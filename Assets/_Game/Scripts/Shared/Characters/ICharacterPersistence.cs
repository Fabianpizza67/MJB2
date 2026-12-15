using CityGame.Economy;

namespace CityGame.Characters
{
    /// <summary>
    /// One change to a character with everything that belongs to it. The online server stores it as a single unit
    /// (CharacterJob): fee or starting money, the new character row, the name history line and the ID card change
    /// are all stored, or none of them.
    /// </summary>
    public sealed class CharacterChange
    {
        /// <summary>The full character after the change (null = the row does not change).</summary>
        public CharacterRecord state;

        /// <summary>A fee or the starting money, already moved in memory with TryTransferBundled.</summary>
        public MoneyMove money;

        public bool startingGrant;
        public NameHistoryEntry history;
        public IdCardRecord newCard;
        public bool cardLost;

        /// <summary>The current card no longer matches the character (new name or gender) and stops being valid.</summary>
        public bool invalidateCard;
        public bool delete;
    }

    /// <summary>
    /// Where the server keeps characters. Null in development host mode (nothing is saved there); the online server
    /// (database or -nodb) provides one that queues each change for the store in the current frame.
    /// </summary>
    public interface ICharacterPersistence
    {
        void Store(long accountId, CharacterChange change);
    }
}
