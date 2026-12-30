using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// The vault of the bank. A few people, a heavy drill and some minutes, while the whole police force is on its way. What is in it belongs to the bank: the
    /// accounts of players are never touched. The drill gets stuck now and then, and somebody has to stand next to it.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        public const string VaultWait = "vault";
        private const float VaultMetres = 2.8f;
        private const float TeamMetres = 16f;
        private const double OpenSeconds = 120d;

        private sealed class Heist
        {
            public LifePlayer starter;
            public float drilled;
            public bool stuck;

            /// <summary>Below zero: still shut.</summary>
            public double openUntil = -1d;
            public long share;
            public readonly List<long> team = new List<long>();
            public readonly List<long> paid = new List<long>();
        }

        private Heist heist;

        /// <summary>In front of the round door behind the counter. Null when the map has no bank.</summary>
        public static Vector3? VaultPlace()
        {
            IslandBuilding bank = IslandData.Current.Find("bank");
            return bank?.World(new Vector3(-bank.width * 0.5f + 1.7f, 0.05f, -bank.depth + 1.2f));
        }

        private bool AtVault(LifePlayer player, float metres)
        {
            Vector3? vault = VaultPlace();
            Vector3? at = life.Where(player.client);
            return vault.HasValue && at.HasValue && (vault.Value - at.Value).sqrMagnitude < metres * metres;
        }

        private bool InTeam(LifePlayer player)
        {
            return player.duty.Length == 0 && !life.IsNewHere(player.owner) && life.Blocked(player.client) == null && AtVault(player, TeamMetres);
        }

        private int TeamNow()
        {
            int n = 0;
            for (int i = 0; i < life.Players.Count; i++)
            {
                n += InTeam(life.Players[i]) ? 1 : 0;
            }
            return n;
        }

        private void HeistRows(LifePlayer player, MenuPage page)
        {
            if (player.duty.Length > 0 || !AtVault(player, VaultMetres))
            {
                return;
            }
            if (heist == null)
            {
                page.Line("The vault of the bank. It takes a heavy drill, " + Rules.heist_team + " people and a few minutes.");
                if (life.Items.Has(player.owner, Items.Drill))
                {
                    page.Button("Put the drill on the vault", "crime drill", true);
                }
            }
            else if (heist.openUntil >= 0d)
            {
                page.Button("Fill your bag", "crime vault", true);
            }
            else if (heist.stuck)
            {
                page.Button("Get the drill going again", "crime unjam", true);
            }
        }

        private string StartHeist(LifePlayer player)
        {
            if (heist != null || player.duty.Length > 0 || !AtVault(player, VaultMetres))
            {
                return "Not now.";
            }
            string no = WhyNot(player, 0);
            if (no != null)
            {
                return no;
            }
            if (!life.Items.Has(player.owner, Items.Drill))
            {
                return "Without a heavy drill this door stays shut.";
            }
            int wait = WaitMinutes(VaultWait);
            if (wait > 0)
            {
                return "The vault is empty since the last time. It is filled again in about " + Mathf.CeilToInt(wait / 60f) + " hours.";
            }
            if (TeamNow() < Rules.heist_team)
            {
                return "You need at least " + Rules.heist_team + " people in the bank for this.";
            }
            heist = new Heist { starter = player };
            LifeChange change = new LifeChange();
            Wait(VaultWait, Rules.heist_wait_hours * 60f, change);
            life.Store(change);
            life.AlertPolice("Silent alarm at the bank! Somebody is drilling the vault. All cars!");
            Gather();
            life.GoTo(string.Empty);
            return "The drill bites. Keep it going for " + Mathf.CeilToInt(Rules.heist_drill_seconds / 60f) + " minutes. The alarm has gone off without a sound.";
        }

        /// <summary>Whoever is in the bank now belongs to it, and the police hears about every one of them.</summary>
        private void Gather()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if (InTeam(p) && AtVault(p, TeamMetres * 0.6f) && !heist.team.Contains(p.owner))
                {
                    heist.team.Add(p.owner);
                    life.WriteCrime("bank_robbery", life.Where(p.client), p.owner, 0, "at the vault");
                    life.Town.Alarm("bank_robbery", life.Where(p.client) ?? Vector3.zero, p);
                    life.Notify(p.owner, LifeView.Task);
                }
            }
        }

        private void TellTeam(string text)
        {
            for (int i = 0; i < heist.team.Count; i++)
            {
                life.TellOwner(heist.team[i], text);
                life.Notify(heist.team[i], LifeView.Task);
            }
        }

        private void EndHeist(string text)
        {
            Heist over = heist;
            TellTeam(text);
            heist = null;
            for (int i = 0; i < over.team.Count; i++)
            {
                life.Notify(over.team[i], LifeView.Task);
            }
        }

        private void HeistSecond()
        {
            if (heist == null)
            {
                return;
            }
            if (heist.openUntil >= 0d)
            {
                if (life.Clock() > heist.openUntil || heist.paid.Count >= heist.team.Count)
                {
                    EndHeist("The vault falls shut again. Time to go!");
                }
                return;
            }
            LifePlayer starter = heist.starter;
            if (life.Player(starter.client) != starter || !AtVault(starter, TeamMetres) || !life.Items.Has(starter.owner, Items.Drill) || TeamNow() == 0)
            {
                EndHeist("Whoever has the drill is gone. The vault stays shut.");
                return;
            }
            Gather();
            if (heist.stuck)
            {
                return;
            }
            heist.drilled += 1f;
            if (heist.drilled < Rules.heist_drill_seconds)
            {
                if (life.random.NextDouble() * 1000d < Rules.heist_jam_percent)
                {
                    heist.stuck = true;
                    TellTeam("The drill is stuck! Somebody has to get it going again, next to the vault.");
                }
                else if ((int)heist.drilled % 15 == 0)
                {
                    TellTeam(null);
                }
                return;
            }
            OpenVault(starter);
        }

        private void OpenVault(LifePlayer starter)
        {
            LifeChange change = new LifeChange();
            life.Items.PackOf(starter.owner).Take(Items.Drill, 1, change);
            life.Items.Done(starter.owner, change);
            heist.openUntil = life.Clock() + OpenSeconds;
            heist.share = Between(Rules.heist_least_cents, Rules.heist_most_cents) / Math.Max(1, heist.team.Count);
            LifeWorld.Log("Crime: the vault of the bank is open, " + heist.team.Count + " people, " + heist.share + " cents each.");
            TellTeam("The vault is open! The drill is worn out. Fill your bag and get out.");
        }

        private string Unjam(LifePlayer player)
        {
            if (heist == null || !heist.stuck || !AtVault(player, VaultMetres) || player.duty.Length > 0)
            {
                return "Not now.";
            }
            life.Act(player);
            heist.stuck = false;
            life.GoTo(string.Empty);
            TellTeam("The drill runs again.");
            return null;
        }

        private string TakeShare(LifePlayer player)
        {
            if (heist == null || heist.openUntil < 0d || !AtVault(player, VaultMetres) || !heist.team.Contains(player.owner) || player.duty.Length > 0)
            {
                return "Not now.";
            }
            if (heist.paid.Contains(player.owner))
            {
                return "Your bag is full. Go!";
            }
            LifeChange change = new LifeChange();
            if (!StolenCash(WalletAccounts.External, MoneyKind.Cash, player, heist.share, "The vault of the bank", change))
            {
                return "Not now.";
            }
            heist.paid.Add(player.owner);
            life.Store(change);
            life.Act(player);
            life.GoTo(string.Empty);
            life.WriteCrime("bank_robbery", life.Where(player.client), player.owner, 0, Money.Format(heist.share));
            return "You have " + Money.Format(heist.share) + " in your bag. The police know the numbers of these notes. Run!";
        }

        private string HeistText(LifePlayer player)
        {
            if (heist == null || !heist.team.Contains(player.owner))
            {
                return null;
            }
            return heist.openUntil >= 0d ? "The vault is open. Fill your bag!" : heist.stuck ? "The drill is stuck! Go to the vault." : "The drill is at " + Mathf.FloorToInt(100f * heist.drilled / Rules.heist_drill_seconds) + "%. Keep the police out.";
        }
    }
}
