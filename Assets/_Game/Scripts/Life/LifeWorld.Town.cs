using System;
using System.Collections.Generic;
using CityGame.Town;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What the people and the police of the town may do with the law: only through the same fines, records and cells as everybody.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>People, traffic and police that the computer plays.</summary>
        public TownWorld Town { get; private set; }

        public string OffenceTitle(string id)
        {
            return OffenceName(id);
        }

        public long OffenceCents(string id)
        {
            OffenceEntry offence = config.Offence(id);
            return offence != null ? offence.cents : 0;
        }

        /// <summary>The first hour of playing: warnings only.</summary>
        public bool IsNewHere(long owner)
        {
            return IsNew(owner);
        }

        public bool NeedsDrivingLicence(long owner)
        {
            return !Cars.HasLicence(owner);
        }

        public void TownRadio(string text)
        {
            AlertPolice(text);
        }

        public void TownCrime(string kind, Vector3 at, long actor, string detail)
        {
            WriteCrime(kind, at, actor, 0, detail);
        }

        /// <summary>Caught by the police of the town: a line in the file for what is serious, and a cell for a few minutes.</summary>
        public void TownArrest(LifePlayer player, List<string> offences, string reason, float minutes, string officer)
        {
            for (int i = 0; i < offences.Count; i++)
            {
                OffenceEntry offence = config.Offence(offences[i]);
                if (offence != null && offence.serious)
                {
                    AddRecord(player.owner, offence.id, "arrested", officer);
                }
            }
            Tell(player.client, "You are under arrest: " + reason + ".");
            AlertPolice(NameOf(player.owner) + " was arrested by the town police: " + reason + ".");
            Detain(player.owner, reason, minutes, officer, false);
        }

        /// <summary>A stroke, a shock or a shot of a player that hits nobody who plays: maybe somebody of the town. True when it did.</summary>
        private bool HitTown(LifePlayer player, float range, string cause)
        {
            TownAgent target = Town != null ? Town.AimedAt(player.client, range) : null;
            if (target == null)
            {
                return false;
            }
            Town.Struck(target, player, cause, 0f, false);
            return true;
        }
    }
}
