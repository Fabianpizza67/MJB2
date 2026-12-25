#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using CityGame.Health;
using CityGame.Phones;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Phone and health steps of the test client: textto number text (waits for the answer), untiltext (a new text arrives; reads it),
    /// callto number, untilcall phase (Incoming, Connected, Ended ...), answer, hangup, health, untilhealth n, takecash.
    /// </summary>
    public partial class AutoClient
    {
        private const float PhoneTimeout = 40f;

        private static IEnumerator PhoneStep(string[] words)
        {
            switch (words[0])
            {
                case "textto":
                    yield return AskPhone(() => PhoneClient.AskNumber(PhoneOp.SendText, words[1], string.Join(" ", words, 2, words.Length - 2)), "textto");
                    break;
                case "untiltext":
                    PhoneClient.Ask(PhoneOp.Open);
                    yield return WaitFor(() => PhoneClient.Chats.Length > 0 && PhoneClient.Unread > 0);
                    Say("untiltext unread " + PhoneClient.Unread + " from " + (PhoneClient.Chats.Length > 0 && PhoneClient.Chats[0].members.Length > 0 ? PhoneClient.Chats[0].members[0] : "-")
                        + " text '" + (PhoneClient.Chats.Length > 0 ? PhoneClient.Chats[0].lastText : string.Empty) + "'");
                    if (PhoneClient.Chats.Length > 0)
                    {
                        PhoneClient.Ask(PhoneOp.OpenChat, PhoneClient.Chats[0].id);
                        yield return WaitFor(() => PhoneClient.Unread == 0);
                        Say("read, unread " + PhoneClient.Unread);
                    }
                    break;
                case "callto":
                    yield return AskPhone(() => PhoneClient.AskNumber(PhoneOp.Call, words[1]), "callto", () => PhoneClient.Phase == CallPhase.Outgoing || PhoneClient.Phase == CallPhase.Connected);
                    break;
                case "untilcall":
                {
                    CallPhase wanted = (CallPhase)Enum.Parse(typeof(CallPhase), words[1]);
                    yield return WaitFor(() => PhoneClient.Phase == wanted);
                    Say("untilcall " + words[1] + " is " + PhoneClient.Phase + " with " + PhoneClient.Call.number);
                    break;
                }
                case "answer":
                    PhoneClient.Ask(PhoneOp.Answer);
                    break;
                case "hangup":
                    PhoneClient.Ask(PhoneOp.HangUp);
                    break;
                case "health":
                    Say("health " + (PlayerHealth.Local != null ? PlayerHealth.Local.Current + " of " + PlayerHealth.Local.Max + " collapsed " + PlayerHealth.LocalCollapsed : "none"));
                    break;
                case "untilhealth":
                    yield return WaitFor(() => PlayerHealth.Local != null && PlayerHealth.Local.Current == (int)Number(words, 1));
                    Say("untilhealth " + words[1] + " is " + (PlayerHealth.Local != null ? PlayerHealth.Local.Current : -1));
                    break;
                case "takecash":
                {
                    CashPickup pickup = null;
                    yield return WaitFor(() => (pickup = FindFirstObjectByType<CashPickup>()) != null);
                    Say("takecash sees " + (pickup != null ? pickup.Prompt : "nothing"));
                    float until = Time.unscaledTime + PhoneTimeout;
                    while (pickup != null && Time.unscaledTime < until)
                    {
                        pickup.Ask();
                        yield return new WaitForSecondsRealtime(0.5f);
                    }
                    Say("takecash " + (pickup == null ? "gone" : "still there"));
                    break;
                }
                default:
                    yield return HomeStep(words);
                    break;
            }
        }

        /// <summary>Asks and prints the server's answer; a success without a text can also be seen from <paramref name="done"/>.</summary>
        private static IEnumerator AskPhone(Action ask, string what, Func<bool> done = null)
        {
            PhoneResultView before = PhoneClient.Result;
            ask();
            yield return WaitFor(() => PhoneClient.Result != before || done != null && done());
            bool good = done != null && done() || PhoneClient.Result != before && PhoneClient.Result.ok;
            Say(what + (good ? " ok" : " refused: " + (PhoneClient.Result != null ? PhoneClient.Result.text : "no answer")));
        }

        /// <summary>A server that is gone gives no answers.</summary>
        private static bool Online => NetworkManager.Singleton != null && NetworkManager.Singleton.IsConnectedClient;

        private static IEnumerator WaitFor(Func<bool> condition)
        {
            float until = Time.unscaledTime + PhoneTimeout;
            while (!condition() && Time.unscaledTime < until && Online)
            {
                yield return null;
            }
        }
    }
}
#endif
