using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CityGame.Characters;
using CityGame.Net;

namespace CityGame.Server
{
    /// <summary>
    /// Making, showing and cancelling invite codes, and who may do that. The console and the F10 panel both come through here, and every method
    /// checks the rights and limits itself. Blocking, so call it from a worker thread. Using a code is part of making the account: see
    /// AuthService and IGameStore.RegisterAccount.
    /// </summary>
    public sealed class InviteService
    {
        public const string Never = "never";
        public const string NotAllowed = "You may not do that.";
        private const int DefaultUses = 1;
        private const int DefaultDays = 7;
        private const int MostUses = 1000000;
        private const int MostDays = 36500;
        private const int MaxNote = 100;
        private const int MostShown = 200;

        /// <summary>Who asks. Filled in by the server from the session, never from what a client says.</summary>
        public sealed class Person
        {
            /// <summary>0 for the server console.</summary>
            public long accountId;
            public string name;
            public bool isAdmin;
            public bool isInviter;
        }

        private readonly IGameStore store;
        private readonly ServerConfig config;
        private readonly Func<DateTime> clock;
        private readonly Action<string, string> log;

        public InviteService(IGameStore store, ServerConfig config, Func<DateTime> clock, Action<string, string> log)
        {
            this.store = store;
            this.config = config;
            this.clock = clock;
            this.log = log;
        }

        /// <summary>Makes a code. Empty uses or days mean the standard. <paramref name="code"/> is null when it was refused; the text says why.</summary>
        public string Make(Person by, string uses, string days, string note, out string code)
        {
            code = null;
            if (!by.isAdmin && !by.isInviter)
            {
                return NotAllowed;
            }
            int mostUses = by.isAdmin ? MostUses : config.inviter_max_uses_per_invite;
            int mostDays = by.isAdmin ? MostDays : config.inviter_max_expiry_days;
            int useCount = DefaultUses;
            if (!string.IsNullOrWhiteSpace(uses) && (!TryNumber(uses, out useCount) || useCount < 1 || useCount > mostUses))
            {
                return "The number of uses must be 1 to " + mostUses + ".";
            }
            int dayCount = Math.Min(DefaultDays, mostDays);
            bool never = string.Equals((days ?? string.Empty).Trim(), Never, StringComparison.OrdinalIgnoreCase);
            if (never && !by.isAdmin)
            {
                return "Your codes must end: choose 1 to " + mostDays + " days.";
            }
            if (!never && !string.IsNullOrWhiteSpace(days) && (!TryNumber(days, out dayCount) || dayCount < 1 || dayCount > mostDays))
            {
                return "The number of days must be 1 to " + mostDays + (by.isAdmin ? ", or never." : ".");
            }
            DateTime now = clock();
            InviteRecord invite = new InviteRecord
            {
                code = NewCode(), createdById = by.accountId, createdAt = now, expiresAt = never ? (DateTime?)null : now.AddDays(dayCount), maxUses = useCount, note = CleanNote(note)
            };
            if (!store.CreateInvite(invite, by.isAdmin ? -1 : config.inviter_max_active_invites))
            {
                return "You already have " + config.inviter_max_active_invites + " active codes, the most you may have. Cancel one first.";
            }
            code = invite.code;
            string until = never ? "never ends" : "until " + Time(invite.expiresAt);
            log(by.name, "invite made " + InviteCodes.Masked(code) + ", " + Count(useCount) + ", " + until + (invite.note.Length > 0 ? ", note: " + invite.note : string.Empty));
            return "New invite code: " + InviteCodes.Format(code) + " (" + Count(useCount) + ", " + until + ").";
        }

        /// <summary>Newest first: an admin sees all codes, an inviter only their own.</summary>
        public List<InviteRecord> List(Person by, bool onlyActive)
        {
            if (!by.isAdmin && !by.isInviter)
            {
                return new List<InviteRecord>();
            }
            return store.LoadInvites(by.isAdmin ? (long?)null : by.accountId, onlyActive, MostShown);
        }

        /// <summary>
        /// Stops further use. An inviter who tries somebody else's code gets the same answer as for a code that does not exist. The last four characters
        /// are enough when only one code that still works ends with them.
        /// </summary>
        public string Cancel(Person by, string typed)
        {
            if (!by.isAdmin && !by.isInviter)
            {
                return NotAllowed;
            }
            string code = InviteCodes.Normalize(typed);
            string end = InviteCodes.Format(typed);
            if (code == null && end.Length == 4)
            {
                List<InviteRecord> found = List(by, true).FindAll(i => i.code.EndsWith(end, StringComparison.Ordinal));
                if (found.Count > 1)
                {
                    return found.Count + " codes end with " + end + ". Give the whole code.";
                }
                code = found.Count == 1 ? found[0].code : null;
            }
            if (code == null || !store.CancelInvite(code, by.isAdmin ? (long?)null : by.accountId))
            {
                return "There is no such code, or it was cancelled before.";
            }
            log(by.name, "invite cancelled " + InviteCodes.Masked(code));
            return "The code " + InviteCodes.Masked(code) + " is cancelled. Accounts that were made with it stay.";
        }

