using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Races.EditorTools
{
    /// <summary>Who gets the money when a race does not end as planned: leaving before and after the start, cancelling, and a server that stops or crashes.</summary>
    public static partial class SelfTestsRaces
    {
        private static void Refunds()
        {
            Track t = new Track();
            t.races.Organise(t.P(Ann), 3, 5000);
            t.Wait(190f);
            t.Clean("alone at the sign up");
            t = Begin(1, 5000, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
            t.races.Withdraw(t.P(Bob));
            Check(t.Bank(Bob) == Start && t.Bank(Cor) == Start && t.races.Current != null, "a driver who withdraws gets the fee back, and who bet on them the bet");
            t.races.Withdraw(t.P(Ann));
            t.Clean("everybody withdrew");
            t = Begin(1, 5000, false, false);
            t.races.StartNow(t.P(Ann));
            t.Put(Ann, 852f, -446f);
            t.Wait(70f);
            t.Clean("not enough on the grid");
            t = Begin(1, 5000);
            t.rig.life.Admin("t", "cancelrace", new List<string>());
            t.Clean("an admin cancels");
            t = Begin(1, 5000);
            t.races.Withdraw(t.P(Ann));
            Check(t.races.Current != null, "giving up during the race is not for free");
            t.races.Withdraw(t.P(Bob));
            t.Clean("nobody finishes");
        }

        private static void Disconnects()
        {
            Track t = Begin(1, 5000, true);
            t.rig.life.Leave(Cor);
            t.cars.Remove(Cor);
            Check(t.races.Current != null && t.Bank(Cor) == Start - 5000 && t.wallet.GetBank(RaceWorld.Pot) == 15000, "who disconnects after the start leaves the fee in the pot, the others race on");
            t.rig.Join(Cor);
            Check(t.races.Current.drivers.Count == 3 && t.races.Withdraw(t.P(Cor)).Contains("stays in the pot") && t.Bank(Cor) == Start - 5000, "coming back changes nothing");
            t.Laps(TrackLine.Length * 1.1f / 25f, (Ann, 30f), (Bob, 25f));
            Check(t.Bank(Ann) == Start - 5000 + 10500 && t.Bank(Bob) == Start - 5000 + 4500 && t.Bank(Cor) == Start - 5000, "and share the whole pot: " + t.Bank(Ann) + " " + t.Bank(Bob));
            t.Clean("one disconnected");
            t = Begin(1, 5000);
            t.rig.life.Leave(Bob);
            t.cars.Remove(Bob);
            Check(t.races.Current != null, "one of two is left and has to finish");
            t.Laps(TrackLine.Length * 1.1f / 30f, (Ann, 30f));
            Check(t.Bank(Ann) == Start + 5000 && t.Bank(Bob) == Start - 5000, "the only one who finishes gets the whole pot");
            t.Clean("one of two disconnected");

            // The winner is in, then the last one quits: that ends it.
            t = Begin(1, 5000);
            t.Laps(TrackLine.Length * 1.1f / 30f, (Ann, 30f), (Bob, 2f));
            t.rig.life.Leave(Bob);
            Check(t.races.Current == null && t.Bank(Ann) == Start + 5000 && t.Bank(Bob) == Start - 5000, "quitting behind the winner saves nothing");
            t.Clean("quit behind the winner");
            t = Begin(1, 5000);
            t.rig.life.Leave(Ann);
            t.rig.life.Leave(Bob);
            t.Clean("everybody disconnected, so nobody finished");

            // Before the start it is for free: at the sign up and while the lights are red.
            t = Begin(1, 5000, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
            t.rig.life.Leave(Bob);
            Check(t.Bank(Bob) == Start && t.Bank(Cor) == Start && t.races.Current != null, "leaving at the sign up gives the fee and the bets back");
            t.races.Withdraw(t.P(Ann));
            t.Clean("left at the sign up");
            foreach (bool quits in new[] { false, true })
            {
                t = Begin(1, 5000, false, false);
                t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
                t.races.StartNow(t.P(Ann));
                t.Put(Ann, 852f, -446f);
                t.Put(Bob, 845f, -450f);
                t.Wait(3f);
                Check(t.races.Current != null && t.races.Current.stage == RaceStage.Lights, "the lights are red");
                if (quits)
                {
                    t.races.Withdraw(t.P(Bob));
                }
                else
                {
                    t.rig.life.Leave(Bob);
                }
                t.Clean("left at the red lights");
            }

            // A bet on somebody who quits is a bet on somebody who lost: who had it right gets it all.
            foreach (bool quits in new[] { false, true })
            {
                t = Begin(1, 0, false, false);
                t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
                Grid(t);
                if (quits)
                {
                    t.races.Withdraw(t.P(Bob));
                }
                else
                {
                    t.rig.life.Leave(Bob);
                }
                t.cars.Remove(Bob);
                Check(t.Bank(Cor) == Start - 3000 && t.races.Stakes.Count == 1, "a bet on who quit stays in");
                t.Laps(TrackLine.Length * 1.1f / 30f, (Ann, 30f));
                Check(t.Bank(Cor) == Start, "nobody had the winner right, so it goes back like after any race");
                t.Clean("a bet on who quit");
            }

            // The server stops in the middle: that is not quitting, also not when somebody is in already.
            t = Begin(1, 5000);
            t.Laps(TrackLine.Length * 1.1f / 30f, (Ann, 30f), (Bob, 2f));
            Check(t.races.Current != null, "one is in, one is not");
            t.rig.life.LeaveAll();
            Check(t.Bank(Ann) == Start && t.Bank(Bob) == Start, "a server that stops gives everything back");
            t.Clean("the server stops");

            // Somebody who bet goes home; the bet still counts.
            t = Begin(1, 0, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 1, 4000);
            Grid(t);
            t.rig.life.Leave(Cor);
            t.Laps(TrackLine.Length * 1.1f / 25f, (Ann, 30f), (Bob, 25f));
            Check(t.Bank(Cor) == Start, "a bet is paid to somebody who is gone");
            t.Clean("who bet went home");
        }

        private static void Restart()
        {
            Track t = Begin(1, 5000, false, false);
            t.races.Bet(t.P(Cor), t.races.Current.id, 2, 3000);
            Check(t.wallet.GetBank(RaceWorld.Pot) == 13000, "in the pot before the crash");
            long race = t.races.Current.id;
            StoreReplay replay = new StoreReplay(t.rig);
            Check(replay.money.TryGetValue(RaceWorld.Pot, out long stored) && stored == 13000, "and the same is stored");
            RaceWorld next = new RaceWorld(t.rig.life, replay.data) { Drivers = into => { } };
            next.Second();
            next.Second();
            Check(t.Bank(Ann) == Start && t.Bank(Bob) == Start && t.Bank(Cor) == Start && t.wallet.GetBank(RaceWorld.Pot) == 0, "the next server gives it all back, once");
            Check(new StoreReplay(t.rig).Count(LifeTables.RaceStakes) == 0, "and forgets the stakes");
            next.Organise(t.P(Ann), 1, 0);
            Check(next.Current.id > race, "numbers of races are never used twice");
        }
    }
}
