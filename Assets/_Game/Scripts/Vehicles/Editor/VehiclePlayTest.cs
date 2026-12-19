using System.Globalization;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Player;
using CityGame.Settings;
using CityGame.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// City/Run Vehicle Play Test: enters Play mode as host and goes through the car loop for real: the test area, taking cars (with the
    /// limit), keys and locks, getting in, driving and braking, the lamps, getting out beside the car, running out of fuel and filling
    /// up (paid), crash damage with dents and smoke, a repair kit and the garage, the car gates, then 12 cars driving at Low quality
    /// (frame time, allocations, draw calls). Prints "VEHICLE PLAYTEST PASS/FAIL" and a "VEHICLE PERF" line, then leaves Play mode.
    /// </summary>
    [InitializeOnLoad]
    public static class VehiclePlayTest
    {
        private const string RunningKey = "CityGame.VehiclePlayTest.Running";
        private const float StepTimeout = 30f;
        private const int MeasureFrames = 300;

        private static int step;
        private static double stepStart;
        private static int checks;
        private static string failures = string.Empty;
        private static VehicleEntry car;
        private static VehicleEntry second;
        private static float topKmh;
        private static float stoppedAfter;
        private static long moneyBefore;
        private static int frames;
        private static double frameSeconds;
        private static int batches;
        private static int triangles;
        private static int quality;
        private static bool readout;

        static VehiclePlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Vehicle Play Test", priority = 104)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the vehicle play test.");
                return;
            }
            step = 0;
            SessionState.SetBool(RunningKey, true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static float Waited => (float)(EditorApplication.timeSinceStartup - stepStart);

        private static void Next()
        {
            step++;
            stepStart = EditorApplication.timeSinceStartup;
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (!EditorApplication.isPlaying)
            {
                return;
            }
            try
            {
                Advance();
            }
            catch (System.Exception e)
            {
                Check(false, "test threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                Finish();
            }
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static VehicleService Service => VehicleService.Current;

        private static PlayerController Player
        {
            get
            {
                NetworkObject own = PlayerRegistry.Get(Me);
                return own != null ? own.GetComponent<PlayerController>() : null;
            }
        }

        private static void Advance()
        {
            switch (step)
            {
                case 0:
                    checks = 0;
                    failures = string.Empty;
                    quality = QualitySettings.GetQualityLevel();
                    VehicleNet.TestThrottle = float.NaN;
                    VehicleNet.TestAutopilot = false;
                    readout = VehicleClientSettings.SpeedReadout;
                    VehicleClientSettings.SpeedReadout = true;
                    stepStart = EditorApplication.timeSinceStartup;
                    step = 1;
                    break;
                case 1:
                    if (Net != null && Waited > 1f)
                    {
                        Net.StartHost();
                        Next();
                    }
                    break;
                case 2:
                    if (Player != null && VehicleService.Exists && VehicleWorldNet.Instance != null && Waited > 1f)
                    {
                        Check(VehicleTestArea.Built, "the test area is built");
                        Lamps();
                        Player.ServerTeleport(L.World(L.ArrivalLocal), L.ArrivalYaw);
                        Next();
                    }
                    else if (Waited > StepTimeout)
                    {
                        Check(false, "host, own player, car service and world object spawn");
                        Finish();
                    }
                    break;
                case 3:
                    if (Waited > 0.5f)
                    {
                        TakeCars();
                        Next();
                    }
                    break;
                case 4:
                    if (Waited > 0.5f)
                    {
                        // Next to the first car: lock and unlock with the key, then get in.
                        Vector3 side = car.net.transform.TransformPoint(car.net.Layout.exit[0]);
                        Player.ServerTeleport(side, 0f);
                        Next();
                    }
                    break;
                case 5:
                    if (Waited > 0.5f)
                    {
                        string locked = Service.TryToggleLock(car.net, Me);
                        Check(car.net.Locked, "lock: the key locks the car (" + locked + ")");
                        Service.TryToggleLock(car.net, Me);
                        Check(!car.net.Locked, "lock: and unlocks it");
                        string enter = Service.TryEnter(car.net, Me, 1);
                        Check(enter == null, "enter: E gets you in (" + enter + ")");
                        Check(car.net.Driver == Me, "enter: the nearest seat on this side is the driver's");
                        Next();
                    }
                    break;
                case 6:
                    // The view slides through the door first.
                    if (Waited > 0.5f && !(Player.TryGetComponent(out CityGame.Player.PlayerView view) && view.IsSliding))
                    {
                        Check(Player.Mount != null, "enter: the player rides in the car (mounted)");
                        Check(car.net.IsLocalDriver, "enter: this computer drives");
                        Camera cam = Camera.main;
                        Vector3 local = car.net.VisualRoot.InverseTransformPoint(cam.transform.position);
                        Check(Mathf.Abs(local.x) < car.net.Model.width * 0.5f && local.y > 0.5f && local.y < car.net.Model.height,
                            "first person: the camera is inside the car (" + local.ToString("F2") + ")");
                        Check(car.net.GetComponentInChildren<VehicleVisual>() != null, "the car is drawn");
                        VehicleNet.TestThrottle = 1f;
                        VehicleNet.TestBrake = 0f;
                        VehicleNet.TestSteer = 0f;
                        topKmh = 0f;
                        Next();
                    }
                    break;
                case 7:
                    topKmh = Mathf.Max(topKmh, car.net.Authority.State.SpeedKmh);
                    if (Waited > 4f)
                    {
                        Check(topKmh > 40f, "drive: full throttle for 4 s reaches " + topKmh.ToString("0") + " km/h (> 40)");
                        Check(Vector3.Distance(Player.transform.position, car.net.MountOf(0).SeatPosition) < 0.3f, "drive: the driver moves with the car");
                        Check(car.net.Shown.speed > 5f, "drive: the shown car moves");
                        VehicleAudio sound = car.net.GetComponentInChildren<VehicleAudio>();
                        AudioSource engineSource = sound != null ? sound.GetComponent<AudioSource>() : null;
                        Check(sound != null && sound.Audible && engineSource != null && engineSource.isPlaying && engineSource.pitch > 0.6f,
                            "sound: the own car's engine plays and rises with rpm (pitch " + (engineSource != null ? engineSource.pitch.ToString("0.00") : "-") + ")");
                        VehicleHud hud = Object.FindAnyObjectByType<VehicleHud>();
                        Check(hud != null && hud.HudText != null && hud.HudText.Contains("km/h"),
                            "hud: the comfort readout shows the speed (" + (hud != null && hud.HudText != null ? hud.HudText.Replace('\n', '|') : "none") + ")");
                        VehicleNet.TestThrottle = 0f;
                        VehicleNet.TestBrake = 1f;
                        stoppedAfter = 0f;
                        Next();
                    }
                    break;
                case 8:
                    if (car.net.Authority.State.SpeedKmh < 0.5f && VehicleNet.TestBrake > 0f && Waited > 0.3f)
                    {
                        // Stopped: let go of the brake (holding it would start reversing) and pull the handbrake.
                        VehicleNet.TestBrake = 0f;
                        VehicleNet.TestHandbrake = true;
                        stoppedAfter = Waited;
                    }
                    if (Waited > 4f)
                    {
                        Check(stoppedAfter > 0f && stoppedAfter < 3.5f && car.net.Authority.State.SpeedKmh < 1f,
                            "brake: the car stops from " + topKmh.ToString("0") + " km/h in " + stoppedAfter.ToString("0.0") + " s");
                        VehicleNet.TestHandbrake = false;
                        VehicleNet.TestBrake = 1f;
                        Next();
                    }
                    break;
                case 9:
                    if (Waited > 2.5f)
                    {
                        Check(car.net.Authority.State.gear < 0 && car.net.Authority.State.ForwardSpeed < -2f,
                            "reverse: holding the brake when stopped drives backwards (" + car.net.Authority.State.ForwardSpeed.ToString("0.0") + " m/s)");
                        // Throttle while reversing brakes again.
                        VehicleNet.TestBrake = 0f;
                        VehicleNet.TestThrottle = 1f;
                        stoppedAfter = 0f;
                        Next();
                    }
                    break;
                case 10:
                    if (stoppedAfter <= 0f && car.net.Authority.State.SpeedKmh < 0.5f && Waited > 0.2f)
                    {
                        VehicleNet.TestThrottle = 0f;
                        VehicleNet.TestHandbrake = true;
                        stoppedAfter = Waited;
                    }
                    if (Waited > 3f)
                    {
                        Check(stoppedAfter > 0f && car.net.Authority.State.SpeedKmh < 1f, "reverse: throttle while reversing stops the car");
                        Check(VehicleLamps.BlinkOn(0.1d) && !VehicleLamps.BlinkOn(0.5d), "lamps: indicators blink on the server clock");
                        car.net.ServerSetLamps(VehicleLamps.Headlights | VehicleLamps.Hazards);
                        Next();
                    }
                    break;
                case 11:
                    if (Waited > 0.3f)
                    {
                        Check(car.net.Lamps == (VehicleLamps.Headlights | VehicleLamps.Hazards), "lamps: headlights and hazards are synced");
                        VehicleNet.TestThrottle = float.NaN;
                        VehicleNet.TestHandbrake = false;
                        string exit = Service.TryExit(car.net, Me, false);
                        Check(exit == null, "exit: E gets you out when stopped (" + exit + ")");
                        Next();
                    }
                    break;
                case 12:
                    if (Waited > 0.6f)
                    {
                        Check(Player.Mount == null, "exit: no longer mounted");
                        Vector3 local = car.net.transform.InverseTransformPoint(Player.transform.position);
                        Check(Mathf.Abs(local.x) > car.net.Model.width * 0.5f, "exit: standing beside the car, not in it (" + local.ToString("F1") + ")");
                        Check(car.net.Seats.Count == 0, "exit: the seat is free");
                        Fuel();
                        Next();
                    }
                    break;
                case 13:
                    if (Waited > 0.3f)
                    {
                        Damage();
                        Next();
                    }
                    break;
                case 14:
                    if (Waited > 0.5f)
                    {
                        VehicleVisual visual = car.net.GetComponentInChildren<VehicleVisual>();
                        MeshFilter body = visual.transform.Find("Body").GetComponent<MeshFilter>();
                        Check(body.sharedMesh != null && body.sharedMesh.name.EndsWith("dented"), "damage: the body is dented");
                        Check(visual.transform.Find("Smoke") != null, "damage: a wrecked engine smokes");
                        Repair();
                        Next();
                    }
                    break;
                case 15:
                    if (Waited > 0.5f)
                    {
                        Gates();
                        Next();
                    }
                    break;
                case 16:
                    if (Waited > 1.5f)
                    {
                        Check(L.InBox(car.net.Authority.State.position + Vector3.up, L.CityGateMin - new Vector3(30f, 5f, 5f), L.CityGateMax + new Vector3(30f, 5f, 5f)),
                            "gates: driving into the pad gate puts the car on the north road in the city");
                        StartMeasure();
                        Next();
                    }
                    break;
                case 17:
                    if (Waited > 2f)
                    {
                        frames = 0;
                        frameSeconds = 0d;
                        batches = 0;
                        triangles = 0;
                        Next();
                    }
                    break;
                case 18:
                    Measure();
                    if (frames >= MeasureFrames)
                    {
                        Report();
                        Finish();
                    }
                    break;
            }
        }

        private static void TakeCars()
        {
            int sedan = VehicleConfigStore.Current.ModelIndex("lindro_sedan");
            string first = Service.TryTakeTestCar(Me, sedan, 6);
            car = null;
            foreach (VehicleEntry e in Service.Entries)
            {
                if (e.saved.ownerAccountId == VehicleService.OwnerIdOf(Me))
                {
                    car = e;
                }
            }
            Check(car != null && car.net != null && car.net.IsSpawned, "lot: the kiosk gives a car (" + first + ")");
            if (car == null)
            {
                throw new System.InvalidOperationException("no car");
            }
            Check(VehiclePlates.IsValid(car.saved.plate) && car.net.Plate == car.saved.plate, "lot: the car has a valid plate " + car.saved.plate);
            Check(car.net.Paint == 6, "lot: the chosen colour");
            Check(Service.HasKey(VehicleService.OwnerIdOf(Me), car.saved.id), "lot: the player holds the key");
            Check(car.saved.ownerCitizen == CharacterService.Current.Find(Me).record.citizenNumber, "lot: the car is linked to the citizen number");
            Service.TryTakeTestCar(Me, VehicleConfigStore.Current.ModelIndex("velcore_fulmine"), 0);
            string third = Service.TryTakeTestCar(Me, 0, 0);
            Check(Service.CountOwned(VehicleService.OwnerIdOf(Me)) == 2, "lot: at most 2 cars per player (" + third + ")");
            foreach (VehicleEntry e in Service.Entries)
            {
                if (e != car && e.saved.ownerAccountId == VehicleService.OwnerIdOf(Me))
                {
                    second = e;
                }
            }
            Check(second != null && second.saved.plate != car.saved.plate, "lot: plates are unique");
        }

        private static void Fuel()
        {
            VehicleModelConfig model = car.net.Model;
            car.saved.fuel = 0f;
            Service.ServerFrame(car.net, 0f, Vector2.zero, 0, 0f, 0f, 0f, 0f);
            Check(car.net.Status.power == 0 && car.net.Status.fuel == 0, "fuel: an empty tank leaves no power");
            string account = CharacterService.Current.Find(Me).wallet;
            Wallets.Service.AddCash(account, 50000, "vehicle play test");
            moneyBefore = Wallets.Service.GetCash(account) + Wallets.Service.GetBank(account);
            Player.ServerTeleport(L.World(L.PumpALocal) + new Vector3(0f, 0.1f, -2f), 0f);
            car.net.ServerPlace(L.World(L.PumpALocal) + new Vector3(0f, 0.1f, 4f), 90f);
            string answer = Service.TryRefill(Me, Service.NearestCar(Me, L.World(L.PumpALocal), L.PumpReach), false);
            long paid = moneyBefore - (Wallets.Service.GetCash(account) + Wallets.Service.GetBank(account));
            long expected = Mathf.CeilToInt(model.fuel_litres * VehicleConfigStore.Current.economy.fuel_cents_per_litre);
            Check(Mathf.Approximately(car.saved.fuel, model.fuel_litres) && paid == expected, "fuel: a full tank costs " + Money.Format(expected) + " (paid " + Money.Format(paid) + ": " + answer + ")");
            string charge = Service.TryRefill(Me, car, true);
            Check(charge.StartsWith("This car cannot be charged"), "fuel: a petrol car cannot be charged");
        }

        private static void Damage()
        {
            Service.ApplyHit(car, 70f, new Vector2(0f, 1f));
            VehicleStatus s = car.net.Status;
            Check(s.Part(VehicleParts.Front) < 100 && s.Part(VehicleParts.Engine) < 100, "damage: a 70 km/h front hit damages the front and the engine");
            Check(s.Part(VehicleParts.Lights) < 100 && s.Part(VehicleParts.Windows) < 100, "damage: lights and glass break at that speed");
            Check(s.power < 255, "damage: a damaged engine gives less power");
        }

        private static void Repair()
        {
            string account = CharacterService.Current.Find(Me).wallet;
            string buy = Service.TryBuyRepairKit(Me);
            Check(Service.RepairKits(VehicleService.OwnerIdOf(Me)) == 1, "repair: a kit is bought (" + buy + ")");
            int before = VehicleParts.Missing(car.saved.damage);
            string use = Service.TryUseRepairKit(Me, car);
            Check(VehicleParts.Missing(car.saved.damage) < before && Service.RepairKits(VehicleService.OwnerIdOf(Me)) == 0, "repair: the kit fixes part of it (" + use + ")");
            long cost = Service.RepairCost(car);
            long money = Wallets.Service.GetCash(account) + Wallets.Service.GetBank(account);
            string garage = Service.TryGarageRepair(Me, car);
            long paid = money - (Wallets.Service.GetCash(account) + Wallets.Service.GetBank(account));
            Check(VehicleParts.Missing(car.saved.damage) == 0 && paid == cost && cost > 0, "repair: the garage fixes everything for " + Money.Format(cost) + " (" + garage + ")");
            Check(car.net.Status.power == 255, "repair: full power again");
        }

        /// <summary>The pad's lamps: the pools show only at night, and Low still uses at most its 4 pooled real lights there.</summary>
        private static void Lamps()
        {
            VehicleTestAreaLights lights = Object.FindFirstObjectByType<VehicleTestAreaLights>();
            Check(lights != null, "lamps: the test area has lamps");
            if (lights == null)
            {
                return;
            }
            lights.Apply(1f);
            Check(lights.PoolsVisible, "lamps: the light pools show at night");
            lights.Apply(0f);
            Check(!lights.PoolsVisible, "lamps: and are not drawn by day");
            StreetLightPool pool = Object.FindFirstObjectByType<StreetLightPool>();
            Vector3 eye = L.World(new Vector3(0f, 1.7f, -L.TrackRadius));
            int lit = pool != null ? pool.Refresh(eye, GraphicsPreset.Low, 1f) : -1;
            float farthest = 0f;
            for (int i = 0; pool != null && i < pool.transform.childCount; i++)
            {
                Light light = pool.transform.GetChild(i).GetComponent<Light>();
                if (light != null && light.enabled)
                {
                    farthest = Mathf.Max(farthest, Vector3.Distance(light.transform.position, eye));
                }
            }
            int padLamps = 0;
            for (int i = 0; i < LampRegistry.Positions.Count; i++)
            {
                padLamps += Vector3.Distance(LampRegistry.Positions[i], L.Centre) < 300f ? 1 : 0;
            }
            Check(lit > 0 && lit <= StreetLightPool.LightCounts[0] && farthest < 80f && padLamps >= 40,
                "lamps: at night on Low the pad gets the 4 pooled lights, no extra ones (" + lit + " lights, farthest " + farthest.ToString("0") + " m, "
                + padLamps + " pad lamps registered)");
            pool?.Refresh(eye, GraphicsPreset.Low, 0f);
        }

        private static void Gates()
        {
            // Get in and roll slowly into the pad's city gate.
            Vector3 gate = (L.World(L.PadGateMinLocal) + L.World(L.PadGateMaxLocal)) * 0.5f;
            car.net.ServerPlace(new Vector3(gate.x + 4f, 0.1f, gate.z), 270f);
            Physics.SyncTransforms();
            Player.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 0f);
            Physics.SyncTransforms();
            string enter = Service.TryEnter(car.net, Me, 1);
            Check(enter == null, "gates: get in next to the gate (" + enter + ")");
            VehicleNet.TestThrottle = 0.3f;
            VehicleNet.TestBrake = 0f;
        }

        private static void StartMeasure()
        {
            VehicleNet.TestThrottle = float.NaN;
            if (car.net.Seats.Count > 0)
            {
                Service.TryExit(car.net, Me, true);
            }
            QualitySettings.SetQualityLevel(0, true);
            // 12 cars driving circles on the test pad, the camera looking at them from the side.
            for (int i = VehicleService.Current.Count; i < 12; i++)
            {
                Vector3 p = L.World(new Vector3(-40f + (i % 6) * 14f, 0.1f, (i / 6) * 22f - 11f));
                Service.Create(0, string.Empty, i % VehicleConfigStore.Current.models.Length, i % VehiclePaints.Count, p, 90f, false);
            }
            car.net.ServerPlace(L.World(new Vector3(-30f, 0.1f, 40f)), 0f);
            second.net.ServerPlace(L.World(new Vector3(-10f, 0.1f, 40f)), 0f);
            VehicleNet.TestAutopilot = true;
            Player.ServerTeleport(L.World(new Vector3(0f, 0.1f, -45f)), 0f);
            // Measured at night: the lamp heads, the light pools and the pooled real lights are all on.
            if (DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.ServerSetHours(WorldControlRules.Night);
            }
        }

        private static void Measure()
        {
            frames++;
            frameSeconds += Time.unscaledDeltaTime;
            batches += UnityStats.batches;
            triangles += UnityStats.triangles;
            allocatedNow = System.GC.GetAllocatedBytesForCurrentThread();
            if (frames == 1)
            {
                allocatedStart = allocatedNow;
            }
        }

        private static long allocatedStart;
        private static long allocatedNow;

        private static void Report()
        {
            int driven = 0;
            int moving = 0;
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                driven++;
                if (VehicleNet.All[i].Authority.State.SpeedKmh > 5f)
                {
                    moving++;
                }
            }
            Check(moving >= 10, "perf: " + moving + " of " + driven + " cars are driving");
            Check(VehicleAudio.AudibleCount <= 4, "sound: at Low at most 4 cars make sound (" + VehicleAudio.AudibleCount + ")");
            double ms = frameSeconds / frames * 1000d;
            long bytesPerFrame = (allocatedNow - allocatedStart) / Mathf.Max(1, frames - 1);
            Debug.Log("VEHICLE PERF (Low, night, editor host, " + driven + " cars driving): " + ms.ToString("0.00", CultureInfo.InvariantCulture) + " ms per frame, "
                + bytesPerFrame + " bytes allocated per frame (main thread, editor), " + (batches / frames) + " batches, " + (triangles / frames) + " triangles");
        }

        private static void Check(bool ok, string what)
        {
            checks++;
            if (!ok)
            {
                failures += "\n  FAILED: " + what;
            }
            Debug.Log((ok ? "  ok   " : "  FAIL ") + what);
        }

        private static void Finish()
        {
            VehicleNet.TestThrottle = float.NaN;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestHandbrake = false;
            VehicleNet.TestAutopilot = false;
            VehicleClientSettings.SpeedReadout = readout;
            QualitySettings.SetQualityLevel(quality, true);
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            Debug.Log(failures.Length == 0 ? "VEHICLE PLAYTEST PASS (" + checks + " checks)" : "VEHICLE PLAYTEST FAIL (" + checks + " checks)" + failures);
            EditorApplication.isPlaying = false;
        }
    }
}
