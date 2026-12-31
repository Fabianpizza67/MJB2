using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.CarTrade
{
    /// <summary>The window, the alarm and the wires.</summary>
    public sealed partial class CarTheft
    {
        /// <summary>Cables look alike on purpose: a colour and a stripe, each a number of <see cref="WireBook"/>.</summary>
        private sealed class WireGame
        {
            public long car;
            public int[] left;
            public int[] right;
            public int at;
            public int wrong;
            public double started;
        }

        private readonly Dictionary<ulong, WireGame> games = new Dictionary<ulong, WireGame>();
        private readonly Dictionary<long, double> again = new Dictionary<long, double>();

        private void AddBreakMenus()
        {
            life.AddMenu("hotwire", CheckWires, WirePage, WireAct);
        }

        // ---------------------------------------------------------------- the window

        /// <summary>What the page of what is in front of you offers at a car of somebody else.</summary>
        public void Rows(LifePlayer player, VehicleEntry car, MenuPage page)
        {
            if (!car.saved.locked || WhyNot(player, car) != null)
            {
                return;
            }
            bool open = VehicleService.IsBroken(car, WindowOf(player, car));
            page.Button(open ? "Reach in through the broken window" : "Smash the window", "smash " + car.saved.plate, !open);
        }

        private int WindowOf(LifePlayer player, VehicleEntry car)
        {
            Vector3? at = life.Where(player.client);
            return VehicleService.WindowNear(car, at ?? Vector3.zero);
        }

        public string Smash(LifePlayer player, string plate)
        {
            VehicleEntry car = CarNear(player.client);
            if (car == null || car.saved.plate != plate)
            {
                return "The car is too far away.";
            }
            if (!car.saved.locked)
            {
                return "It is not even locked.";
            }
            string no = WhyNot(player, car) ?? life.Blocked(player.client);
            if (no != null)
            {
                return no;
            }
            if (life.Cars.InUse(car))
            {
                return "Somebody sits in it.";
            }
            CarGuard g = Begin(player, car);
            bool smashed = Cars.SmashWindow(car, WindowOf(player, car));
            Cars.SetLocked(car, false);
            life.Act(player);
            life.GoTo(string.Empty);
            if (!smashed)
            {
                return "You reach in and pull the lock. The door is open.";
            }
            life.CarCrime(life.Where(player.client), player.owner, car.saved.ownerAccountId, car.saved.plate + ", window broken");
            bool alarm = Alarm(player, car, g);
            return "Glass everywhere! You pull the lock from inside. " + (alarm ? "The alarm goes off!" : "Get in before somebody looks.");
        }

        /// <summary>Written down before anything else, so the limits hold after a restart as well.</summary>
        private CarGuard Begin(LifePlayer player, VehicleEntry car)
        {
            life.EndProtection(player.owner);
            CarGuard g = Of(car.saved.id);
            bool goesOn = g.lastBy == player.owner && g.lastAt.HasValue && g.lastAt.Value.AddMinutes(Rules.busy_minutes) > life.Now();
            if (!goesOn)
            {
                g.lastAt = life.Now();
                g.lastBy = player.owner;
                g.failures = 0;
                g.heard = false;
                LifeChange change = new LifeChange();
                Write(change, g);
                Line(change, Tried, car, player.owner, 0);
                life.Store(change);
            }
            return g;
        }

        /// <summary>Does the alarm go off now? The whole street hears it, the owner gets a message and the police know the plate.</summary>
        private bool Alarm(LifePlayer player, VehicleEntry car, CarGuard g)
        {
            bool factory = TheftRules.FactoryAlarm(ModelOf(car).tier, car.saved.id);
            if (Roll() >= Rules.AlarmChance(factory, g.alarm, g.failures))
            {
                return false;
            }
            Cars.SoundAlarm(car);
            Vector3 at = life.Cars.CarAt(car);
            if (!g.heard)
            {
                g.heard = true;
                g.told = true;
                life.TellOwner(car.saved.ownerAccountId, "Car alarm: somebody is at your " + ModelOf(car).FullName + " " + car.saved.plate + ", " + LifeWorld.PlaceName(at) + "!");
                life.TownRadio("Car alarm: " + car.saved.plate + ", " + LifeWorld.PlaceName(at) + ".");
            }
            life.Town?.Crime("car_alarm", at, player.owner);
            return true;
        }

        // ---------------------------------------------------------------- the wires

        /// <summary>Somebody without the key turned the engine on. A page opens when they can try the wires; else why not, or null for the normal words.</summary>
        public string NoKey(ulong client, VehicleEntry car)
        {
            LifePlayer player = life.Player(client);
            if (player == null || car.saved.ownerAccountId == 0)
            {
                return null;
            }
            string no = CheckWires(player, car.saved.id.ToString());
            if (no == null)
            {
                life.ShowPage?.Invoke(client, "hotwire:" + car.saved.id);
                return "No key. But there are wires under the wheel...";
            }
            return no;
        }

        private string CheckWires(LifePlayer player, string arg)
        {
            VehicleEntry car = CarOf(player.client);
            if (car == null || car.saved.id.ToString() != arg)
            {
                games.Remove(player.client);
                return "Sit behind the wheel first.";
            }
            if (MayDrive(player.owner, car.saved.id))
            {
                return "The wires are joined. Just start it.";
            }
            if (again.TryGetValue(player.owner, out double at) && life.Clock() < at)
            {
                return "The wires are too hot to touch. Give it a moment.";
            }
            return WhyNot(player, car) ?? life.Blocked(player.client);
        }

        private WireGame GameOf(LifePlayer player, VehicleEntry car)
        {
            if (games.TryGetValue(player.client, out WireGame game) && game.car == car.saved.id)
            {
                return game;
            }
            CarGuard g = Begin(player, car);
            int n = TheftRules.Wires(DearOf(car), g.immobiliser);
            int[] all = WireBook.Shuffled(WireBook.Count, life.random);
            game = new WireGame { car = car.saved.id, left = new int[n], right = new int[n], started = life.Clock() };
            int[] place = WireBook.Shuffled(n, life.random);
            for (int i = 0; i < n; i++)
            {
                game.left[i] = all[i];
                game.right[place[i]] = all[i];
            }
            games[player.client] = game;
            return game;
        }

        private MenuPage WirePage(LifePlayer player, string arg)
        {
            WireGame game = GameOf(player, CarOf(player.client));
            float rest = Mathf.Max(0f, Rules.wire_seconds - (float)(life.Clock() - game.started));
            MenuPage page = new MenuPage
            {
                title = "Under the steering wheel", text = "Wire " + (game.at + 1) + " of " + game.left.Length + ": " + WireBook.Name(game.left[game.at]) + ".\nWhich contact has the same colours? Be quick.",
                wires = new WireView { left = game.left, right = game.right, at = game.at, seconds = rest }
            };
            for (int i = 0; i < game.right.Length; i++)
            {
                page.Button("Contact " + (i + 1), "to " + i);
            }
            return page;
        }

        private string WireAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!games.TryGetValue(player.client, out WireGame game) || !act.StartsWith("to ", StringComparison.Ordinal) || !int.TryParse(act.Substring(3), out int to) || to < 0
                || to >= game.right.Length)
            {
                return null;
            }
            VehicleEntry car = CarOf(player.client);
            if (life.Clock() - game.started > Rules.wire_seconds)
            {
                return Failed(player, car, "Too slow: the wires give a spark and go dead.");
            }
            if (game.right[to] != game.left[game.at])
            {
                game.wrong++;
                return game.wrong < Rules.wire_mistakes ? "Zap! That is not the one." : Failed(player, car, "A bang, and smoke. That was the wrong one again.");
            }
            game.at++;
            if (game.at < game.left.Length)
            {
                return "Good.";
            }
            // Everything is joined right. Whether this engine wants to is up to the car; nobody hears how likely that was.
            return Roll() < Rules.StartChance(DearOf(car), Of(car.saved.id).immobiliser) ? Started(player, car) : Failed(player, car, "Every wire is right, but the engine coughs and dies.");
        }

        private string Failed(LifePlayer player, VehicleEntry car, string why)
        {
            games.Remove(player.client);
            CarGuard g = Of(car.saved.id);
            g.failures++;
            again[player.owner] = life.Clock() + (g.immobiliser ? Rules.retry_immobiliser_seconds : Rules.retry_seconds);
            life.GoTo(string.Empty);
            return why + (Alarm(player, car, g) ? " And the alarm goes off!" : " Start again in a moment.");
        }

        /// <summary>The driver was forced out at gunpoint: no wires needed, and everybody knows at once.</summary>
        public void Hijacked(LifePlayer player, VehicleEntry car)
        {
            CarGuard g = Of(car.saved.id);
            g.takenBy = player.owner;
            g.takenAt = life.Now();
            g.lastBy = player.owner;
            g.lastAt = life.Now();
            g.heard = true;
            g.told = false;
            LifeChange change = new LifeChange();
            Write(change, g);
            Line(change, Taken, car, player.owner, 0);
            life.Store(change);
            Cars?.SetLocked(car, false);
            life.SetStolen(car.saved.id, true, player.owner);
        }

        private string Started(LifePlayer player, VehicleEntry car)
        {
            games.Remove(player.client);
            CarGuard g = Of(car.saved.id);
            g.takenBy = player.owner;
            g.takenAt = life.Now();
            LifeChange change = new LifeChange();
            Write(change, g);
            Line(change, Taken, car, player.owner, 0);
            life.Store(change);
            life.GoTo(string.Empty);
            life.CarCrime(life.Where(player.client), player.owner, car.saved.ownerAccountId, car.saved.plate);
            if (g.heard)
            {
                life.SetStolen(car.saved.id, true, player.owner);
                life.TownRadio("Car stolen: " + car.saved.plate + ", " + LifeWorld.PlaceName(life.Cars.CarAt(car)) + ".");
            }
            g.told = false;
            Cars.StartEngine(car, player.client);
            return "The engine starts! Drive.";
        }
    }
}
