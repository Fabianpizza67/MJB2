using System.Collections;
using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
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
    /// City/Run Car Look And Sound Play Test: hosts and puts every model on the test pad. Measures the real wheels against the real bodies,
    /// the levels of detail, the number of real lights and full car sounds on every quality, drives the new estate from the test lot, and
    /// makes pictures by day and night in Temp/CarLook. The last console line is "CAR LOOK PLAYTEST PASS/FAIL".
    /// </summary>
    [InitializeOnLoad]
    public static partial class CarLookPlayTest
    {
        private const string RunningKey = "CityGame.CarLookPlayTest";
        private const string Folder = "Temp/CarLook";
        private const string Estate = "corvane_halden";

        private static readonly Stack<IEnumerator> Running = new Stack<IEnumerator>();
        private static readonly List<VehicleEntry> Row = new List<VehicleEntry>();
        private static bool begun;
        private static float waitUntil;
        private static int checks;
        private static string failures;
        private static int quality;

        static CarLookPlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Car Look And Sound Play Test", priority = 108)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the car look play test.");
                return;
            }
            SessionState.SetBool(RunningKey, true);
            begun = false;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
            EditorApplication.isPlaying = true;
        }

        private static NetworkManager Net => NetworkManager.Singleton;
        private static ulong Me => Net.LocalClientId;
        private static VehicleService Service => VehicleService.Current;
        private static VehicleConfig Config => VehicleConfigStore.Current;

        private static PlayerController Player
        {
            get
            {
                NetworkObject own = PlayerRegistry.Get(Me);
                return own != null ? own.GetComponent<PlayerController>() : null;
            }
        }

        private static void Check(bool ok, string what)
        {
            checks++;
            if (ok)
            {
                Debug.Log("  ok   " + what);
                return;
            }
            failures += "\n  FAILED: " + what;
            Debug.LogError("  FAIL " + what);
        }

        private static void Tick()
        {
            if (!SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                return;
            }
            if (!EditorApplication.isPlaying || Time.unscaledTime < waitUntil)
            {
                return;
            }
            try
            {
                if (!begun)
                {
                    begun = true;
                    checks = 0;
                    failures = string.Empty;
                    quality = QualitySettings.GetQualityLevel();
                    Directory.CreateDirectory(Folder);
                    Row.Clear();
                    Running.Clear();
                    Running.Push(Steps());
                }
                waitUntil = 0f;
                if (Running.Peek().MoveNext())
                {
                    object next = Running.Peek().Current;
                    if (next is IEnumerator more)
                    {
                        Running.Push(more);
                    }
                    else
                    {
                        waitUntil = Time.unscaledTime + (next is float s ? s : 0f);
                    }
                    return;
                }
                Running.Pop();
                if (Running.Count == 0)
                {
                    Finish();
                }
            }
            catch (System.Exception e)
            {
                Check(false, "test threw " + e.GetType().Name + ": " + e.Message + " " + e.StackTrace);
                Finish();
            }
        }

        private static void Finish()
        {
            StopDriving();
            VehicleNet.TestThrottle = float.NaN;
            VehicleNet.TestKeepEngine = false;
            QualitySettings.SetQualityLevel(quality, true);
            SessionState.SetBool(RunningKey, false);
            EditorApplication.update -= Tick;
            begun = false;
            Debug.Log(failures.Length == 0 ? "CAR LOOK PLAYTEST PASS (" + checks + " checks)" : "CAR LOOK PLAYTEST FAIL (" + checks + " checks)" + failures);
            EditorApplication.isPlaying = false;
        }

        private static void StopDriving()
        {
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestHandbrake = false;
            VehicleNet.TestAutoDrive = false;
        }

        private static IEnumerator Steps()
        {
            yield return 1f;
            Net.StartHost();
            for (int i = 0; i < 100 && (Player == null || !VehicleService.Exists || VehicleWorldNet.Instance == null); i++)
            {
                yield return 0.1f;
            }
            Check(Player != null && VehicleService.Exists, "host, own player and the car service are there");
            yield return 1f;
            // A steering wheel may be plugged into this computer: its pedals must not move the test cars.
            StopDriving();
            VehicleNet.TestKeepEngine = true;
            Use(GraphicsPreset.High);
            DayNightCycle.Instance.ServerSetHours(13f);
            Player.ServerTeleport(L.World(new Vector3(0f, 0.1f, -20f)), 0f);
            for (int m = 0; m < Config.models.Length; m++)
            {
                Row.Add(Service.Create(VehicleService.OwnerIdOf(Me), CharacterService.Current.Find(Me).record.citizenNumber, m, VehiclePaints.Default(Config.models[m]),
                    L.World(new Vector3((m - 4) * 4.5f, 0.1f, 0f)), 180f, false));
            }
            yield return 1.5f;
            Wheels();
            yield return Details();
            yield return Lights();
            yield return Sounds();
            yield return NewModel();
        }

        private static void Use(GraphicsPreset preset)
        {
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                if (QualityTier.ForLevel(i) == preset)
                {
                    QualitySettings.SetQualityLevel(i, true);
                    return;
                }
            }
        }

        // ---------------------------------------------------------------- wheels

        /// <summary>The real transforms of the drawn wheels, also when the body leans as far as it can and the wheels are turned all the way.</summary>
        private static void Wheels()
        {
            foreach (VehicleEntry entry in Row)
            {
                VehicleNet net = entry.net;
                VehicleVisual visual = net.Visual;
                VehicleModelMeshes meshes = VehicleModelMeshes.Get(net.ModelIndex, net.Paint);
                float half = WheelFitCheck.HalfWidth(meshes.Body(visual.BodyDetail));
                WheelFitCheck.Result worst = new WheelFitCheck.Result { sideways = 1f, above = 1f, hood = 1f };
                float mostTravel = 0f;
                for (int turn = -1; turn <= 1; turn++)
                {
                    for (int push = -1; push <= 1; push++)
                    {
                        VehicleSnapshot shown = net.Shown;
                        shown.steer = turn;
                        for (int i = 0; i < 400; i++)
                        {
                            shown.speed += push * 14f * Time.deltaTime;
                            visual.Show(shown, net.ShownLamps, net.Status, false);
                        }
                        for (int w = 0; w < 4; w++)
                        {
                            Transform wheel = visual.WheelTransform(w);
                            Vector3[] points = meshes.Wheel(visual.BodyDetail).vertices;
                            WheelFitCheck.Add(ref worst, meshes.shape, half, points, visual.transform.worldToLocalMatrix * wheel.localToWorldMatrix, w);
                            mostTravel = Mathf.Max(mostTravel, Mathf.Abs(wheel.localPosition.y - meshes.style.wheelRadius));
                        }
                    }
                }
                Check(visual.BodyDetail == CarDetail.High && mostTravel > 0.03f, "wheels: " + net.Model.id + " was measured in detail, its springs moved " + (mostTravel * 100f).ToString("0.0") + " cm");
                Check(worst.Fits, "wheels: " + net.Model.id + " keeps its wheels inside the body (" + (worst.sideways * 100f).ToString("0.0") + " cm beside, " + (worst.above * 100f).ToString("0.0") + " cm under the arch)");
                foreach (Collider c in net.GetComponents<BoxCollider>())
                {
                    Vector3 size = ((BoxCollider)c).size;
                    Check(Mathf.Abs(size.x - net.Model.width) < 0.25f && Mathf.Abs(size.z - net.Model.length) < 0.25f, "collider: " + net.Model.id + " is as large as before (" + size.ToString("F2") + ")");
                }
            }
        }

        private static IEnumerator Details()
        {
            float[] places = { -6f, 25f, 45f, 75f, 110f };
            for (int i = 0; i < places.Length; i++)
            {
                Row[i].net.ServerPlace(L.World(new Vector3(-100f + i * 5f, 0.1f, 0f)) + new Vector3(places[i], 0f, 0f), 90f);
            }
            Player.ServerTeleport(L.World(new Vector3(-112f, 0.1f, 0f)), 90f);
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High })
            {
                Use(preset);
                yield return 1f;
                bool right = true;
                string seen = string.Empty;
                int high = 0;
                foreach (VehicleEntry entry in Row)
                {
                    VehicleVisual visual = entry.net.Visual;
                    float distance = (Camera.main.transform.position - visual.transform.position).magnitude;
                    right &= visual.BodyDetail == CarDrawRules.Detail(preset, distance) || visual.BodyDetail == CarDrawRules.Detail(preset, distance * 1.09f);
                    high += visual.BodyDetail == CarDetail.High ? 1 : 0;
                    seen += " " + Mathf.RoundToInt(distance) + " m " + visual.BodyDetail + " (" + visual.CountDrawCalls() + " draws)";
                }
                Check(right && (preset == GraphicsPreset.High ? high > 0 : high == 0), "detail on " + preset + ":" + seen);
            }
            BackInRow();
            yield return 0.5f;
        }

        private static void BackInRow()
        {
            for (int m = 0; m < Row.Count; m++)
            {
                Row[m].net.ServerPlace(L.World(new Vector3((m - 4) * 4.5f, 0.1f, 0f)), 180f);
            }
            Player.ServerTeleport(L.World(new Vector3(0f, 0.1f, -20f)), 0f);
        }

        // ---------------------------------------------------------------- lights

        private static int RealLights()
        {
            int n = 0;
            foreach (VehicleNet net in VehicleNet.All)
            {
                foreach (Light light in net.GetComponentsInChildren<Light>())
                {
                    n += light.enabled ? 1 : 0;
                }
            }
            return n;
        }

        /// <summary>The sky turns to another time in a few seconds.</summary>
        private static IEnumerator Until(float hours)
        {
            for (int i = 0; i < 200 && Mathf.Abs(SunMath.DeltaHours(DayNightCycle.Instance.DisplayHours, hours)) > 0.1f; i++)
            {
                yield return 0.1f;
            }
            yield return 0.6f;
        }

        private static IEnumerator Lights()
        {
            DayNightCycle.Instance.ServerSetHours(23.5f);
            yield return Until(23.5f);
            foreach (VehicleEntry entry in Row)
            {
                entry.net.ServerSetLamps(VehicleLamps.Headlights);
            }
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.High, GraphicsPreset.Medium, GraphicsPreset.Low })
            {
                Use(preset);
                Seat(Row[4], false);
                yield return 1f;
                int others = RealLights();
                Seat(Row[4], true);
                yield return 1f;
                int with = RealLights();
                int expect = CarBeams.MostLights[(int)preset];
                Check(with == expect && others == Mathf.Max(0, expect - 1) && CarBeams.ActiveCount == with, "lights on " + preset + ": " + with + " real ones with the own car, " + others + " without");
                Seat(Row[4], false);
                yield return 0.4f;
                Picture("night_" + preset, L.World(new Vector3(-9f, 2.2f, -15f)), new Vector3(7f, 24f, 0f));
                Picture("night_behind_" + preset, L.World(new Vector3(-4f, 3f, 11f)), new Vector3(12f, 165f, 0f));
            }
            Use(GraphicsPreset.High);
            VehicleNet first = Row[0].net;
            first.ServerSetLamps(VehicleLamps.Auto);
            Service.TryCabin(first, Me, CabinAction.Engine, 1);
            VehicleCabin cabin = first.Cabin;
            Check(VehicleLamps.Effective(first.Lamps, VehicleVisual.Night, true) == (VehicleLamps.Auto | VehicleLamps.Headlights), "lights: automatic lights are on at night");
            Check(first.EffectiveLamps == (cabin.EngineOn ? VehicleLamps.Auto | VehicleLamps.Headlights : VehicleLamps.Auto), "lights: and only with the engine running");
            VehicleEntry police = Row[Config.ModelIndex("politie")];
            police.net.ServerSetLamps(VehicleLamps.Siren);
            yield return 0.1f;
            int beacons = 0;
            for (int i = 0; i < 12; i++)
            {
                yield return 0.1f;
                beacons += Lit(police.net, "LampBeaconLeft") != Lit(police.net, "LampBeaconRight") ? 1 : 0;
            }
            Check(beacons >= 11, "lights: the light bar flashes left and right in turn with the siren");
            Picture("night_police", L.World(new Vector3(9f, 2f, -8f)), new Vector3(6f, 30f, 0f));
            police.net.ServerSetLamps(0);
            DayNightCycle.Instance.ServerSetHours(13f);
            yield return Until(13f);
            Check(RealLights() == 0 && VehicleLamps.Effective(VehicleLamps.Auto, VehicleVisual.Night, true) == VehicleLamps.Auto, "lights: no real lights and no automatic lights by day");
            foreach (GraphicsPreset preset in new[] { GraphicsPreset.Low, GraphicsPreset.High })
            {
                Use(preset);
                yield return 0.5f;
                Picture("day_" + preset, L.World(new Vector3(-9f, 2.2f, -15f)), new Vector3(7f, 24f, 0f));
                Picture("day_behind_" + preset, L.World(new Vector3(-4f, 3f, 11f)), new Vector3(12f, 165f, 0f));
            }
        }

        private static bool Lit(VehicleNet net, string lamp)
        {
            foreach (MeshRenderer r in net.GetComponentsInChildren<MeshRenderer>())
            {
                if (r.name == lamp)
                {
                    return r.enabled;
                }
            }
            return false;
        }

        private static void Seat(VehicleEntry entry, bool inside)
        {
            VehicleSeats seats = VehicleSeats.None;
            if (inside)
            {
                seats[0] = Me;
            }
            entry.net.ServerSetSeats(seats);
            if (!inside)
            {
                Player.ServerTeleport(L.World(new Vector3(0f, 0.1f, -20f)), 0f);
            }
        }

        private static void Picture(string name, Vector3 at, Vector3 turn)
        {
            RenderTexture target = new RenderTexture(1280, 720, 24);
            GameObject go = new GameObject("Shot");
            Camera shot = go.AddComponent<Camera>();
            shot.CopyFrom(Camera.main);
            shot.targetTexture = target;
            shot.fieldOfView = 60f;
            shot.aspect = 16f / 9f;
            go.transform.SetPositionAndRotation(at, Quaternion.Euler(turn));
            shot.Render();
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 1280f, 720f), 0, 0);
            RenderTexture.active = active;
            File.WriteAllBytes(Folder + "/" + name + ".png", picture.EncodeToPNG());
            shot.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(go);
        }

        // ---------------------------------------------------------------- the new model

        private static IEnumerator NewModel()
        {
            Use(GraphicsPreset.High);
            foreach (VehicleEntry entry in Row)
            {
                Service.Remove(entry);
            }
            Row.Clear();
            yield return 0.2f;
            int model = Config.ModelIndex(Estate);
            string answer = Service.TryTakeTestCar(Me, model, VehiclePaints.Default(Config.Model(model)));
            yield return 0.8f;
            VehicleNet net = VehicleNet.All.Count == 1 ? VehicleNet.All[0] : null;
            Check(net != null && net.Model.id == Estate && answer.Contains("Halden"), "estate: the test lot gives one (" + answer + ")");
            if (net == null)
            {
                yield break;
            }
            Check(VehicleEquipment.AppOf(Config, net.Model) == "car_corvane" && net.Model.seats == 5, "estate: five seats and the brand's app");
            net.ServerPlace(L.World(new Vector3(-40f, 0.1f, 0f)), 90f);
            Seat(Service.Find(net), true);
            yield return 1.2f;
            Check(net.IsLocalDriver && net.Visual.Cabin != null && net.Visual.Cabin.screenKind == VehicleScreen.Wide, "estate: the driver sits in front of the widest screen");
            Check(Service.TryCabin(net, Me, CabinAction.Engine, 1) == null || net.EngineOn, "estate: the engine starts");
            VehicleNet.TestAutoDrive = true;
            VehicleNet.TestThrottle = 1f;
            float fastest = 0f;
            for (int i = 0; i < 60 && fastest < 50f; i++)
            {
                yield return 0.1f;
                fastest = Mathf.Max(fastest, net.Shown.speed * 3.6f);
            }
            Check(fastest >= 50f, "estate: drives (" + Mathf.RoundToInt(fastest) + " km/h)");
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 1f;
            yield return 2.5f;
            StopDriving();
            Seat(Service.Find(net), false);
            yield return 0.2f;
            Service.Remove(Service.Find(net));
        }
    }
}
