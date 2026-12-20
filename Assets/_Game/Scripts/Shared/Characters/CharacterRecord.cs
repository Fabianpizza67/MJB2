using System;
using System.Collections.Generic;

namespace CityGame.Characters
{
    /// <summary>What happened to an ID card.</summary>
    public enum IdCardStatus : byte
    {
        Valid = 0,
        Lost = 1,
        Replaced = 2
    }

    /// <summary>One issued ID card. The details are printed at the moment of issue and never change afterwards.</summary>
    [Serializable]
    public class IdCardRecord
    {
        /// <summary>1 for the first card of a character, then counting up with every new card.</summary>
        public int version;
        public string citizenNumber = string.Empty;
        public string firstName = string.Empty;
        public string lastName = string.Empty;
        public byte gender;

        /// <summary>The pose struck for the photo (see <see cref="IdCardRules.Poses"/>).</summary>
        public byte pose;

        public DateTime issuedAtUtc;
        public IdCardStatus status;

        public IdCardRecord Copy()
        {
            return (IdCardRecord)MemberwiseClone();
        }
    }

    /// <summary>A character as stored, for one account. Used by the store, the server's character service and the tests.</summary>
    [Serializable]
    public class CharacterRecord
    {
        /// <summary>False until the player has completed the character creator once.</summary>
        public bool finished;

        /// <summary>An admin asked for a new name: the player picks one (for free) at the next login.</summary>
        public bool mustRename;

        /// <summary>The character has left the arrival area once; from then on changes cost money.</summary>
        public bool arrivalDone;

        public string firstName = string.Empty;
        public string lastName = string.Empty;

        /// <summary>Empty until the character is finished.</summary>
        public string citizenNumber = string.Empty;

        public CharacterLooks looks = CharacterLooks.Default;

        /// <summary>True when the one-time starting money was paid out (or the account is older than character creation).</summary>
        public bool startingMoneyGiven;

        /// <summary>The newest card (any status), or null before the first visit to the town hall.</summary>
        public IdCardRecord card;

        public DateTime? createdAtUtc;

        public string FullName => (firstName + " " + lastName).Trim();

        /// <summary>True when the player holds a card that is still valid.</summary>
        public bool HasValidCard => card != null && card.status == IdCardStatus.Valid;

        public CharacterRecord Copy()
        {
            CharacterRecord copy = (CharacterRecord)MemberwiseClone();
            copy.card = card?.Copy();
            return copy;
        }
    }

    /// <summary>One line of the name history (the police record): every name a character ever had.</summary>
    [Serializable]
    public class NameHistoryEntry
    {
        public string citizenNumber = string.Empty;
        public string firstName = string.Empty;
        public string lastName = string.Empty;

        /// <summary>created, redo, name change, forced rename, admin setname, deleted.</summary>
        public string reason = string.Empty;

        /// <summary>The account name of whoever made the change ("console" for the server console).</summary>
        public string changedBy = string.Empty;

        public DateTime atUtc = DateTime.UtcNow;
    }

    /// <summary>What the admin command "character info" shows.</summary>
    public class CharacterInfo
    {
        public long accountId;
        public string username = string.Empty;
        public CharacterRecord character;
        public List<NameHistoryEntry> history = new List<NameHistoryEntry>();
        public long cashCents;
        public long bankCents;

        /// <summary>Whether a name typed by an admin is this account's username or its finished character's full name.</summary>
        public static bool IsCalled(string username, CharacterRecord character, string name)
        {
            return string.Equals(username, name, StringComparison.OrdinalIgnoreCase)
                || character.finished && string.Equals(character.FullName, name, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Rules about ID cards that client and server share.</summary>
    public static class IdCardRules
    {
        /// <summary>The three poses for the photo at the town hall.</summary>
        public static readonly string[] Poses = { "Straight", "Three-quarter", "Chin up" };
    }
}
