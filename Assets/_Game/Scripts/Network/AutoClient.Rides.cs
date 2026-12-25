#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Globalization;
using CityGame.Bikes;
using CityGame.Core;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Player;
using CityGame.Rides;
using CityGame.Transit;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Network
{
    /// <summary>
    /// Bike and bus steps of the test client, all as a player does them: tobike rent|own|other (walks to the nearest one), mount bike|bus (aims and presses the key),
    /// route x z, ride push turn seconds, ridekey Name, alongside seconds (does the rider stay in their place?), dismount, untilbus seconds (at a stop, until one stands there with
    /// open doors), driveline stop (at the wheel, along the line), untilstop stop, bushud, busnav x z, rides (everything this client sees), untilonboard n.
    /// </summary>
    public partial class AutoClient
    {
        private static string F(float value)
        {
            return value.ToString("F1", CultureInfo.InvariantCulture);
        }

        private static IEnumerator RideStep(string[] words)
        {
            switch (words[0])
            {
                case "rides":
                    foreach (RideNet ride in UnityEngine.Object.FindObjectsByType<RideNet>(FindObjectsSortMode.None))
                    {
                        if (ride is BusNet bus)
                        {
                            Say("bus " + bus.Number + " at " + bus.transform.position + " doors " + bus.Doors + " aboard " + bus.Aboard + " late " + bus.Late + " next " + BusLine.City.stops[bus.Next].name);
                        }
                    }
                    Say("rides: " + UnityEngine.Object.FindObjectsByType<BikeNet>(FindObjectsSortMode.None).Length + " bikes, " + BusNet.All.Count + " buses");
                    break;
                case "untilbike":
                {
                    // Until somebody sits on a bike that is not a rental one, or (off) nobody does.
                    float until = Time.unscaledTime + 150f;
                    bool on = words.Length < 2 || words[1] != "off";
                    while (Time.unscaledTime < until && !(NearBike("own") != null && NearBike("own").Aboard > 0 == on))
                    {
                        yield return null;
                    }
                    Say("untilbike " + (NearBike("own") != null ? "aboard " + NearBike("own").Aboard : "none"));
                    break;
                }
                case "tobike":
                {
                    BikeNet bike = NearBike(words[1]);
                    if (bike == null)
                    {
                        Say("tobike " + words[1] + ": there is none");
                        break;
                    }
                    yield return WalkTo(new Vector2(bike.transform.position.x, bike.transform.position.z), 1.4f);
                    Say("tobike " + words[1] + ": " + F(Vector3.Distance(bike.transform.position, Self.position)) + " m from it, frame " + bike.Frame + ", locked " + bike.Locked);
                    break;
                }
                case "mount":
                    yield return Mount(words[1]);
                    break;
                case "ride":
                {
                    RideNet ride = RideNet.Local;
                    if (ride == null)
                    {
                        Say("ride: not riding");
                        break;
                    }
                    Vector3 last = ride.transform.position;
                    float way = 0f;
                    float top = 0f;
                    float until = Time.unscaledTime + Number(words, 3);
                    RideControls.TestDrive = new Vector2(Number(words, 1), Number(words, 2));
                    while (Time.unscaledTime < until && RideNet.Local == ride)
                    {
                        yield return null;
                        way += Vector3.Distance(ride.transform.position, last);
                        last = ride.transform.position;
                        top = Mathf.Max(top, Mathf.Abs(ride.Shown.speed));
                    }
                    RideControls.TestDrive = Vector2.zero;
                    yield return new WaitForSecondsRealtime(0.5f);
                    Say("ride " + F(way) + " m, top speed " + F(top * 3.6f) + " km/h, now at " + ride.transform.position + ", own " + Self.position);
                    break;
                }
                case "ridekey":
                    GameMessages.Show("-");
                    RideControls.TestKey = (RideKey)Enum.Parse(typeof(RideKey), words[1]);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("ridekey " + words[1] + ": '" + GameMessages.Last + "'" + (RideNet.Local is BusNet b ? " doors " + b.Doors + " off " + b.Off + " place " + b.PlaceOf(NetworkManager.Singleton.LocalClientId) : string.Empty));
                    break;
                case "alongside":
                    yield return Alongside(Number(words, 1));
                    break;
                case "dismount":
                {
                    RideNet ride = RideNet.Local;
                    RideControls.TestKey = RideKey.Exit;
                    float until = Time.unscaledTime + 4f;
                    while (RideNet.Local != null && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(1f);
                    bool free = Self.GetComponent<PlayerController>().Mount == null;
                    Say("dismount " + (ride != null && RideNet.Local == null && free ? "off" : "still on") + " at " + Self.position + ", '" + GameMessages.Last + "'");
                    RideControls.TestDrive = null;
                    break;
                }
                case "untilbus":
                {
                    float until = Time.unscaledTime + Number(words, 1);
                    BusNet bus = null;
                    while (bus == null && Time.unscaledTime < until)
                    {
                        bus = OpenBus();
                        yield return null;
                    }
                    Say("untilbus " + (bus != null ? "bus " + bus.Number + " stands " + F(Vector3.Distance(bus.transform.position, Self.position)) + " m away, late " + bus.Late : "none came"));
                    break;
                }
                case "untilstop":
                {
                    int stop = (int)Number(words, 1);
                    float until = Time.unscaledTime + 240f;
                    while (RideNet.Local is BusNet on && !(on.Stopped == stop && on.Doors) && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    Say("untilstop " + BusLine.City.stops[stop].name + " " + (RideNet.Local is BusNet at && at.Stopped == stop && at.Doors ? "reached" : "not reached"));
                    break;
                }
                case "untilonboard":
                {
                    float until = Time.unscaledTime + 90f;
                    while (RideNet.Local != null && RideNet.Local.Aboard < (int)Number(words, 1) && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    Say("untilonboard: " + (RideNet.Local != null ? RideNet.Local.Aboard : 0));
                    break;
                }
                case "driveline":
                    yield return DriveLine((int)Number(words, 1));
                    break;
                case "skipfilm":
                    yield return new WaitForSecondsRealtime(3f);
                    Life.UI.ArrivalRide.Skip();
                    yield return new WaitForSecondsRealtime(1f);
                    break;
                case "phonemap":
                {
                    PhoneController phone = PhoneController.Local;
                    phone.SetOpen(true);
                    phone.SetFocus(true);
                    BusStop stop = BusLine.City.stops[(int)Number(words, 1)];
                    if (!PhoneClient.Installed.Contains("maps"))
                    {
                        PhoneClient.AskText(PhoneOp.InstallApp, "maps");
                        yield return new WaitForSecondsRealtime(2f);
                    }
                    MapsPage maps = phone.Window.Open("maps") as MapsPage;
                    if (maps != null && words.Length > 1)
                    {
                        maps.Choose(new MapPlace { kind = MapPlace.Kind.Place, name = "Bus stop " + stop.name, at = new Vector2(stop.shelter.x, stop.shelter.z), under = "Bus line " + BusLine.Name }, true);
                    }
                    yield return new WaitForSecondsRealtime(1f);
                    Say("phonemap " + (maps != null ? "open" : "NOT open"));
                    break;
                }
                case "phoneaway":
                    PhoneController.Local.SetFocus(false);
                    PhoneController.Local.SetOpen(false);
                    break;
                case "route":
                    yield return Route(new Vector2(Number(words, 1), Number(words, 2)));
                    break;
                case "bushud":
                    yield return new WaitForSecondsRealtime(0.8f);
                    Say("bushud " + BusHud.Seen.Replace("\n", " / "));
                    break;
                case "busnav":
                {
                    Vector2 at = new Vector2(Self.position.x, Self.position.z);
                    bool found = PhoneNavigation.StartBus(at, new Vector2(Number(words, 1), Number(words, 2)), "the goal");
                    yield return new WaitForSecondsRealtime(1f);
                    Say("busnav " + found + (found ? " part " + PhoneNavigation.Bus + " from " + BusLine.City.stops[PhoneNavigation.Trip.board].name + " to " + BusLine.City.stops[PhoneNavigation.Trip.leave].name : string.Empty));
                    break;
                }
                case "busnavnow":
                    Say("busnav part " + PhoneNavigation.Bus + ": " + PhoneNavigation.BusFirst + ", " + PhoneNavigation.BusSecond);
                    break;
                default:
                    yield return RaceStep(words);
                    break;
            }
        }

        private static BikeNet NearBike(string kind)
        {
            BikeNet best = null;
            foreach (BikeNet b in UnityEngine.Object.FindObjectsByType<BikeNet>(FindObjectsSortMode.None))
            {
                if (b.IsSpawned && b.Rental == (kind == "rent") && (best == null || (b.transform.position - Self.position).sqrMagnitude < (best.transform.position - Self.position).sqrMagnitude))
                {
                    best = b;
                }
            }
            return best;
        }

        private static BusNet OpenBus()
        {
            for (int i = 0; i < BusNet.All.Count; i++)
            {
                if (BusNet.All[i].Doors && Vector3.Distance(BusNet.All[i].transform.position, Self.position) < 12f)
                {
                    return BusNet.All[i];
                }
            }
            return null;
        }

        private static IEnumerator Mount(string kind)
        {
            RideNet ride = kind == "bus" ? OpenBus() : NearBike(kind);
            if (ride == null)
            {
                Say("mount " + kind + ": FAILED, there is none");
                yield break;
            }
            Collider hull = ride.GetComponent<Collider>();
            if (kind == "bus")
            {
                Vector3 near = hull.ClosestPoint(Self.position);
                yield return WalkTo(new Vector2(near.x, near.z), 1.3f);
            }
            PlayerView view = Self.GetComponent<PlayerView>();
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            Cursor.lockState = CursorLockMode.Locked;
            Interactable found = null;
            string how = string.Empty;
            float until = Time.unscaledTime + 4f;
            while (!(found is BikeInteractable || found is BusInteractable) && Time.unscaledTime < until)
            {
                view.TestLookAt(Vector3.Lerp(hull.ClosestPoint(view.TestEye.position), hull.bounds.center, 0.25f));
                yield return null;
                yield return null;
                found = Aimed(view, out how);
            }
            if (!(found is BikeInteractable || found is BusInteractable))
            {
                Say("mount " + kind + ": FAILED, cannot be aimed at (" + (found != null ? found.name : "nothing") + "), from " + Self.position + " to " + ride.transform.position + InTheWay(view, ride));
                yield break;
            }
            string prompt = found.Prompt;
            GameMessages.Show("-");
            yield return PressEnter();
            string by = "the key";
            if (RideNet.Local == null)
            {
                by = "its Interact";
                found.Interact(false);
            }
            float wait = Time.unscaledTime + 4f;
            while (RideNet.Local == null && Time.unscaledTime < wait)
            {
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.5f);
            bool on = RideNet.Local != null && Self.GetComponent<PlayerController>().Mount != null;
            Say("mount " + kind + ": " + (on ? "on it, place " + RideNet.Local.PlaceOf(NetworkManager.Singleton.LocalClientId) : "refused") + ", prompt '" + prompt + "', " + how + ", by " + by + ", '" + GameMessages.Last + "'");
        }

        /// <summary>How far this player moves inside what they ride: nothing at all when it is right.</summary>
        private static IEnumerator Alongside(float seconds)
        {
            RideNet ride = RideNet.Local;
            if (ride == null)
            {
                Say("alongside: not riding");
                yield break;
            }
            Vector3 first = ride.transform.InverseTransformPoint(Self.position);
            Vector3 from = ride.transform.position;
            float worst = 0f;
            float jump = 0f;
            float turn = 0f;
            Vector3 last = from;
            float until = Time.unscaledTime + seconds;
            float way = 0f;
            while (Time.unscaledTime < until && RideNet.Local == ride)
            {
                // After everything of this frame has moved.
                yield return new WaitForEndOfFrame();
                worst = Mathf.Max(worst, Vector3.Distance(ride.transform.InverseTransformPoint(Self.position), first));
                float step = Vector3.Distance(ride.transform.position, last);
                jump = Mathf.Max(jump, step - 14f * Time.unscaledDeltaTime);
                way += step;
                last = ride.transform.position;
                turn = Mathf.Max(turn, Mathf.Abs(Mathf.DeltaAngle(Self.eulerAngles.y, ride.transform.eulerAngles.y)));
            }
            Say("alongside " + F(way) + " m in " + seconds + " s, moved inside at most " + (worst * 100f).ToString("F1", CultureInfo.InvariantCulture) + " cm, largest jump of the ride " + F(jump) + " m, "
                + (RideNet.Local == ride ? "still aboard" : "NO LONGER aboard") + " place " + ride.PlaceOf(NetworkManager.Singleton.LocalClientId));
        }

        /// <summary>Along the walking route of the phone, on foot or on a bike.</summary>
        private static IEnumerator Route(Vector2 to)
        {
            Vector2 at = new Vector2(Self.position.x, Self.position.z);
            var way = new World.Roads.RouteNavigator(World.Roads.WalkPaths.Graph, true);
            if (!way.Start(at, to, "there"))
            {
                Say("route: there is no way");
                yield break;
            }
            float began = Time.unscaledTime;
            float moved = began;
            float walked = 0f;
            Vector3 last = Self.position;
            Vector3 still = Self.position;
            string trace = " by";
            float note = began;
            for (int i = 0; i <= way.Route.points.Count; i++)
            {
                Vector2 goal = i < way.Route.points.Count ? way.Route.points[i] : to;
                while (FlatTo(goal) > (RideNet.Local != null ? 2.2f : 0.8f) && Time.unscaledTime - moved < 6f && Time.unscaledTime < began + 170f)
                {
                    walked += Vector3.Distance(Self.position, last);
                    last = Self.position;
                    if (Time.unscaledTime > note)
                    {
                        note = Time.unscaledTime + 8f;
                        trace += " " + Mathf.RoundToInt(last.x) + "," + Mathf.RoundToInt(last.z) + ">" + Mathf.RoundToInt(goal.x) + "," + Mathf.RoundToInt(goal.y);
                    }
                    if (Vector3.Distance(still, last) > 1f)
                    {
                        still = last;
                        moved = Time.unscaledTime;
                    }
                    Vector3 d = new Vector3(goal.x - Self.position.x, 0f, goal.y - Self.position.z);
                    if (RideNet.Local != null)
                    {
                        float off = Mathf.DeltaAngle(RideNet.Local.Shown.yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
                        float limit = Mathf.Abs(off) > 25f ? 1.6f : Mathf.Clamp(d.magnitude * 0.6f, 2f, 5.5f);
                        RideControls.TestDrive = new Vector2(RideNet.Local.Shown.speed < limit ? 1f : -0.3f, Mathf.Clamp(off / 20f, -1f, 1f));
                    }
                    else
                    {
                        Vector3 keys = Quaternion.Euler(0f, -Self.GetComponent<PlayerView>().Yaw, 0f) * d.normalized;
                        PlayerController.TestMove = new Vector2(keys.x, keys.z);
                    }
                    yield return null;
                }
            }
            PlayerController.TestMove = Vector2.zero;
            if (RideNet.Local != null)
            {
                RideControls.TestDrive = Vector2.zero;
            }
            yield return new WaitForSecondsRealtime(1f);
            Say("route " + (FlatTo(to) < 6f ? "there" : "STUCK, " + F(FlatTo(to)) + " m short, route " + F(way.Route.length) + trace) + " after " + F(walked) + " m in " + F(Time.unscaledTime - began) + " s at " + Self.position + (RideNet.Local != null ? " riding" : " on foot"));
        }

        /// <summary>At the wheel along the line to a stop, and stops there with the doors beside it.</summary>
        private static IEnumerator DriveLine(int stop)
        {
            BusNet bus = RideNet.Local as BusNet;
            if (bus == null || !bus.IsLocalDriver)
            {
                Say("driveline: not at the wheel");
                yield break;
            }
            BusLine line = BusLine.City;
            RideSpec k = BusBody.Spec;
            float to = line.stops[stop].at;
            float worst = 0f;
            float began = Time.unscaledTime;
            float left = 999f;
            while (Time.unscaledTime < began + 200f && RideNet.Local == bus)
            {
                RideState s = bus.Shown;
                float at = line.Near(new Vector2(s.x, s.z), 0f, 0f, out float off);
                left = line.Ahead(at, to);
                worst = Mathf.Max(worst, off);
                if (left < 1f || left > line.length - 8f)
                {
                    break;
                }
                RideState here = line.PoseAt(at, 0f, k);
                float soon = at + 0.3f + Mathf.Abs(s.speed) * 0.3f;
                float bend = Mathf.DeltaAngle(line.PoseAt(soon - 1f, 0f, k).yaw, line.PoseAt(soon + 1f, 0f, k).yaw) * 0.5f * Mathf.Deg2Rad;
                float right = Vector3.Dot(s.Position - here.Position, here.Rotation * Vector3.right);
                float want = Mathf.Atan((k.front - k.rear) * bend) * Mathf.Rad2Deg + 1.5f * Mathf.DeltaAngle(s.yaw, here.yaw) - 15f * right;
                float reach = Mathf.Min(k.maxSteer, Mathf.Atan(k.sideGrip * 4.6f / Mathf.Max(1f, s.speed * s.speed)) * Mathf.Rad2Deg);
                float limit = Mathf.Min(Mathf.Min(line.LimitAt(at), line.LimitAt(at + 8f)) * 0.8f, Mathf.Sqrt(2f * 1.2f * Mathf.Max(0.1f, left)));
                RideControls.TestDrive = new Vector2(s.speed < limit ? 1f : -0.6f, Mathf.Clamp(want / reach, -1f, 1f));
                yield return null;
            }
            while (Mathf.Abs(bus.Shown.speed) > 0.15f && Time.unscaledTime < began + 210f)
            {
                RideControls.TestDrive = new Vector2(bus.Shown.speed > 0f ? -0.5f : 0.5f, 0f);
                yield return null;
            }
            RideControls.TestDrive = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.7f);
            Say("driveline " + line.stops[stop].name + ": " + (left < 1f || left > line.length - 8f ? "there" : F(left) + " m short") + " after " + F(Time.unscaledTime - began) + " s, at most " + F(worst) + " m beside the line, at "
                + bus.transform.position + ", late " + bus.Late);
        }
    }
}
#endif
