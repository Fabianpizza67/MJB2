using System.Collections.Generic;
using System.Diagnostics;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Runs all car sounds from one place, once a frame after the cars moved. Four times a second it picks who is heard: the nearest few cars
    /// with everything, the next few with one plain loop, the rest silent. Sirens carry farther and are picked on their own. No garbage.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class CarSoundMixer : MonoBehaviour
    {
        private const float SelectInterval = 0.25f;
        private const int MostSirens = 3;
        /// <summary>Who is already heard stays a little longer, so two cars at the same distance do not take turns.</summary>
        private const float Keep = 0.9f;

        private static readonly List<VehicleAudio> Cars = new List<VehicleAudio>(64);
        private static readonly int[] Picked = new int[16];
        private static float[] distances = new float[64];
        private static CarSoundMixer instance;

        private static float nextSelect;

        public static int FullCount { get; private set; }
        public static int SimpleCount { get; private set; }
        public static int SirenCount { get; private set; }

        /// <summary>Milliseconds the car sounds took on the main thread in the last frame.</summary>
        public static float FrameMilliseconds { get; private set; }

        // For the cars, this frame:
        internal static Vector3 Ear { get; private set; }
        internal static Vector3 EarVelocity { get; private set; }
        internal static bool HighDetail { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Clear()
        {
            Cars.Clear();
            instance = null;
            nextSelect = 0f;
            FullCount = SimpleCount = SirenCount = 0;
        }

        public static void Add(VehicleAudio car)
        {
            CarSoundBank.Warm();
            if (!Cars.Contains(car))
            {
                Cars.Add(car);
            }
            if (instance == null)
            {
                GameObject go = new GameObject("Car Sounds");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<CarSoundMixer>();
            }
        }

        public static void Remove(VehicleAudio car)
        {
            Cars.Remove(car);
        }

        private void LateUpdate()
        {
            TickAll();
        }

        /// <summary>One frame of all car sounds.</summary>
        public static void TickAll()
        {
            long start = Stopwatch.GetTimestamp();
            CityGame.Audio.EngineDucking.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            if (!CarSoundBank.Ready)
            {
                CarSoundBank.Tick();
            }
            else
            {
                Listen();
                if (Time.unscaledTime >= nextSelect)
                {
                    nextSelect = Time.unscaledTime + SelectInterval;
                    Select();
                }
                float dt = Mathf.Min(Time.deltaTime, 0.1f);
                for (int i = 0; i < Cars.Count; i++)
                {
                    Cars[i].Tick(dt);
                }
            }
            FrameMilliseconds = (Stopwatch.GetTimestamp() - start) * 1000f / Stopwatch.Frequency;
        }

        private static void Listen()
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Ear = cam.transform.position;
            }
            VehicleNet own = VehicleNet.LocalVehicle;
            EarVelocity = own != null ? Velocity(own.Shown) : Vector3.zero;
        }

        internal static Vector3 Velocity(in VehicleSnapshot shown)
        {
            float yaw = shown.yaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(yaw) * shown.speed, 0f, Mathf.Cos(yaw) * shown.speed);
        }

        private static void Select()
        {
            GraphicsPreset preset = QualityTier.Current;
            HighDetail = preset == GraphicsPreset.High;
            if (distances.Length < Cars.Count)
            {
                distances = new float[Mathf.NextPowerOfTwo(Cars.Count)];
            }
            for (int i = 0; i < Cars.Count; i++)
            {
                VehicleAudio car = Cars[i];
                car.Wanted = CarSoundLevel.Silent;
                car.SirenWanted = false;
                distances[i] = !car.Usable ? float.MaxValue : car.Own ? -1f : Vector3.Distance(car.transform.position, Ear) * (car.Level == CarSoundLevel.Full ? Keep : 1f);
            }
            int full = CarSoundRules.Full(preset);
            int count = NearestPick.Pick(distances, Cars.Count, CarSoundRules.MaxDistance, full + CarSoundRules.Simple(preset), Picked);
            for (int i = 0; i < count; i++)
            {
                Cars[Picked[i]].Wanted = i < full ? CarSoundLevel.Full : CarSoundLevel.Simple;
            }
            FullCount = Mathf.Min(count, full);
            SimpleCount = count - FullCount;
            for (int i = 0; i < Cars.Count; i++)
            {
                distances[i] = Cars[i].Usable && Cars[i].SirenOn ? distances[i] : float.MaxValue;
            }
            SirenCount = NearestPick.Pick(distances, Cars.Count, CarSoundRules.SirenDistance, MostSirens, Picked);
            for (int i = 0; i < SirenCount; i++)
            {
                Cars[Picked[i]].SirenWanted = true;
            }
        }
    }
}
