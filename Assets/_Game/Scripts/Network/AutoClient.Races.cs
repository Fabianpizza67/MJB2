#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using CityGame.Core;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Race steps of the test client: task (the line in the corner), untiltask words_in_it, racelap kmh side (waits for green, drives the circuit by itself so
    /// many metres right of the middle until the race says it has finished), sinkcar (drives on until the car is in the water).
    /// </summary>
    public partial class AutoClient
    {
        private static string TaskText => (LifeClient.Task.text ?? string.Empty).Replace('\n', '/');
        private static bool Racing => TaskText.Contains("Race: lap");

        private static IEnumerator RaceStep(string[] words)
        {
            switch (words[0])
            {
                case "task":
                    Say("task '" + TaskText + "'");
                    break;
                case "untiltask":
                {
                    string wanted = words[1].Replace('_', ' ');
                    float until = Time.unscaledTime + 200f;
                    while (!TaskText.Contains(wanted) && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    Say("untiltask '" + TaskText + "'");
                    break;
                }
                case "racelap":
                    yield return RaceLap(Number(words, 1), Number(words, 2));
                    break;
                case "sinkcar":
                    yield return SinkCar();
                    break;
                default:
                    yield return VoiceStep(words);
                    break;
            }
        }

        private static IEnumerator RaceLap(float kmh, float side)
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car == null)
            {
                Say("racelap: FAILED, not in a car");
                yield break;
            }
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 0f;
            float until = Time.unscaledTime + 200f;
            while (!Racing && Time.unscaledTime < until)
            {
                yield return null;
            }
            Say("racelap: green, '" + TaskText + "'");
            float[] t = CoastData.Current.track;
            int n = t.Length / 2;
            float began = Time.unscaledTime;
            until = began + 300f;
            float top = 0f;
            while (Racing && Time.unscaledTime < until)
            {
                Vector3 at = car.Shown.position;
                float speed = Mathf.Abs(car.Shown.speed);
                top = Mathf.Max(top, speed);
                int near = 0;
                float best = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    float d = (new Vector2(t[i * 2], t[i * 2 + 1]) - new Vector2(at.x, at.z)).sqrMagnitude;
                    if (d < best)
                    {
                        best = d;
                        near = i;
                    }
                }
                float turn = Bearing(car, t, near + 2 + Mathf.RoundToInt(speed * 0.12f), side);
                float bend = Mathf.Abs(Bearing(car, t, near + 4 + Mathf.RoundToInt(speed * 0.5f), side));
                float want = Mathf.Lerp(kmh, 32f, Mathf.Clamp01(bend / 40f)) / 3.6f;
                VehicleNet.TestSteer = Mathf.Clamp(turn / 28f, -1f, 1f);
                VehicleNet.TestThrottle = speed < want ? 0.8f : 0f;
                VehicleNet.TestBrake = speed > want + 2f ? 0.5f : 0f;
                yield return null;
            }
            Say(string.Format(CultureInfo.InvariantCulture, "racelap: {0:F1} s, top {1:F0} km/h, '{2}', '{3}'", Time.unscaledTime - began, top * 3.6f, TaskText, GameMessages.Last));
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestBrake = 1f;
            yield return new WaitForSecondsRealtime(4f);
        }

        /// <summary>Degrees to a point of the track ahead, to the right is more.</summary>
        private static float Bearing(VehicleNet car, float[] t, int i, float side)
        {
            int n = t.Length / 2;
            Vector2 a = new Vector2(t[i % n * 2], t[i % n * 2 + 1]);
            Vector2 b = new Vector2(t[(i + 1) % n * 2], t[(i + 1) % n * 2 + 1]);
            Vector2 along = (b - a).normalized;
            Vector2 to = a + new Vector2(along.y, -along.x) * side - new Vector2(car.Shown.position.x, car.Shown.position.z);
            Vector3 forward = car.transform.forward;
            return Vector3.SignedAngle(new Vector3(forward.x, 0f, forward.z), new Vector3(to.x, 0f, to.y), Vector3.up);
        }

        private static IEnumerator SinkCar()
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car == null)
            {
                Say("sinkcar: FAILED, not in a car");
                yield break;
            }
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestThrottle = 0.7f;
            float until = Time.unscaledTime + 60f;
            while (car.Shown.position.y > -2.5f && Time.unscaledTime < until)
            {
                yield return null;
            }
            VehicleNet.TestThrottle = 0f;
            yield return new WaitForSecondsRealtime(1f);
            Say("sinkcar " + car.Plate + " at " + car.Shown.position + ", '" + GameMessages.Last + "'");
        }
    }
}
#endif
