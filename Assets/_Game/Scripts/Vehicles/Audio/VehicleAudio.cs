using System.Collections.Generic;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// A car's sounds: engine or electric whine by rpm and speed, horn, tyre squeal, crash, lock chirp and (own car only) the indicator
    /// tick. Voice limit: only the nearest cars within <see cref="MaxDistance"/> make sound (8, or 4 at Low; your own car always);
    /// the others stop their sources so they cost nothing. Sources are made the first time a car becomes audible.
    /// </summary>
    public sealed class VehicleAudio : MonoBehaviour
    {
        public const float MaxDistance = 70f;
        private const float RadioDistance = 28f;
        private const int VoicesHigh = 8;
        private const int VoicesLow = 4;
        private const float SelectInterval = 0.25f;
        private const float FiringPerRpm = 1.6f / 60f;
        private const float EnginePitchBaseHz = 80f;

        private static readonly List<VehicleAudio> all = new List<VehicleAudio>();
        private static VehicleAudio[] ranked = new VehicleAudio[16];
        private static float[] rankedDistance = new float[16];
        private static float nextSelect;
        private static int selectedFrame = -1;

        private VehicleNet car;
        private AudioSource engine;
        private AudioSource horn;
        private AudioSource squeal;
        private AudioSource shots;
        private AudioSource radio;
        private AudioLowPassFilter radioMuffle;
        private bool inside;
        private bool audible;
        private bool wantAudible;
        private int lastHealth = -1;
        private bool lastLocked;
        private bool lastBlink;

        /// <summary>How many cars are making sound now (tests, performance overlay).</summary>
        public static int AudibleCount { get; private set; }

        public bool Audible => audible;

        public void Build(VehicleNet owner)
        {
            car = owner;
            lastLocked = owner.Locked;
        }

        private void OnEnable()
        {
            all.Add(this);
        }

        private void OnDisable()
        {
            all.Remove(this);
            SetAudible(false);
        }

        private void Update()
        {
            if (car == null || !car.IsSpawned)
            {
                return;
            }
            if (selectedFrame != Time.frameCount && Time.unscaledTime >= nextSelect)
            {
                selectedFrame = Time.frameCount;
                nextSelect = Time.unscaledTime + SelectInterval;
                Select();
            }
            if (wantAudible != audible)
            {
                SetAudible(wantAudible);
            }
            VehicleStatus status = car.Status;
            int health = 0;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                health += status.Part(i);
            }
            int drop = lastHealth < 0 ? 0 : lastHealth - health;
            lastHealth = health;
            bool locked = car.Locked;
            bool lockChanged = locked != lastLocked;
            lastLocked = locked;
            if (!audible)
            {
                return;
            }
            if (drop >= 3)
            {
                shots.PlayOneShot(VehicleSoundBank.Crash, Mathf.Clamp(0.35f + drop / 60f, 0.35f, 1f));
            }
            if (lockChanged)
            {
                shots.PlayOneShot(VehicleSoundBank.Chirp, 0.6f);
            }
            if (inside != car.HasLocalPlayer)
            {
                // Your own car sounds as it always did; only what is outside gets quieter (see CabinSound).
                inside = car.HasLocalPlayer;
                engine.bypassListenerEffects = horn.bypassListenerEffects = squeal.bypassListenerEffects = shots.bypassListenerEffects = inside;
            }
            Drive(car.Shown, status);
            Radio();
            Lamps(car.ShownLamps);
        }

        private void Drive(in VehicleSnapshot shown, VehicleStatus status)
        {
            VehicleModelConfig model = car.Model;
            float speed = Mathf.Abs(shown.speed);
            bool electricNow = model.Energy == EnergyKind.Electric || model.Energy == EnergyKind.Hybrid && speed < 50f / 3.6f && shown.rpm < 2600f;
            bool running = status.power > 0 && car.EngineOn;
            if (!running)
            {
                StopLoop(engine);
            }
            else if (electricNow)
            {
                Loop(engine, VehicleSoundBank.Whine);
                engine.pitch = 0.45f + Mathf.Min(speed / 45f, 1.4f);
                engine.volume = 0.05f + Mathf.Min(speed / 40f, 1f) * (shown.Throttle ? 0.4f : 0.22f);
            }
            else
            {
                Loop(engine, VehicleSoundBank.Engine);
                float rpm = Mathf.Max(shown.rpm, 700f);
                engine.pitch = Mathf.Clamp(rpm * FiringPerRpm / EnginePitchBaseHz, 0.2f, 3f);
                engine.volume = shown.Throttle ? 0.75f : 0.4f;
            }
            if (shown.slip > 0.25f && speed > 3f)
            {
                Loop(squeal, VehicleSoundBank.Squeal);
                squeal.volume = Mathf.Clamp01((shown.slip - 0.25f) * 1.6f) * Mathf.Clamp01(speed / 10f) * 0.7f;
                squeal.pitch = 0.9f + Mathf.Min(speed / 60f, 0.3f);
            }
            else
            {
                StopLoop(squeal);
            }
        }

        /// <summary>A radio in somebody else's car, heard from outside: soft and dull with the windows shut.</summary>
        private void Radio()
        {
            VehicleCabin cabin = car.Cabin;
            if (cabin.radio == 0 || inside)
            {
                if (radio != null)
                {
                    StopLoop(radio);
                }
                return;
            }
            if (radio == null)
            {
                GameObject go = new GameObject("Radio");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1f, 0.5f);
                radio = go.AddComponent<AudioSource>();
                Set(radio, true);
                radio.maxDistance = RadioDistance;
                radio.minDistance = 2f;
                radioMuffle = go.AddComponent<AudioLowPassFilter>();
            }
            bool open = cabin.windows != 0;
            Loop(radio, VehicleSoundBank.Music);
            radio.volume = RadioVolume(cabin.radio, open);
            radioMuffle.cutoffFrequency = open ? 5000f : 500f;
        }

        public static float RadioVolume(int percent, bool windowOpen)
        {
            return percent / 100f * (windowOpen ? 0.55f : 0.16f);
        }

        private void Lamps(int lamps)
        {
            if ((lamps & VehicleLamps.Horn) != 0)
            {
                Loop(horn, VehicleSoundBank.Horn);
                horn.volume = 0.9f;
            }
            else
            {
                StopLoop(horn);
            }
            bool blinking = (lamps & (VehicleLamps.IndicatorLeft | VehicleLamps.IndicatorRight | VehicleLamps.Hazards)) != 0;
            bool on = blinking && VehicleLamps.BlinkOn(car.NetworkManager.ServerTime.Time);
            if (on != lastBlink)
            {
                lastBlink = on;
                if (blinking && car.HasLocalPlayer)
                {
                    shots.PlayOneShot(VehicleSoundBank.Tick, on ? 0.5f : 0.3f);
                }
            }
        }

        private static void Loop(AudioSource source, AudioClip clip)
        {
            if (source.clip != clip)
            {
                source.clip = clip;
                source.Play();
            }
            else if (!source.isPlaying)
            {
                source.Play();
            }
        }

        private static void StopLoop(AudioSource source)
        {
            if (source.isPlaying)
            {
                source.Stop();
            }
        }

        private void SetAudible(bool value)
        {
            audible = value;
            if (value && engine == null)
            {
                engine = MakeSource(true);
                horn = MakeSource(true);
                squeal = MakeSource(true);
                shots = MakeSource(false);
            }
            if (engine == null)
            {
                return;
            }
            if (!value)
            {
                engine.Stop();
                horn.Stop();
                squeal.Stop();
                shots.Stop();
                if (radio != null)
                {
                    radio.Stop();
                }
            }
        }

        private AudioSource MakeSource(bool loop)
        {
            AudioSource source = gameObject.AddComponent<AudioSource>();
            Set(source, loop);
            return source;
        }

        private static void Set(AudioSource source, bool loop)
        {
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 4f;
            source.maxDistance = MaxDistance;
            source.dopplerLevel = 0f;
            source.priority = 100;
        }

        /// <summary>Marks the nearest cars audible (own car first). No allocations: a small insertion-sorted array.</summary>
        private static void Select()
        {
            Camera cam = Camera.main;
            Vector3 listener = cam != null ? cam.transform.position : Vector3.zero;
            int voices = QualityTier.Current == GraphicsPreset.Low ? VoicesLow : VoicesHigh;
            if (ranked.Length < voices)
            {
                ranked = new VehicleAudio[voices];
                rankedDistance = new float[voices];
            }
            int count = 0;
            for (int i = 0; i < all.Count; i++)
            {
                VehicleAudio audio = all[i];
                audio.wantAudible = false;
                if (audio.car == null || !audio.car.IsSpawned)
                {
                    continue;
                }
                float d = audio.car.HasLocalPlayer ? -1f : (audio.transform.position - listener).sqrMagnitude;
                if (d > MaxDistance * MaxDistance)
                {
                    continue;
                }
                int at = count < voices ? count : voices;
                while (at > 0 && rankedDistance[at - 1] > d)
                {
                    if (at < voices)
                    {
                        ranked[at] = ranked[at - 1];
                        rankedDistance[at] = rankedDistance[at - 1];
                    }
                    at--;
                }
                if (at < voices)
                {
                    ranked[at] = audio;
                    rankedDistance[at] = d;
                    if (count < voices)
                    {
                        count++;
                    }
                }
            }
            for (int i = 0; i < count; i++)
            {
                ranked[i].wantAudible = true;
                ranked[i] = null;
            }
            AudibleCount = count;
        }
    }
}
