#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Drugs.Scene;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for injuries and drugs: body (what the screen of this player knows about the own body), useitem (takes an item in the hand and
    /// uses it), giveup (on the ground), labs (tents and tables that are drawn here), wounds (the visible injuries of everybody near).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator MedicalStep(string[] words)
        {
            HearPages();
            switch (words[0])
            {
                case "body":
                {
                    BodyView b = LifeClient.Body;
                    Say("body lines '" + Plain(string.Join("; ", b.lines)) + "' down " + b.down + " bed " + b.bed + " bleeds " + b.bleeds + " blur " + b.blur + " shake " + b.shake + " breath " + b.breath
                        + " drug " + b.drug + " boost " + Mathf.CeilToInt(b.boost) + " crash " + Mathf.CeilToInt(b.crash) + " note '" + Plain(b.note) + "'");
                    break;
                }
                case "useitem":
                {
                    int slot = -1;
                    for (int i = 0; i < Pack.Pockets; i++)
                    {
                        slot = slot < 0 && LifeClient.ItemAt(i)?.id == words[1] ? i : slot;
                    }
                    if (slot >= 0)
                    {
                        lifeAnswer = null;
                        yield return Free();
                        LifeNet.Instance.Ask(LifeAsk.Hold, slot);
                        yield return Free();
                        LifeNet.Instance.Ask(LifeAsk.UseHeld);
                        yield return Free();
                        yield return new WaitForSecondsRealtime(0.8f);
                    }
                    Say("useitem " + words[1] + ": " + (slot < 0 ? "not in the pockets" : lifeAnswer ?? "done"));
                    break;
                }
                case "giveup":
                    yield return Free();
                    LifeNet.Instance.Ask(LifeAsk.GiveUp);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("giveup");
                    break;
                case "labs":
                    Say("labs " + LabScene.Count);
                    break;
                case "wounds":
                {
                    // Without a screen no bodies are drawn, so this is what the server told about them.
                    string seen = string.Empty;
                    foreach (PlayerLife person in FindObjectsByType<PlayerLife>(FindObjectsSortMode.None))
                    {
                        LifeStatus status = person.Status;
                        seen += (person.IsOwner ? " own " : " other ") + status.wounds + (status.Has(LifeStatus.DownFlag) ? " down" : string.Empty) + (status.bed != 0 ? " bed " + status.bed : string.Empty) + ";";
                    }
                    Say("wounds" + seen);
                    break;
                }
                default:
                    yield return TheftStep(words);
                    break;
            }
        }
    }
}
#endif
