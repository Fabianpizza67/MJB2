using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Core;
using CityGame.Core.EditorTools;
using CityGame.Player;
using CityGame.Settings;
using CityGame.Vehicles.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The inside of cars without Play mode: keys, look and click, the rules of every button, interiors, mirrors, the view and bodies.</summary>
    public static class SelfTestsCabin
    {
        private const string ControlsPath = "Assets/_Game/Settings/Controls.inputactions";

        public static void Run()
        {
            Keys();
            Seats();
            Engine();
            WindowsAndWipers();
            Cruise();
            Belts();
            LookAndClick();
            Interiors();
            Picture();
            Bodies();
        }

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "cabin: " + what);
        }

        private static void Keys()
        {
            // A fresh copy from disk: the defaults, not what somebody bound on this computer.
            InputActionAsset controls = InputActionAsset.FromJson(System.IO.File.ReadAllText(ControlsPath));
            List<string> clashes = InputClashes.Find(controls);
            Check(clashes.Count == 0, "no default key does two things at once (" + string.Join("; ", clashes) + ")");
            Check(Has(controls, "Player/EnterExit", "<Keyboard>/f") && Has(controls, "Vehicle/IndicatorLeft", "<Keyboard>/q") && Has(controls, "Vehicle/IndicatorRight", "<Keyboard>/e"),
                "F gets in and out, Q and E are the indicators");
            Check(Has(controls, "Player/Interact", "<Keyboard>/e"), "E is still Use on foot");
            controls.FindAction("Vehicle/Horn").ApplyBindingOverride(0, "<Keyboard>/q");
            Check(InputClashes.Find(controls).Count == 1, "a key that is bound twice is found");
            controls.RemoveAllBindingOverrides();
            string missing = string.Empty;
            foreach (InputAction action in controls.FindActionMap("Vehicle", true).actions)
            {
                bool wheel = false;
                bool pad = false;
                foreach (InputBinding binding in action.bindings)
                {
                    wheel |= binding.groups != null && binding.groups.Contains("Wheel");
                    pad |= binding.groups != null && binding.groups.Contains("Gamepad") || binding.path.StartsWith("<Gamepad>");
                }
                bool driving = action.name == "Throttle" || action.name == "Brake" || action.name == "Steer" || action.name == "CabinScroll" || action.name == "WheelDebug"
                    || action.name == "Telemetry" || action.name == "CopyWheelReport";
                if (!driving && !(wheel && pad))
                {
                    missing += " " + action.name;
                }
            }
            Check(missing.Length == 0, "every car button can be bound on a controller and a wheel" + missing);
            for (int i = 0; i < Screens.CarKeyList.Count; i++)
            {
                missing += controls.FindAction(Screens.CarKeyList.Actions[i]) == null ? " " + Screens.CarKeyList.Actions[i] : string.Empty;
            }
            Check(Screens.CarKeyList.Names.Length == Screens.CarKeyList.Actions.Length && missing.Length == 0, "the key list names real actions" + missing);
            Object.DestroyImmediate(controls);
        }

        private static bool Has(InputActionAsset controls, string action, string path)
        {
            foreach (InputBinding binding in controls.FindAction(action, true).bindings)
            {
                if (binding.path == path)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Seats()
        {
            Check(Screens.CarScreenController.CanUseScreen(0) && Screens.CarScreenController.CanUseScreen(1), "driver and front passenger can use the screen");
            Check(!Screens.CarScreenController.CanUseScreen(2) && !Screens.CarScreenController.CanUseScreen(4) && !Screens.CarScreenController.CanUseScreen(-1), "nobody else can");
            CabinAction[] driverOnly = { CabinAction.Engine, CabinAction.Wipers, CabinAction.CruiseSet, CabinAction.CruiseResume, CabinAction.CruiseCancel, CabinAction.CruiseUp, CabinAction.CruiseDown };
            bool ok = true;
            foreach (CabinAction action in driverOnly)
            {
                ok &= CabinRules.CanUse(action, 0) && !CabinRules.CanUse(action, 1) && !CabinRules.CanUse(action, 3);
            }
            Check(ok, "engine, wipers and cruise control are the driver's");
            VehicleCabin cabin = default;
            for (int a = 0; a < (int)CabinAction.Count; a++)
            {
                ok &= CabinRules.Apply(ref cabin, (CabinAction)a, 1, -1, Facts()) != null;
            }
            Check(ok && cabin.Equals(default), "nothing works for somebody outside the car");
        }

        private static CabinFacts Facts(float kmh = 50f)
        {
            return new CabinFacts { speedKmh = kmh, forwardGear = true, hasKey = true, isOwner = true, hasApp = true, hasEnergy = true, engineWorks = true, onWheels = true, windows = 4, topSpeedKmh = 180f };
        }

        private static void Engine()
        {
            VehicleCabin cabin = default;
            CabinFacts car = Facts();
            car.hasKey = false;
            Check(CabinRules.Apply(ref cabin, CabinAction.Engine, 1, 0, car) != null && !cabin.EngineOn, "no key, no engine");
            car = Facts();
            car.hasEnergy = false;
            Check(CabinRules.Apply(ref cabin, CabinAction.Engine, 1, 0, car) != null && !cabin.EngineOn, "no fuel, no engine");
            car = Facts();
            car.onWheels = false;
            VehicleCabin upside = default;
            SelfTests.Check(CabinRules.Apply(ref upside, CabinAction.Engine, 1, 0, car) != null && !upside.EngineOn, "cabin: the engine does not start when the car is not on its wheels");
            car.onWheels = true;
            car.engineWorks = false;
            Check(CabinRules.Apply(ref cabin, CabinAction.Engine, 1, 0, car) != null && !cabin.EngineOn, "a broken engine does not start");
            Check(CabinRules.Apply(ref cabin, CabinAction.Engine, 2, 0, Facts()) == null && cabin.EngineOn, "the button starts it");
            car = Facts();
            car.hasKey = false;
            Check(CabinRules.Apply(ref cabin, CabinAction.Engine, 2, 0, car) == null && !cabin.EngineOn, "the same button stops it, also without the key");
            CabinRules.Apply(ref cabin, CabinAction.Engine, 1, 0, Facts());
            CabinRules.Apply(ref cabin, CabinAction.Belt, 0, 0, Facts());
            CabinRules.Apply(ref cabin, CabinAction.Belt, 0, 1, Facts());
            CabinRules.Apply(ref cabin, CabinAction.Wipers, 2, 0, Facts());
            cabin.radio = 50;
            CabinRules.LeftSeat(ref cabin, 0, false);
            Check(cabin.EngineOn && cabin.wipers == 2 && !cabin.Belted(0) && cabin.Belted(1) && cabin.radio == 50, "the driver leaving does not stop the engine or the wipers; the passenger keeps belt and radio");
            CabinRules.LeftSeat(ref cabin, 1, true);
            Check(cabin.belts == 0 && cabin.radio == 50 && !cabin.Accessory, "with nobody in front the radio plays on as long as the car has power");
            cabin.Powered = true;
            CabinRules.PowerOff(ref cabin);
            Check(!cabin.Powered && cabin.radio == 0 && cabin.EngineOn, "without power the radio is off");
        }

        private static void WindowsAndWipers()
        {
            VehicleCabin cabin = default;
            for (int i = 0; i < 4; i++)
            {
                CabinRules.Apply(ref cabin, CabinAction.Window, i, 0, Facts());
            }
            Check(cabin.windows == 15, "the driver opens every window");
            CabinRules.Apply(ref cabin, CabinAction.Window, 2, 2, Facts());
            Check(cabin.windows == 11, "somebody in the back shuts their own");
            Check(CabinRules.Apply(ref cabin, CabinAction.Window, 0, 2, Facts()) != null && CabinRules.Apply(ref cabin, CabinAction.Window, 4, 4, Facts()) != null && cabin.windows == 11,
                "but no other one, and the middle seat has none");
            CabinFacts coupe = Facts();
            coupe.windows = 2;
            Check(CabinRules.Apply(ref cabin, CabinAction.Window, 3, 0, coupe) != null, "a window that is not there cannot move");
            VehicleCabin off = default;
            Check(CabinRules.Apply(ref off, CabinAction.Wipers, 3, 0, Facts()) != null && off.wipers == 0, "wipers need the engine");
            off.EngineOn = true;
            string order = string.Empty;
            for (int i = 0; i < 3; i++)
            {
                CabinRules.Apply(ref off, CabinAction.Wipers, 3, 0, Facts());
                order += off.wipers;
            }
            Check(order == "120", "the wiper stalk goes slow, fast, off");
            Check(VehicleVisual.WipeAt(0f, 0.6f) < 0.01f && VehicleVisual.WipeAt(0.6f, 0.6f) > 0.99f && VehicleVisual.WipeAt(1.2f, 0.6f) < 0.01f && VehicleVisual.WipeAt(2f, 0.6f) < 0.01f,
                "a wipe goes up and down once and then rests");
            Check(CabinSound.Closed(0, false) == 1f && CabinSound.Closed(1, false) < 0.5f && CabinSound.Closed(3, false) == 0f && CabinSound.Closed(0, true) == 0f,
                "sound: shut is quiet, open windows or a missing door are not");
            Check(VehicleAudio.RadioVolume(80, false) < VehicleAudio.RadioVolume(80, true) * 0.5f && VehicleAudio.RadioVolume(0, true) == 0f, "sound: a radio is softer outside with the windows shut");
        }

        private static void Cruise()
        {
            VehicleCabin cabin = new VehicleCabin { EngineOn = true };
            Check(CabinRules.Apply(ref cabin, CabinAction.CruiseSet, 0, 0, Facts(20f)) != null && !cabin.CruiseOn, "cruise control not below 30 km/h");
            CabinFacts back = Facts();
            back.forwardGear = false;
            Check(CabinRules.Apply(ref cabin, CabinAction.CruiseSet, 0, 0, back) != null, "nor in reverse");
            Check(CabinRules.Apply(ref cabin, CabinAction.CruiseResume, 0, 0, Facts()) != null, "nor resume without a speed");
            Check(CabinRules.Apply(ref cabin, CabinAction.CruiseSet, 0, 0, Facts(63.4f)) == null && cabin.CruiseOn && cabin.cruiseKmh == 63, "it takes the speed of now");
            CabinRules.Apply(ref cabin, CabinAction.CruiseUp, 0, 0, Facts());
            Check(cabin.cruiseKmh == 68, "up is 5 km/h faster");
            for (int i = 0; i < 60; i++)
            {
                CabinRules.Apply(ref cabin, CabinAction.CruiseUp, 0, 0, Facts());
            }
            Check(cabin.cruiseKmh == 180, "never above the car's top speed");
            for (int i = 0; i < 60; i++)
            {
                CabinRules.Apply(ref cabin, CabinAction.CruiseDown, 0, 0, Facts());
            }
            Check(cabin.cruiseKmh == 30, "never below 30");
            Check(CabinRules.CruiseMustStop(cabin, 50f, true, true, false) && CabinRules.CruiseMustStop(cabin, 50f, true, false, true) && CabinRules.CruiseMustStop(cabin, 15f, true, false, false)
                && CabinRules.CruiseMustStop(cabin, 50f, false, false, false) && !CabinRules.CruiseMustStop(cabin, 50f, true, false, false), "it lets go for the brake, the handbrake, reverse and a low speed");
            CabinRules.Apply(ref cabin, CabinAction.CruiseCancel, 0, 0, Facts());
            Check(!cabin.CruiseOn && CabinRules.Apply(ref cabin, CabinAction.CruiseResume, 0, 0, Facts()) == null && cabin.CruiseOn && cabin.cruiseKmh == 30, "cancel and resume");
            CruiseControl foot = new CruiseControl();
            float speed = 10f;
            for (int i = 0; i < 3000; i++)
            {
                speed += (foot.Throttle(80f, speed, 0.02f) * 4f - 0.0015f * speed * speed - 0.2f) * 0.02f;
            }
            Check(Mathf.Abs(speed * 3.6f - 80f) < 1.5f, "the foot of the cruise control settles at the speed (" + (speed * 3.6f).ToString("0.0") + " of 80)");
        }

        private static void Belts()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            float factor = config.damage.seatbelt_injury_factor;
            Check(factor > 0f && factor < 1f && Mathf.Approximately(CabinRules.Injury(50f, true, factor), 50f * factor) && CabinRules.Injury(50f, false, factor) == 50f,
                "a belt leaves " + factor.ToString("0.00") + " of an injury");
        }

        private static void LookAndClick()
        {
            CabinPanel panel = new CabinPanel(new Vector3(0f, 1f, 1f), Quaternion.identity, new Vector2(0.4f, 0.2f));
            Check(CabinControls.Hit(panel, new Vector3(0f, 1f, 0f), Vector3.forward, 0f, out Vector2 middle, out float away) && (middle - new Vector2(0.5f, 0.5f)).magnitude < 0.001f
                && Mathf.Abs(away - 1f) < 0.001f, "the middle of a screen");
            Check(CabinControls.Hit(panel, new Vector3(-0.19f, 1.09f, 0f), Vector3.forward, 0f, out Vector2 corner, out _) && corner.x < 0.05f && corner.y < 0.06f, "its top left corner is 0, 0");
            Check(!CabinControls.Hit(panel, new Vector3(0.21f, 1f, 0f), Vector3.forward, 0f, out _, out _) && CabinControls.Hit(panel, new Vector3(0.21f, 1f, 0f), Vector3.forward, 0.02f, out _, out _),
                "just beside it misses, unless there is a margin");
            Check(!CabinControls.Hit(panel, new Vector3(0f, 1f, 2f), Vector3.back, 0f, out _, out _), "the back of it cannot be clicked");
            CabinLayout cabin = new CabinLayout(VehicleConfigStore.Current.models[VehicleConfigStore.Current.ModelIndex("lindro_sedan")]);
            Vector3 eye = cabin.seats.eye[0];
            CabinControls.TryGetHandTarget(cabin, CabinControl.DriverWindow0, Quaternion.identity, out Vector3 at, out _);
            Vector3 way = (at - eye).normalized;
            Check(CabinControls.Find(cabin, eye, way, 0, Quaternion.identity, 0, out _) == CabinControl.DriverWindow0
                && CabinControls.Find(cabin, eye, way, 0, Quaternion.identity, (ushort)(1 << VehicleLooseParts.DoorFrontLeft), out _) == CabinControl.None, "a switch is gone with its door");
            Quaternion turned = Quaternion.Euler(0f, 0f, 70f);
            CabinControls.TryGetHandTarget(cabin, CabinControl.VolumeUp, turned, out at, out _);
            way = (at - eye).normalized;
            Check(CabinControls.Find(cabin, eye, way, 0, turned, 0, out _) == CabinControl.VolumeUp && CabinControls.Find(cabin, eye, way, 0, Quaternion.identity, 0, out _) != CabinControl.VolumeUp,
                "the buttons on the steering wheel turn with it");
            Buckles();
        }

        /// <summary>Every seat of every model has its own buckle that can be looked at, and a strap that is drawn differently when it is worn.</summary>
        private static void Buckles()
        {
            string wrong = string.Empty;
            for (int m = 0; m < VehicleConfigStore.Current.models.Length; m++)
            {
                if (VehicleConfigStore.Current.models[m].OpenSeat)
                {
                    // An open seat: there is no belt on it.
                    continue;
                }
                CabinLayout cabin = new CabinLayout(VehicleConfigStore.Current.models[m]);
                for (int seat = 0; seat < VehicleSeats.Max; seat++)
                {
                    CabinControl belt = CabinControls.BeltOf(seat);
                    bool there = CabinControls.TryGetHandTarget(cabin, belt, Quaternion.identity, out Vector3 at, out _);
                    bool good = CabinControls.SeatOfBelt(belt) == seat && there == seat < cabin.seats.seats;
                    if (there)
                    {
                        Vector3 eye = cabin.seats.eye[seat];
                        good &= CabinControls.Find(cabin, eye, (at - eye).normalized, seat, Quaternion.identity, 0, out _) == belt && !CabinControls.CanUse(belt, (seat + 1) % cabin.seats.seats);
                        good &= SeatBelts.Get(m, (byte)(1 << seat)) != SeatBelts.Get(m, 0) && Mathf.Abs(SeatBelts.Anchor(cabin, seat).x) < cabin.HalfWidthAt(SeatBelts.Anchor(cabin, seat).y);
                    }
                    wrong += good ? string.Empty : " " + VehicleConfigStore.Current.models[m].id + " seat " + seat;
                }
            }
            Check(wrong.Length == 0, "every seat has its own seatbelt within reach" + wrong);
        }

        private static void Interiors()
        {
            CarInterior made = new CarInterior { seat = 1, seatColour = 4, trim = 2, dashColour = 1, ambientColour = 6, ambientBrightness = 7, ambientOn = 1 };
            Check(CarInterior.Unpack(made.Pack()).Equals(made) && CarInterior.FromText(made.ToText()).Value.Equals(made), "an interior survives the network and the database");
            Check(CarInterior.FromText("") == null && CarInterior.FromText("1,2") == null && CarInterior.FromText("a,b,c,d,e,f,g") == null, "broken text gives the standard interior");
            CarInterior cheap = CarInteriorRules.Clean(CabinLevel.Cheap, made);
            Check(cheap.seat == CarInterior.Fabric && cheap.trim == CarInterior.Plastic && cheap.ambientOn == 0, "a cheap car only has fabric, plain plastic and no ambient light");
            Check(CarInteriorRules.Clean(CabinLevel.Top, made).Equals(made), "a top car keeps every choice");
            Check(!CarInteriorRules.IsAllowed(CabinLevel.Mid, InteriorPart.Seat, 99), "a value that does not exist is refused");
            bool good = true;
            foreach (VehicleModelConfig model in VehicleConfigStore.Current.models)
            {
                CabinLayout cabin = new CabinLayout(model);
                float tilt = Vector3.Angle(cabin.wheelRotation * Vector3.up, Vector3.up);
                good &= Mathf.Abs(cabin.wheelCentre.x - cabin.driverX) < 0.001f && tilt >= 20f && tilt <= 30f && (cabin.wheelRotation * Vector3.up).z > 0f
                    && cabin.wheelRadius > 0.16f && cabin.wheelRadius < 0.2f;
            }
            Check(good, "every steering wheel is in front of the driver, leans 20 to 30 degrees and has a normal size");
        }

        private static void Picture()
        {
            Check(VehicleMirrors.For(GraphicsPreset.Low, 0) == MirrorQuality.Still && VehicleMirrors.For(GraphicsPreset.Medium, 0) == MirrorQuality.Small
                && VehicleMirrors.For(GraphicsPreset.High, 0) == MirrorQuality.Full && VehicleMirrors.For(GraphicsPreset.High, 1) == MirrorQuality.Still
                && VehicleMirrors.For(GraphicsPreset.Low, 2) == MirrorQuality.Small, "mirrors follow the quality level and the choice of the player");
            Check(VehicleMirrors.StillTint(1f).grayscale < VehicleMirrors.StillTint(0f).grayscale * 0.2f, "the still mirror is dark at night");
            Check(VehicleVisual.DoorOfSeat(0, true, -0.4f) == VehicleLooseParts.DoorFrontLeft && VehicleVisual.DoorOfSeat(1, true, 0.4f) == VehicleLooseParts.DoorFrontRight
                && VehicleVisual.DoorOfSeat(2, true, -0.4f) == VehicleLooseParts.DoorRearLeft && VehicleVisual.DoorOfSeat(3, true, 0.4f) == VehicleLooseParts.DoorRearRight
                && VehicleVisual.DoorOfSeat(2, false, -0.4f) == VehicleLooseParts.DoorFrontLeft, "everybody uses their own door");
            Check(VehicleVisual.SwingOpen(0f) == 0f && VehicleVisual.SwingOpen(0.5f) > 0.99f && VehicleVisual.SwingOpen(1f) < 0.001f, "a door opens and shuts again");
            Vector3 from = new Vector3(-2f, 1.7f, 0f);
            Vector3 door = new Vector3(-1f, 1.3f, 0.2f);
            Vector3 to = new Vector3(-0.4f, 1.2f, 0f);
            Check(PlayerView.SlidePoint(from, door, to, 0f) == from && Vector3.Distance(PlayerView.SlidePoint(from, door, to, 0.5f), door) < 0.001f
                && Vector3.Distance(PlayerView.SlidePoint(from, door, to, 1f), to) < 0.001f, "the view slides through the door opening");
            bool under = true;
            foreach (VehicleModelConfig model in VehicleConfigStore.Current.models)
            {
                CabinLayout cabin = new CabinLayout(model);
                for (int seat = 0; seat < cabin.seats.seats && !model.IsTrailer; seat++)
                {
                    foreach (float forward in new[] { -VehicleClientSettings.SeatForward, 0f, VehicleClientSettings.SeatForward })
                    {
                        Vector3 eye = VehicleSeatMount.EyeAt(cabin, cabin.seats.eye[seat], new Vector2(forward, VehicleClientSettings.SeatUp), 0.05f);
                        under &= eye.y <= cabin.CeilingAt(eye.z) - 0.1f && eye.y > cabin.beltY + 0.08f;
                    }
                }
            }
            Check(under, "the eyes stay below the roof and above the windowsill with every seat setting");
            Vector2 clamped = VehicleClientSettings.ClampSeat(new Vector2(5f, -5f));
            Check(Mathf.Approximately(clamped.x, VehicleClientSettings.SeatForward) && Mathf.Approximately(clamped.y, -VehicleClientSettings.SeatUp), "the seat stops at its ends");
        }

        private static void Bodies()
        {
            CharacterLooks looks = CharacterLooks.Default;
            Vector3 normal = CharacterMeshBuilder.Scale(looks);
            looks.width = CharacterCatalog.WidestPercent;
            Vector3 wide = CharacterMeshBuilder.Scale(looks);
            Check(Mathf.Abs(wide.x / normal.x - 1.25f) < 0.001f && Mathf.Approximately(wide.y, normal.y) && wide.z > normal.z, "the width slider makes the body wider, not taller");
            Check(CharacterMeshCache.Key(looks) == CharacterMeshCache.Key(CharacterLooks.Default) && !looks.SameBody(CharacterLooks.Default) && !looks.Equals(CharacterLooks.Default),
                "it uses the same mesh but is another look");
            LooksState sent = LooksState.From(looks, true);
            Check(sent.Looks.Equals(looks) && !sent.Equals(LooksState.From(CharacterLooks.Default, true)), "the width is sent to others");
            using SeatFitCheck check = new SeatFitCheck();
            foreach (VehicleModelConfig model in VehicleConfigStore.Current.models)
            {
                if (model.IsTrailer)
                {
                    // Nobody ever sits in one.
                    continue;
                }
                string problems = check.CheckModel(model, 0.005f, out int tried, out float narrowest);
                Check(problems.Length == 0 && narrowest > SeatFit.NarrowestSqueeze, tried + " bodies fit in the " + model.id + problems);
            }
        }
    }
}
