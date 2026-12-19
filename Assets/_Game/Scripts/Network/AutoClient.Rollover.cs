#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for gears and rollovers: gear P|R|N|D (moves the own lever), gearwatch seconds (writes down the letters this
    /// client sees on the nearest car, each with its speed), untiloff and untilon seconds (until the nearest car is off or on its wheels for
    /// this client and lies still; with the word broken also until this client sees the broken engine), pushcar seconds (holds the interact key on it until it stands again).
    /// </summary>
    public partial class AutoClient
    {
        private const float GearRange = 40f;

        private static IEnumerator RolloverStep(string[] words)
        {
            switch (words[0])
            {
                case "gear":
                {
                    VehicleNet.TestThrottle = float.IsNaN(VehicleNet.TestThrottle) ? 0f : VehicleNet.TestThrottle;
                    VehicleNet.TestShift = words[1] == "P" ? GearShift.Park : words[1] == "R" ? GearShift.Reverse : words[1] == "N" ? GearShift.Neutral : GearShift.Drive;
                    yield return new WaitForSecondsRealtime(1f);
                    Say("gear " + words[1] + " shows " + (VehicleNet.LocalVehicle != null ? VehicleNet.LocalVehicle.Shown.GearLetter.ToString() : "nothing"));
                    break;
                }
                case "gearwatch":
                {
                    float until = Time.unscaledTime + Number(words, 1);
                    string seen = string.Empty;
                    char last = ' ';
                    float forward = 0f;
                    float back = 0f;
                    while (Time.unscaledTime < until)
                    {
                        VehicleNet car = NearestCar(GearRange);
                        if (car != null)
                        {
                            char letter = car.Shown.GearLetter;
                            seen += letter != last ? letter.ToString() : string.Empty;
                            last = letter;
                            forward = Mathf.Max(forward, car.Shown.speed);
                            back = Mathf.Min(back, car.Shown.speed);
                        }
                        yield return null;
                    }
                    Say("gearwatch " + seen + " forward " + Mathf.RoundToInt(forward * 3.6f) + " back " + Mathf.RoundToInt(-back * 3.6f));
                    break;
                }
                case "untiloff":
                case "untilon":
                {
                    bool off = words[0] == "untiloff";
                    float until = Time.unscaledTime + Number(words, 1);
                    VehicleNet car = NearestCar(GearRange);
                    while (Time.unscaledTime < until && (car == null || car.OffWheels != off))
                    {
                        yield return null;
                        car = NearestCar(GearRange);
                    }
                    // Only compare when the car lies (or stands) still; the engine is decided then as well.
                    float still = 0f;
                    float lastRoll = 999f;
                    while (Time.unscaledTime < until && car != null && still < 2f)
                    {
                        still = Mathf.Abs(Mathf.DeltaAngle(lastRoll, car.Shown.roll)) < 0.05f ? still + Time.unscaledDeltaTime : 0f;
                        lastRoll = car.Shown.roll;
                        yield return null;
                    }
                    // A car can balance on its edge for seconds and fall back; the server then throws it again.
                    while (words.Length > 2 && Time.unscaledTime < until && car != null && !(car.Status.EngineBroken && car.OffWheels == off))
                    {
                        yield return null;
                    }
                    Say(words[0] + (car == null ? " none" : " " + (car.OffWheels == off ? "yes" : "no") + " roll " + Mathf.RoundToInt(Mathf.Abs(Mathf.DeltaAngle(0f, car.Shown.roll)))
                        + " engine " + (car.Status.EngineBroken ? "broken" : "fine")));
                    break;
                }
                case "pushcar":
                {
                    float start = Time.unscaledTime;
                    float until = start + Number(words, 1);
                    float progress = 0f;
                    int people = 0;
                    VehicleNet car = NearestCar(GearRange);
                    while (Time.unscaledTime < until && car != null && car.OffWheels)
                    {
                        car.RequestPush();
                        progress = Mathf.Max(progress, car.PushProgress);
                        people = Mathf.Max(people, car.PushPeople);
                        yield return null;
                    }
                    Say("pushcar " + (car != null && !car.OffWheels ? "stands" : "still down") + " people " + people + " progress " + Mathf.RoundToInt(progress * 100f) + " seconds "
                        + (Time.unscaledTime - start).ToString("0.0", CultureInfo.InvariantCulture));
                    break;
                }
                default:
                    yield return WorldStep(words);
                    break;
            }
        }
    }
}
#endif
