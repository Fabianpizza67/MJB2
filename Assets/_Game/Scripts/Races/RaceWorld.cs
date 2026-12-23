using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World;
using UnityEngine;

namespace CityGame.Races
{
    public sealed class RaceRecord
    {
        public string board;
        public long owner;
        public long ms;
        public string car;
        public DateTime at;
    }

    /// <summary>
    /// Server only: the racetrack. Times every driver on the circuit and the drag strip, keeps the records, runs organised races with entry fees and bets,
    /// and the pit crew. Money of players waits in one account of its own; nothing is ever paid out that was not paid in. This file: loading, timing, records.
    /// </summary>
    public sealed partial class RaceWorld
    {
        public const string LapBoard = "lap";
        public const string DragBoard = "drag";

        /// <summary>No car in the game is faster than this.</summary>
        private const double LeastLap = 15d;
        private const double LeastDrag = 3d;
        private const int BoardRows = 6;

        private readonly LifeWorld life;
        private readonly List<RaceRecord> records = new List<RaceRecord>();
        private readonly Dictionary<ulong, LapClock> clocks = new Dictionary<ulong, LapClock>();
        private readonly List<RaceCar> cars = new List<RaceCar>();
        private readonly HashSet<ulong> present = new HashSet<ulong>();
        private readonly List<ulong> gone = new List<ulong>();
        private readonly DragStrip strip = new DragStrip();
        private double lastStep = -1d;

        // Replaceable for the self-tests.
        public Func<VehicleService> Service = () => VehicleService.Exists ? VehicleService.Current : null;
        public Action<List<RaceCar>> Drivers;

        /// <summary>For the board beside the race office, and its number, which changes with it.</summary>
        public string Board { get; private set; } = string.Empty;
        public int BoardVersion { get; private set; }

        public byte StripLights => strip.Lights;

        public RaceWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            Drivers = DriversOnTrack;
            foreach (LifeRow r in data.Rows(LifeTables.RaceRecords))
            {
                records.Add(new RaceRecord { board = r.Text(0), owner = r.Long(1), ms = r.Long(2), car = r.Text(3), at = r.Time(4) ?? DateTime.UtcNow });
            }
            LoadMoney(data);
            strip.Say = (client, text) => life.Tell(client, text);
            strip.Finished = (client, seconds, car) => Record(DragBoard, client, seconds, car);
            AddMenus();
        }

        private RaceRules Rules => life.config.races;

        // ---------------------------------------------------------------- timing

        private void DriversOnTrack(List<RaceCar> into)
        {
            VehicleService service = Service();
            if (service == null)
            {
                return;
            }
            foreach (VehicleEntry v in service.Entries)
            {
                if (v.net == null || v.net.Authority == null || v.net.Seats.Driver == VehicleSeats.Empty)
                {
                    continue;
                }
                Vector3 at = v.net.transform.position;
                if (TrackLine.Near(at))
                {
                    into.Add(new RaceCar { client = v.net.Seats.Driver, car = v.saved.id, name = v.net.Model.brand + " " + v.net.Model.name, at = new Vector2(at.x, at.z), kmh = Mathf.Abs(v.net.Authority.State.SpeedKmh) });
                }
            }
        }

        /// <summary>Every physics step.</summary>
        public void Step(double now)
        {
            double before = lastStep < 0d ? now : lastStep;
            lastStep = now;
            cars.Clear();
            Drivers(cars);
            if (cars.Count == 0 && clocks.Count == 0)
            {
                strip.Step(cars, before, now);
                return;
            }
            present.Clear();
            for (int i = 0; i < cars.Count; i++)
            {
                RaceCar c = cars[i];
                present.Add(c.client);
                if (!clocks.TryGetValue(c.client, out LapClock clock))
                {
                    clocks.Add(c.client, clock = new LapClock());
                }
                LapEvent what = clock.Step(c.at, before, now);
                if (what != LapEvent.None)
                {
                    OverTheLine(c, clock, what);
                }
            }
            gone.Clear();
            foreach (ulong client in clocks.Keys)
            {
                if (!present.Contains(client))
                {
                    gone.Add(client);
                }
            }
            for (int i = 0; i < gone.Count; i++)
            {
                clocks.Remove(gone[i]);
            }
            strip.Step(cars, before, now);
        }

        private void OverTheLine(RaceCar c, LapClock clock, LapEvent what)
        {
            if (what == LapEvent.Lap && clock.LastLap > LeastLap)
            {
                bool best = Record(LapBoard, c.client, clock.LastLap, c.name);
                life.Tell(c.client, "Lap: " + RaceText.Time(clock.LastLap) + (best ? ". Your best!" : "."));
            }
            else if (what == LapEvent.Cut)
            {
                life.Tell(c.client, "This lap does not count: you left the track.");
            }
            InRace(c, clock, what);
        }

        /// <summary>True when it is the best of this person.</summary>
        private bool Record(string board, ulong client, double seconds, string car)
        {
            LifePlayer player = life.Player(client);
            long ms = (long)Math.Round(seconds * 1000d);
            if (player == null || player.owner == 0 || seconds < (board == LapBoard ? LeastLap : LeastDrag))
            {
                return false;
            }
            RaceRecord mine = records.Find(r => r.board == board && r.owner == player.owner);
            if (mine != null && mine.ms <= ms)
            {
                return false;
            }
            if (mine == null)
            {
                records.Add(mine = new RaceRecord { board = board, owner = player.owner });
            }
            mine.ms = ms;
            mine.car = car.Length > 80 ? car.Substring(0, 80) : car;
            mine.at = life.Now();
            LifeChange change = new LifeChange();
            change.Write(LifeTables.RaceRecords, board, mine.owner, mine.ms, mine.car, mine.at);
            life.Store(change);
            MakeBoard();
            return true;
        }

        public List<RaceRecord> Best(string board)
        {
            List<RaceRecord> list = records.FindAll(r => r.board == board);
            list.Sort((a, b) => a.ms != b.ms ? a.ms.CompareTo(b.ms) : a.at.CompareTo(b.at));
            return list;
        }

        private string NameOf(long owner)
        {
            LifePerson person = life.Person(owner);
            return string.IsNullOrEmpty(person.name) ? person.username : person.name;
        }

        private void MakeBoard()
        {
            StringBuilder text = new StringBuilder();
            Rows(text, "FASTEST LAPS", LapBoard);
            text.Append('\n');
            Rows(text, "DRAG STRIP", DragBoard);
            Board = text.ToString();
            BoardVersion++;
        }

        private void Rows(StringBuilder text, string title, string board)
        {
            text.Append(title).Append('\n');
            List<RaceRecord> best = Best(board);
            for (int i = 0; i < best.Count && i < BoardRows; i++)
            {
                string name = NameOf(best[i].owner);
                text.Append(i + 1).Append(".  ").Append(RaceText.Time(best[i].ms / 1000d)).Append("  ").Append(name.Length > 20 ? name.Substring(0, 20) : name).Append('\n');
            }
            if (best.Count == 0)
            {
                text.Append("Nobody yet\n");
            }
        }

        // ---------------------------------------------------------------- the rest of daily life

        public void Second()
        {
            if (BoardVersion == 0)
            {
                MakeBoard();
            }
            RaceSecond();
            PitSecond();
        }

        public void Leave(LifePlayer player)
        {
            pits.Remove(player.owner);
            RaceLeave(player.owner);
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            string line = PitLine(player) ?? RaceLine(player);
            if (line != null)
            {
                view.text += (view.text.Length > 0 ? "\n" : string.Empty) + line;
            }
        }
    }
}
