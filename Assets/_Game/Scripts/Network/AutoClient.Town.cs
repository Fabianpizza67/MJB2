#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Player;
using CityGame.Town;
using CityGame.Town.Scene;
using CityGame.Vehicles;
using Unity.Netcode;
using Unity.Profiling;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Town steps of the test client: town (what is shown), townlook Kind [metres] (turns to the nearest one within so many metres, waits at most 20 s for it),
    /// frames seconds name (frame times and draw calls), cruise kmh seconds x z (drives the car it sits in to a point at a speed),
    /// ram Kind seconds (drives the car it sits in at the nearest one), townshow Kind metres turned [speed] (puts one there, only on this screen), admintab number (opens F10 there, for admins).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator TownStep(string[] words)
        {
            Transform self = NetworkManager.Singleton.LocalClient.PlayerObject.transform;
            switch (words[0])
            {
                case "town":
                    Say(TownScene.Describe());
                    break;
                case "townlook":
                {
                    TownKind kind = (TownKind)System.Enum.Parse(typeof(TownKind), words[1]);
                    float within = words.Length > 2 ? Number(words, 2) : 30f;
                    float until = Time.unscaledTime + 20f;
                    Vector3 at = Vector3.zero;
                    bool found = false;
                    while (Time.unscaledTime < until && !(found = TownScene.Nearest(kind, self.position, out at) && Vector3.Distance(at, self.position) < within))
                    {
                        yield return null;
                    }
                    PlayerView view = self.GetComponent<PlayerView>();
                    for (int i = 0; i < 20 && found; i++)
                    {
                        TownScene.Nearest(kind, self.position, out at);
                        view.TestLookAt(at + Vector3.up);
                        yield return null;
                    }
                    Say("townlook " + words[1] + (found ? " at " + Vector3.Distance(at, self.position).ToString("F0", CultureInfo.InvariantCulture) + " m" : ": none"));
                    break;
                }
                case "townshow":
                {
                    TownKind kind = (TownKind)System.Enum.Parse(typeof(TownKind), words[1]);
                    Vector3 ahead = self.position + self.forward * Number(words, 2);
                    float turned = self.eulerAngles.y + Number(words, 3);
                    float speed = words.Length > 4 ? Number(words, 4) : 0f;
                    for (int i = 0; i < 12; i++)
                    {
                        TownMove move = new TownMove { at = ahead + Quaternion.Euler(0f, turned, 0f) * Vector3.forward * (speed * i * 0.1f), yaw = turned, speed = speed };
                        if (i == 0)
                        {
                            TownScene.Came(new TownLook { id = (ushort)(500 + (int)kind), kind = kind }, move);
                        }
                        else
                        {
                            TownScene.Moved((ushort)(500 + (int)kind), move, i);
                        }
                        yield return new WaitForSecondsRealtime(0.1f);
                    }
                    break;
                }
                case "admintab":
                    Object.FindAnyObjectByType<UI.AdminPanel>().TestShow((int)Number(words, 1), words.Length > 2 ? words[2] : string.Empty);
                    break;
                case "frames":
                    yield return Frames(Number(words, 1), words.Length > 2 ? words[2] : string.Empty);
                    break;
                case "cruise":
                    yield return Cruise(Number(words, 1), Number(words, 2), () => new Vector3(Number(words, 3), 0f, Number(words, 4)), words[0]);
                    break;
                case "ram":
                {
                    TownKind kind = (TownKind)System.Enum.Parse(typeof(TownKind), words[1]);
                    Vector3 last = self.position;
                    yield return Cruise(55f, Number(words, 2), () => TownScene.Nearest(kind, VehicleNet.LocalVehicle != null ? VehicleNet.LocalVehicle.transform.position : last, out Vector3 at) ? last = at : last, "ram");
                    break;
                }
            }
        }

        private static IEnumerator Frames(float seconds, string name)
        {
            List<float> times = new List<float>(8192);
            using (ProfilerRecorder draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count"))
            using (ProfilerRecorder triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count"))
            using (ProfilerRecorder main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 512))
            {
                float until = Time.unscaledTime + seconds;
                double work = 0d;
                while (Time.unscaledTime < until)
                {
                    // As fast as it can: the settings of the game put their limit back all the time.
                    QualitySettings.vSyncCount = 0;
                    Application.targetFrameRate = -1;
                    yield return null;
                    times.Add(Time.unscaledDeltaTime * 1000f);
                    work += main.LastValue * 1e-6d;
                }
                times.Sort();
                Say(string.Format(CultureInfo.InvariantCulture, "frames {0} {1}: middle {2:F2} ms, 95% under {3:F2}, 99% under {4:F2}, longest {5:F1}, main thread {6:F2}, {7} draw calls, {8}k triangles, {9} frames; {10}", name,
                    Settings.QualityTier.Current, times[times.Count / 2], times[(int)(times.Count * 0.95f)], times[(int)(times.Count * 0.99f)], times[times.Count - 1], work / times.Count, draws.LastValue, triangles.LastValue / 1000,
                    times.Count, TownScene.Describe()));
            }
        }

        /// <summary>The names of what stands close to the own car.</summary>
        private static string Around(Transform car)
        {
            string text = string.Empty;
            foreach (Collider c in Physics.OverlapBox(car.position + Vector3.up * 1.2f, new Vector3(1.6f, 1f, 2.9f), car.rotation))
            {
                if (!c.transform.IsChildOf(car))
                {
                    text += " [" + (c.transform.parent != null ? c.transform.parent.name + "/" : string.Empty) + c.name + " " + c.GetType().Name + "]";
                }
            }
            return text.Length > 0 ? text : " nothing with a collider";
        }

        private static IEnumerator Cruise(float kmh, float seconds, System.Func<Vector3> goal, string name)
        {
            float until = Time.unscaledTime + seconds;
            float top = 0f;
            float left = 0f;
            float still = 0f;
            while (Time.unscaledTime < until && VehicleNet.LocalVehicle != null)
            {
                VehicleNet car = VehicleNet.LocalVehicle;
                Vector3 way = goal() - car.transform.position;
                way.y = 0f;
                left = way.magnitude;
                if (left < 6f && name == "cruise")
                {
                    break;
                }
                float speed = Mathf.Abs(car.Shown.speed) * 3.6f;
                top = Mathf.Max(top, speed);
                still = speed < 3f ? still + Time.unscaledDeltaTime : 0f;
                if (still > 3f)
                {
                    still = -100f;
                    Say(name + ": stuck at " + car.transform.position.ToString("F1") + " against" + Around(car.transform));
                }
                float angle = Vector3.SignedAngle(car.transform.forward, way, Vector3.up);
                VehicleNet.TestSteer = Mathf.Clamp(angle / 25f, -1f, 1f);
                // Slower before the end and while it still has to turn round.
                float wish = Mathf.Min(kmh, name == "ram" ? 36f + left : 14f + left * 0.9f);
                wish = Mathf.Abs(angle) > 35f ? Mathf.Min(wish, 14f) : wish;
                VehicleNet.TestThrottle = Mathf.Clamp01((wish - speed) * 0.12f);
                VehicleNet.TestBrake = speed > wish + 4f ? Mathf.Clamp01((speed - wish) * 0.05f) : 0f;
                yield return null;
            }
            VehicleNet.TestThrottle = VehicleNet.TestSteer = 0f;
            VehicleNet.TestBrake = 0f;
            Say(string.Format(CultureInfo.InvariantCulture, "{0}: top {1:F0} km/h, {2:F0} m left, {3}", name, top, left, VehicleNet.LocalVehicle != null ? "in the car" : "not in a car"));
        }
    }
}
#endif
