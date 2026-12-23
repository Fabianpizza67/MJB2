using System.Collections;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using CityGame.Settings;
using CityGame.Vehicles.Screens;
using CityGame.World;
using UnityEngine;

namespace CityGame.Vehicles.Editor
{
    /// <summary>Using the inside of a car, weather on the glass, and every body size in every seat.</summary>
    public static partial class CabinPlayTest
    {
        private const float Answer = 0.25f;

        /// <summary>Looks at a button from the local player's eyes and clicks it.</summary>
        private static bool Click(CabinControl control)
        {
            CarScreenController look = CarScreenController.Instance;
            VehicleVisual visual = car.net.Visual;
            int seat = car.net.Seats.SeatOf(Me);
            Vector3 eye = car.net.VisualRoot.InverseTransformPoint(car.net.MountOf(seat).EyeAnchor.position);
            if (!CabinControls.TryGetHandTarget(visual.Cabin, control, visual.WheelTurn, out Vector3 at, out _))
            {
                return false;
            }
            look.Aim(visual, eye, (at - eye).normalized);
            bool found = look.Target == control;
            look.Act(true, true, 0f);
            look.Act(false, false, 0f);
            return found;
        }

        private static IEnumerator Use()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            bool autoStart = VehicleClientSettings.AutoStart;
            bool readout = VehicleClientSettings.SpeedReadout;
            VehicleClientSettings.AutoStart = false;
            VehicleNet.TestKeepEngine = true;
            int model = config.ModelIndex("lindro_sedan");
            yield return Beside(model);
            SitDown(0);
            Camera cam = Camera.main;
            yield return 0.1f;
            VehicleVisual visual = car.net.Visual;
            PlayerSlide(out bool sliding);
            Check(sliding, "enter: the view slides into the seat");
            Check(visual.OpenDoors != 0, "enter: the driver's door swings open");
            Check(Vector3.Distance(cam.transform.position, car.net.MountOf(0).EyeAnchor.position) > 0.3f, "enter: the view is not in the seat at once");
            yield return 1.3f;
            PlayerSlide(out sliding);
            Check(!sliding && Vector3.Distance(cam.transform.position, car.net.MountOf(0).EyeAnchor.position) < 0.05f, "enter: after about a second the view is in the seat");
            Check(visual.OpenDoors == 0, "enter: the door is shut again");
            Check(Mathf.Abs(cam.fieldOfView - VehicleClientSettings.CabinFov) < 0.1f, "view: the in-car field of view is used");
            Check(!car.net.Cabin.EngineOn, "engine: sitting down does not start it");
            Check(CarScreenController.Instance.CanUse, "screen: works with the engine off");

            // Engine and key.
            Check(Click(CabinControl.Engine), "look and click: the start button is hit");
            yield return Answer;
            Check(car.net.Cabin.EngineOn, "engine: the start button starts it");
            Click(CabinControl.Engine);
            yield return Answer;
            Check(!car.net.Cabin.EngineOn, "engine: and stops it");
            Service.GiveKey(car.saved.id, 987654321L);
            Click(CabinControl.Engine);
            yield return Answer;
            Check(!car.net.Cabin.EngineOn, "engine: does not start without the key item");
            Service.GiveKey(car.saved.id, MyId);

            // Every button that the driver can reach, from where the driver's eyes are.
            string missed = string.Empty;
            for (int m = 0; m < config.models.Length; m++)
            {
                missed += Missed(new CabinLayout(config.models[m]), config.models[m].id);
            }
            Check(missed.Length == 0, "look and click: every button of every model can be hit from its seat" + missed);

