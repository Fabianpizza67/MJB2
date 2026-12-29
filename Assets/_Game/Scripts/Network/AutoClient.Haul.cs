#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for trucks with a trailer: couple (couples or lets go, as the key does), backup seconds (backs up until a trailer is in reach),
    /// agree throttle seconds steer (drives and tells every correction), rig (what this client sees of every truck with a trailer) bunk (to bed or up again), bunkstate and rigwatch seconds (how well truck and trailer stay together on this screen).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator HaulStep(string[] words)
        {
            switch (words[0])
            {
                case "couple":
                {
                    VehicleNet truck = VehicleNet.LocalVehicle;
                    truck?.RequestCoupling();
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("couple: " + (truck == null ? "in no truck" : truck.Trailer != null ? "with " + truck.Trailer.Plate : "without a trailer"));
                    break;
                }
                case "backup":
                {
                    VehicleNet truck = VehicleNet.LocalVehicle;
                    float until = Time.unscaledTime + Number(words, 1);
                    VehicleNet.TestThrottle = 0.35f;
                    VehicleNet.TestBrake = 0f;
                    VehicleNet.TestSteer = 0f;
                    VehicleNet.TestShift = GearShift.Reverse;
                    while (truck != null && truck.TrailerInReach() == null && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    VehicleNet.TestThrottle = 0f;
                    VehicleNet.TestBrake = 1f;
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("backup: " + (truck != null && truck.TrailerInReach() != null ? "in reach of " + truck.TrailerInReach().Plate : "no trailer in reach"));
                    break;
                }
                case "rig":
                    for (int i = 0; i < VehicleNet.All.Count; i++)
                    {
                        VehicleNet truck = VehicleNet.All[i];
                        if (truck.Model.IsSemi)
                        {
                            Say("rig " + truck.Plate + " at " + truck.Shown.position.ToString("F1") + " yaw " + truck.Shown.yaw.ToString("F0") + (truck.Trailer == null ? ", no trailer"
                                : ", trailer " + truck.Trailer.Plate + " yaw " + truck.Trailer.VisualRoot.eulerAngles.y.ToString("F0") + ", pin off by " + Millimetres(PinOff(truck)) + " mm"));
                        }
                    }
                    break;
                case "agree":
                    yield return Agree(Number(words, 1), Number(words, 2), words.Length > 3 ? Number(words, 3) : 0f);
                    break;
                case "bunk":
                {
                    VehicleNet truck = VehicleNet.LocalVehicle;
                    if (truck == null)
                    {
                        Say("bunk: in no truck");
                        break;
                    }
                    bool braked = truck.Cabin.Handbrake;
                    VehicleNet.TestThrottle = 0f;
                    VehicleNet.TestBrake = 0f;
                    VehicleNet.TestHandbrake = true;
                    yield return new WaitForSecondsRealtime(0.7f);
                    truck.RequestCabin(CabinAction.Bunk);
                    yield return new WaitForSecondsRealtime(0.7f);
                    VehicleNet.TestHandbrake = false;
                    VehicleNet.TestThrottle = float.NaN;
                    Say("bunk: " + BunkText(truck) + ", handbrake when getting in " + braked);
                    break;
                }
                case "bunkstate":
                    Say("bunkstate: " + (VehicleNet.LocalVehicle != null ? BunkText(VehicleNet.LocalVehicle) : "in no vehicle"));
                    break;
                case "rigwatch":
                    yield return RigWatch(Number(words, 1));
                    break;
                default:
                    Say("unknown step " + words[0]);
                    break;
            }
        }

        private static string BunkText(VehicleNet truck)
        {
            int seat = truck.Seats.SeatOf(NetworkManager.Singleton.LocalClientId);
            return "seat " + seat + " of " + truck.Plate + (seat >= 0 && truck.Cabin.Resting(seat) ? ", in bed" : ", not in bed");
        }

        /// <summary>Drives, and says where and by how much the server put the own vehicle right.</summary>
        private static IEnumerator Agree(float throttle, float seconds, float steer)
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            VehicleNet.TestThrottle = throttle;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestSteer = steer;
            float start = Time.unscaledTime;
            float longest = 0f;
            int seen = VehicleNet.ShownCorrections;
            while (car != null && Time.unscaledTime - start < seconds)
            {
                Vector3 was = car.Shown.position;
                float speed = car.Shown.speed;
                yield return null;
                longest = Mathf.Max(longest, Time.unscaledDeltaTime);
                if (VehicleNet.ShownCorrections != seen)
                {
                    seen = VehicleNet.ShownCorrections;
                    Vector3 moved = car.Shown.position - was;
                    Say("put right after " + (Time.unscaledTime - start).ToString("F2") + " s at " + was.ToString("F1") + ", " + (speed * 3.6f).ToString("F0") + " kmh, moved " + Millimetres(moved.magnitude) + " mm in "
                        + Millimetres(Time.unscaledDeltaTime) + " ms, largest so far " + Millimetres(car.Predictor != null ? car.Predictor.LargestCorrection : 0f) + " mm, gear " + car.Shown.gear + ", trailer " + car.Shown.trailerYaw.ToString("F1"));
                }
            }
            Say("agree: at " + (car != null ? car.Shown.position.ToString("F1") + ", " + (car.Shown.speed * 3.6f).ToString("F0") + " kmh" : "no car") + ", longest frame " + Millimetres(longest) + " ms");
        }

        /// <summary>How far the pin of the drawn trailer is from the plate of the drawn truck, over the ground.</summary>
        private static float PinOff(VehicleNet truck)
        {
            Vector3 pin = truck.Trailer.VisualRoot.TransformPoint(0f, 0f, TrailerShape.Pin(truck.Trailer.Model.length));
            Vector3 plate = truck.VisualRoot.TransformPoint(0f, 0f, TrailerShape.Plate(truck.Model.wheelbase));
            return new Vector2(pin.x - plate.x, pin.z - plate.z).magnitude;
        }

        private static IEnumerator RigWatch(float seconds)
        {
            VehicleNet truck = null;
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                truck = VehicleNet.All[i].Trailer != null && VehicleNet.All[i].Model.IsSemi ? VehicleNet.All[i] : truck;
            }
            if (truck == null)
            {
                Say("rigwatch: no truck with a trailer");
                yield break;
            }
            float until = Time.unscaledTime + seconds;
            float off = 0f;
            float swing = 0f;
            float jump = 0f;
            float bend = 0f;
            float top = 0f;
            Vector3 last = truck.Trailer.VisualRoot.position;
            float yaw = truck.Trailer.VisualRoot.eulerAngles.y;
            while (Time.unscaledTime < until && truck.Trailer != null)
            {
                yield return null;
                if (truck.Trailer == null)
                {
                    break;
                }
                Transform t = truck.Trailer.VisualRoot;
                off = Mathf.Max(off, PinOff(truck));
                swing = Mathf.Max(swing, Mathf.Abs(Mathf.DeltaAngle(yaw, t.eulerAngles.y)));
                jump = Mathf.Max(jump, Vector3.Distance(t.position, last) - Mathf.Abs(truck.Shown.speed) * Time.unscaledDeltaTime);
                bend = Mathf.Max(bend, Mathf.Abs(Mathf.DeltaAngle(truck.VisualRoot.eulerAngles.y, t.eulerAngles.y)));
                top = Mathf.Max(top, Mathf.Abs(truck.Shown.speed) * 3.6f);
                last = t.position;
                yaw = t.eulerAngles.y;
            }
            Say("rigwatch: pin off by at most " + Millimetres(off) + " mm, jump " + Millimetres(jump) + " mm, swing in one frame " + swing.ToString("F1") + ", most bend " + bend.ToString("F0") + ", top " + top.ToString("F0") + " kmh");
        }
    }
}
#endif
