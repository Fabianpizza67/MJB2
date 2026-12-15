namespace CityGame.Characters
{
    /// <summary>
    /// The admin tools (forcerename, setname, deletechar). The server's admin code checks the admin flag and finds the
    /// account; this part changes the character, online (in memory and stored) or offline (only stored).
    /// </summary>
    public sealed partial class CharacterService
    {
        /// <summary>The player must pick a new name (free) at the next login. Null when done, otherwise the reason.</summary>
        public string ForceRename(long accountId, CharacterRecord stored, string by)
        {
            CharacterEntry entry = FindAccount(accountId);
            CharacterRecord record = entry != null ? entry.record : stored;
            if (record == null || !record.finished)
            {
                return "That player has no finished character.";
            }
            CharacterRecord next = record.Copy();
            next.mustRename = true;
            Save(accountId, entry, next, new CharacterChange());
            if (entry != null)
            {
                Tell(entry.clientId, "An admin asked you to pick a new name. You choose it at your next login.");
            }
            Log(by + " asked account " + accountId + " (" + record.FullName + ") for a new name.");
            return null;
        }

        /// <summary>Gives the character a name chosen by an admin (the same name rules apply). The old name stays in the history.</summary>
        public string SetName(long accountId, CharacterRecord stored, string firstName, string lastName, string by)
        {
            CharacterEntry entry = FindAccount(accountId);
            CharacterRecord record = entry != null ? entry.record : stored;
            if (record == null || !record.finished)
            {
                return "That player has no finished character.";
            }
            string problem = NameRules.CheckFull(firstName, lastName, filter);
            if (problem != null)
            {
                return problem;
            }
            CharacterRecord next = record.Copy();
            next.firstName = firstName;
            next.lastName = lastName;
            next.mustRename = false;
            CharacterChange change = new CharacterChange { history = History(next, "admin setname", by) };
            if (next.HasValidCard)
            {
                next.card.status = IdCardStatus.Replaced;
                change.invalidateCard = true;
            }
            Save(accountId, entry, next, change);
            if (entry != null)
            {
                Tell(entry.clientId, "An admin changed your name to " + next.FullName + ". Collect a new ID card at the town hall.");
            }
            Log(by + " set the name of account " + accountId + " to " + next.FullName + " (was " + record.FullName + ").");
            return null;
        }

        /// <summary>
        /// Deletes the character: the account goes back to "no character" and makes a new one at the next login. Money,
        /// shops and the name history stay; the starting money is never paid again; old ID cards become invalid.
        /// An online player is disconnected first.
        /// </summary>
        public string DeleteCharacter(long accountId, CharacterRecord stored, string by)
        {
            CharacterEntry entry = FindAccount(accountId);
            CharacterRecord record = entry != null ? entry.record : stored;
            if (record == null || !record.finished)
            {
                return "That player has no finished character.";
            }
            CharacterRecord next = new CharacterRecord { looks = record.looks, startingMoneyGiven = record.startingMoneyGiven };
            if (record.card != null)
            {
                next.card = record.card.Copy();
                if (next.card.status == IdCardStatus.Valid)
                {
                    next.card.status = IdCardStatus.Replaced;
                }
            }
            NameHistoryEntry last = History(record, "deleted", by);
            CharacterChange change = new CharacterChange { delete = true, history = last };
            if (persistence != null && accountId != 0)
            {
                persistence.Store(accountId, change);
            }
            if (entry != null)
            {
                entry.record = next;
                entry.holdingCard = false;
                Kick(entry.clientId, "An admin deleted your character. Make a new one when you log in again.");
            }
            Log(by + " deleted the character " + record.FullName + " (" + record.citizenNumber + ") of account " + accountId + ".");
            return null;
        }

        private void Save(long accountId, CharacterEntry entry, CharacterRecord next, CharacterChange change)
        {
            if (entry != null)
            {
                change.state = next;
                Commit(entry, next, change);
                return;
            }
            change.state = next.Copy();
            if (persistence != null && accountId != 0)
            {
                persistence.Store(accountId, change);
            }
        }
    }
}