            Click(CabinControl.Engine);
            yield return Answer;
            Click(CabinControl.WiperStalk);
            yield return Answer;
            Check(car.net.Cabin.wipers == 1, "wipers: the stalk goes to slow");
            float moved = 0f;
            for (int i = 0; i < 12; i++)
            {
                moved = Mathf.Max(moved, Mathf.Abs(visual.WiperDegrees));
                yield return 0.1f;
            }
            Check(moved > 20f, "wipers: the arms move (" + moved.ToString("0") + " degrees)");
            Click(CabinControl.WiperStalk);
            yield return Answer;
            Click(CabinControl.WiperStalk);
            yield return Answer;
            Check(car.net.Cabin.wipers == 0, "wipers: fast and then off");
            Check(Click(CabinControl.DriverWindow0), "look and click: the window switch on the door is hit");
            yield return 2f;
            Check(car.net.Cabin.WindowOpen(0) && visual.WindowDown(0) > 0.95f, "windows: the driver's window goes down");
            CabinSound sound = Object.FindAnyObjectByType<CabinSound>();
            Check(sound != null && sound.Shut < 0.5f, "sound: an open window lets the outside in");
            Picture("window_open", car.net.VisualRoot.InverseTransformPoint(cam.transform.position), new Vector3(18f, -70f, 0f), 70f);
            Click(CabinControl.DriverWindow0);
            yield return 2.2f;
            Check(visual.WindowDown(0) < 0.05f && sound.Shut > 0.95f, "sound: with everything shut the outside is quieter");
            Click(CabinControl.Belt);
            yield return Answer;
            Check(car.net.Cabin.Belted(0), "belt: clicked on");
            Click(CabinControl.Hazards);
            yield return Answer;
            Check((car.net.Lamps & VehicleLamps.Hazards) == VehicleLamps.Hazards, "hazards: the button switches them on");
            Click(CabinControl.Hazards);
            yield return Answer;
            Click(CabinControl.LightDial);
            yield return Answer;
            Check(car.net.Lamps != 0, "lights: the dial switches them");
            Click(CabinControl.DoorLock);
            yield return Answer;
            Check(car.net.Locked, "locks: the switch on the door locks the car");
            Click(CabinControl.DoorLock);
            yield return Answer;

            yield return Screens();
            yield return Cruise();
            yield return Weather();
            yield return Mirrors();

            string exit = Service.TryExit(car.net, Me, true);
            yield return 0.2f;
            PlayerSlide(out sliding);
            Check(exit == null && sliding && visual.OpenDoors != 0, "exit: the door opens and the view slides out (" + exit + ")");
            // Since build 3 leaving a car does not switch the engine off any more (see the car decisions); the belt is undone.
            Check(car.net.Cabin.EngineOn && !car.net.Cabin.Belted(0), "exit: the engine keeps running and the belt is off");
            yield return 1.3f;
            Check(Mathf.Abs(cam.fieldOfView - VehicleClientSettings.CabinFov) > 1f, "exit: the normal field of view is back");
            Service.Remove(car);

            // The setting that starts the engine.
            VehicleClientSettings.AutoStart = true;
            Sit(model, 0);
            yield return 1.5f;
            Check(car.net.Cabin.EngineOn, "engine: starts by itself with the setting on");
            VehicleClientSettings.AutoStart = autoStart;
            VehicleClientSettings.SpeedReadout = true;
            yield return 0.3f;
            VehicleHud hud = Object.FindAnyObjectByType<VehicleHud>();
            Check(hud != null && hud.HudText != null && hud.HudText.Contains("km/h"), "comfort: the speed readout shows when switched on");
            VehicleClientSettings.SpeedReadout = readout;
            yield return LeaveAndRemove();

            // Front passenger and back seat.
            Sit(model, 1);
            yield return 1.3f;
            Check(CarScreenController.Instance.CanUse, "screen: the front passenger can use it");
            Click(CabinControl.Engine);
            yield return Answer;
            Check(!car.net.Cabin.EngineOn, "engine: not for a passenger");
            Check(Click(CabinControl.OwnWindow1), "look and click: the passenger's own window switch is hit");
            yield return Answer;
            Check(car.net.Cabin.windows == 2, "windows: the passenger opens their own");
            car.net.RequestCabin(CabinAction.Window, 0);
            yield return Answer;
            Check(car.net.Cabin.windows == 2, "windows: but not the driver's");
            yield return LeaveAndRemove();
            Sit(model, 2);
            yield return 1.3f;
            Check(!CarScreenController.Instance.CanUse, "screen: not from the back seat");
            Check(Click(CabinControl.RearBelt2), "belt: the buckle of a back seat is hit");
            yield return Answer;
            Check(car.net.Cabin.Belted(2) && !car.net.Cabin.Belted(0), "belt: clicked on in the back");
            Picture("back_seat", car.net.VisualRoot.InverseTransformPoint(cam.transform.position), new Vector3(10f, 10f, 0f), 70f);
            yield return LeaveAndRemove();
        }

        private static void PlayerSlide(out bool sliding)
        {
            sliding = Player.TryGetComponent(out CityGame.Player.PlayerView view) && view.IsSliding;
        }

