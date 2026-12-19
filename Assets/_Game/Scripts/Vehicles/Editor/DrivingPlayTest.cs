using System;
using System.Globalization;
using CityGame.Network;
using CityGame.Player;
using CityGame.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Plays the driving work in the real city as a host: rolling over and pushing the car back, the broken engine, and every bridge
    /// (walking and road bridges) on foot and with two cars in both directions. Menu: City/Run Driving Play Test.
    /// </summary>
    [InitializeOnLoad]
    public static partial class DrivingPlayTest
    {
        private const string RunningKey = "CityGame.DrivingPlayTest.Running";

        private static int step;
        private static double stepStart;
        private static int checks;
        private static string failures = string.Empty;
        private static VehicleEntry car;
        private static int tries;
        private static float turned;
        private static Vector3 lay;
        private static float best;

        static DrivingPlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Driving Play Test", priority = 109)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the driving play test.");
                return;
            }
            step = 0;
            SessionState.SetBool(RunningKey, true);
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static float Waited => (float)(EditorApplication.timeSinceStartup - stepStart);
        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static VehicleService Service => VehicleService.Current;
        private static PlayerController Player => PlayerRegistry.Get(Me).GetComponent<PlayerController>();
        private static VehicleState State => car.net.Authority.State;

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
            catch (Exception e)
            {
                Check(false, "test threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                Finish();
            }
        }

        private static void Advance()
        {
            switch (step)
            {
                case 0:
                    checks = 0;
                    failures = string.Empty;
                    Next();
                    break;
                case 1:
                    if (Net != null && Waited > 1f)
                    {
                        Net.StartHost();
                        Next();
                    }
                    break;
                case 2:
                    if (VehicleService.Exists && PlayerRegistry.Get(Me) != null && Waited > 1f)
                    {
                        car = Make("lindro_sedan");
                        Enter(L.World(new Vector3(-20f, 0.1f, 0f)), 0f, 3);
                        tries = 0;
                        Next();
                    }
                    else if (Waited > 30f)
                    {
                        Check(false, "host, player and city start");
                        Finish();
                    }
                    break;
                case 3:
                    RollOver();
                    break;
                case 4:
                    LieStill();
                    break;
                case 5:
                    PushBack();
                    break;
                case 6:
                    if (Waited > 0.5f)
                    {
                        Upright();
                        BrokenEngine();
                        Next();
                    }
                    break;
                default:
                    if (!Bridges())
                    {
                        Finish();
                    }
                    break;
            }
        }

        private static VehicleEntry Make(string model)
        {
            return Service.Create(VehicleService.OwnerIdOf(Me), "123456789", VehicleConfigStore.Current.ModelIndex(model), 2, L.World(new Vector3(-20f, 0.1f, 10f)), 0f, false);
        }

        private static void Enter(Vector3 place, float yaw, int level)
        {
            car.net.ServerPlace(place, yaw);
            Physics.SyncTransforms();
            Player.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 0f);
            Physics.SyncTransforms();
            string answer = Service.TryEnter(car.net, Me, level);
            Check(car.net.Driver == Me, car.saved.model + " can be driven (" + answer + ")");
        }

        /// <summary>A hard shove from the side, again when the car happens to land on its wheels.</summary>
        private static void RollOver()
        {
            VehicleNet.TestThrottle = 0f;
            if (Waited < 0.5f)
            {
                return;
            }
            if (tries == 0 || !State.tumbling && Waited > 1f)
            {
                if (++tries > 12)
                {
                    Check(false, "rollover: a shove from the side leaves the car on its side or roof");
                    Finish();
                    return;
                }
                car.net.ServerPlace(L.World(new Vector3(-20f, 0.1f, 0f)), 0f);
                car.saved.damage = VehicleParts.Full();
                car.net.Authority.Push(new Vector2(car.net.Simulator.Tuning.flipSide * (1.1f + tries * 0.07f), 0f));
                stepStart = EditorApplication.timeSinceStartup;
            }
            if (!State.Overturned || !car.roll.settled)
            {
                return;
            }
            lay = State.position;
            Check(true, "rollover: a shove from the side leaves the car at " + State.roll.ToString("0") + " degrees (try " + tries + ")");
            Check(!car.saved.engineBroken && VehicleParts.Missing(car.saved.damage) > 0, "rollover: at " + car.roll.fastestKmh.ToString("0") + " km/h the body is damaged and the engine is fine");
            VehicleNet.TestThrottle = 1f;
            Next();
        }

        private static void LieStill()
        {
            if (Waited < 1.5f)
            {
                return;
            }
            Check(State.position == lay && State.Overturned, "rollover: full throttle does nothing on the roof");
            Check(!car.net.EngineOn, "rollover: the engine is off");
            VehicleNet.TestThrottle = float.NaN;
            string why = Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
            Check(why != null && !car.net.EngineOn, "rollover: and does not start (" + why + ")");
            string exit = Service.TryExit(car.net, Me, false);
            Vector3 p = Player.transform.position;
            Check(exit == null && car.net.Seats.Count == 0 && p.y < 0.6f && p.y > -0.2f, "rollover: the driver can get out, onto the ground (" + exit + ", " + p.y.ToString("0.00") + " m)");
            string again = Service.TryEnter(car.net, Me, 3);
            Check(again != null && car.net.Seats.Count == 0, "rollover: nobody can get in (" + again + ")");
            VehicleInteractable use = car.net.GetComponent<VehicleInteractable>();
            Check(!use.UsesEnterKey && use.Repeats && use.Prompt.Contains("Push") && use.Progress < 0f, "recovery: the car asks to be pushed (" + use.Prompt + ")");
            best = 0f;
            Next();
        }

        private static void PushBack()
        {
            VehicleInteractable use = car.net.GetComponent<VehicleInteractable>();
            if (Waited < 1.5f)
            {
                use.Interact(true);
                best = Mathf.Max(best, car.net.PushProgress);
                turned = 0f;
                return;
            }
            if (turned == 0f)
            {
                // Letting go: the progress goes back.
                if (Waited < 3.2f)
                {
                    return;
                }
                Check(best > 0.1f && car.net.PushProgress < best * 0.8f && State.Overturned, "recovery: letting go loses the progress again (" + best.ToString("0.00") + " to " + car.net.PushProgress.ToString("0.00") + ")");
                turned = 1f;
            }
            if (turned == 1f)
            {
                if (car.net.PushProgress > 0f)
                {
                    return;
                }
                turned = 2f;
                stepStart = EditorApplication.timeSinceStartup - 10d;
            }
            use.Interact(true);
            if (State.Overturned)
            {
                if (Waited > 25f)
                {
                    Check(false, "recovery: one person pushes the car back");
                    Finish();
                }
                return;
            }
            float seconds = Waited - 10f;
            Check(seconds > 4.5f && seconds < 6f, "recovery: one person pushes the car back in " + seconds.ToString("0.0", CultureInfo.InvariantCulture) + " s");
            Next();
            stepStart += 2d;
        }

        private static void Upright()
        {
            Check(!State.tumbling && Mathf.Abs(State.roll) < 2f && Mathf.Abs(State.position.y - 0.02f) < 0.25f, "recovery: it stands on its wheels again (" + State.roll.ToString("0.0") + " degrees)");
            Check(car.net.PushProgress == 0f && car.net.GetComponent<VehicleInteractable>().UsesEnterKey, "recovery: and can be entered again");
            Physics.SyncTransforms();
            Player.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]), 0f);
            Physics.SyncTransforms();
            string answer = Service.TryEnter(car.net, Me, 3);
            Check(car.net.Driver == Me, "recovery: the driver gets in (" + answer + ")");
        }

        private static void BrokenEngine()
        {
            string on = Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
            Check(car.net.EngineOn, "engine: starts after a light roll (" + on + ")");
            bool broke = Service.ApplyRoll(car, 130f);
            Service.TryCabin(car.net, Me, CabinAction.Engine, 0);
            string why = Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
            Check(broke && car.saved.engineBroken && car.net.Status.EngineBroken && car.net.Status.power == 0 && why != null && !car.net.EngineOn, "engine: a fast roll breaks it and it does not start (" + why + ")");
            Service.TryBuyRepairKit(Me);
            string kit = Service.TryUseRepairKit(Me, car);
            Check(car.saved.engineBroken && car.net.Status.power == 0, "engine: a repair kit does not fix it (" + kit + ")");
            string mechanic = Service.TryMechanic(Me);
            Check(mechanic != null && !car.saved.engineBroken && car.net.Status.power == 255 && Service.TryMechanic(Me) == null, "engine: the garage sends a mechanic (" + mechanic + ")");
            Service.ApplyRoll(car, 130f);
            string garage = Service.TryGarageRepair(Me, car);
            Check(!car.saved.engineBroken && !car.net.Status.EngineBroken, "engine: a garage repair fixes it (" + garage + ")");
            Service.ApplyRoll(car, 130f);
            string admin = Service.Admin("test", Me, "repaircar", new System.Collections.Generic.List<string> { car.saved.plate }, null);
            Check(!car.saved.engineBroken && car.net.Status.power == 255, "engine: repaircar fixes it (" + admin + ")");
            Service.TryExit(car.net, Me, true);
            VehicleNet.TestThrottle = float.NaN;
            StartBridges();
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
            VehicleNet.TestSteer = 0f;
            PlayerController.TestMove = Vector2.zero;
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            Debug.Log(failures.Length == 0 ? "DRIVING PLAYTEST PASS (" + checks + " checks)" : "DRIVING PLAYTEST FAIL (" + checks + " checks)" + failures);
            EditorApplication.isPlaying = false;
        }
    }
}
