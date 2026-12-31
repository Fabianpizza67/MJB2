#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Text;
using CityGame.Characters;
using CityGame.Life;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Character steps of the test client. After every login the creator is finished automatically (so the older
    /// tests keep working) unless the step "nocreate" came first. Other steps: character, create First Last, hold,
    /// show, drop, townhall service [pose|gender] [First Last], barber hairstyle, others,
    /// untilat x z, untilclose (another player within 2.2 m), untilcard (a card was shown to this client).
    /// Sitting, emotes and animation: see AutoClient.Pose.cs.
    /// </summary>
    public partial class AutoClient
    {
        private bool skipCreator;
        private static bool cardSeen;

        private IEnumerator AfterLogin(string username)
        {
            float until = Time.unscaledTime + 15f;
            while ((PlayerCharacter.Local == null || PlayerCharacter.Local.Own.mode == CharacterMode.Unknown) && Time.unscaledTime < until)
            {
                yield return null;
            }
            if (PlayerCharacter.Local == null)
            {
                Say("character: no character object");
                yield break;
            }
            CharacterMode mode = PlayerCharacter.Local.Own.mode;
            if (skipCreator || mode == CharacterMode.Playing)
            {
                skipCreator = false;
                Say("character mode " + mode);
                yield break;
            }
            string last = LettersOf(username);
            yield return Send(mode == CharacterMode.Rename ? CharacterRequest.Rename : CharacterRequest.Create,
                mode == CharacterMode.Rename ? "Nieuw" : "Auto", last, PlayerCharacter.Local.Looks);
        }

        /// <summary>A name the rules accept, made from the account name (letters only).</summary>
        private static string LettersOf(string username)
        {
            StringBuilder letters = new StringBuilder();
            foreach (char c in username)
            {
                if (char.IsLetter(c) && letters.Length < 18)
                {
                    letters.Append(letters.Length == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c));
                }
            }
            return letters.Length >= 2 ? letters.ToString() : "Speler";
        }

        private static IEnumerator Send(CharacterRequest kind, string first, string last, CharacterLooks looks)
        {
            string answer = null;
            void Heard(CharacterRequest k, bool ok, string text)
            {
                answer = (ok ? "ok" : "refused: " + text);
            }
            PlayerCharacter.Answered += Heard;
            PlayerCharacter.Local.SendCharacter(kind, first, last, looks);
            yield return WaitAnswer(() => answer);
            PlayerCharacter.Answered -= Heard;
            yield return new WaitForSecondsRealtime(0.5f);
            Say("character " + kind + " " + (answer ?? "no answer") + " -> " + Describe());
        }

        private static IEnumerator WaitAnswer(System.Func<string> answer)
        {
            float until = Time.unscaledTime + 10f;
            while (answer() == null && Time.unscaledTime < until)
            {
                yield return null;
            }
        }

        private static string Describe()
        {
            PlayerCharacter c = PlayerCharacter.Local;
            if (c == null)
            {
                return "none";
            }
            OwnCharacterState s = c.Own;
            string card = s.cardStatus == OwnCharacterState.NoCard ? "none" : ((IdCardStatus)s.cardStatus) + " v" + s.cardVersion;
            return s.mode + " '" + s.firstName + " " + s.lastName + "' citizen " + s.citizenNumber + " inWorld " + s.inWorld + " free " + s.freeRedo
                + " card " + card + " holding " + c.Holding + " hair " + c.Looks.hairStyle + " gender " + c.Looks.gender;
        }

        private IEnumerator CharacterStep(string[] words)
        {
            switch (words[0])
            {
                case "nocreate":
                    skipCreator = true;
                    break;
                case "character":
                    Say("character " + Describe());
                    break;
                case "create":
                    yield return Send(CharacterRequest.Create, words[1], words[2], PlayerCharacter.Local.Looks);
                    break;
                case "hold":
                case "show":
                case "drop":
                case "townhall":
                case "barber":
                    yield return Request(words);
                    break;
                case "untilat":
                {
                    // Waits (at most 60 s) until the test server has put this player near x z.
                    Vector2 spot = new Vector2(Number(words, 1), Number(words, 2));
                    float until = Time.unscaledTime + 60f;
                    while (Time.unscaledTime < until && (PlayerCharacter.Local == null
                        || Vector2.Distance(new Vector2(PlayerCharacter.Local.transform.position.x, PlayerCharacter.Local.transform.position.z), spot) > 1.5f))
                    {
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                    break;
                }
                case "untilclose":
                {
                    // Waits (at most 60 s) until another player stands within 2.2 m.
                    float until = Time.unscaledTime + 60f;
                    while (Time.unscaledTime < until && !SomeoneClose())
                    {
                        yield return null;
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                    break;
                }
                case "town":
                case "townlook":
                case "townshow":
                case "admintab":
                case "frames":
                case "cruise":
                case "ram":
                    yield return TownStep(words);
                    break;
                case "profile":
                case "resolution":
                case "without":
                case "drawn":
                    yield return PerfStep(words);
                    break;
                case "untilcard":
                {
                    float until = Time.unscaledTime + 60f;
                    while (Time.unscaledTime < until && !cardSeen)
                    {
                        yield return null;
                    }
                    break;
                }
                case "untilmessage":
                {
                    // A message only stays for a moment, so this looks every frame.
                    float until = Time.realtimeSinceStartup + 60f;
                    while ((CityGame.Core.GameMessages.Last == null || !CityGame.Core.GameMessages.Last.Contains(words[1])) && Time.realtimeSinceStartup < until)
                    {
                        yield return null;
                    }
                    Say("message '" + CityGame.Core.GameMessages.Last + "'");
                    break;
                }
                case "others":
                {
                    StringBuilder seen = new StringBuilder();
                    int count = 0;
                    foreach (PlayerCharacter other in Object.FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None))
                    {
                        if (other.IsOwner)
                        {
                            continue;
                        }
                        count++;
                        seen.Append(" [made ").Append(other.IsMade).Append(" hair ").Append(other.Looks.hairStyle).Append(" width ").Append(other.Looks.width).Append(" skin ").Append(other.Looks.skinTone)
                            .Append(" body ").Append(other.Looks.PackBody().ToString("X")).Append(']');
                    }
                    Say("others " + count + seen);
                    break;
                }
                default:
                    yield return PoseStep(words);
                    break;
            }
        }

        private static IEnumerator Request(string[] words)
        {
            PlayerCharacter c = PlayerCharacter.Local;
            string answer = null;
            void Heard(CharacterRequest k, bool ok, string text)
            {
                answer = (ok ? "ok" : "refused: " + text);
            }
            PlayerCharacter.Answered += Heard;
            switch (words[0])
            {
                case "hold":
                {
                    int slot = -1;
                    for (int i = 0; i < LifeClient.Size && (words.Length < 2 || words[1] != "off"); i++)
                    {
                        slot = LifeClient.ItemAt(i)?.id == Items.IdCard ? i : slot;
                    }
                    LifeNet.Instance.Ask(LifeAsk.Hold, slot);
                    answer = "asked for place " + slot;
                    break;
                }
                case "show": c.SendShow(); break;
                case "drop": c.SendDrop(); break;
                case "barber":
                {
                    CharacterLooks looks = c.Looks;
                    looks.hairStyle = (byte)Number(words, 1);
                    looks.width = words.Length > 2 ? (byte)Number(words, 2) : looks.width;
                    c.SendBarber(looks);
                    break;
                }
                default:
                {
                    TownHallService service = (TownHallService)System.Enum.Parse(typeof(TownHallService), words[1]);
                    byte extra = (byte)Number(words, 2);
                    string first = words.Length > 4 ? words[3] : string.Empty;
                    string last = words.Length > 4 ? words[4] : string.Empty;
                    c.SendTownHall(service, service == TownHallService.ChangeGender ? (byte)0 : extra, service == TownHallService.ChangeGender ? extra : (byte)0, first, last);
                    break;
                }
            }
            yield return WaitAnswer(() => answer);
            PlayerCharacter.Answered -= Heard;
            yield return new WaitForSecondsRealtime(0.5f);
            Say(words[0] + " " + (answer ?? "no answer") + " -> " + Describe());
        }

        private static bool SomeoneClose()
        {
            if (PlayerCharacter.Local == null)
            {
                return false;
            }
            Vector3 me = PlayerCharacter.Local.transform.position;
            foreach (PlayerCharacter other in Object.FindObjectsByType<PlayerCharacter>(FindObjectsSortMode.None))
            {
                if (!other.IsOwner && Vector3.Distance(other.transform.position, me) < 2.2f)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Started once: logs every card that is shown to this client.</summary>
        private static void WatchCards()
        {
            PlayerCharacter.CardShown += (card, own) =>
            {
                if (!own)
                {
                    cardSeen = true;
                    Say("card shown to me: '" + card.firstName + " " + card.lastName + "' citizen " + card.citizenNumber + " v" + card.version);
                }
            };
        }
    }
}
#endif
