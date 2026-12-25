using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Picking pockets, stealing cars and robbing a shop. Everything takes time, is checked again at the end, and is written in the crime log.</summary>
    public sealed partial class LifeWorld
    {
        private const float StealReach = 2f;
        private const int Pins = 3;
        private const int WrongPins = 4;

        private readonly Dictionary<string, DateTime> robbedAgain = new Dictionary<string, DateTime>();
        private readonly Dictionary<long, DateTime> robberAgain = new Dictionary<long, DateTime>();
        private readonly Dictionary<long, double> stealAgain = new Dictionary<long, double>();
        private readonly Dictionary<long, double> breakAgain = new Dictionary<long, double>();
        private readonly Dictionary<ulong, LockGame> locks = new Dictionary<ulong, LockGame>();
        private readonly List<Notice> notices = new List<Notice>();

        /// <summary>Who may drive a car without its key, because they broke it open. Gone when the owner drives it again.</summary>
        private readonly Dictionary<long, long> hotwired = new Dictionary<long, long>();

        private sealed class LockGame
        {
            public long car;
            public readonly int[] pin = new int[Pins];
            public int at;
            public int wrong;
            public string hint = "Feel where the first pin gives way.";
        }

        private struct Notice
        {
            public long owner;
            public string text;
            public double at;
        }

        /// <summary>Is somebody looking away from another? Replaceable for the self-tests.</summary>
        public Func<ulong, ulong, bool> IsBehind = LifeAim.IsBehind;

        private bool IsNew(long owner)
        {
            return Of(owner).onlineSeconds < config.law.new_player_minutes * 60f;
        }

        /// <summary>Somebody broke into a home, or tried to. With an alarm the police hear it at once.</summary>
        public void BurglaryCrime(int number, LifePlayer burglar, long victim, string detail, bool alarm)
        {
            WriteCrime("burglary", Where(burglar.client), burglar.owner, victim, detail);
            if (alarm)
            {
                AlertPolice("Alarm: burglary at " + World.Interiors.HomeBook.Address(number) + ".");
            }
        }

        // ---------------------------------------------------------------- pockets

        public string StartStealing(LifePlayer thief, LifePlayer victim)
        {
            string no = WhyNoTheft(thief, victim);
            if (no != null)
            {
                return no;
            }
            if (stealAgain.TryGetValue(thief.owner, out double again) && Clock() < again)
            {
                return "Your hands are still shaking. Wait a few minutes.";
            }
            stealAgain[thief.owner] = Clock() + config.law.pickpocket_wait_minutes * 60f;
            thief.doing = new Doing { kind = "steal", target = victim.client, until = Clock() + config.law.pickpocket_seconds };
            Notify(thief.owner, LifeView.Task);
            return "Stay close behind them...";
        }

        private string WhyNoTheft(LifePlayer thief, LifePlayer victim)
        {
            Vector3? a = Where(thief.client);
            Vector3? b = Where(victim.client);
            if (thief.duty.Length > 0)
            {
                return "Not while you are at work.";
            }
            if (!a.HasValue || !b.HasValue || (a.Value - b.Value).sqrMagnitude > StealReach * StealReach || !IsBehind(thief.client, victim.client))
            {
                return "You have to stand close behind them.";
            }
            if (IsNew(victim.owner) || IsNew(thief.owner))
            {
                return IsNew(victim.owner) ? "They are new here. Leave them alone." : "You are new here. Look around first.";
            }
            if (WealthOf(victim) < config.law.pickpocket_poor_below_cents || IsDetained(victim.owner) || victim.cuffed || Collapsed(victim.client))
            {
                return "There is nothing to take.";
            }
            return null;
        }

        private void FinishStealing(LifePlayer thief, LifePlayer victim)
        {
            string from = WalletOf(victim.client);
            string to = WalletOf(thief.client);
            LifeChange change = new LifeChange();
            long cash = Math.Min(config.law.pickpocket_most_cents, Wallets.Service.GetCash(from));
            cash = cash > 0 ? Math.Max(1, (long)(cash * (0.4d + random.NextDouble() * 0.6d))) : 0;
            if (cash > 0 && !Wallets.Service.TryTransferBundled(from, MoneyKind.Cash, to, MoneyKind.Cash, cash, "Pickpocket", change.money.Add))
            {
                cash = 0;
            }
            // One thing out of one pocket, never out of the backpack.
            Pack theirs = Items.PackOf(victim.owner);
            List<int> full = new List<int>();
            for (int i = 0; i < Pack.Pockets; i++)
            {
                if (theirs.CountAt(i) > 0)
                {
                    full.Add(i);
                }
            }
            string item = null;
            if (full.Count > 0)
            {
                int slot = full[random.Next(full.Count)];
                string id = theirs.ItemAt(slot);
                if (Items.PackOf(thief.owner).Room(Life.Items.Find(id)) >= 1)
                {
                    int mark = theirs.MarkAt(slot);
                    theirs.TakeFrom(slot, 1, change);
                    Items.PackOf(thief.owner).Put(Life.Items.Find(id), 1, change, mark);
                    item = id;
                }
            }
            if (cash == 0 && item == null)
            {
                Tell(thief.client, "Their pockets are empty.");
                return;
            }
            Items.Done(victim.owner, change);
            Items.Changed(thief.owner);
            string loot = (cash > 0 ? Money.Format(cash) : string.Empty) + (item != null ? (cash > 0 ? " and " : string.Empty) + ItemService.Amount(item, 1) : string.Empty);
            Tell(thief.client, "You took " + loot + ".");
            WriteCrime("pickpocket", Where(victim.client), thief.owner, victim.owner, loot);
            notices.Add(new Notice { owner = victim.owner, text = "Your pocket feels empty: " + loot + " is gone! Tell the police.", at = Clock() + config.law.pickpocket_notice_seconds });
        }

        // ---------------------------------------------------------------- shops

        private void RobRow(LifePlayer player, MenuPage page)
        {
            ItemDef held = Held(player);
            if (held != null && held.id == Life.Items.Pistol && player.duty.Length == 0)
            {
                page.Button("Threaten the cashier", "rob", true);
            }
        }

        public string StartRobbery(LifePlayer player, string shop)
        {
            ItemDef held = Held(player);
            if (held == null || held.id != Life.Items.Pistol || player.duty.Length > 0)
            {
                return "\"Very funny.\"";
            }
            if (robbedAgain.TryGetValue(shop, out DateTime again) && Now() < again)
            {
                return "\"The register is empty! Somebody was here before you.\"";
            }
            if (robberAgain.TryGetValue(player.owner, out again) && Now() < again)
            {
                return "They know your face now. Not again so soon.";
            }
            if (IsNew(player.owner))
            {
                return "You are new here. Look around first.";
            }
            robbedAgain[shop] = Now().AddMinutes(config.law.robbery_shop_wait_minutes);
            robberAgain[player.owner] = Now().AddMinutes(config.law.robbery_player_wait_minutes);
            player.doing = new Doing { kind = "rob", shop = shop, until = Clock() + config.law.robbery_seconds };
            Notify(player.owner, LifeView.Task);
            AlertPolice("Silent alarm: robbery in " + (shop == Jobs.Cafe ? "Cafe De Linde, Lindenkade 13" : "the supermarket, Marktstraat 14") + ".");
            WriteCrime("robbery", Where(player.client), player.owner, 0, shop + ", started");
            goTo = string.Empty;
            return "\"Please don't shoot! I'll open the register...\" Stay here with the gun in your hand.";
        }

        private void FinishRobbery(LifePlayer player, string shop)
        {
            LifeChange change = new LifeChange();
            long least = config.law.robbery_least_cents;
            long cents = least + (long)(random.NextDouble() * Math.Max(0, config.law.robbery_most_cents - least));
            if (Wallets.Service.TryTransferBundled(WalletAccounts.External, MoneyKind.Bank, WalletOf(player.client), MoneyKind.Cash, cents, "Robbery", change.money.Add))
            {
                Store(change);
                Tell(player.client, "The cashier gives you " + Money.Format(cents) + ". Run!");
                WriteCrime("robbery", Where(player.client), player.owner, 0, shop + ", " + Money.Format(cents));
            }
        }

        // ---------------------------------------------------------------- cars

        private string CanBreak(LifePlayer player, VehicleEntry car)
        {
            long owner = car.saved.ownerAccountId;
            if (!car.saved.locked || owner == 0 || owner == player.owner || VehicleService.Current.HasKey(player.owner, car.saved.id))
            {
                return "This car is not locked for you.";
            }
            if (player.duty.Length > 0)
            {
                return "Not while you are at work.";
            }
            return IsNew(player.owner) ? "You are new here. Look around first." : IsNew(owner) ? "The owner is new here. Leave it alone." : null;
        }

        private void AddLockMenu()
        {
            AddMenu("lock", CheckLock, LockPage, LockAct);
        }

        private string CheckLock(LifePlayer player, string arg)
        {
            VehicleEntry car = CarNear(player.client);
            if (car == null || car.saved.id.ToString() != arg)
            {
                locks.Remove(player.client);
                return "The car is too far away.";
            }
            if (breakAgain.TryGetValue(player.owner, out double again) && Clock() < again)
            {
                return "Your tools are bent. Wait a moment.";
            }
            return CanBreak(player, car) ?? Blocked(player.client);
        }

        private MenuPage LockPage(LifePlayer player, string arg)
        {
            if (!locks.TryGetValue(player.client, out LockGame game) || game.car.ToString() != arg)
            {
                game = new LockGame { car = long.Parse(arg) };
                for (int i = 0; i < Pins; i++)
                {
                    game.pin[i] = random.Next(5);
                }
                locks[player.client] = game;
            }
            MenuPage page = new MenuPage { title = "The lock: pin " + (game.at + 1) + " of " + Pins, text = game.hint + "\nMistakes: " + game.wrong + " of " + WrongPins + "." };
            string[] places = { "Far left", "Left", "Middle", "Right", "Far right" };
            for (int i = 0; i < places.Length; i++)
            {
                page.Button(places[i], "try " + i);
            }
            return page;
        }

        private string LockAct(LifePlayer player, string arg, string act, string typed)
        {
            if (!locks.TryGetValue(player.client, out LockGame game) || game.car.ToString() != arg || !act.StartsWith("try ", StringComparison.Ordinal) || !int.TryParse(act.Substring(4), out int at))
            {
                return null;
            }
            VehicleEntry car = VehicleService.Current.FindId(game.car);
            if (at != game.pin[game.at])
            {
                game.wrong++;
                game.hint = game.pin[game.at] < at ? "It gives a little more to the left." : "It gives a little more to the right.";
                if (game.wrong < WrongPins)
                {
                    return null;
                }
                locks.Remove(player.client);
                breakAgain[player.owner] = Clock() + config.law.car_break_wait_minutes * 60f;
                TellOwner(car.saved.ownerAccountId, "Car alarm: somebody is trying to break into " + car.saved.plate + "!");
                VehicleService.Current.TryFind(car);
                WriteCrime("car_theft", Where(player.client), player.owner, car.saved.ownerAccountId, car.saved.plate + ", tried");
                goTo = string.Empty;
                return "The alarm goes off!";
            }
            game.at++;
            game.hint = "Click! On to the next pin.";
            if (game.at < Pins)
            {
                return null;
            }
            locks.Remove(player.client);
            breakAgain[player.owner] = Clock() + config.law.car_break_wait_minutes * 60f;
            hotwired[car.saved.id] = player.owner;
            VehicleService.Current.SetLocked(car, false);
            SetStolen(car.saved.id, true, player.owner);
            WriteCrime("car_theft", Where(player.client), player.owner, car.saved.ownerAccountId, car.saved.plate);
            TellOwner(car.saved.ownerAccountId, "Somebody broke open your car " + car.saved.plate + "! The police know it.");
            AlertPolice("Car stolen: " + car.saved.plate + ", " + PlaceName(Where(player.client)) + ".");
            goTo = string.Empty;
            return "The car is open. You can start it.";
        }

        public bool IsStolen(long car)
        {
            return stolen.ContainsKey(car);
        }

        public void SetStolen(long car, bool on, long thief)
        {
            if (on)
            {
                stolen[car] = thief;
                Store(new LifeChange().Write(LifeTables.Stolen, car, Now(), thief));
                return;
            }
            hotwired.Remove(car);
            if (stolen.Remove(car))
            {
                Store(new LifeChange().Delete(LifeTables.Stolen, car));
            }
        }

        /// <summary>A car does not exist any more: a report about it ends too.</summary>
        public void CarGone(long car)
        {
            SetStolen(car, false, 0);
            Cars.CarGone(car);
            Companies.VehicleGone(car);
        }

        /// <summary>For the car service: may somebody start this car without its key? Null = the normal rule.</summary>
        public bool? MayStart(long person, VehicleEntry car)
        {
            if (hotwired.TryGetValue(car.saved.id, out long thief) && thief == person)
            {
                return true;
            }
            return IsPoliceCar(car) ? IsOfficer(person) : Companies.VehicleKey(person, car);
        }

        /// <summary>The owner drives the car again: it is back.</summary>
        public void OwnerDrives(long person, VehicleEntry car)
        {
            if (car.saved.ownerAccountId == person && person != 0 && stolen.ContainsKey(car.saved.id))
            {
                SetStolen(car.saved.id, false, 0);
                TellOwner(person, "Your car " + car.saved.plate + " is back. The report is closed.");
            }
        }

        // ---------------------------------------------------------------- every second

        private void CrimeSecond()
        {
            for (int i = notices.Count - 1; i >= 0; i--)
            {
                if (Clock() >= notices[i].at)
                {
                    TellOwner(notices[i].owner, notices[i].text);
                    notices.RemoveAt(i);
                }
            }
            for (int i = 0; i < list.Count; i++)
            {
                LifePlayer player = list[i];
                Doing doing = player.doing;
                if (doing == null)
                {
                    continue;
                }
                LifePlayer victim = doing.kind == "steal" ? Player(doing.target) : null;
                bool still = Blocked(player.client) == null && (doing.kind == "steal"
                    ? victim != null && WhyNoTheft(player, victim) == null
                    : Held(player)?.id == Life.Items.Pistol && CanReach(player.client, doing.shop == Jobs.Cafe ? DeskKind.CafeCounter : DeskKind.MarketTill));
                if (still && Clock() < doing.until)
                {
                    continue;
                }
                player.doing = null;
                Notify(player.owner, LifeView.Task);
                if (!still)
                {
                    Tell(player.client, doing.kind == "steal" ? "It did not work." : "You left too early. There is no money.");
                }
                else if (doing.kind == "steal")
                {
                    FinishStealing(player, victim);
                }
                else
                {
                    FinishRobbery(player, doing.shop);
                }
            }
        }
    }
}