        /// <summary>Gives or takes the inviter role. <paramref name="account"/> is null when nothing was done.</summary>
        public string SetInviter(Person by, string name, bool value, out CharacterInfo account)
        {
            account = null;
            if (!by.isAdmin)
            {
                return NotAllowed;
            }
            CharacterInfo found = Find(name, out string problem);
            if (found == null)
            {
                return problem;
            }
            if (store.FindAccount(found.username).isInviter == value)
            {
                return found.username + (value ? " is already an inviter." : " is not an inviter.");
            }
            store.SetInviter(found.accountId, value);
            account = found;
            log(by.name, (value ? "inviter added " : "inviter removed ") + found.username);
            if (value)
            {
                return found.username + " is now an inviter: F10 shows their own invites.";
            }
            int left = store.LoadInvites(found.accountId, true, MostShown).Count;
            return found.username + " is no longer an inviter." + (left > 0 ? " Codes that still work: " + left + ". Cancel them in the list if you want that." : string.Empty);
        }

        public string WhoInvited(string name)
        {
            CharacterInfo found = Find(name, out string problem);
            if (found == null)
            {
                return problem;
            }
            InviteHistory history = store.LoadInviteHistory(found.accountId);
            return found.username + " was invited by: " + Describe(history) + "."
                + (history.invited.Count > 0 ? "\nInvited by " + found.username + ": " + string.Join(", ", history.invited) + "." : string.Empty);
        }

        public static string Describe(InviteHistory history)
        {
            return !history.usedCode ? "nobody (the account is from before the invite codes)" : history.invitedBy.Length == 0 ? "the server console" : history.invitedBy;
        }

        /// <summary>Rows for the panel: code, status, uses, end, maker and note, separated by tabs.</summary>
        public List<string> Rows(List<InviteRecord> invites)
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < invites.Count; i++)
            {
                InviteRecord invite = invites[i];
                rows.Add(InviteCodes.Format(invite.code) + "\t" + invite.Status(clock()) + "\t" + invite.uses + "/" + invite.maxUses + "\t"
                    + (invite.expiresAt.HasValue ? Time(invite.expiresAt) : Never) + "\t" + Maker(invite) + "\t" + invite.note);
            }
            return rows;
        }

        /// <summary>For the console. Its output ends up in the log of the machine, so only the end of each code is shown.</summary>
        public string Text(List<InviteRecord> invites)
        {
            if (invites.Count == 0)
            {
                return "No invite codes.";
            }
            StringBuilder text = new StringBuilder("Invite codes, newest first (only the last 4 characters; F10 shows them whole):");
            for (int i = 0; i < invites.Count; i++)
            {
                InviteRecord invite = invites[i];
                text.Append("\n  ").Append(InviteCodes.Masked(invite.code)).Append("   ").Append(invite.Status(clock())).Append("   used ").Append(invite.uses).Append('/').Append(invite.maxUses)
                    .Append("   ends ").Append(invite.expiresAt.HasValue ? Time(invite.expiresAt) : Never).Append("   by ").Append(Maker(invite));
                if (invite.note.Length > 0)
                {
                    text.Append("   ").Append(invite.note);
                }
            }
            return text.ToString();
        }

        /// <summary>The account with this username, or of the character with this name. Null with the reason when it is not exactly one.</summary>
        private CharacterInfo Find(string name, out string problem)
        {
            name = (name ?? string.Empty).Trim();
            List<CharacterInfo> found = name.Length == 0 ? new List<CharacterInfo>() : store.FindCharacters(name);
            if (found.Count == 1)
            {
                problem = null;
                return found[0];
            }
            problem = name.Length == 0 ? "Give a name." : found.Count == 0 ? "There is no account or character called " + name + "."
                : found.Count + " characters are called " + name + ". Use the username instead: " + string.Join(", ", found.ConvertAll(c => c.username)) + ".";
            return null;
        }

        /// <summary>Every character is drawn on its own from the system's secure random source, without favouring any.</summary>
        private static string NewCode()
        {
            char[] code = new char[InviteCodes.Length];
            for (int i = 0; i < code.Length; i++)
            {
                code[i] = InviteCodes.Alphabet[RandomNumberGenerator.GetInt32(InviteCodes.Alphabet.Length)];
            }
            return new string(code);
        }

        private static bool TryNumber(string text, out int number)
        {
            return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out number);
        }

        private static string CleanNote(string note)
        {
            note = ServerLog.Clean(note).Trim();
            return note.Length > MaxNote ? note.Substring(0, MaxNote) : note;
        }

        private static string Maker(InviteRecord invite)
        {
            return invite.createdById == 0 ? "console" : invite.createdByName;
        }

        private static string Count(int uses)
        {
            return uses == 1 ? "1 use" : uses + " uses";
        }

        private static string Time(DateTime? time)
        {
            return time.Value.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + " UTC";
        }
    }
}
