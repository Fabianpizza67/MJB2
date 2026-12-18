#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using System.Text;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for how well cars agree over the network: weave throttle seconds steer (swings the wheel left and right
    /// as a steering wheel would) and carwatch seconds (waits until a car drives, writes down where this client sees it until it stands).
    /// </summary>
    public partial class AutoClient
    {
        private const float WeaveSeconds = 2.5f;
        private const float SampleSeconds = 0.1f;

        private static IEnumerator Weave(float throttle, float seconds, float steer)
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            int before = VehicleNet.ShownCorrections;
            VehicleNet.TestDirect = true;
            VehicleNet.TestThrottle = throttle;
            VehicleNet.TestBrake = 0f;
            float start = Time.unscaledTime;
            float top = 0f;
            while (Time.unscaledTime - start < seconds)
            {
                VehicleNet.TestSteer = steer * Mathf.Sin((Time.unscaledTime - start) * 2f * Mathf.PI / WeaveSeconds);
                top = car != null ? Mathf.Max(top, car.Shown.speed * 3.6f) : top;
                yield return null;
            }
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestDirect = false;
            Say("weave top " + Mathf.RoundToInt(top).ToString(CultureInfo.InvariantCulture) + " kmh corrections " + (VehicleNet.ShownCorrections - before) + " largest "
                + Millimetres(car != null && car.Predictor != null ? car.Predictor.LargestCorrection : 0f) + " mm");
        }

        /// <summary>Samples, the biggest jump (movement in one frame beyond what the speed explains) and where the car ends.</summary>
        private static IEnumerator CarWatch(float seconds)
        {
            VehicleNet car = null;
            float until = Time.unscaledTime + seconds;
            while (car == null && Time.unscaledTime < until)
            {
                for (int i = 0; i < VehicleNet.All.Count && car == null; i++)
                {
                    car = Mathf.Abs(VehicleNet.All[i].Shown.speed) > 1f ? VehicleNet.All[i] : null;
                }
                yield return null;
            }
            if (car == null)
            {
                Say("carwatch saw nothing drive");
                yield break;
            }
            StringBuilder path = new StringBuilder();
            Vector3 last = car.Shown.position;
            float jump = 0f;
            float stood = 0f;
            float nextSample = 0f;
            while (stood < 1f && Time.unscaledTime < until)
            {
                yield return null;
                Vector3 now = car.Shown.position;
                float speed = Mathf.Abs(car.Shown.speed);
                jump = Mathf.Max(jump, Vector3.Distance(now, last) - speed * Time.unscaledDeltaTime);
                last = now;
                stood = speed < 0.05f ? stood + Time.unscaledDeltaTime : 0f;
                if (Time.unscaledTime >= nextSample)
                {
                    nextSample = Time.unscaledTime + SampleSeconds;
                    path.Append(' ').Append(Millimetres(now.x)).Append(',').Append(Millimetres(now.z));
                }
            }
            Say("carwatch jump " + Millimetres(jump) + " mm end " + Millimetres(last.x) + "," + Millimetres(last.z) + " path" + path);
        }

        private static string Millimetres(float metres)
        {
            return Mathf.RoundToInt(metres * 1000f).ToString(CultureInfo.InvariantCulture);
        }
    }
}
#endif
