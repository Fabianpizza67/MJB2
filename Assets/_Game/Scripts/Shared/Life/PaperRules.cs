using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Contracts between players: the "papers" block of life.config.json.</summary>
    [Serializable]
    public sealed class PaperRules
    {
        /// <summary>Contracts that one player can be writing at the same time, or that wait for a signature.</summary>
        public int most_drafts = 10;
        public int most_letters = 2000;
        public int most_signers = 4;

        /// <summary>For another paper copy from the archive in the town hall.</summary>
        public int archive_fee_cents = 1500;

        /// <summary>A contract that not everybody signed becomes a draft again after this many days.</summary>
        public float open_days = 7f;

        public void Limit()
        {
            most_drafts = Mathf.Clamp(most_drafts, 1, 100);
            most_letters = Mathf.Clamp(most_letters, 200, 4000);
            most_signers = Mathf.Clamp(most_signers, 2, 6);
            archive_fee_cents = Mathf.Clamp(archive_fee_cents, 0, 1000000);
            open_days = Mathf.Clamp(open_days, 0.01f, 365f);
        }
    }
}
