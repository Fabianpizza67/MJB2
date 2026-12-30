#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Life;
using CityGame.Core;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for fighting: takeout (an item in the hand, or empty hands without a name), aimat x y z (looks at a point), punch times, strike (with what is in the hand),
    /// block on|off, trigger seconds, reload, throw, fighting (what the screen of this player knows about hands, items and the rope).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator FightStep(string[] words)
        {
            LifeNet net = LifeNet.Instance;
            switch (words[0])
            {
                case "takeout":
                {
                    int slot = -1;
                    for (int i = 0; i < Pack.Pockets && words.Length > 1; i++)
                    {
                        slot = slot < 0 && LifeClient.ItemAt(i)?.id == words[1] ? i : slot;
                    }
                    yield return Free();
                    net.Ask(LifeAsk.Hold, slot);
                    yield return Free();
                    yield return new WaitForSecondsRealtime(0.6f);
                    Say("takeout " + (words.Length > 1 ? words[1] + (slot < 0 ? ": not in the pockets" : ": slot " + slot) : "nothing"));
                    break;
                }
                case "punch":
                {
                    int count = Mathf.Max(1, (int)Number(words, 1));
                    for (int i = 0; i < count; i++)
                    {
                        net.Fight(FightAsk.Punch);
                        yield return new WaitForSecondsRealtime(0.75f);
                    }
                    Say("punch " + count);
                    break;
                }
                case "strike":
                    yield return Free();
                    net.Ask(LifeAsk.UseHeld);
                    yield return new WaitForSecondsRealtime(1f);
                    Say("strike");
                    break;
                case "block":
                    net.Fight(FightAsk.Block, words.Length < 2 || words[1] != "off");
                    yield return new WaitForSecondsRealtime(0.3f);
                    Say("block");
                    break;
                case "trigger":
                    net.Fight(FightAsk.Trigger, true);
                    yield return new WaitForSecondsRealtime(Mathf.Clamp(Number(words, 1), 0.05f, 10f));
                    net.Fight(FightAsk.Trigger, false);
                    yield return new WaitForSecondsRealtime(0.4f);
                    Say("trigger");
                    break;
                case "reload":
                    net.Fight(FightAsk.Reload);
                    yield return new WaitForSecondsRealtime(3.5f);
                    Say("reload");
                    break;
                case "throw":
                    net.Fight(FightAsk.Throw);
                    yield return new WaitForSecondsRealtime(1.5f);
                    Say("throw");
                    break;
                case "fighting":
                {
                    string all = string.Empty;
                    for (int i = 0; i < Pack.Pockets; i++)
                    {
                        ItemDef def = LifeClient.ItemAt(i);
                        all += def != null ? " " + def.id : string.Empty;
                    }
                    string seen = string.Empty;
                    foreach (PlayerLife person in FindObjectsByType<PlayerLife>(FindObjectsSortMode.None))
                    {
                        seen += (person.IsOwner ? " own " : " other ") + "flags " + person.Status.flags + " held " + person.Status.item + ";";
                    }
                    Say("fighting pockets" + all + " |" + seen + " message '" + Plain(GameMessages.Last ?? string.Empty) + "'");
                    break;
                }
                default:
                    yield return MedicalStep(words);
                    break;
            }
        }
    }
}
#endif
