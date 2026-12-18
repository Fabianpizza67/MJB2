using System;

namespace CityGame.Economy
{
    /// <summary>
    /// Server-side money store. Only the server ever talks to it; clients just see their own numbers.
    /// Accounts are string ids, see <see cref="WalletAccounts"/>.
    /// The special account <see cref="WalletAccounts.External"/> is the world outside the game economy
    /// (importers, card companies, NPC customers): it never runs out and never stores anything.
    /// Host mode uses the in-memory TestWalletService, the dedicated server the database-backed DbWalletService.
    /// </summary>
    public interface IWalletService
    {
        /// <summary>Raised with the account id after its balance changed.</summary>
        event Action<string> Changed;

        /// <summary>Raised after every move that happened, also bundled ones (the bank history listens).</summary>
        event Action<MoneyMove> Moved;

        /// <summary>Creates the account with these balances if it does not exist yet. True when it was created.</summary>
        bool Open(string account, long cashCents, long bankCents);

        long GetCash(string account);

        long GetBank(string account);

        /// <summary>
        /// Moves money in one step: all or nothing. Fails for amounts of 0 or less, unknown accounts,
        /// the same account and kind on both sides, or when the source does not have enough.
        /// </summary>
        bool TryTransfer(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason);

        /// <summary>
        /// Like <see cref="TryTransfer"/>, but the move is not stored on its own: it is handed to <paramref name="bundle"/>,
        /// which must store it together with another change in one unit (a fee and what it pays for). Only call it when
        /// that change is already known to be valid, and store both in the same frame.
        /// </summary>
        bool TryTransferBundled(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason, Action<MoneyMove> bundle);

        /// <summary>Adds new cash to an account (from outside the economy). Fails for amounts of 0 or less.</summary>
        bool AddCash(string account, long amountCents, string reason);
    }

    /// <summary>A money move that happened in memory and still has to be stored (see TryTransferBundled).</summary>
    public sealed class MoneyMove
    {
        public string from;
        public MoneyKind fromKind;
        public string to;
        public MoneyKind toKind;
        public long amountCents;
        public string reason;
    }
}
