#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.Globalization;
using CityGame.Economy;
using CityGame.Player;
using CityGame.Shop;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Development builds only: a client that plays a list of steps from the command line, for end-to-end tests
    /// against a real server: -cityauto "register name password;login name password;walk 3;where;logout;quit".
    /// Every step logs one line starting with [auto].
    /// </summary>
    public class AutoClient : MonoBehaviour
    {
        public const string Flag = "-cityauto";
        private const float StepTimeout = 45f;

        private OnlineClient client;

#if !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int flag = Array.IndexOf(args, Flag);
            if (flag >= 0 && flag + 1 < args.Length)
            {
                GameObject go = new GameObject("AutoClient");
                DontDestroyOnLoad(go);
                Application.targetFrameRate = 30;
                go.AddComponent<AutoClient>().StartCoroutine(nameof(Play), args[flag + 1]);
            }
        }
#endif

        private IEnumerator Play(string script)
        {
            yield return null;
            client = OnlineClient.Instance;
            string[] steps = script.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < steps.Length; i++)
            {
                string[] words = steps[i].Trim().Split(' ');
                yield return Step(words);
            }
        }

        private static float Number(string[] words, int index)
        {
            return index < words.Length ? float.Parse(words[index], CultureInfo.InvariantCulture) : 0f;
        }

        private IEnumerator Step(string[] words)
        {
            switch (words[0])
            {
                case "register":
                {
                    System.Threading.Tasks.Task<bool> task = client.Register(words[1], words[2], "player@example.com", true);
                    while (!task.IsCompleted)
                    {
                        yield return null;
                    }
                    Say("register " + (task.Result ? "ok" : "refused: " + client.Message));
                    break;
                }
                case "login":
                {
                    System.Threading.Tasks.Task<bool> task = client.Login(words[1], words[2], true);
                    float until = Time.unscaledTime + StepTimeout;
                    while (!task.IsCompleted || (client.State == OnlineClient.Phase.Connecting && Time.unscaledTime < until))
                    {
                        yield return null;
                    }
                    while (client.State == OnlineClient.Phase.Online && PlayerIdentity.Local == null)
                    {
                        yield return null;
                    }
                    Say(client.State == OnlineClient.Phase.Online ? "login ok as " + PlayerIdentity.Local.DisplayName
                        + (PlayerIdentity.Local.IsAdmin ? " (admin)" : string.Empty) : "login refused: " + client.Message);
                    break;
                }
                case "relogin":
                {
                    // Keeps trying, for tests that restart the server.
                    float until = Time.unscaledTime + 90f;
                    while (client.State != OnlineClient.Phase.Online && Time.unscaledTime < until)
                    {
                        yield return new WaitForSecondsRealtime(2f);
                        yield return Step(new[] { "login", words[1], words[2] });
                    }
                    break;
                }
                case "walk":
                    PlayerController.TestMove = new Vector2(0f, 1f);
                    yield return new WaitForSecondsRealtime(Number(words, 1));
                    PlayerController.TestMove = Vector2.zero;
                    yield return new WaitForSecondsRealtime(1f);
                    break;
                case "fps":
                    Application.targetFrameRate = (int)Number(words, 1);
                    break;
                case "net":
                    Say("simulated ping " + Number(words, 1) + " ms, loss " + Number(words, 2) + "%: "
                        + BadNetwork.Apply((int)Number(words, 1), (int)Number(words, 2)));
                    break;
                case "starts":
                    yield return MeasureStarts((int)Number(words, 1));
                    break;
                case "wait":
                    yield return new WaitForSecondsRealtime(Number(words, 1));
                    break;
                case "where":
                {
                    Vector3 p = NetworkManager.Singleton.LocalClient.PlayerObject.transform.position;
                    Say(string.Format(CultureInfo.InvariantCulture, "at {0:F2} {1:F2} {2:F2}", p.x, p.y, p.z));
                    break;
                }
                case "money":
                {
                    PlayerWallet wallet = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PlayerWallet>();
                    Say("money " + wallet.Cash + " " + wallet.Bank);
                    break;
                }
                case "shop":
                    Say("shop owner '" + ShopController.Instance.OwnerName + "' mine " + ShopController.Instance.LocalIsOwner);
                    break;
                case "admin":
                {
                    string[] answer = null;
                    Action<AdminRequest, string[]> heard = (request, lines) => answer = lines;
                    PlayerAdmin.Local.Answered += heard;
                    AdminRequest wanted = (AdminRequest)Enum.Parse(typeof(AdminRequest), words[1]);
                    string target = words.Length > 2 ? words[2] : string.Empty;
                    string duration = words.Length > 3 ? words[3] : string.Empty;
                    PlayerAdmin.Local.Ask(wanted, target, duration, "test");
                    float until = Time.unscaledTime + 10f;
                    while (answer == null && Time.unscaledTime < until)
                    {
                        yield return null;
                    }
                    if (PlayerAdmin.Local != null)
                    {
                        PlayerAdmin.Local.Answered -= heard;
                    }
                    Say("admin " + words[1] + ": " + (answer == null ? "no answer" : answer.Length + " lines, first: " + (answer.Length > 0 ? answer[0] : string.Empty)));
                    break;
                }
                case "flood":
                    for (int i = 0; i < 3000; i++)
                    {
                        PlayerAdmin.Local.Ask(AdminRequest.Players);
                    }
                    yield return new WaitForSecondsRealtime(3f);
                    Say("after flood: " + client.State + " " + client.Message);
                    break;
                case "untiloffline":
                    while (client.State == OnlineClient.Phase.Online)
                    {
                        yield return null;
                    }
                    Say("offline: " + client.Message);
                    break;
                case "logout":
                    client.Logout();
                    while (client.State != OnlineClient.Phase.Idle)
                    {
                        yield return null;
                    }
                    Say("logout ok");
                    break;
                case "quit":
                    Say("quit");
                    Application.Quit();
                    break;
            }
        }

        /// <summary>Walks a few times from standing still and logs how late the player starts and how far it lags behind.</summary>
        private static IEnumerator MeasureStarts(int times)
        {
            const float WalkSeconds = 1.5f;
            const float WalkSpeed = 4f;
            MoveDelayMeter meter = MoveDelayMeter.Local;
            Transform player = NetworkManager.Singleton.LocalClient.PlayerObject.transform;
            float milliseconds = 0f;
            float lag = 0f;
            int frames = 0;
            int worst = 0;
            for (int i = 0; i < times; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                int before = meter.Count;
                Vector3 from = player.position;
                float begin = Time.unscaledTime;
                PlayerController.TestMove = new Vector2(0f, i % 2 == 0 ? 1f : -1f);
                while (Time.unscaledTime - begin < WalkSeconds)
                {
                    yield return null;
                }
                // What is missing compared to a player that walked at full speed from the first moment.
                lag += (Time.unscaledTime - begin - Vector3.Distance(from, player.position) / WalkSpeed) * 1000f;
                PlayerController.TestMove = Vector2.zero;
                if (meter.Count == before)
                {
                    Say("start " + i + ": no movement seen");
                    continue;
                }
                milliseconds += meter.Milliseconds;
                frames += meter.Frames;
                worst = Mathf.Max(worst, meter.Frames);
            }
            ulong ping = NetworkManager.Singleton.NetworkConfig.NetworkTransport.GetCurrentRtt(NetworkManager.ServerClientId);
            Say(string.Format(CultureInfo.InvariantCulture, "starts {0}: first movement after {1:F0} ms, {2:F1} frames (worst {3}), full-speed lag {4:F0} ms, ping {5} ms",
                times, milliseconds / times, (float)frames / times, worst, lag / times, ping));
        }

        private static void Say(string text)
        {
            Debug.Log("[auto] " + text);
        }
    }
}
#endif
