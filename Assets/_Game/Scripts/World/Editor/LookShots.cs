using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Player;
using CityGame.Settings;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.LowLevel;
using UnityEngine.Rendering.Universal;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// Pictures of the running game without a window, a sound or a frame rate test. The shots are lines in a text file, so another view needs no new code:
    /// <c>name | level | hour | clear, rain, storm, wet or fog | x y z | yaw pitch | fov | seconds to wait | person, car, town, seat or nothing</c>.
    /// Batch: Unity -batchmode -executeMethod CityGame.World.EditorTools.LookShots.Run -shots file.txt -shotfolder folder (without -quit).
    /// </summary>
    [InitializeOnLoad]
    public static partial class LookShots
    {
        private const string RunningKey = "CityGame.LookShots.Running";
        private const string MainScene = "Assets/_Game/Scenes/Neighbourhood.unity";
        private const int Width = 1920;
        private const int Height = 1080;
        private const int Frames = 12;

        private static float hour = 13f;
        private static bool lighting;

        static LookShots()
        {
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        public static void Run()
        {
            EditorUtility.audioMasterMute = true;
            SessionState.SetBool(RunningKey, true);
            EditorSceneManager.OpenScene(MainScene, OpenSceneMode.Single);
            EditorApplication.isPlaying = true;
        }

        private static async void OnPlayModeChanged(PlayModeStateChange change)
        {
            if (change != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(RunningKey, false))
            {
                return;
            }
            SessionState.SetBool(RunningKey, false);
            AudioListener.volume = 0f;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 40;
            int quality = QualitySettings.GetQualityLevel();
            bool setup = Voice.VoiceSettings.SetupDone;
            Voice.VoiceSettings.SetupDone = true;
            int failed = 0;
            try
            {
                failed = await Take();
            }
            catch (Exception e)
            {
                Debug.LogError("LOOKSHOTS threw " + e);
                failed = 100;
            }
            EditorApplication.update -= Light;
            toRender = null;
            GraphicsSettings.Instance?.SetPreset(QualityTier.ForLevel(quality));
            Voice.VoiceSettings.SetupDone = setup;
            Debug.Log("LOOKSHOTS DONE, failed: " + failed);
            EditorUtility.audioMasterMute = false;
            EditorApplication.Exit(failed == 0 ? 0 : 1);
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private static async Task<int> Take()
        {
            string folder = Argument("-shotfolder") ?? "Logs/look";
            Directory.CreateDirectory(folder);
            string[] lines = File.ReadAllLines(Argument("-shots"));
            await Until(() => NetworkManager.Singleton != null, "network");
            await Task.Delay(1000);
            NetworkManager net = NetworkManager.Singleton;
            net.StartHost();
            await Until(() => PlayerRegistry.Get(net.LocalClientId) != null && CityDoorsNet.Instance != null, "host with doors");
            await Until(() => CharacterService.Current.Find(net.LocalClientId) != null && CharacterService.Current.Find(net.LocalClientId).inWorld, "own character");
            PlayerController player = PlayerRegistry.Get(net.LocalClientId).GetComponent<PlayerController>();

            Camera own = Camera.main;
            Camera eye = new GameObject("LookShots").AddComponent<Camera>();
            eye.CopyFrom(own);
            eye.tag = "MainCamera";
            eye.nearClipPlane = 0.05f;
            own.tag = "Untagged";
            own.enabled = false;
            RenderTexture target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.targetTexture = target;
            Texture2D picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            EditorApplication.update += Light;
            RenderAfterLateUpdate();
            // A picture that is made by hand leaves out what is drawn for one camera only.
            Nature.TreeField.ForEveryCamera = true;
            int failed = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#')
                {
                    continue;
                }
                try
                {
                    if (line[0] == '!')
                    {
                        Command(line.Substring(1));
                        continue;
                    }
                    await One(line.Split('|'), player, eye, target, picture, folder);
                }
                catch (Exception e)
                {
                    failed++;
                    Debug.LogError("LOOKSHOTS " + line + ": " + e);
                }
            }
            return failed;
        }

        private static async Task One(string[] part, PlayerController player, Camera eye, RenderTexture target, Texture2D picture, string folder)
        {
            string name = part[0].Trim();
            GraphicsPreset preset = (GraphicsPreset)Enum.Parse(typeof(GraphicsPreset), part[1].Trim());
            if (GraphicsSettings.Instance.Preset != preset)
            {
                GraphicsSettings.Instance.SetPreset(preset);
                QualitySettings.vSyncCount = 0;
            }
            hour = Number(part[2]);
            lighting = true;
            DayNightCycle.Instance.ServerFreeze(true);
            DayNightCycle.Instance.ServerSetHours(hour);
            Weather(part[3].Trim());
            float[] at = Numbers(part[4]);
            float[] turn = Numbers(part[5]);
            Vector3 place = new Vector3(at[0], at[1], at[2]);
            Quaternion look = Quaternion.Euler(turn[1], turn[0], 0f);
            eye.fieldOfView = Number(part[6]);
            eye.transform.SetPositionAndRotation(place, look);
            InteriorStreamer.Instance.EnsureSolid(place);
            // The own body stands behind the camera, so that everything that follows the player is here.
            player.ServerTeleport(place - Vector3.up * 1.4f - look * Vector3.forward * 0.8f, turn[0]);
            await Task.Delay((int)(Number(part[7]) * 1000f));
            string extra = part.Length > 8 ? part[8].Trim() : string.Empty;
            if (extra.Length > 0)
            {
                Aim(extra, eye, player.transform);
            }
            float fov = eye.fieldOfView;
            aim = () =>
            {
                eye.transform.SetPositionAndRotation(place, look);
                if (extra.Length > 0)
                {
                    Aim(extra, eye, player.transform);
                }
                Feel(eye, fov);
            };
            toRender = eye;
            left = Frames;
            await Until(() => left <= 0, "the picture");
            toRender = null;
            Overlay(target);
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), picture.EncodeToPNG());
            Debug.Log("LOOKSHOTS took " + name + ", trees " + (Nature.TreeField.Instance != null ? Nature.TreeField.Instance.LastTrees : -1));
        }

        private struct AfterLateUpdate
        {
        }

        private static Camera toRender;
        private static Action aim;
        private static int left;

        /// <summary>Trees and grass are handed over in LateUpdate and only count for that frame, so the picture has to be made right after it.</summary>
        private static void RenderAfterLateUpdate()
        {
            PlayerLoopSystem loop = PlayerLoop.GetCurrentPlayerLoop();
            for (int i = 0; i < loop.subSystemList.Length; i++)
            {
                if (loop.subSystemList[i].type != typeof(UnityEngine.PlayerLoop.PreLateUpdate))
                {
                    continue;
                }
                List<PlayerLoopSystem> steps = new List<PlayerLoopSystem>(loop.subSystemList[i].subSystemList);
                steps.Add(new PlayerLoopSystem { type = typeof(AfterLateUpdate), updateDelegate = Picture });
                loop.subSystemList[i].subSystemList = steps.ToArray();
            }
            PlayerLoop.SetPlayerLoop(loop);
        }

        private static void Picture()
        {
            if (toRender == null || left <= 0)
            {
                return;
            }
            left--;
            aim?.Invoke();
            toRender.Render();
        }

        private static void Weather(string kind)
        {
            WeatherState weather = WeatherState.Instance;
            weather.SetWeather(kind == "rain" ? WeatherSetting.Rain : kind == "storm" ? WeatherSetting.Storm : WeatherSetting.Clear);
            if (kind == "wet")
            {
                weather.SetRaining(true);
                weather.Advance(60f);
                weather.SetRaining(false);
                CityAtmosphere.ForcedMist = 0f;
                UnityEngine.Object.FindAnyObjectByType<SkyController>()?.Jump();
                return;
            }
            weather.Advance(kind == "clear" || kind == "fog" ? 400f : 60f);
            CityAtmosphere.ForcedMist = kind == "fog" ? 0.9f : 0f;
            UnityEngine.Object.FindAnyObjectByType<SkyController>()?.Jump();
        }

        /// <summary>The game leaves the light alone in batch mode; here it is wanted.</summary>
        private static void Light()
        {
            if (lighting && DayNightCycle.Instance != null)
            {
                DayNightCycle.Instance.ApplyLighting(hour);
            }
        }

        /// <summary>Before the nearest person, before a car, or in its driver's seat.</summary>
        private static void Aim(string what, Camera eye, Transform own)
        {
            string[] words = what.Split(' ');
            float back = words.Length > 1 ? Number(words[1]) : 0f;
            float side = words.Length > 2 ? Number(words[2]) : 0f;
            float up = words.Length > 3 ? Number(words[3]) : 0f;
            if (words[0] == "person")
            {
                CharacterModel best = Nearest(UnityEngine.Object.FindObjectsByType<CharacterModel>(FindObjectsSortMode.InstanceID), own.position, m => m.Visible && !m.IsStudio && !m.transform.IsChildOf(own) && m.Seen);
                if (best != null)
                {
                    Place(eye, best.transform, best.transform.position + Vector3.up * up, back, side);
                }
            }
            else if (words[0] == "ride")
            {
                ride.Tick();
                eye.transform.SetPositionAndRotation(ride.EyeAnchor.position, ride.EyeAnchor.rotation * Quaternion.Euler(back, side, 0f));
            }
            else if (words[0] == "bus")
            {
                Transit.BusNet bus = Nearest(Transit.BusNet.All.ToArray(), own.position, b => !b.Off);
                if (bus != null)
                {
                    Vector3 at = bus.transform.TransformPoint(Transit.BusBody.Driver);
                    Place(eye, bus.transform, at + Vector3.up * up, back, side);
                }
            }
            else if (words[0] == "town")
            {
                CityGame.Town.Scene.TownView view = CityGame.Town.Scene.TownScene.Find(lastTown);
                if (view != null)
                {
                    Place(eye, view.transform, view.transform.position + Vector3.up * up, back, side);
                    eye.transform.position += Vector3.up * (words.Length > 4 ? Number(words[4]) : 0f);
                    eye.transform.LookAt(view.transform.position + Vector3.up * up, Mathf.Abs(back) + Mathf.Abs(side) < 1f ? view.transform.forward : Vector3.up);
                }
            }
            else
            {
                Vehicles.VehicleNet car = Nearest(UnityEngine.Object.FindObjectsByType<Vehicles.VehicleNet>(FindObjectsSortMode.InstanceID), own.position, v => true);
                if (car == null)
                {
                    return;
                }
                if (words[0] == "seat")
                {
                    // After the way to look: how fast the rain thinks it goes in m/s, and the wipers (0, 1 or 2).
                    CityGame.Vehicles.VehicleVisual.ForPictures = true;
                    CityGame.Vehicles.VehicleVisual.PictureSpeed = up;
                    CityGame.Vehicles.VehicleVisual.PictureWipers = words.Length > 4 ? (int)Number(words[4]) : 0;
                    Transform seat = car.MountOf(0).EyeAnchor;
                    eye.transform.SetPositionAndRotation(seat.position, seat.rotation * Quaternion.Euler(back, side, 0f));
                    return;
                }
                CityGame.Vehicles.VehicleVisual.PictureSpeed = 0f;
                Place(eye, car.transform, car.transform.position + Vector3.up * up, back, side);
            }
        }

        private static void Place(Camera eye, Transform of, Vector3 middle, float back, float side)
        {
            Vector3 from = middle + of.forward * back + of.right * side;
            eye.transform.SetPositionAndRotation(from, Quaternion.LookRotation(middle - from));
        }

        private static T Nearest<T>(T[] all, Vector3 place, Func<T, bool> fits) where T : Component
        {
            T best = null;
            float near = float.MaxValue;
            for (int i = 0; i < all.Length; i++)
            {
                float d = (all[i].transform.position - place).sqrMagnitude;
                if (d < near && fits(all[i]))
                {
                    near = d;
                    best = all[i];
                }
            }
            return best;
        }

        private static float Number(string text)
        {
            return float.Parse(text.Trim(), CultureInfo.InvariantCulture);
        }

        private static float[] Numbers(string text)
        {
            string[] parts = text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            List<float> numbers = new List<float>();
            for (int i = 0; i < parts.Length; i++)
            {
                numbers.Add(Number(parts[i]));
            }
            return numbers.ToArray();
        }

        private static async Task Until(Func<bool> condition, string what, float seconds = 60f)
        {
            double end = EditorApplication.timeSinceStartup + seconds;
            while (!condition())
            {
                if (EditorApplication.timeSinceStartup > end)
                {
                    throw new TimeoutException("waited too long for: " + what);
                }
                await Task.Yield();
            }
        }
    }
}
