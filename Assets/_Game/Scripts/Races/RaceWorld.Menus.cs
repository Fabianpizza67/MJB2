using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Races
{
    /// <summary>The app Races and the desk of the race office: the race of now, betting, records, the pit crew. Organising is only done at the desk.</summary>
    public sealed partial class RaceWorld
    {
        private static readonly int[] LapChoices = { 1, 3, 5, 10 };
        private static readonly int[] FeeChoices = { 0, 10, 25, 50, 100, 250, 500 };
        private static readonly int[] BetChoices = { 5, 10, 25, 50, 100 };

        private void AddMenus()
        {
            life.AddMenu("races", null, Page, (p, a, act, t) => Act(p, act, "races"));
            life.AddMenu("raceoffice", AtOffice, Page, (p, a, act, t) => Act(p, act, "raceoffice"));
        }

        private string AtOffice(LifePlayer player, string arg)
        {
            Vector3? at = life.Where(player.client);
            Vector3 desk = RacePlaces.Desk;
            return !at.HasValue || new Vector2(at.Value.x - desk.x, at.Value.z - desk.z).magnitude > RacePlaces.DeskReach ? "Walk up to the race office first." : life.Blocked(player.client);
        }

        private MenuPage Page(LifePlayer player, string arg)
        {
            switch (arg)
            {
                case "records": return RecordsPage();
                case "pit": return PitPage(player);
                case "drag":
                    return new MenuPage { title = "Drag strip", text = "Stand still just before the line in one of the two lanes. After two seconds the amber lights count down; drive on green. Two cars side by side race each other. Over the line too early gives no time." }
                        .Button("Back", "go");
            }
            if (arg.StartsWith("bet", StringComparison.Ordinal) && Current != null && long.TryParse(arg.Substring(3), NumberStyles.None, CultureInfo.InvariantCulture, out long on) && DriverOf(on) != null)
            {
                return BetPage(player, on);
            }
            if (arg.StartsWith("new", StringComparison.Ordinal))
            {
                return NewPage(arg);
            }
            return MainPage(player);
        }

        private MenuPage MainPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Races", text = "The circuit of " + (TrackLine.Length / 1000f).ToString("0.0", CultureInfo.InvariantCulture) + " km and the drag strip are always open. Every lap is timed." };
            Race race = Current;
            if (race == null)
            {
                page.Line("There is no organised race now.");
                for (int i = 0; i < results.Count; i++)
                {
                    page.Line((i == 0 ? "Last race:  " : string.Empty) + results[i]);
                }
                page.Button("Organise a race (at the race office)", "go new");
            }
            else
            {
                AddRace(page, player, race);
            }
            page.Button("Records", "go records");
            page.Button("Pit stop", "go pit");
            page.Button("How the drag strip works", "go drag");
            return page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
        }

        private void AddRace(MenuPage page, LifePlayer player, Race race)
        {
            string stage = race.stage == RaceStage.SignUp ? "sign up closes in " + Mathf.Max(0, Mathf.CeilToInt((float)(race.until - life.Clock()))) + " s" : race.stage == RaceStage.Running ? "running" : "about to start";
            page.Line("Race of " + race.laps + " lap(s), entry fee " + Money.Format(race.fee) + ": " + stage + ".");
            page.Line("Prizes " + Money.Format(Sum(race.id, RaceStake.Fee)) + ", bets " + Money.Format(Sum(race.id, RaceStake.Bet)) + ".");
            RaceStake bet = null;
            for (int i = 0; i < stakes.Count; i++)
            {
                bet = stakes[i].race == race.id && stakes[i].owner == player.owner && stakes[i].kind == RaceStake.Bet ? stakes[i] : bet;
            }
            bool open = race.stage <= RaceStage.Grid;
            bool drives = DriverOf(player.owner) != null;
            for (int i = 0; i < race.drivers.Count; i++)
            {
                RaceDriver d = race.drivers[i];
                string name = NameOf(d.owner) + (d.Finished ? "   " + RaceText.Time(d.time) : race.stage == RaceStage.Running ? "   lap " + Mathf.Min(d.laps + 1, race.laps) + (d.gaveUp ? ", gave up" : string.Empty) : string.Empty);
                if (open && !drives && bet == null)
                {
                    page.Button("Bet on " + name + "   (bets " + Money.Format(Sum(race.id, RaceStake.Bet, d.owner)) + ")", "go bet" + d.owner);
                }
                else
                {
                    page.Line(i + 1 + ".  " + name);
                }
            }
            if (bet != null)
            {
                page.Line("You bet " + Money.Format(bet.cents) + " on " + NameOf(bet.on) + ".");
                if (open)
                {
                    page.Button("Take my bet back", "unbet");
                }
            }
            if (race.stage == RaceStage.SignUp && !drives)
            {
                page.Button("Sign up as a driver   " + Money.Format(race.fee), "join " + race.id + " " + race.fee, race.fee > 0);
            }
            if (race.stage == RaceStage.SignUp && race.organiser == player.owner)
            {
                page.Button("Start now", "start", true);
            }
            if (drives && !DriverOf(player.owner).Finished && !DriverOf(player.owner).gaveUp)
            {
                page.Button(HasStarted(race) ? "Give up (the entry fee stays in the pot)" : "Withdraw, with my fee back", "out", true);
            }
        }

        private MenuPage BetPage(LifePlayer player, long on)
        {
            MenuPage page = new MenuPage { title = "Bet on " + NameOf(on), text = "Everybody who has the winner right shares all bets. When nobody has, all bets go back. At most " + Money.Format(Rules.max_bet_cents) + "." };
            for (int i = 0; i < BetChoices.Length; i++)
            {
                if (BetChoices[i] * 100 <= Rules.max_bet_cents)
                {
                    page.Button("Bet " + Money.Format(BetChoices[i] * 100), "bet " + Current.id + " " + on + " " + BetChoices[i] * 100, true);
                }
            }
            return page.Button("Back", "go");
        }

        private MenuPage NewPage(string arg)
        {
            MenuPage page = new MenuPage { title = "Organise a race", text = "The entry fees are the prizes. You drive as well. At least two drivers, otherwise everybody gets the money back. Who leaves after the start does not." };
            if (arg == "new")
            {
                for (int i = 0; i < LapChoices.Length; i++)
                {
                    page.Button(LapChoices[i] + (LapChoices[i] == 1 ? " lap" : " laps"), "go new" + LapChoices[i]);
                }
                return page.Button("Back", "go");
            }
            page.Line(arg.Substring(3) + " lap(s). What is the entry fee?");
            for (int i = 0; i < FeeChoices.Length; i++)
            {
                if (FeeChoices[i] * 100 <= Rules.max_fee_cents)
                {
                    page.Button(FeeChoices[i] == 0 ? "Free" : Money.Format(FeeChoices[i] * 100), "new " + arg.Substring(3) + " " + FeeChoices[i] * 100, FeeChoices[i] > 0);
                }
            }
            return page.Button("Back", "go new");
        }

        private MenuPage RecordsPage()
        {
            MenuPage page = new MenuPage { title = "Records", text = "The best time of everybody." };
            foreach (string board in new[] { LapBoard, DragBoard })
            {
                page.Line(board == LapBoard ? "Circuit, one lap" : "Drag strip, " + Mathf.RoundToInt(World.Coast.CoastData.Current.stripFinish - World.Coast.CoastData.Current.stripStart) + " m");
                List<RaceRecord> best = Best(board);
                for (int i = 0; i < best.Count && i < 10; i++)
                {
                    page.Line(i + 1 + ".  " + RaceText.Time(best[i].ms / 1000d) + "   " + NameOf(best[i].owner) + "   " + best[i].car);
                }
                if (best.Count == 0)
                {
                    page.Line("Nobody yet.");
                }
            }
            return page.Button("Back", "go");
        }

        private MenuPage PitPage(LifePlayer player)
        {
            PitOrder p = PitOf(player.owner);
            MenuPage page = new MenuPage { title = "Pit stop", text = "Choose what the crew does. Then stop in a pit box; drive off when you have enough. A repair costs the damage and " + Money.Format(Rules.pit_cents) + ", petrol the normal price." };
            page.Button("Repair: " + (p.repair ? "yes" : "no"), "repair");
            page.Button("Refuel or charge: " + (p.fuel ? "yes" : "no"), "fuel");
            return page.Button("Back", "go");
        }

        private string Act(LifePlayer player, string act, string here)
        {
            string[] parts = act.Split(' ');
            long a = parts.Length > 1 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long x) ? x : -1;
            long b = parts.Length > 2 && long.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out long y) ? y : -1;
            long c = parts.Length > 3 && long.TryParse(parts[3], NumberStyles.None, CultureInfo.InvariantCulture, out long z) ? z : -1;
            switch (parts[0])
            {
                case "with":
                    player.payCash = !player.payCash;
                    return null;
                case "go":
                    if (parts.Length > 1 && parts[1] == "new" && here == "races")
                    {
                        return "Organise a race at the desk of the race office, beside the pits.";
                    }
                    life.GoTo(parts.Length > 1 ? here + ":" + parts[1] : here);
                    return null;
                case "repair":
                    PitOf(player.owner).repair ^= true;
                    PitOf(player.owner).done = false;
                    return null;
                case "fuel":
                    PitOf(player.owner).fuel ^= true;
                    PitOf(player.owner).done = false;
                    return null;
                case "join": return Join(player, a, b);
                case "out": return Withdraw(player);
                case "unbet": return TakeBetBack(player);
                case "start": return StartNow(player);
                case "bet":
                    life.GoTo(here);
                    return Bet(player, a, b, c);
                case "new":
                    if (AtOffice(player, string.Empty) != null)
                    {
                        return "Walk up to the race office first.";
                    }
                    life.GoTo(here);
                    return Organise(player, (int)Math.Min(a, 100), b);
                default: return null;
            }
        }
    }
}
