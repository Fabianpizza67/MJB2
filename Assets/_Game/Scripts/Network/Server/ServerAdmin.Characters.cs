#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>
    /// Admin tools for characters (console and F10 panel): character info, forcerename, setname and deletechar. Every
    /// action is written to the admin log; the name history is only readable here, never by players.
    /// </summary>
    public sealed partial class ServerAdmin
    {
        private const float DeleteConfirmSeconds = 60f;
        public const string ConfirmWord = "confirm";

        private readonly Dictionary<string, DateTime> deleteAsked = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public async Task<List<string>> CharacterInfo(string by, string name)
        {
            if (AccountRules.CheckUsername(name) != null)
            {
                return new List<string> { "That is not a username." };
            }
            CharacterInfo info = await Task.Run(() => host.Store.LoadCharacterInfo(name));
            if (info == null)
            {
                return new List<string> { "There is no account called " + name + "." };
            }
            InviteHistory invited = await Task.Run(() => host.Store.LoadInviteHistory(info.accountId));
            CharacterEntry online = CharacterService.Exists ? CharacterService.Current.FindAccount(info.accountId) : null;
            CharacterRecord c = online != null ? online.record : info.character;
            List<string> lines = new List<string>
            {
                "Account " + info.username + " (id " + info.accountId + ")" + (online != null ? ", online" : ", offline"),
                c.finished ? "Character: " + c.FullName + "   citizen " + CitizenNumbers.Format(c.citizenNumber) + (c.mustRename ? "   (must pick a new name)" : string.Empty)
                    : "Character: not made yet (goes through the creator at the next login)",
                "Gender " + CharacterCatalog.Pick(CharacterCatalog.Genders, c.looks.gender) + "   " + CharacterCatalog.Pick(CharacterCatalog.BodyTypes, c.looks.bodyType)
                    + ", " + CharacterCatalog.HeightLabel(c.looks.height) + ", " + CharacterCatalog.WidthLabel(c.looks.width) + " wide" + ", hair " + CharacterCatalog.Pick(CharacterCatalog.HairStyles, c.looks.hairStyle).ToLowerInvariant(),
                "ID card: " + (c.card == null ? "none" : "C" + c.card.version.ToString("D3", CultureInfo.InvariantCulture) + " " + c.card.status
                    + ", issued " + c.card.issuedAtUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC"),
                "Arrival area done: " + (c.arrivalDone ? "yes" : "no") + "   starting money given: " + (c.startingMoneyGiven ? "yes" : "no"),
                "Money (stored): cash " + Money.Format(info.cashCents) + ", bank " + Money.Format(info.bankCents),
                "Invited by: " + InviteService.Describe(invited),
                "Name history (police record, oldest first):"
            };
            if (info.history.Count == 0)
            {
                lines.Add("  (none)");
            }
            for (int i = 0; i < info.history.Count; i++)
            {
                NameHistoryEntry h = info.history[i];
                lines.Add("  " + h.atUtc.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "  " + h.firstName + " " + h.lastName
                    + "  (" + h.reason + ", by " + h.changedBy + ", citizen " + h.citizenNumber + ")");
            }
            Log(by, "character info " + info.username);
            return lines;
        }

        public async Task<string> ForceRename(string by, string name)
        {
            CharacterInfo info = await Find(name);
            if (info == null)
            {
                return "There is no account called " + name + ".";
            }
            string problem = CharacterService.Current.ForceRename(info.accountId, info.character, by);
            if (problem != null)
            {
                return problem;
            }
            Log(by, "forcerename " + info.username);
            return info.username + " must pick a new name at the next login" + (CharacterService.Current.FindAccount(info.accountId) != null ? " (told now)." : ".");
        }

        public async Task<string> SetName(string by, string name, string firstName, string lastName)
        {
            CharacterInfo info = await Find(name);
            if (info == null)
            {
                return "There is no account called " + name + ".";
            }
            string problem = CharacterService.Current.SetName(info.accountId, info.character, NameRules.Tidy(firstName), NameRules.Tidy(lastName), by);
            if (problem != null)
            {
                return problem;
            }
            Log(by, "setname " + info.username + " " + NameRules.Tidy(firstName) + " " + NameRules.Tidy(lastName));
            return info.username + " is now called " + NameRules.Tidy(firstName) + " " + NameRules.Tidy(lastName) + ".";
        }

        /// <summary>Two steps: the first call only asks for confirmation, the second (with "confirm") within a minute deletes.</summary>
        public async Task<string> DeleteCharacter(string by, string name, bool confirmed)
        {
            if (IsSelf(by, name))
            {
                return "You cannot delete your own character.";
            }
            CharacterInfo info = await Find(name);
            if (info == null)
            {
                return "There is no account called " + name + ".";
            }
            if (!info.character.finished && CharacterService.Current.FindAccount(info.accountId) == null)
            {
                return info.username + " has no character.";
            }
            string key = by + "|" + info.username;
            if (!confirmed || !deleteAsked.TryGetValue(key, out DateTime asked) || (DateTime.UtcNow - asked).TotalSeconds > DeleteConfirmSeconds)
            {
                deleteAsked[key] = DateTime.UtcNow;
                return "This deletes the character of " + info.username + " (money, shops and the name history stay). Repeat with \"" + ConfirmWord
                    + "\" within a minute to do it.";
            }
            deleteAsked.Remove(key);
            string problem = CharacterService.Current.DeleteCharacter(info.accountId, info.character, by);
            if (problem != null)
            {
                return problem;
            }
            Log(by, "deletechar " + info.username);
            return "The character of " + info.username + " was deleted. A new one is made at the next login.";
        }

        private async Task<CharacterInfo> Find(string name)
        {
            if (AccountRules.CheckUsername(name) != null)
            {
                return null;
            }
            return await Task.Run(() => host.Store.LoadCharacterInfo(name));
        }
    }
}
#endif
