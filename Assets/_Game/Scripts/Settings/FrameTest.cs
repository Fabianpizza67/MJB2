#if CITY_FRAME_TEST
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using CityGame.Characters;
using CityGame.Player;
using CityGame.World;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace CityGame.Settings
{
    /// <summary>
    /// Measures the frame rate, always at the same places in the same light and weather, so that two runs can be compared. Only in the build that
    /// tools\frame-test.cmd makes. It plays alone (a host on this computer, no login), looks slowly around at every place and writes a table.
    /// With "-pictures folder" it measures nothing and writes one picture of every place instead, without a window (-batchmode).
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class FrameTest : MonoBehaviour
    {
        private struct Spot
        {
            public string name;
            public Vector3 at;
            public float yaw;
            public float hour;
            public WeatherSetting weather;
        }

        private const float Settle = 8f;
        private const float Measure = 15f;
        private const int Most = 15 * 1000;

        private static readonly Spot[] Spots =
        {
            new Spot { name = "downtown-day", at = new Vector3(-7f, 1.7f, 7f), yaw = 90f, hour = 13f, weather = WeatherSetting.Clear },
            new Spot { name = "downtown-rain", at = new Vector3(-7f, 1.7f, 7f), yaw = 90f, hour = 16f, weather = WeatherSetting.Rain },
            new Spot { name = "downtown-night", at = new Vector3(-7f, 1.7f, 7f), yaw = 90f, hour = 22.5f, weather = WeatherSetting.Clear },
            new Spot { name = "downtown-night-rain", at = new Vector3(-7f, 1.7f, 7f), yaw = 90f, hour = 22.5f, weather = WeatherSetting.Rain },
            new Spot { name = "square-day", at = new Vector3(-35f, 1.7f, 62f), yaw = 0f, hour = 13f, weather = WeatherSetting.Clear }
        };

        private readonly float[] frames = new float[Most];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            GameObject go = new GameObject("FrameTest");
            DontDestroyOnLoad(go);
            go.AddComponent<FrameTest>().StartCoroutine(nameof(Run));
        }

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private IEnumerator Run()
        {
            string pictures = Argument("-pictures");
            string only = Argument("-level");
            AudioListener.volume = pictures != null ? 0f : AudioListener.volume;
            while (NetworkManager.Singleton == null)
            {
                yield return null;
            }
            yield return new WaitForSecondsRealtime(1f);
            NetworkManager net = NetworkManager.Singleton;
            // Only this computer: nobody can join, and the firewall has nothing to ask.
            UnityTransport transport = net.GetComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", transport.ConnectionData.Port, "127.0.0.1");
            net.StartHost();
            UI.LoginScreen login = FindAnyObjectByType<UI.LoginScreen>();
            if (login != null)
            {
                login.enabled = false;
            }
            while (PlayerRegistry.Get(net.LocalClientId) == null || CharacterService.Current == null || CharacterService.Current.Find(net.LocalClientId) == null
                || !CharacterService.Current.Find(net.LocalClientId).inWorld || DayNightCycle.Instance == null || WeatherState.Instance == null)
            {
                yield return null;
            }
            PlayerController player = PlayerRegistry.Get(net.LocalClientId).GetComponent<PlayerController>();
            StringBuilder table = new StringBuilder("level,place,average fps,slowest 1% fps,slowest 5% ms,frames\r\n");
            foreach (GraphicsPreset level in new[] { GraphicsPreset.Low, GraphicsPreset.Medium, GraphicsPreset.High, GraphicsPreset.Ultra })
            {
                if (only != null && !string.Equals(only, level.ToString(), StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                GraphicsSettings.Instance.SetPreset(level);
                foreach (Spot spot in Spots)
                {
                    yield return Go(player, spot);
                    if (pictures != null)
                    {
                        yield return Picture(spot, Path.Combine(pictures, level + "-" + spot.name + ".png"));
                    }
                    else
                    {
                        yield return Look(spot, level, table);
                    }
                }
            }
            if (pictures == null)
            {
                string file = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "frame-test-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + ".csv");
                File.WriteAllText(file, SystemInfo.graphicsDeviceName + "," + SystemInfo.processorType.Replace(',', ' ') + "," + Screen.width + "x" + Screen.height + "\r\n" + table);
                Debug.Log("FRAMETEST wrote " + file);
            }
            Debug.Log("FRAMETEST done");
            Application.Quit();
        }

        private static IEnumerator Go(PlayerController player, Spot spot)
        {
            DayNightCycle.Instance.ServerFreeze(true);
            DayNightCycle.Instance.ServerSetHours(spot.hour);
            WeatherState.Instance.SetWeather(spot.weather);
            WeatherState.Instance.Advance(spot.weather == WeatherSetting.Rain ? 60f : 400f);
            player.ServerTeleport(spot.at - Vector3.up * 1.6f, spot.yaw);
            yield return new WaitForSecondsRealtime(Settle);
        }

        /// <summary>Always the same slow look around, whatever the frame rate is.</summary>
        private IEnumerator Look(Spot spot, GraphicsPreset level, StringBuilder table)
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            shownSpot = spot;
            looking = Camera.main;
            int count = 0;
            float start = Time.realtimeSinceStartup;
            WaitForEndOfFrame end = new WaitForEndOfFrame();
            while (Time.realtimeSinceStartup - start < Measure && count < Most)
            {
                turn = Mathf.Sin((Time.realtimeSinceStartup - start) / Measure * Mathf.PI * 2f) * 60f;
                yield return end;
                frames[count++] = Time.unscaledDeltaTime;
            }
            looking = null;
            FrameRateLimit.Apply();
            if (count < 20)
            {
                table.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},too few frames,,,{2}\r\n", level, spot.name, count);
                yield break;
            }
            Array.Sort(frames, 0, count);
            float all = 0f;
            for (int i = 0; i < count; i++)
            {
                all += frames[i];
            }
            float worst = 0f;
            int part = Mathf.Max(1, count / 100);
            for (int i = count - part; i < count; i++)
            {
                worst += frames[i];
            }
            table.AppendFormat(CultureInfo.InvariantCulture, "{0},{1},{2:F0},{3:F0},{4:F2},{5}\r\n", level, spot.name, count / all, part / worst, frames[(int)(count * 0.95f)] * 1000f, count);
        }

        private Camera byHand;
        private Camera looking;
        private Spot shownSpot;
        private float turn;

        /// <summary>
        /// Looks around while it measures. For pictures: without a window nothing is drawn by itself. After everything else in LateUpdate, because trees and grass are handed over there and only
        /// count for that frame.
        /// </summary>
        private void LateUpdate()
        {
            if (looking != null)
            {
                // After the player's own view, which would put the camera back.
                looking.transform.SetPositionAndRotation(shownSpot.at, Quaternion.Euler(0f, shownSpot.yaw + turn, 0f));
            }
            if (byHand == null)
            {
                return;
            }
            DayNightCycle.Instance.ApplyLighting(shownSpot.hour);
            byHand.transform.SetPositionAndRotation(shownSpot.at, Quaternion.Euler(0f, shownSpot.yaw, 0f));
            byHand.Render();
        }

        private IEnumerator Picture(Spot spot, string file)
        {
            Camera eye = Camera.main;
            if (eye == null)
            {
                Debug.LogError("FRAMETEST no camera for " + file);
                yield break;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            RenderTexture target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            eye.targetTexture = target;
            World.Nature.TreeField.ForEveryCamera = true;
            shownSpot = spot;
            byHand = eye;
            yield return new WaitForSecondsRealtime(3f);
            byHand = null;
            Texture2D picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            RenderTexture.active = target;
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            RenderTexture.active = null;
            eye.targetTexture = null;
            File.WriteAllBytes(file, picture.EncodeToPNG());
            Destroy(picture);
            target.Release();
            Destroy(target);
            Debug.Log("FRAMETEST picture " + file);
        }
    }
}
#endif