        /// <summary>The buttons of a model that a look from the right seat does not hit.</summary>
        private static string Missed(CabinLayout cabin, string name)
        {
            string missed = string.Empty;
            for (int i = 0; i < CabinControls.All.Length; i++)
            {
                CabinControl control = CabinControls.All[i];
                for (int seat = 0; seat < cabin.seats.seats; seat++)
                {
                    if (!CabinControls.CanUse(control, seat) || !CabinControls.TryGetHandTarget(cabin, control, Quaternion.identity, out Vector3 at, out _))
                    {
                        continue;
                    }
                    Vector3 eye = VehicleSeatMount.EyeAt(cabin, cabin.seats.eye[seat], Vector2.zero, 0f);
                    Vector3 way = (at - eye).normalized;
                    float yaw = Mathf.Abs(Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg);
                    float pitch = -Mathf.Asin(way.y) * Mathf.Rad2Deg;
                    CabinControl hit = CabinControls.Find(cabin, eye, way, seat, Quaternion.identity, 0, out _);
                    if (hit != control || yaw > 120f || pitch > 74f)
                    {
                        missed += "\n    " + name + " seat " + seat + " " + control + ": hits " + hit + ", yaw " + yaw.ToString("0") + " pitch " + pitch.ToString("0");
                    }
                }
            }
            return missed;
        }

        private static IEnumerator Screens()
        {
            CarScreenController look = CarScreenController.Instance;
            VehicleVisual visual = car.net.Visual;
            CabinPanel screen = visual.Cabin.screen;
            Vector3 eye = car.net.VisualRoot.InverseTransformPoint(car.net.MountOf(0).EyeAnchor.position);
            look.Aim(visual, eye, (screen.centre - eye).normalized);
            Check(look.OnScreen && look.Target == CabinControl.None, "look and click: looking at the centre screen");
            Vector2 size = CarScreen.SizeOf(look.Screen.Kind);
            Check(Mathf.Abs(look.ScreenPoint.x - size.x * 0.5f) < 3f && Mathf.Abs(look.ScreenPoint.y - size.y * 0.5f) < 3f, "look and click: the middle is the middle");
            look.Aim(visual, eye, Vector3.up);
            Check(!look.OnScreen, "look and click: the roof is not the screen");
            CarTile[] pages = { CarTile.Car, CarTile.Settings, CarTile.Navigation, CarTile.Radio, CarTile.Phone };
            for (int i = 0; i < pages.Length; i++)
            {
                look.Screen.Show(pages[i]);
                yield return 0.6f;
                Picture("screen_" + pages[i], screen.centre + screen.rotation * new Vector3(0f, 0f, -0.3f), screen.rotation.eulerAngles, 42f);
            }
            look.Screen.ShowInterior();
            yield return 0.6f;
            Picture("screen_Interior", screen.centre + screen.rotation * new Vector3(0f, 0f, -0.3f), screen.rotation.eulerAngles, 42f);
            look.Screen.Home();
            CabinPanel dials = visual.Cabin.instruments;
            Picture("dials", dials.centre + dials.rotation * new Vector3(0f, 0.02f, -0.12f), dials.rotation.eulerAngles, 70f);
        }

        private static IEnumerator Cruise()
        {
            car.net.RequestCabin(CabinAction.CruiseSet);
            yield return Answer;
            Check(!car.net.Cabin.CruiseOn, "cruise: refused when standing still");
            VehicleNet.TestThrottle = 1f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestSteer = 0f;
            for (int i = 0; i < 80 && car.net.Authority.State.SpeedKmh < 42f; i++)
            {
                yield return 0.1f;
            }
            car.net.RequestCabin(CabinAction.CruiseSet);
            VehicleNet.TestThrottle = 0f;
            yield return 1.5f;
            int held = car.net.Cabin.cruiseKmh;
            float kmh = car.net.Authority.State.SpeedKmh;
            Check(car.net.Cabin.CruiseOn && Mathf.Abs(kmh - held) < 4f, "cruise: holds " + held + " km/h without the pedal (" + kmh.ToString("0.0") + ")");
            car.net.RequestCabin(CabinAction.CruiseDown);
            yield return Answer;
            Check(car.net.Cabin.cruiseKmh == held - CabinRules.CruiseStepKmh, "cruise: one step slower");
            VehicleNet.TestBrake = 1f;
            yield return 0.4f;
            Check(!car.net.Cabin.CruiseOn, "cruise: the brake lets it go");
            yield return 1.2f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestHandbrake = true;
        }

