using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Races
{
    public enum RaceStage
    {
        SignUp,
        Grid,
        Lights,
        Running
    }

    public sealed class RaceDriver
    {
        public long owner;
        public ulong client;

        /// <summary>The car they stood on the grid with; another car does not count.</summary>
        public long car;
        public int laps;
        public bool started;
        public bool early;
        public bool gaveUp;
        public double time = -1d;
        public long prize;

        public bool Finished => time >= 0d;
    }

    public sealed class Race
    {
        public long id;
        public long organiser;
        public int laps;
        public long fee;
        public RaceStage stage;
        public double until;
        public double greenAt;
        public double firstIn = -1d;
        public readonly List<RaceDriver> drivers = new List<RaceDriver>();
    }

    /// <summary>One organised race at a time: sign up and bet, line up on the grid, the lights, the laps, and who came first.</summary>
    public sealed partial class RaceWorld
    {
        private const double LightSeconds = 5d;
        private readonly List<string> results = new List<string>();

        public Race Current { get; private set; }

        /// <summary>0 off, 1-5 red, 6 green.</summary>
        public byte Lights { get; private set; }

        private RaceDriver DriverOf(long owner)
        {
            return Current?.drivers.Find(d => d.owner == owner);
        }

        public string Organise(LifePlayer player, int laps, long fee)
        {
            if (Current != null)
            {
                return "There is already a race. Wait until it is over.";
            }
            if (laps < 1 || laps > 10 || fee < 0 || fee > Rules.max_fee_cents)
            {
                return "From 1 to 10 laps, with an entry fee up to " + Money.Format(Rules.max_fee_cents) + ".";
            }
            Current = new Race { id = nextRace++, organiser = player.owner, laps = laps, fee = fee, stage = RaceStage.SignUp, until = life.Clock() + Rules.signup_seconds };
            string no = Join(player, Current.id, fee);
            if (no != null && DriverOf(player.owner) == null)
            {
                Current = null;
                return no;
            }
            TellTrack("A race of " + laps + " lap(s) starts soon. Entry fee " + Money.Format(fee) + ". Sign up or bet at the race office or with the app Races.");
            LifeWorld.Log(life.Person(player.owner).username + " organises race " + Current.id + " (" + laps + " laps, " + fee + " cents).");
            return "Your race is open. It begins in " + Rules.signup_seconds / 60 + " minutes, or when you start it.";
        }

        private bool AtTrack(ulong client)
        {
            Vector3? at = life.Where(client);
            return at.HasValue && TrackLine.Near(at.Value);
        }

        public string Join(LifePlayer player, long race, long seenFee)
        {
            if (Current == null || Current.id != race || Current.stage != RaceStage.SignUp)
            {
                return "You are too late to sign up.";
            }
            if (Current.fee != seenFee)
            {
                return "The entry fee has changed. Have another look.";
            }
            if (!AtTrack(player.client))
            {
                return "Come to the racetrack first.";
            }
            if (DriverOf(player.owner) != null)
            {
                return "You are already in.";
            }
            if (stakes.Exists(s => s.race == race && s.owner == player.owner))
            {
                return "You bet on this race. Take your bet back first.";
            }
            if (Current.drivers.Count >= Rules.max_drivers)
            {
                return "The race is full.";
            }
            string no = Current.fee > 0 ? PayIn(player, race, RaceStake.Fee, 0, Current.fee) : null;
            if (no != null)
            {
                return no;
            }
            Current.drivers.Add(new RaceDriver { owner = player.owner, client = player.client });
            TellDrivers();
            return "You are in. Be on the straight behind the start line, in your car, when the sign up closes.";
        }

        /// <summary>Green light: from here on, who stops for whatever reason did not finish, and pays like everybody who lost.</summary>
        private bool HasStarted(Race race)
        {
            return race.stage == RaceStage.Running || race.stage == RaceStage.Lights && life.Clock() >= race.greenAt;
        }

        /// <summary>Before the green light: out, with the fee and all bets on this driver paid back. After it: giving up.</summary>
        public string Withdraw(LifePlayer player)
        {
            RaceDriver d = DriverOf(player.owner);
            if (d == null)
            {
                return "You are not in a race.";
            }
            if (!HasStarted(Current))
            {
                TakeOut(d, "the driver withdrew.");
                Check();
                return "You are out of the race.";
            }
            d.gaveUp = true;
            Check();
            return "You gave up. The entry fee stays in the pot.";
        }

        private void TakeOut(RaceDriver d, string why)
        {
            Race race = Current;
            race.drivers.Remove(d);
            RefundWhere(s => s.race == race.id && (s.kind == RaceStake.Fee ? s.owner == d.owner : s.on == d.owner), why);
            life.Notify(d.owner, LifeView.Task);
            TellDrivers();
        }

        public string Bet(LifePlayer player, long race, long on, long cents)
        {
            if (Current == null || Current.id != race || Current.stage > RaceStage.Grid)
            {
                return "You are too late to bet.";
            }
            if (cents <= 0 || cents > Rules.max_bet_cents)
            {
                return "Bet at most " + Money.Format(Rules.max_bet_cents) + ".";
            }
            if (DriverOf(player.owner) != null)
            {
                return "Drivers do not bet on their own race.";
            }
            if (DriverOf(on) == null)
            {
                return "That driver is not in the race.";
            }
            if (!AtTrack(player.client))
            {
                return "Come to the racetrack first.";
            }
            if (stakes.Exists(s => s.race == race && s.owner == player.owner))
            {
                return "One bet for every race. Take it back first.";
            }
            return PayIn(player, race, RaceStake.Bet, on, cents) ?? "You bet " + Money.Format(cents) + " on " + NameOf(on) + ".";
        }

        public string TakeBetBack(LifePlayer player)
        {
            if (Current == null || Current.stage > RaceStage.Grid || !stakes.Exists(s => s.race == Current.id && s.owner == player.owner && s.kind == RaceStake.Bet))
            {
                return "There is no bet to take back.";
            }
            long race = Current.id;
            RefundWhere(s => s.race == race && s.owner == player.owner && s.kind == RaceStake.Bet, "you took it back.");
            return null;
        }

        public string StartNow(LifePlayer player)
        {
            if (Current == null || Current.stage != RaceStage.SignUp || Current.organiser != player.owner)
            {
                return "Only the organiser can start the race.";
            }
            if (Current.drivers.Count < 2)
            {
                return "A race needs at least two drivers.";
            }
            Current.until = life.Clock();
            return "Everybody to the start!";
        }

        /// <summary>Ends it for whatever reason; everybody gets everything back.</summary>
        public void Cancel(string why)
        {
            Race race = Current;
            if (race == null)
            {
                return;
            }
            Current = null;
            Lights = 0;
            RefundWhere(s => s.race == race.id, why);
            for (int i = 0; i < race.drivers.Count; i++)
            {
                life.TellOwner(race.drivers[i].owner, "The race is cancelled: " + why);
                life.Notify(race.drivers[i].owner, LifeView.Task);
            }
            LifeWorld.Log("Race " + race.id + " is cancelled: " + why);
        }

        // ---------------------------------------------------------------- how it goes

        private void RaceSecond()
        {
            PayOrphans();
            Race race = Current;
            if (race == null)
            {
                Lights = 0;
                return;
            }
            double now = life.Clock();
            switch (race.stage)
            {
                case RaceStage.SignUp when now >= race.until:
                    if (race.drivers.Count < 2)
                    {
                        Cancel("there were not enough drivers.");
                        return;
                    }
                    race.stage = RaceStage.Grid;
                    race.until = now + Rules.grid_seconds;
                    TellRace("Drive to the start: on the straight, behind the white line, and stand still. " + Rules.grid_seconds + " seconds.");
                    break;
                case RaceStage.Grid when now >= race.until || AllReady(race):
                    ToLights(race, now);
                    break;
                case RaceStage.Lights:
                    double to = race.greenAt - now;
                    if (to <= 0d)
                    {
                        Lights = 6;
                        race.stage = RaceStage.Running;
                        TellRace("Go!");
                    }
                    else
                    {
                        Lights = (byte)Mathf.Clamp(6 - Mathf.CeilToInt((float)to), 1, 5);
                    }
                    break;
                case RaceStage.Running:
                    Lights = now > race.greenAt + 5d ? (byte)0 : Lights;
                    if (race.firstIn >= 0d && now > race.firstIn + Rules.finish_seconds || now > race.greenAt + (race.laps + 1d) * Rules.lap_most_seconds)
                    {
                        Finish(race);
                    }
                    break;
            }
        }

        private bool Ready(RaceDriver d, out long car)
        {
            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i].client == d.client && cars[i].kmh < 3f && TrackLine.OnGrid(cars[i].at))
                {
                    car = cars[i].car;
                    return true;
                }
            }
            car = 0;
            return false;
        }

        private bool AllReady(Race race)
        {
            for (int i = 0; i < race.drivers.Count; i++)
            {
                if (!Ready(race.drivers[i], out _))
                {
                    return false;
                }
            }
            return race.drivers.Count >= 2;
        }

        private void ToLights(Race race, double now)
        {
            for (int i = race.drivers.Count - 1; i >= 0; i--)
            {
                RaceDriver d = race.drivers[i];
                if (Ready(d, out d.car))
                {
                    if (clocks.TryGetValue(d.client, out LapClock clock))
                    {
                        clock.Reset();
                    }
                    continue;
                }
                TakeOut(d, "the driver was not on the grid.");
                life.TellOwner(d.owner, "You were not on the grid in time. The race starts without you.");
            }
            if (race.drivers.Count < 2)
            {
                Cancel("there were not enough drivers on the grid.");
                return;
            }
            race.stage = RaceStage.Lights;
            race.greenAt = now + LightSeconds + life.random.Next(1, 3);
            Lights = 1;
        }

        /// <summary>The time of the physics and of the seconds are the same clock on the server.</summary>
        private void InRace(RaceCar c, LapClock clock, LapEvent what)
        {
            Race race = Current;
            RaceDriver d = race == null || race.stage < RaceStage.Lights ? null : race.drivers.Find(x => x.client == c.client);
            if (d == null || d.Finished || d.gaveUp || d.car != c.car)
            {
                return;
            }
            if (!d.started)
            {
                d.started = true;
                if (clock.Began < race.greenAt)
                {
                    d.early = true;
                    life.Tell(d.client, "False start! " + Rules.false_start_seconds + " seconds are added to your time.");
                }
            }
            else if (what == LapEvent.Lap && ++d.laps >= race.laps)
            {
                d.time = clock.Began - race.greenAt + (d.early ? Rules.false_start_seconds : 0);
                race.firstIn = race.firstIn < 0d ? life.Clock() : race.firstIn;
                TellRace(NameOf(d.owner) + " finished in " + RaceText.Time(d.time) + ".");
                Check();
                return;
            }
            TellDrivers();
        }

        private void RaceLeave(long owner)
        {
            RaceDriver d = DriverOf(owner);
            if (d == null || d.Finished)
            {
                return;
            }
            if (HasStarted(Current))
            {
                // Closing the game must not save a losing driver the fee, nor the bets on them.
                d.gaveUp = true;
                TellDrivers();
            }
            else
            {
                TakeOut(d, "the driver left before the start.");
            }
            Check();
        }

        /// <summary>The server stops: everybody gets everything back, before the players are taken out one by one as if they had quit.</summary>
        public void Stop()
        {
            Cancel("the server restarts.");
        }

        /// <summary>After somebody left, gave up or finished: is there still a race?</summary>
        private void Check()
        {
            Race race = Current;
            if (race == null)
            {
                return;
            }
            int busy = 0;
            int done = 0;
            for (int i = 0; i < race.drivers.Count; i++)
            {
                done += race.drivers[i].Finished ? 1 : 0;
                busy += race.drivers[i].Finished || race.drivers[i].gaveUp ? 0 : 1;
            }
            if (race.stage == RaceStage.SignUp)
            {
                if (race.drivers.Count == 0)
                {
                    Cancel("everybody withdrew.");
                }
                return;
            }
            if (race.drivers.Count < 2 && done == 0)
            {
                Cancel("there are not enough drivers left.");
            }
            else if (busy == 0)
            {
                Finish(race);
            }
        }

        private void Finish(Race race)
        {
            List<RaceDriver> order = race.drivers.FindAll(d => d.Finished);
            if (order.Count == 0)
            {
                Cancel("nobody reached the finish.");
                return;
            }
            order.Sort((a, b) => a.time != b.time ? a.time.CompareTo(b.time) : a.owner.CompareTo(b.owner));
            Current = null;
            Lights = 0;
            Settle(race, order);
            results.Clear();
            for (int i = 0; i < order.Count; i++)
            {
                results.Add(i + 1 + ".  " + NameOf(order[i].owner) + "   " + RaceText.Time(order[i].time) + (order[i].early ? " (false start)" : string.Empty) + (order[i].prize > 0 ? "   " + Money.Format(order[i].prize) : string.Empty));
                life.TellOwner(order[i].owner, "You are number " + (i + 1) + " of " + race.drivers.Count + (order[i].prize > 0 ? " and win " + Money.Format(order[i].prize) : string.Empty) + ".");
            }
            for (int i = 0; i < race.drivers.Count; i++)
            {
                if (!race.drivers[i].Finished)
                {
                    results.Add("-   " + NameOf(race.drivers[i].owner) + "   did not finish");
                }
                life.Notify(race.drivers[i].owner, LifeView.Task);
            }
            LifeWorld.Log("Race " + race.id + " is over, won by " + life.Person(order[0].owner).username + ".");
        }

        // ---------------------------------------------------------------- telling

        private void TellTrack(string text)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (AtTrack(life.Players[i].client))
                {
                    life.Tell(life.Players[i].client, text);
                }
            }
        }

        private void TellRace(string text)
        {
            for (int i = 0; Current != null && i < Current.drivers.Count; i++)
            {
                life.TellOwner(Current.drivers[i].owner, text);
            }
            TellDrivers();
        }

        private void TellDrivers()
        {
            for (int i = 0; Current != null && i < Current.drivers.Count; i++)
            {
                life.Notify(Current.drivers[i].owner, LifeView.Task);
            }
        }

        private int PlaceOf(RaceDriver d)
        {
            int place = 1;
            for (int i = 0; i < Current.drivers.Count; i++)
            {
                RaceDriver o = Current.drivers[i];
                place += o != d && Ahead(o, d) ? 1 : 0;
            }
            return place;
        }

        private bool Ahead(RaceDriver a, RaceDriver b)
        {
            if (a.Finished || b.Finished)
            {
                return a.Finished && (!b.Finished || a.time < b.time);
            }
            if (a.laps != b.laps)
            {
                return a.laps > b.laps;
            }
            clocks.TryGetValue(a.client, out LapClock x);
            clocks.TryGetValue(b.client, out LapClock y);
            int pa = x?.Passed ?? -1;
            int pb = y?.Passed ?? -1;
            return pa != pb ? pa > pb : x != null && y != null && x.PassedAt < y.PassedAt;
        }

        private string RaceLine(LifePlayer player)
        {
            RaceDriver d = DriverOf(player.owner);
            if (d == null)
            {
                return null;
            }
            int left = Mathf.Max(0, Mathf.CeilToInt((float)(Current.until - life.Clock())));
            switch (Current.stage)
            {
                case RaceStage.SignUp: return "Race of " + Current.laps + " lap(s): sign up is open, " + Current.drivers.Count + " driver(s).";
                case RaceStage.Grid: return "Race: stand still behind the start line. " + left + " s.";
                case RaceStage.Lights: return "Race: wait for the green light.";
                default:
                    return d.Finished ? "Race: finished in " + RaceText.Time(d.time) + "." : d.gaveUp ? null
                        : "Race: lap " + Mathf.Min(d.laps + 1, Current.laps) + " of " + Current.laps + ", place " + PlaceOf(d) + " of " + Current.drivers.Count + ".";
            }
        }
    }
}
