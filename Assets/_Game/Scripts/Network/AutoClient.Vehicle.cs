#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using System.Text;
using CityGame.Player;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Car steps of the test client: untilcar (waits for a car within 8 m), car (asks to get in the nearest car), drive throttle seconds
    /// steer, brake seconds, carcheat factor (multiplies the own car's power on this computer only, as a cheater would), exitcar, lockcar,
    /// cars (what this client sees of every car: plate, driver, speed, position).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator VehicleStep(string[] words)
        {
            switch (words[0])
            {
                case "untilcar":
                {
                    float until = Time.unscaledTime + 60f;
                    while (Time.unscaledTime < until && NearestCar(8f) == null)
                    {
                        yield return null;
                    }
                    VehicleNet found = NearestCar(8f);
                    Say("untilcar " + (found != null ? found.Plate : "none"));
                    break;
                }
                case "car":
                {
                    VehicleNet car = NearestCar(8f);
                    if (car == null)
                    {
                        Say("car none");
                        break;
                    }
                    car.RequestEnter();
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("car " + (car.HasLocalPlayer ? "in" : "refused") + " seat " + car.Seats.SeatOf(NetworkManager.Singleton.LocalClientId)
                        + " driver " + car.IsLocalDriver);
                    break;
                }
                case "drive":
                {
                    VehicleNet car = VehicleNet.LocalVehicle;
                    VehicleNet.TestThrottle = Number(words, 1);
                    VehicleNet.TestBrake = 0f;
                    VehicleNet.TestSteer = words.Length > 3 ? Number(words, 3) : 0f;
                    float top = 0f;
                    float until = Time.unscaledTime + Number(words, 2);
                    while (Time.unscaledTime < until)
                    {
                        if (car != null)
                        {
                            top = Mathf.Max(top, Mathf.Abs(car.Shown.speed) * 3.6f);
                        }
                        yield return null;
                    }
                    Say("drive top " + Mathf.RoundToInt(top).ToString(CultureInfo.InvariantCulture) + " kmh corrections " + VehicleNet.ShownCorrections);
                    break;
                }
                case "brake":
                {
                    VehicleNet car = VehicleNet.LocalVehicle;
                    VehicleNet.TestThrottle = 0f;
                    VehicleNet.TestBrake = 1f;
                    VehicleNet.TestSteer = 0f;
                    // Let go once stopped: holding the brake at a standstill engages reverse.
                    float until = Time.unscaledTime + Number(words, 1);
                    while (Time.unscaledTime < until && (car == null || Mathf.Abs(car.Shown.speed) > 0.4f))
                    {
                        yield return null;
                    }
                    VehicleNet.TestBrake = 0f;
                    VehicleNet.TestHandbrake = true;
                    yield return new WaitForSecondsRealtime(0.3f);
                    VehicleNet.TestHandbrake = false;
                    Say("brake speed " + (car != null ? Mathf.RoundToInt(Mathf.Abs(car.Shown.speed) * 3.6f) : -1));
                    break;
                }
                case "weave":
                    yield return Weave(Number(words, 1), Number(words, 2), Number(words, 3));
                    break;
                case "carwatch":
                    yield return CarWatch(Number(words, 1));
                    break;
                case "carcheat":
                    VehicleNet.TestPowerCheat = Number(words, 1);
                    Say("carcheat " + words[1]);
                    break;
                case "exitcar":
                {
                    VehicleNet car = VehicleNet.LocalVehicle;
                    VehicleNet.TestThrottle = float.NaN;
                    if (car != null)
                    {
                        car.RequestExit();
                    }
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("exitcar " + (VehicleNet.LocalVehicle == null ? "out" : "still in"));
                    break;
                }
                case "lockcar":
                {
                    VehicleNet car = VehicleNet.LocalVehicle ?? NearestCar(25f);
                    if (car != null)
                    {
                        car.RequestToggleLock();
                    }
                    yield return new WaitForSecondsRealtime(1f);
                    Say("lockcar " + (car != null ? car.Locked.ToString() : "none"));
                    break;
                }
                case "cars":
                {
                    StringBuilder seen = new StringBuilder();
                    for (int i = 0; i < VehicleNet.All.Count; i++)
                    {
                        VehicleNet car = VehicleNet.All[i];
                        Vector3 p = car.Shown.position;
                        seen.Append(" [").Append(car.Plate).Append(" driver ").Append(car.Driver == VehicleSeats.Empty ? "-" : car.Driver.ToString())
                            .Append(" kmh ").Append(Mathf.RoundToInt(Mathf.Abs(car.Shown.speed) * 3.6f))
                            .Append(" at ").Append(Mathf.RoundToInt(p.x)).Append(',').Append(Mathf.RoundToInt(p.z)).Append(']');
                    }
                    Say("cars " + VehicleNet.All.Count + seen);
                    break;
                }
                default:
                    yield return WorldStep(words);
                    break;
            }
        }

        private static VehicleNet NearestCar(float range)
        {
            NetworkObject own = PlayerRegistry.Get(NetworkManager.Singleton.LocalClientId);
            if (own == null)
            {
                return null;
            }
            VehicleNet best = null;
            float bestDistance = range * range;
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                float d = (VehicleNet.All[i].transform.position - own.transform.position).sqrMagnitude;
                if (d < bestDistance)
                {
                    bestDistance = d;
                    best = VehicleNet.All[i];
                }
            }
            return best;
        }
    }
}
#endif
