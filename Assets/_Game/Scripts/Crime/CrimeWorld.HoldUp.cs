using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Town;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// Holding somebody up. A weapon that points at a player tells them; whether they put their hands up, run or fight is up to them. Then the robber gets the
    /// cash they carry and one thing out of their pockets, never more, and after that they are left alone for a while.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private const float KnifeMetres = 2.6f;
        private const float RobMetres = 3f;
        private const double AgainSeconds = 9d;

        partial void HoldUpSecond()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer robber = life.Players[i];
                string held = robber.duty == Jobs.Police ? null : life.Held(robber)?.id;
                if (!Weapons.Threatens(held) || life.Blocked(robber.client) != null || life.IsNewHere(robber.owner))
                {
                    continue;
                }
                LifePlayer victim = life.Player(life.PersonAimedAt(robber.client, Weapons.IsGun(held) ? Rules.holdup_metres : KnifeMetres));
                if (victim == null || life.Collapsed(victim.client) || victim.tied || victim.cuffed)
                {
                    continue;
                }
                Fighter f = victim.fighter;
                f.heldUpBy = robber.client;
                f.heldUpUntil = life.Clock() + 4d;
                if (life.Clock() < f.heldUpToldAt + AgainSeconds)
                {
                    continue;
                }
                f.heldUpToldAt = life.Clock();
                string no = WhyNot(robber, victim.owner);
                if (no != null)
                {
                    life.Tell(robber.client, no);
                    continue;
                }
                life.Tell(victim.client, "Somebody points a " + (Weapons.IsGun(held) ? "gun" : "knife") + " at you! Put your hands up, run or fight.");
                life.Tell(robber.client, "They see your weapon. With their hands up you can rob them: open the menu for people.");
            }
        }

        /// <summary>Somebody who does not resist: tied or on the ground, or with their hands up in front of a weapon.</summary>
        private bool Yields(LifePlayer player, LifePlayer near)
        {
            return near.tied || near.downUntil > life.Clock() || near.handsUp && Weapons.Threatens(life.Held(player)?.id);
        }

        /// <summary>The person a row is about, when they are still close.</summary>
        private LifePlayer Close(LifePlayer player, string owner, float metres)
        {
            LifePlayer other = long.TryParse(owner, out long id) ? life.Player(life.ClientOf(id)) : null;
            Vector3? a = life.Where(player.client);
            Vector3? b = other != null && other != player ? life.Where(other.client) : null;
            return a.HasValue && b.HasValue && (a.Value - b.Value).sqrMagnitude < metres * metres ? other : null;
        }

        partial void RobRows(LifePlayer player, LifePlayer near, MenuPage page)
        {
            if (player.duty.Length == 0 && !near.cuffed && Yields(player, near))
            {
                page.Button("Rob them: their cash and one thing", "crime rob " + near.owner, true);
            }
        }

        private string Rob(LifePlayer player, string owner)
        {
            LifePlayer victim = Close(player, owner, RobMetres);
            if (victim == null)
            {
                return "They are too far away.";
            }
            if (player.duty.Length > 0)
            {
                return "Not while you are at work.";
            }
            string no = WhyNot(player, victim.owner);
            if (no != null)
            {
                return no;
            }
            if (victim.cuffed || life.Collapsed(victim.client) || !Yields(player, victim))
            {
                return "They have to put their hands up first.";
            }
            Attacks(player);
            life.Act(player);
            LifeChange change = new LifeChange();
            long cash = CashOf(victim);
            bool poor = life.WealthOf(victim) < Rules.poor_below_cents;
            cash = poor ? (long)Math.Round(cash * (double)Rules.poor_percent / 100d) : cash;
            if (cash > 0 && !StolenCash(life.WalletOf(victim.client), MoneyKind.Cash, player, cash, "Robbery", change))
            {
                cash = 0;
            }
            string item = poor ? null : OneThing(player, victim, change);
            Protect(victim.owner, change);
            life.Items.Done(victim.owner, change);
            life.Items.Changed(player.owner);
            string loot = cash > 0 && item != null ? Money.Format(cash) + " and " + item : cash > 0 ? Money.Format(cash) : item ?? "nothing";
            life.WriteCrime("robbery", life.Where(victim.client), player.owner, victim.owner, loot);
            life.Tell(victim.client, "You were robbed: " + loot + " is gone. Call 112. Nobody can do you anything for the next minutes.");
            life.GoTo(string.Empty);
            return loot == "nothing" ? "They have nothing on them." : "You took " + loot + ". Get away!";
        }

        /// <summary>One thing out of a pocket, picked by chance. Of an officer at work it is the gun; the other gear stays with the police.</summary>
        private string OneThing(LifePlayer player, LifePlayer victim, LifeChange change)
        {
            Pack theirs = life.Items.PackOf(victim.owner);
            Pack mine = life.Items.PackOf(player.owner);
            List<int> full = new List<int>();
            for (int i = 0; i < Pack.Most; i++)
            {
                ItemDef def = Items.Find(theirs.ItemAt(i));
                if (def == null || theirs.CountAt(i) <= 0)
                {
                    continue;
                }
                if (def.id == Items.Pistol)
                {
                    if (mine.Room(Items.Find(Items.DockPistol)) < 1)
                    {
                        continue;
                    }
                    int rounds = theirs.MarkAt(i);
                    theirs.TakeFrom(i, 1, change);
                    mine.Put(Items.Find(Items.DockPistol), 1, change, rounds);
                    return "the gun of an officer";
                }
                if (!def.police && mine.Room(def) >= 1)
                {
                    full.Add(i);
                }
            }
            if (full.Count == 0)
            {
                return null;
            }
            int slot = full[life.random.Next(full.Count)];
            ItemDef one = Items.Find(theirs.ItemAt(slot));
            int mark = theirs.MarkAt(slot);
            theirs.TakeFrom(slot, 1, change);
            mine.Put(one, 1, change, mark);
            return ItemService.Amount(one.id, 1);
        }

        // ---------------------------------------------------------------- people of the town

        private void CitizenRow(LifePlayer player, MenuPage page)
        {
            if (player.duty.Length == 0 && Weapons.Threatens(life.Held(player)?.id) && life.Town.HeldUpBy(player.client, Rules.holdup_metres) != null)
            {
                page.Button("Take the money of the person with their hands up", "crime citizen", true);
            }
        }

        private string RobCitizen(LifePlayer player)
        {
            TownAgent agent = life.Town.HeldUpBy(player.client, Rules.holdup_metres);
            string no = WhyNot(player, 0);
            if (agent == null || no != null || player.duty.Length > 0)
            {
                return no ?? "Point a weapon at somebody first.";
            }
            Vector3 at = agent.now.at;
            life.Act(player);
            life.Town.RunsOff(agent, player);
            life.GoTo(string.Empty);
            LifeChange change = new LifeChange();
            string wait = "citizen:" + player.owner;
            long cents = WaitMinutes(wait) > 0 ? 0 : Between(Rules.citizen_least_cents, Rules.citizen_most_cents);
            if (cents > 0 && StolenCash(WalletAccounts.External, MoneyKind.Cash, player, cents, "Robbery", change))
            {
                Wait(wait, Rules.citizen_wait_minutes, change);
                life.Store(change);
            }
            life.WriteCrime("robbery", at, player.owner, 0, "somebody of the town, " + Money.Format(cents));
            return cents > 0 ? "They give you " + Money.Format(cents) + " and run." : "Their pockets are empty. People here heard about you.";
        }

        private long Between(long least, long most)
        {
            return least + (long)(life.random.NextDouble() * Math.Max(0, most - least));
        }

        /// <summary>A line in the corner of the screen about what somebody does or what is done to them.</summary>
        public void FillTask(LifePlayer player, TaskView view)
        {
            string text = player.tied ? "Your hands are tied. Keep pressing the key for punching to work the rope loose. It gives way by itself after " + Mathf.CeilToInt(TiedMinutes(player.owner)) + " minutes at most." : JobText(player) ?? HeistText(player);
            if (!string.IsNullOrEmpty(text))
            {
                view.text += (view.text.Length > 0 ? "\n" : string.Empty) + text;
            }
        }
    }
}