        private static IEnumerator Weather()
        {
            WeatherState weather = WeatherState.Instance;
            WeatherSetting before = weather.Setting;
            weather.SetWeather(WeatherSetting.Rain);
            car.net.RequestCabin(CabinAction.Wipers, 2);
            yield return 6f;
            Vector3 eye = car.net.VisualRoot.InverseTransformPoint(car.net.MountOf(0).EyeAnchor.position);
            Picture("rain_high", eye, new Vector3(4f, 12f, 0f), 70f);
            Check(RainEffect.DryRoom == car.net.Visual.transform, "rain: does not fall inside the car");
            QualitySettings.SetQualityLevel(LevelOf(GraphicsPreset.Low), true);
            yield return 1.5f;
            Picture("rain_low", eye, new Vector3(4f, 12f, 0f), 70f);
            QualitySettings.SetQualityLevel(LevelOf(GraphicsPreset.High), true);
            car.net.RequestCabin(CabinAction.Wipers, 0);
            weather.SetWeather(before);
            yield return 1f;
        }

        private static IEnumerator Mirrors()
        {
            int choice = VehicleClientSettings.MirrorsChoice;
            VehicleClientSettings.MirrorsChoice = 0;
            GraphicsPreset[] levels = { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High };
            MirrorQuality[] wanted = { MirrorQuality.Still, MirrorQuality.Small, MirrorQuality.Full };
            for (int i = 0; i < levels.Length; i++)
            {
                QualitySettings.SetQualityLevel(LevelOf(levels[i]), true);
                yield return 1.5f;
                VehicleMirrors[] mirrors = Object.FindObjectsByType<VehicleMirrors>(FindObjectsSortMode.None);
                Check(mirrors.Length == 1 && mirrors[0].Quality == wanted[i], "mirrors: " + levels[i] + " uses " + wanted[i]);
                CabinLayout cabin = car.net.Visual.Cabin;
                Vector3 eye = car.net.VisualRoot.InverseTransformPoint(car.net.MountOf(0).EyeAnchor.position);
                Quaternion turn = Quaternion.LookRotation(cabin.innerMirror - eye);
                Picture("mirror_" + levels[i], eye, turn.eulerAngles, 40f);
            }
            VehicleClientSettings.MirrorsChoice = choice;
        }

        private static IEnumerator Sizes()
        {
            VehicleModelConfig[] models = VehicleConfigStore.Current.models;
            using SeatFitCheck check = new SeatFitCheck();
            for (int m = 0; m < models.Length; m++)
            {
                string problems = check.CheckModel(models[m], 0.005f, out int tried, out float narrowest);
                Check(problems.Length == 0, "bodies: " + tried + " sizes fit in the seats of " + models[m].id + " (narrowest " + narrowest.ToString("P0") + ")" + problems);
                yield return null;
            }
            // Pictures of the biggest and the smallest people in the lowest and the highest car.
            string[] shown = { "velcore_fulmine", "zeppa_uno", "astrel_terra" };
            for (int i = 0; i < shown.Length; i++)
            {
                Sit(VehicleConfigStore.Current.ModelIndex(shown[i]), 1);
                car.net.ServerSetSeats(VehicleSeats.None);
                Player.ServerTeleport(car.net.transform.position + new Vector3(0f, 0.1f, -12f), 0f);
                yield return 0.5f;
                CabinLayout cabin = new CabinLayout(car.net.Model);
                for (int seat = 0; seat < cabin.seats.seats; seat++)
                {
                    CharacterLooks looks = CharacterLooks.Default;
                    bool big = (seat & 1) == 0;
                    looks.bodyType = (byte)(big ? 2 : 0);
                    looks.height = (byte)(big ? CharacterCatalog.HeightSteps - 1 : 0);
                    looks.width = big ? CharacterCatalog.WidestPercent : CharacterCatalog.NarrowestPercent;
                    CharacterModel body = CharacterModel.Create(car.net.VisualRoot, 0);
                    body.Show(looks, true);
                    SeatPose pose = new SeatPose();
                    SeatFit.Solve(cabin, seat, looks.bodyType, body.BaseScale, pose);
                    body.Rig.Apply(pose.pose);
                    body.transform.localPosition = cabin.seats.SeatFeet(seat);
                    body.transform.localScale = Vector3.Scale(body.BaseScale, pose.squeeze);
                }
                Picture("people_" + shown[i] + "_side", new Vector3(-3.4f, 1.3f, 0.4f), new Vector3(6f, 92f, 0f), 45f);
                Picture("people_" + shown[i] + "_front", new Vector3(-1f, 1.5f, 3.6f), new Vector3(8f, 165f, 0f), 45f);
                Picture("people_" + shown[i] + "_in", new Vector3(0f, cabin.roofY - 0.15f, cabin.dashBack), new Vector3(25f, 195f, 0f), 80f);
                yield return LeaveAndRemove();
            }
        }
    }
}
