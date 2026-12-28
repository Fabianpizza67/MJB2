#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;
using CityGame.Papers;
using CityGame.Phones.UI;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for companies and contracts, through the same messages as the windows: desk key and dial key (open a page at a desk or on
    /// the phone), press act [typed_text] (a choice on that page), rows (what is on it), lookother (turns to the nearest other player),
    /// signature seed (draws the own signature), offer title text (puts the open contract before the person in front), untilpaper (waits for a contract),
    /// sign seed [company], paper (what the open contract says), cards (the number of contracts in the pockets).
    /// For work: pick text (the first row with these words, '_' for a space), bar (presses "Now!" in the middle of a cooking step), hear word (until the
    /// server says this word to everybody), crates (what this player sees of crates and what is in the own arms), app name (takes the phone in the hand
    /// with this app open, so that the pages of dial can be seen; phoneaway puts it away).
    /// </summary>
    public partial class AutoClient
    {
        private static MenuPage shownPage;
        private static bool shownOnPhone;
        private static string lifeAnswer;
        private static PaperView shownPaper;
        private static int papersSeen;
        private static bool hearsPages;
        private static bool asked;

        private static void HearPages()
        {
            if (hearsPages)
            {
                return;
            }
            hearsPages = true;
            LifeClient.PageCame += (phone, page) =>
            {
                if (!asked)
                {
                    Say("a page came that this player did not ask for: " + page.key);
                }
                asked = false;
                shownPage = page;
                shownOnPhone = phone;
            };
            LifeClient.Answered += text => lifeAnswer = text;
            PaperClient.Came += view =>
            {
                shownPaper = view.close ? null : view;
                papersSeen++;
            };
        }

        private static string Plain(string text)
        {
            return (text ?? string.Empty).Replace('\n', ' ');
        }

        private static IEnumerator CompanyStep(string[] words)
        {
            HearPages();
            if (!Online && System.Array.IndexOf(new[] { "desk", "dial", "app", "press", "pick", "bar", "hear" }, words[0]) >= 0)
            {
                yield break;
            }
            switch (words[0])
            {
                case "desk":
                case "dial":
                    yield return Free();
                    shownPage = null;
                    lifeAnswer = null;
                    asked = true;
                    LifeNet.Instance.OpenPage(words[1], words[0] == "dial");
                    yield return WaitFor(() => shownPage != null || !string.IsNullOrEmpty(lifeAnswer));
                    Say(words[0] + " " + words[1] + ": " + PageText());
                    break;
                case "app":
                {
                    PhoneController phone = PhoneController.Local;
                    phone.SetOpen(true);
                    phone.SetFocus(true);
                    yield return Free();
                    shownPage = null;
                    lifeAnswer = null;
                    asked = true;
                    bool open = phone.Window.Open(words[1]) != null;
                    yield return WaitFor(() => !open || shownPage != null || !string.IsNullOrEmpty(lifeAnswer));
                    Say("app " + words[1] + ": " + (open ? PageText() : "not on this phone"));
                    break;
                }
                case "press":
                {
                    MenuPage from = shownPage;
                    if (from == null)
                    {
                        Say("press: no page is open");
                        break;
                    }
                    // Acts and texts have spaces: "hire+3" and "Two_words".
                    string act = words[1].Replace('+', ' ');
                    string typed = words.Length > 2 ? words[2].Replace('_', ' ') : string.Empty;
                    yield return Free();
                    shownPage = null;
                    lifeAnswer = null;
                    int papers = papersSeen;
                    asked = true;
                    LifeNet.Instance.Choose(shownOnPhone, from, act, typed);
                    yield return WaitFor(() => shownPage != null || papersSeen != papers || !string.IsNullOrEmpty(lifeAnswer));
                    yield return new WaitForSecondsRealtime(0.3f);
                    Say("press " + act + ": " + PageText());
                    break;
                }
                case "untilinvited":
                {
                    // Until a company asks for this player on the phone, and says yes.
                    float until = Time.unscaledTime + 90f;
                    string yes = null;
                    while (yes == null && Time.unscaledTime < until)
                    {
                        yield return CompanyStep(new[] { "dial", "company" });
                        yes = shownPage != null ? shownPage.rows.Find(r => r.act != null && r.act.StartsWith("yes ", System.StringComparison.Ordinal))?.act : null;
                        yield return new WaitForSecondsRealtime(yes == null ? 2f : 0f);
                    }
                    if (yes != null)
                    {
                        yield return CompanyStep(new[] { "press", yes.Replace(' ', '+') });
                    }
                    Say("untilinvited: " + (yes ?? "nobody asked"));
                    break;
                }
                case "pick":
                {
                    string words1 = words[1].Replace('_', ' ');
                    MenuRow row = shownPage != null ? shownPage.rows.Find(r => !string.IsNullOrEmpty(r.act) && r.text.Contains(words1)) : null;
                    if (row == null)
                    {
                        Say("pick '" + words1 + "': no such row");
                        break;
                    }
                    yield return CompanyStep(words.Length > 2 ? new[] { "press", row.act.Replace(' ', '+'), words[2] } : new[] { "press", row.act.Replace(' ', '+') });
                    break;
                }
                case "bar":
                {
                    MenuRow now = shownPage != null && shownPage.bar > 0f ? shownPage.rows.Find(r => r.text == "Now!" || (r.act ?? string.Empty).StartsWith("stop ", System.StringComparison.Ordinal)) : null;
                    if (now == null)
                    {
                        Say("bar: no bar is running");
                        break;
                    }
                    // The answer to "go" is a moment old by now: the step before waited 0.3 seconds, and this press waits 0.4.
                    yield return new WaitForSecondsRealtime(Mathf.Max(0f, shownPage.bar * 0.5f - 0.75f));
                    yield return CompanyStep(new[] { "press", now.act.Replace(' ', '+') });
                    break;
                }
                case "hear":
                {
                    float until = Time.unscaledTime + 120f;
                    bool heard = false;
                    while (!heard && Time.unscaledTime < until && Online)
                    {
                        for (int i = 0; i < Core.GameMessages.Capacity; i++)
                        {
                            heard |= Core.GameMessages.Get(i)?.Contains(words[1]) == true;
                        }
                        yield return null;
                    }
                    Say("hear " + words[1] + (heard ? string.Empty : ": never"));
                    shownPage = null;
                    break;
                }
                case "crates":
                {
                    LifeStatus me = NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PlayerLife>().Status;
                    Say("crates: " + Freight.Scene.CrateScene.Count + " on the ground" + (me.Has(LifeStatus.CrateFlag) ? ", one in the arms" : string.Empty));
                    break;
                }
                case "rows":
                    for (int i = 0; shownPage != null && i < shownPage.rows.Count; i++)
                    {
                        Say("row " + Plain(shownPage.rows[i].text) + (string.IsNullOrEmpty(shownPage.rows[i].act) ? string.Empty : "  [" + shownPage.rows[i].act + "]"));
                    }
                    break;
                case "lookother":
                {
                    Transform other = FindOther();
                    if (other != null)
                    {
                        NetworkManager.Singleton.LocalClient.PlayerObject.GetComponent<PlayerView>().TestLookAt(other.position + Vector3.up * 1.5f);
                        yield return new WaitForSecondsRealtime(0.6f);
                    }
                    Say("lookother " + (other != null ? Vector3.Distance(other.position, NetworkManager.Singleton.LocalClient.PlayerObject.transform.position).ToString("F2", CultureInfo.InvariantCulture) + " m" : "nobody"));
                    break;
                }
                case "signature":
                    yield return AskPaper(PaperAsk.Signature, new PaperRequest { strokes = Drawn((int)Number(words, 1)) });
                    Say("signature: " + lifeAnswer);
                    break;
                case "offer":
                    yield return AskPaper(PaperAsk.Offer, new PaperRequest
                    {
                        id = shownPaper != null ? shownPaper.id : 0, version = shownPaper != null ? shownPaper.version : 0, title = words[1].Replace('_', ' '), text = words[2].Replace('_', ' ')
                    });
                    Say("offer: " + lifeAnswer);
                    break;
                case "untilpaper":
                    yield return WaitFor(() => shownPaper != null);
                    Say("untilpaper: " + PaperText());
                    break;
                case "sign":
                    yield return AskPaper(PaperAsk.Sign, new PaperRequest
                    {
                        id = shownPaper != null ? shownPaper.id : 0, version = shownPaper != null ? shownPaper.version : 0, strokes = Drawn((int)Number(words, 1)), company = (long)Number(words, 2)
                    });
                    Say("sign: " + lifeAnswer);
                    break;
                case "paper":
                    Say("paper: " + PaperText());
                    break;
                case "readpaper":
                {
                    // Reads the first contract in the pockets, as "Use" in the inventory does.
                    int at = -1;
                    for (int i = 0; i < LifeClient.Size && at < 0; i++)
                    {
                        ItemDef def = LifeClient.ItemAt(i);
                        at = def != null && def.use == "read" ? i : -1;
                    }
                    shownPaper = null;
                    if (at >= 0)
                    {
                        yield return Free();
                        LifeNet.Instance.Ask(LifeAsk.Use, at);
                        yield return WaitFor(() => shownPaper != null);
                    }
                    Say("readpaper " + (at < 0 ? "no contract in the pockets" : "from place " + at + " no. " + LifeClient.MarkAt(at) + ": " + PaperText()));
                    break;
                }
                default:
                    yield return LivingStep(words);
                    break;
            }
        }

        /// <summary>The game sends no second question while the first has no answer; the server allows only so many in a second.</summary>
        private static IEnumerator Free()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            yield return WaitFor(() => !LifeClient.Waiting);
        }

        private static IEnumerator AskPaper(PaperAsk what, PaperRequest request)
        {
            yield return Free();
            lifeAnswer = null;
            LifeNet.Instance.AskPaper(what, request);
            yield return WaitFor(() => lifeAnswer != null);
            yield return new WaitForSecondsRealtime(0.3f);
        }

        private static string PageText()
        {
            return shownPage == null ? "no page" + (string.IsNullOrEmpty(lifeAnswer) ? string.Empty : ", answer '" + lifeAnswer + "'")
                : "'" + shownPage.key + "' " + Plain(shownPage.title) + ", " + shownPage.rows.Count + " rows" + (string.IsNullOrEmpty(shownPage.answer) ? string.Empty : ", answer '" + Plain(shownPage.answer) + "'")
                + (shownPage.text.Length > 0 ? ", text '" + Plain(shownPage.text) + "'" : string.Empty);
        }

        private static string PaperText()
        {
            if (shownPaper == null)
            {
                return "none";
            }
            string signers = string.Empty;
            for (int i = 0; i < shownPaper.names.Length; i++)
            {
                signers += (i > 0 ? "; " : string.Empty) + shownPaper.names[i] + " " + (i < shownPaper.strokes.Length ? shownPaper.strokes[i].Length : 0) + " letters of ink " + (i < shownPaper.dates.Length ? shownPaper.dates[i] : string.Empty);
            }
            return "no. " + shownPaper.id + " version " + shownPaper.version + " '" + shownPaper.title + "' text '" + Plain(shownPaper.text) + "' status '" + Plain(shownPaper.status) + "' can " + shownPaper.can + " signers [" + signers + "]";
        }

        /// <summary>A wavy line and a stroke under it, different for every number.</summary>
        private static string Drawn(int seed)
        {
            List<Vector2> wave = new List<Vector2>();
            for (int i = 0; i <= 24; i++)
            {
                float x = i / 24f;
                wave.Add(new Vector2(0.1f + 0.8f * x, 0.5f + 0.25f * Mathf.Sin(x * (9f + seed) + seed)));
            }
            List<Vector2> under = new List<Vector2> { new Vector2(0.15f, 0.2f), new Vector2(0.5f, 0.15f + 0.01f * seed), new Vector2(0.85f, 0.22f) };
            return Strokes.Pack(new List<List<Vector2>> { wave, under });
        }
    }
}
#endif
