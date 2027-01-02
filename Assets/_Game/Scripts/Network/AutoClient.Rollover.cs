#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Globalization;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for gears and rollovers: gear P|R|N|D (moves the own lever), downshift S|M release steer (by hand from the speed it
    /// has to a gear that is two too low, with the clutch let up in so many seconds, and how well the server agrees), gearwatch seconds (writes down the letters this
    /// client sees on the nearest car, each with its speed), untiloff and untilon seconds (until the nearest car is off or on its wheels for
    /// this client and lies still; with the word broken also until this client sees the broken engine), pushcar seconds (holds the interact key on it until it stands again).
    /// </summary>
    public partial class AutoClient
    {
        private const float GearRange = 40f;

        private static IEnumerator Downshift(GearMode mode, float release, float steer)
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car == null || car.Predictor == null)
            {
                Say("downshift: drives nothing");
                yield break;
            }
            VehicleTuning t = VehicleConfigStore.Tuning(car.ModelIndex, 5);
            float from = car.Shown.speed;
            int gear = 1;
            while (gear < t.gears && t.Rpm(Mathf.Max(0f, from), gear) > t.redlineRpm)
            {
                gear++;
            }
            gear = Mathf.Max(1, gear - 2);
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestSteer = steer;
            VehicleNet.TestMode = mode;
            VehicleNet.TestClutch = mode == GearMode.Manual ? 1f : 0f;
            yield return new WaitForSecondsRealtime(0.1f);
            VehicleNet.TestShift = (GearShift)((int)GearShift.Gear1 + gear - 1);
            yield return new WaitForSecondsRealtime(0.1f);
            int before = car.Predictor.Corrections;
            int shownBefore = VehicleNet.ShownCorrections;
            float most = 0f;
            float began = Time.unscaledTime;
            int low = car.Predictor.Current.gear;
            while (car != null && Time.unscaledTime - began < release + 2.5f)
            {
                VehicleNet.TestClutch = mode == GearMode.Manual ? Mathf.Clamp01(1f - (Time.unscaledTime - began) / Mathf.Max(0.02f, release)) : 0f;
                most = Mathf.Max(most, car.Predictor.Current.rpm / t.redlineRpm);
                yield return null;
            }
            Say("downshift " + mode + " to " + gear + " at " + (from * 3.6f).ToString("F0") + " kmh: gear " + low + ", revs " + most.ToString("F2") + " redlines, then " + (car.Shown.speed * 3.6f).ToString("F0")
                + " kmh, corrections " + (car.Predictor.Corrections - before) + ", seen " + (VehicleNet.ShownCorrections - shownBefore) + ", largest so far " + Millimetres(car.Predictor.LargestCorrection) + " mm");
            VehicleNet.TestMode = GearMode.Automatic;
            VehicleNet.TestClutch = 0f;
            VehicleNet.TestShift = GearShift.Drive;
        }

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
                case "downshift":
                    yield return Downshift(words[1] == "M" ? GearMode.Manual : GearMode.Sequential, Number(words, 2), words.Length > 3 ? Number(words, 3) : 0f);
                    break;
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
