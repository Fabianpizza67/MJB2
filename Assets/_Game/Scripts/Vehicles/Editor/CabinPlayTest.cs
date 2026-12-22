using System.Collections;
using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Settings;
using CityGame.Vehicles.Screens;
using CityGame.World;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace CityGame.Vehicles.Editor
{
    /// <summary>
    /// City/Run Cabin Play Test: hosts, sits down in a car of every model and uses the inside the way a player does (look, click, key
    /// requests), checks engine, key, windows, wipers, belts, cruise control, doors, view and mirrors, and that bodies of every size fit.
    /// Pictures of every interior go to Temp/Cabin. The last console line is "CABIN PLAYTEST PASS/FAIL".
    /// </summary>
    [InitializeOnLoad]
    public static partial class CabinPlayTest
    {
        private const string RunningKey = "CityGame.CabinPlayTest";
        private const string Folder = "Temp/Cabin";

        private static readonly Stack<IEnumerator> Running = new Stack<IEnumerator>();
        private static bool begun;
        private static float waitUntil;
        private static int checks;
        private static string failures;
        private static int quality;
        private static VehicleEntry car;

        static CabinPlayTest()
        {
            if (SessionState.GetBool(RunningKey, false))
            {
                EditorApplication.update -= Tick;
                EditorApplication.update += Tick;
            }
        }

        [MenuItem("City/Run Cabin Play Test", priority = 107)]
        public static void Run()
        {
            if (EditorApplication.isPlaying)
            {
                Debug.LogError("Stop Play mode before running the cabin play test.");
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
        private static long MyId => VehicleService.OwnerIdOf(Me);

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
            VehicleNet.TestThrottle = float.NaN;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestHandbrake = false;
            VehicleNet.TestKeepEngine = false;
            QualitySettings.SetQualityLevel(quality, true);
            SessionState.SetBool(RunningKey, false);
            SessionState.SetBool(CostOnlyKey, false);
            SessionState.SetBool(GarbageOnlyKey, false);
            SessionState.SetBool(RadioOnlyKey, false);
            EditorApplication.update -= Tick;
            begun = false;
            Debug.Log(failures.Length == 0 ? "CABIN PLAYTEST PASS (" + checks + " checks)" : "CABIN PLAYTEST FAIL (" + checks + " checks)" + failures);
            EditorApplication.isPlaying = false;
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
            int high = LevelOf(GraphicsPreset.High);
            QualitySettings.SetQualityLevel(high, true);
            // A steering wheel may be plugged into this computer: its pedals must not move the test cars.
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestKeepEngine = true;
            if (SessionState.GetBool(GarbageOnlyKey, false))
            {
                yield return Garbage();
                yield break;
            }
            if (SessionState.GetBool(RadioOnlyKey, false))
            {
                yield return Radio();
                yield break;
            }
            if (!SessionState.GetBool(CostOnlyKey, false))
            {
                yield return Pictures();
                yield return Use();
                yield return Sizes();
            }
            yield return Cost();
            yield return Garbage();
            yield return Radio();
        }

        private static int LevelOf(GraphicsPreset preset)
        {
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                if (QualityTier.ForLevel(i) == preset)
                {
                    return i;
                }
            }
            return quality;
        }

        /// <summary>A car with a key for the local player on the test pad, and the player in a seat of it.</summary>
        private static void Sit(int model, int seat)
        {
            Vector3 place = VehicleTestAreaLayout.World(VehicleTestAreaLayout.ArrivalLocal) + new Vector3(0f, 0.1f, 14f);
            Player.ServerTeleport(place + new Vector3(0f, 0f, -8f), 0f);
            car = Service.Create(MyId, CharacterService.Current.Find(Me).record.citizenNumber, model, 3, place, 0f, false);
            VehicleSeats seats = VehicleSeats.None;
            seats[seat] = Me;
            car.net.ServerSetSeats(seats);
            // Sitting down in front wakes the screens for a moment, like in the game.
            car.power.Wake(VehicleConfigStore.Current.cabin.screens_stay_on_seconds);
        }

        /// <summary>A car with the player standing at the driver's door.</summary>
        private static IEnumerator Beside(int model)
        {
            Sit(model, 0);
            car.net.ServerSetSeats(VehicleSeats.None);
            yield return 1.2f;
            Player.ServerTeleport(car.net.transform.TransformPoint(car.net.Layout.exit[0]) + new Vector3(0f, 0.1f, 0f), 90f);
            yield return 0.5f;
        }

        private static void SitDown(int seat)
        {
            VehicleSeats seats = VehicleSeats.None;
            seats[seat] = Me;
            car.net.ServerSetSeats(seats);
        }

        private static IEnumerator LeaveAndRemove()
        {
            car.net.ServerSetSeats(VehicleSeats.None);
            Player.ServerTeleport(VehicleTestAreaLayout.World(VehicleTestAreaLayout.ArrivalLocal) + new Vector3(0f, 0.1f, 4f), 0f);
            yield return 0.2f;
            Service.Remove(car);
            car = null;
            yield return 0.1f;
        }

        private static void Picture(string name, Vector3 eye, Vector3 turn, float fov = 60f)
        {
            Camera cam = Camera.main;
            RenderTexture target = new RenderTexture(960, 540, 24);
            GameObject go = new GameObject("Shot");
            Camera shot = go.AddComponent<Camera>();
            shot.CopyFrom(cam);
            shot.targetTexture = target;
            shot.fieldOfView = fov;
            shot.aspect = 16f / 9f;
            shot.nearClipPlane = 0.05f;
            go.transform.SetParent(car.net.VisualRoot, false);
            go.transform.localPosition = eye;
            go.transform.localRotation = Quaternion.Euler(turn);
            shot.Render();
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = target;
            Texture2D picture = new Texture2D(960, 540, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0f, 0f, 960f, 540f), 0, 0);
            RenderTexture.active = active;
            File.WriteAllBytes(Folder + "/" + name + ".png", picture.EncodeToPNG());
            shot.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(picture);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(go);
        }

        private static IEnumerator Pictures()
        {
            DayNightCycle day = DayNightCycle.Instance;
            for (int m = 0; m < VehicleConfigStore.Current.models.Length; m++)
            {
                string id = VehicleConfigStore.Current.models[m].id;
                day.ServerSetHours(13f);
                Sit(m, 0);
                yield return 1.5f;
                Vector3 eye = car.net.VisualRoot.InverseTransformPoint(car.net.MountOf(0).EyeAnchor.position);
                VehicleVisual visual = car.net.Visual;
                Check(CabinControls.Find(visual.Cabin, eye, Vector3.up, 0, Quaternion.identity, 0, out _) == CabinControl.None, id + ": looking at the roof hits no button");
                Check(CarScreenController.Instance.Displays.Car == car.net && CarScreenController.Instance.Displays.Paints > 0, id + ": the instruments are drawn");
                Check(CarScreenController.Instance.Displays.HasScreen == (car.net.Model.Screen != VehicleScreen.None), id + ": has the centre screen of its tier");
                Service.TryCabin(car.net, Me, CabinAction.Engine, 1);
                yield return 0.4f;
                Picture(id + "_1day", eye, new Vector3(14f, 12f, 0f), 70f);
                day.ServerSetHours(23.5f);
                car.net.ServerSetLamps(VehicleLamps.Headlights);
                yield return 0.6f;
                Picture(id + "_2night", eye, new Vector3(14f, 12f, 0f), 70f);
                yield return LeaveAndRemove();
            }
            day.ServerSetHours(13f);
        }
    }
}
