using System;
using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Kitchen;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>
    /// The safe in a home. Somebody who already got in can try to find its numbers: six in a row, each on a hand that turns at another speed, with a very
    /// narrow right place, and two mistakes lock it until tomorrow. It hardly ever works, and then only a part of what is in it goes along.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private const float SafeGood = 0.16f;
        private const float SafeBest = 0.06f;
        private const float SlowestTurn = 1.4f;

        private sealed class SafeTry
        {
            public long piece;
            public int number;
            public int wrong;
            public double started = -1d;

            /// <summary>Seconds until the hand is on the right place.</summary>
            public double turn;
            public int bar;
        }

        private readonly Dictionary<long, SafeTry> safes = new Dictionary<long, SafeTry>();

        private CrimeRules SafeRules => life.config.crime;

        private bool MayCrack(LifePlayer player, HomePiece p, FurnitureDesign d)
        {
            Raid raid = raids.Count > 0 && d.kind == "safe" && p.number >= HomeBook.First && !HomeAt(p.number).Lives(player.owner) && AnyoneOnline(HomeAt(p.number)) ? RaidOf(player, p.number) : null;
            return raid != null && raid.safe != p.id;
        }

        private static string SafeWait(HomePiece p)
        {
            return "safe:" + p.id;
        }

        private void AddSafeMenu()
        {
            life.AddMenu("safe", WhyNoCrack, SafePage, (p, a, act, t) => SafeAct(p, a, act));
        }

        private string WhyNoCrack(LifePlayer player, string arg)
        {
            HomePiece p = PieceIn(player, arg);
            FurnitureDesign d = FurnitureBook.Of(p?.item);
            if (d == null || !Near(player, p) || !MayCrack(player, p, d))
            {
                return "There is nothing to open.";
            }
            return life.Blocked(player.client);
        }

        private SafeTry TryOf(LifePlayer player, HomePiece p)
        {
            if (!safes.TryGetValue(player.owner, out SafeTry t) || t.piece != p.id)
            {
                safes[player.owner] = t = new SafeTry { piece = p.id };
            }
            return t;
        }

        private MenuPage SafePage(LifePlayer player, string arg)
        {
            HomePiece p = PieceIn(player, arg);
            SafeTry t = TryOf(player, p);
            MenuPage page = new MenuPage { title = "The lock of the safe" };
            int wait = life.Crime.WaitMinutes(SafeWait(p));
            if (wait > 0)
            {
                page.text = "The lock is blocked for another " + Mathf.CeilToInt(wait / 60f) + " hours.";
                return page;
            }
            page.text = "Number " + (t.number + 1) + " of " + SafeRules.safe_numbers + ". Mistakes: " + t.wrong + " of " + SafeRules.safe_mistakes + ".";
            if (t.started < 0d)
            {
                return page.Button("Turn the dial and listen", "turn");
            }
            page.text += " Stop in the green part.";
            page.bar = (float)t.turn * 2f;
            page.barGood = SafeGood;
            page.barBest = SafeBest;
            page.barId = t.bar;
            return page.Button("Stop!", "stop " + t.bar);
        }

        private string SafeAct(LifePlayer player, string arg, string act)
        {
            HomePiece p = PieceIn(player, arg);
            SafeTry t = TryOf(player, p);
            if (life.Crime.WaitMinutes(SafeWait(p)) > 0)
            {
                return "The lock is blocked.";
            }
            if (act == "turn" && t.started < 0d)
            {
                t.started = life.Clock();
                t.turn = SlowestTurn + life.random.NextDouble() * Math.Max(0f, SafeRules.safe_number_seconds * 0.5f - SlowestTurn);
                t.bar = nextBar++;
                life.Act(player);
                return null;
            }
            if (NumberAfter(act, "stop") != t.bar || t.started < 0d)
            {
                return null;
            }
            double late = life.Clock() - t.started - t.turn;
            t.started = -1d;
            if (Recipes.Points(late, SafeBest, SafeGood) > 1)
            {
                t.number++;
                return t.number < SafeRules.safe_numbers ? "A soft click." : Cracked(player, p);
            }
            t.wrong++;
            if (t.wrong < SafeRules.safe_mistakes)
            {
                return "Nothing. That was not it.";
            }
            safes.Remove(player.owner);
            Home h = HomeAt(p.number);
            LifeChange change = new LifeChange();
            life.Crime.SetWait(SafeWait(p), SafeRules.safe_wait_hours * 60f, change);
            Say(change, h.Head, h.number, "burglary_tried", 0, "Somebody tried to open the safe at " + h.Address + ". It is still shut.");
            life.Store(change);
            life.BurglaryCrime(h.number, player, h.Head, h.Address + ", the safe, tried", true);
            life.GoTo(string.Empty);
            return "The lock blocks, and an alarm goes off! Run!";
        }

        private string Cracked(LifePlayer player, HomePiece p)
        {
            safes.Remove(player.owner);
            Raid raid = RaidOf(player, p.number);
            int things = 0;
            for (int i = 0; i < p.things.Length; i++)
            {
                things += p.things[i] != null ? p.things[i].amount : 0;
            }
            raid.safe = p.id;
            raid.safeLeft = Mathf.CeilToInt(things * SafeRules.safe_percent * 0.01f);
            LifeChange change = new LifeChange();
            life.Crime.SetWait(SafeWait(p), SafeRules.safe_wait_hours * 60f, change);
            life.Store(change);
            LifeWorld.Log("Burglary: account " + player.owner + " opened the safe of home " + p.number + ".");
            life.GoTo("piece:" + p.id);
            return "The door of the safe swings open!";
        }
    }
}
