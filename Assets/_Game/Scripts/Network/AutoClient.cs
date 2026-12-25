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
    /// against a real server: -cityauto "register name password code;login name password;walk 3;where;logout;quit".
    /// Every step logs one line starting with [auto].
    /// </summary>
    public partial class AutoClient : MonoBehaviour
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
            WatchCards();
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
                    System.Threading.Tasks.Task<bool> task = client.Register(words.Length > 3 && words[3] != "none" ? words[3] : string.Empty, words[1], words[2], "player@example.com", true);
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
                    if (client.State == OnlineClient.Phase.Online)
                    {
                        yield return AfterLogin(words[1]);
                    }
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
                case "goto":
                    yield return GoTo(words);
                    break;
                case "zigzag":
                    yield return Zigzag(Number(words, 1));
                    break;
                case "cheat":
                    PlayerController.TestClockCheat = Number(words, 1);
                    PlayerController.TestSpeedCheat = Number(words, 2);
                    Say("cheat clock x" + words[1] + " speed x" + words[2]);
                    break;
                case "watch":
                    yield return Watch(Number(words, 1));
                    break;
                case "follow":
                    yield return Follow(words[1]);
                    break;
                case "wait":
                    yield return new WaitForSecondsRealtime(Number(words, 1));
                    break;
                case "look":
                    // look x y z: turns the eyes to a point in the world.
                    NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PlayerView>().TestLookAt(new Vector3(Number(words, 1), Number(words, 2), Number(words, 3)));
                    yield return new WaitForSecondsRealtime(0.4f);
                    break;
                case "treeday":
                    // treeday n: the trees look as on this day of the year.
                    CityGame.World.Nature.TreeSeasons.ForcedDay = (int)Number(words, 1);
                    yield return new WaitForSecondsRealtime(0.5f);
                    CityGame.World.Nature.TreeField field = CityGame.World.Nature.TreeField.Instance;
                    Say("treeday " + words[1] + ": " + field.LastTrees + " of " + field.Count + " trees in " + field.LastCalls + " calls");
                    break;
                case "water":
                    Say("water: " + CityGame.World.Coast.WaterEffects.Report);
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
                    string duration = words.Length > 3 ? words[3].Replace('_', ' ') : string.Empty;
                    PlayerAdmin.Local.Ask(wanted, target, duration, words.Length > 4 ? words[4] : "test");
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
                case "untilinviter":
                case "untiladmin":
                {
                    float until = Time.unscaledTime + 60f;
                    while (Time.unscaledTime < until && !(words[0] == "untiladmin" ? PlayerIdentity.Local.IsAdmin : PlayerIdentity.Local.IsInviter))
                    {
                        yield return null;
                    }
                    break;
                }
                case "role":
                    Say("role admin " + PlayerIdentity.Local.IsAdmin + " inviter " + PlayerIdentity.Local.IsInviter + " panel " + UI.AdminPanel.Available);
                    break;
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
                default:
                    yield return CharacterStep(words);
                    break;
            }
        }

        private static void Say(string text)
        {
            Debug.Log("[auto] " + text);
        }
    }
}
#endif
