using System;

namespace CityGame.Economy
{
    /// <summary>
    /// Server-side money store. Only the server ever talks to it; clients just see their own numbers.
    /// Accounts are string ids (players: "player:&lt;clientId&gt;", shops: "shop:&lt;name&gt;").
    /// The special account <see cref="Wallets.External"/> is the world outside the game economy
    /// (importers, card companies, NPC customers): it never runs out and never stores anything.
    /// A database-backed implementation can replace <see cref="TestWalletService"/> later.
    /// </summary>
    public interface IWalletService
    {
        /// <summary>Raised with the account id after its balance changed.</summary>
        event Action<string> Changed;

        /// <summary>Creates the account with these balances if it does not exist yet. True when it was created.</summary>
        bool Open(string account, long cashCents, long bankCents);

        long GetCash(string account);

        long GetBank(string account);

        /// <summary>
        /// Moves money in one step: all or nothing. Fails for amounts of 0 or less, unknown accounts,
        /// the same account and kind on both sides, or when the source does not have enough.
        /// </summary>
        bool TryTransfer(string from, MoneyKind fromKind, string to, MoneyKind toKind, long amountCents, string reason);

        /// <summary>Adds new cash to an account (from outside the economy). Fails for amounts of 0 or less.</summary>
        bool AddCash(string account, long amountCents, string reason);
    }
}
