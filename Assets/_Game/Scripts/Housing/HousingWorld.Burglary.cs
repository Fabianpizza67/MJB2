using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Furniture;
using CityGame.Kitchen;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>
    /// Breaking into a home: pick the lock with a bar for every pin, then a few minutes to take a few things. A better lock has more pins and less time to
    /// hit them, an alarm tells the police, a safe stays shut. While nobody who lives there is in the city it is rarely possible, and only for one thing.
    /// New players are left alone and cannot do it.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private const double PinSeconds = 3.0;
        private const int WrongPins = 3;
        private const float TryAgainMinutes = 10f;

        private sealed class Pick
        {
            public int number;
            public int pin;
            public int wrong;
            public double started = -1d;
            public int bar;
        }

        private sealed class Raid
        {
            public long account;
            public int number;
            public long victim;
            public DateTime until;
            public int left;

            /// <summary>The safe that is open, and how much of it goes along.</summary>
            public long safe;
            public int safeLeft;
            public string loot = string.Empty;
        }

        private readonly Dictionary<long, Pick> picks = new Dictionary<long, Pick>();
        private readonly Dictionary<long, DateTime> pickAgain = new Dictionary<long, DateTime>();
        private readonly List<Raid> raids = new List<Raid>();

        /// <summary>When a home was broken into last, also before a restart.</summary>
        private readonly Dictionary<int, DateTime> robbed = new Dictionary<int, DateTime>();

        private void AddBreakMenu()
        {
            AddSafeMenu();
            life.AddMenu("break", (p, a) => WhyNoBreak(p, Look(NumberIn(a))), (p, a) => PickPage(p, Look(NumberIn(a))), (p, a, act, t) => PickAct(p, Look(NumberIn(a)), act));
        }

        private bool AnyoneOnline(Home h)
        {
            bool online = life.Online(h.Head);
            for (int i = 0; i < h.mates.Count; i++)
            {
                online |= life.Online(h.mates[i]);
            }
            return online;
        }

        /// <summary>For a home of people who are away: on a few days there is a way in. The same answer all day, so trying again does not help.</summary>
        public bool WeakToday(int number, string day)
        {
            uint hash = 2166136261;
            string key = day + "/" + number;
            for (int i = 0; i < key.Length; i++)
            {
                hash = (hash ^ key[i]) * 16777619;
            }
            hash ^= hash >> 15;
            return hash % 10000 < Rules.burglary_away_percent * 100f;
        }

        private string WhyNoBreak(LifePlayer player, Home h)
        {
            if (h == null || h.Empty || h.Lives(player.owner) || h.owner == player.owner)
            {
                return "There is nothing to break into.";
            }
            if (!AtDoor(player, h.number) || IsInside(player, h.number))
            {
                return "Stand at the front door first.";
            }
            return WhyNoHarm(player, h.number) ?? life.Blocked(player.client);
        }

        /// <summary>Why nobody may break into this home now, or break something of it: who is new or away is left alone. Null when it is possible.</summary>
        public string WhyNoHarm(LifePlayer player, int number)
        {
            Home h = Look(number);
            if (h.Lives(player.owner) || h.Empty)
            {
                return null;
            }
            if (player.duty.Length > 0)
            {
                return "Not while you are at work.";
            }
            if (life.IsNewHere(player.owner))
            {
                return "You are new here. Look around first.";
            }
            if (life.IsNewHere(h.Head) || h.mates.Exists(life.IsNewHere))
            {
                return "The people who live here are new in the city. Leave it alone.";
            }
            if (RaidOf(player, h.number) != null)
            {
                return null;
            }
            if (pickAgain.TryGetValue(player.owner, out DateTime again) && again > life.Now())
            {
                return "Your hands are still shaking. Come back at " + DutchTime.FromUtc(again).ToString("H:mm") + ".";
            }
            bool online = AnyoneOnline(h);
            float wait = online ? Rules.burglary_wait_hours : Rules.burglary_away_wait_hours;
            if (robbed.TryGetValue(h.number, out DateTime last) && last.AddHours(wait) > life.Now())
            {
                return "Somebody was here before you. The neighbours keep an eye on this home now.";
            }
            if (!online && !WeakToday(h.number, Today))
            {
                return "Nobody is home, and the shutters are down. There is no way in today.";
            }
            return null;
        }

        /// <summary>The door or a window at the street gave way: the same few minutes inside as after picking the lock, but everybody heard it.</summary>
        public string ForcedIn(LifePlayer player, int number)
        {
            Home h = HomeAt(number);
            return h.Empty || h.Lives(player.owner) || RaidOf(player, number) != null ? "It is open." : BrokenIn(player, h);
        }

        /// <summary>The piece of furniture that stands at this point, or null.</summary>
        public HomePiece PieceAt(int number, UnityEngine.Vector3 world)
        {
            HomeSpot spot = HomeBook.Of(number);
            if (spot == null)
            {
                return null;
            }
            UnityEngine.Vector3 p = spot.building.Local(world);
            Home h = HomeAt(number);
            for (int i = 0; i < h.pieces.Count; i++)
            {
                HomePiece one = h.pieces[i];
                FurnitureDesign d = one.state == PieceState.Placed ? FurnitureBook.Of(one.item) : null;
                if (d == null)
                {
                    continue;
                }
                UnityEngine.Vector3 q = UnityEngine.Quaternion.Euler(0f, -one.turn, 0f) * new UnityEngine.Vector3(p.x - one.x, 0f, p.z - one.z);
                if (UnityEngine.Mathf.Abs(q.x) < d.width * 0.5f + 0.1f && UnityEngine.Mathf.Abs(q.z) < d.depth * 0.5f + 0.1f && p.y < d.height + 0.25f)
                {
                    return one;
                }
            }
            return null;
        }

        private MenuPage PickPage(LifePlayer player, Home h)
        {
            if (!picks.TryGetValue(player.owner, out Pick pick) || pick.number != h.number)
            {
                picks[player.owner] = pick = new Pick { number = h.number };
            }
            MenuPage page = new MenuPage { title = "The lock of " + h.Address, text = "Lock level " + h.lockLevel + ": pin " + (pick.pin + 1) + " of " + (h.lockLevel + 1) + ". Mistakes: " + pick.wrong + " of " + WrongPins + "." };
            if (pick.started < 0d)
            {
                return page.Button("Feel for the pin", "feel").Button("Walk away", "away");
            }
            page.text += " Push in the green part.";
            page.bar = (float)PinSeconds * 2f;
            page.barGood = GoodPin(h);
            page.barBest = GoodPin(h) * 0.4f;
            page.barId = pick.bar;
            return page.Button("Push!", "push " + pick.bar);
        }

        /// <summary>Seconds around the middle in which the pin gives way.</summary>
        private static float GoodPin(Home h)
        {
            return h.lockLevel == 1 ? 0.8f : h.lockLevel == 2 ? 0.45f : 0.25f;
        }

        private string PickAct(LifePlayer player, Home h, string act)
        {
            if (!picks.TryGetValue(player.owner, out Pick pick) || pick.number != h.number)
            {
                return null;
            }
            if (act == "away")
            {
                picks.Remove(player.owner);
                life.GoTo(string.Empty);
                return "You act as if nothing happened.";
            }
            if (act == "feel" && pick.started < 0d)
            {
                pick.started = life.Clock();
                pick.bar = nextBar++;
                life.Act(player);
                return null;
            }
            if (NumberAfter(act, "push") != pick.bar || pick.started < 0d)
            {
                return null;
            }
            double late = life.Clock() - pick.started - PinSeconds;
            pick.started = -1d;
            if (Recipes.Points(late, GoodPin(h) * 0.4f, GoodPin(h)) > 1)
            {
                pick.pin++;
                return pick.pin <= h.lockLevel ? "Click!" : BrokenIn(player, h);
            }
            pick.wrong++;
            if (pick.wrong < WrongPins)
            {
                return "It slips back.";
            }
            picks.Remove(player.owner);
            pickAgain[player.owner] = life.Now().AddMinutes(TryAgainMinutes);
            life.BurglaryCrime(h.number, player, h.Head, h.Address + ", tried", h.alarm);
            LifeChange change = new LifeChange();
            Say(change, h.Head, h.number, "burglary_tried", 0, "Somebody tried to pick the lock of " + h.Address + "." + (h.alarm ? " The alarm went off." : string.Empty));
            life.Store(change);
            life.GoTo(string.Empty);
            return h.alarm ? "The alarm goes off! Run!" : "Your pick breaks. It made a lot of noise.";
        }

        private string BrokenIn(LifePlayer player, Home h)
        {
            picks.Remove(player.owner);
            bool online = AnyoneOnline(h);
            pickAgain[player.owner] = life.Now().AddHours(Rules.burglary_wait_hours * 0.25f);
            robbed[h.number] = life.Now();
            raids.Add(new Raid
            {
                account = player.owner, number = h.number, victim = h.Head, until = life.Now().AddMinutes(Rules.burglary_minutes), left = online ? Rules.burglary_most_things : Rules.burglary_away_most_things
            });
            LetIn(player.owner, h.number, Rules.burglary_minutes, false);
            passes[passes.Count - 1].over = "You have been here too long. You slip out before somebody comes.";
            life.BurglaryCrime(h.number, player, h.Head, h.Address, h.alarm);
            LifeChange change = new LifeChange();
            // Without an alarm the people who live there only find out later; it is written down now, so a restart does not make the home new again.
            Say(change, h.Head, h.number, "burglary", 0, h.alarm ? "Alarm! Somebody broke into " + h.Address + ". The police know it." : "Somebody broke into " + h.Address + ".", !h.alarm);
            life.Store(change);
            life.GoTo(string.Empty);
            return "The door is open. You have " + Minutes(Rules.burglary_minutes) + (h.alarm ? ", and the alarm goes off!" : ".");
        }

        private Raid RaidOf(LifePlayer player, int number)
        {
            return raids.Find(r => r.account == player.owner && r.number == number && r.until > life.Now());
        }

        private bool MaySteal(LifePlayer player, HomePiece p, FurnitureDesign d)
        {
            return raids.Count > 0 && d.Stores && p.number >= HomeBook.First && !HomeAt(p.number).Lives(player.owner) && RaidOf(player, p.number) is Raid raid && (d.kind != "safe" || raid.safe == p.id);
        }

        private MenuPage StealPage(LifePlayer player, HomePiece p)
        {
            Raid raid = RaidOf(player, p.number);
            int left = raid.safe == p.id ? raid.safeLeft : raid.left;
            MenuPage page = new MenuPage { title = FurnitureBook.NameOf(p.item), text = left > 0 ? "Quick! You can take " + left + " more." : "You cannot carry more. Get out!" };
            for (int i = 0; i < p.things.Length && left > 0; i++)
            {
                if (p.things[i] != null)
                {
                    page.Item("Take " + ItemService.Amount(p.things[i].item, 1), "steal " + i + " " + p.things[i].item, Items.Find(p.things[i].item));
                }
            }
            return page.rows.Count > 0 || left <= 0 ? page : page.Line("It is empty.");
        }

        private string Steal(LifePlayer player, HomePiece p, string act)
        {
            Raid raid = RaidOf(player, p.number);
            string[] parts = act.Split(' ');
            StockPlace s = parts.Length == 3 && parts[0] == "steal" && int.TryParse(parts[1], out int place) && place >= 0 && place < p.things.Length ? p.things[place] : null;
            if ((raid.safe == p.id ? raid.safeLeft : raid.left) <= 0 || s == null || s.item != parts[2])
            {
                return null;
            }
            Pack pack = life.Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            if (!pack.Put(Items.Find(s.item), 1, change, MarkOut(p, s.item, s.mark)))
            {
                return "Your pockets are full.";
            }
            if (raid.safe == p.id)
            {
                raid.safeLeft--;
            }
            else
            {
                raid.left--;
            }
            string item = s.item;
            raid.loot += (raid.loot.Length > 0 ? ", " : string.Empty) + ItemService.Amount(item, 1);
            s.amount--;
            WriteThing(change, p, Array.IndexOf(p.things, s));
            life.Items.Done(player.owner, change);
            ThingsMoved(p);
            LifeWorld.Log("Burglary: account " + player.owner + " took " + item + " from home " + p.number + ".");
            return "You took " + ItemService.Amount(item, 1) + ".";
        }

        /// <summary>When the burglar is gone, the people who live there see what is missing.</summary>
        private void BurglarySecond()
        {
            for (int i = raids.Count - 1; i >= 0; i--)
            {
                Raid r = raids[i];
                if (r.until > life.Now())
                {
                    continue;
                }
                raids.RemoveAt(i);
                LifeChange change = new LifeChange();
                Say(change, r.victim, r.number, "burglary_end", 0, "There was a burglar at " + HomeBook.Address(r.number) + ". " + (r.loot.Length > 0 ? "Gone: " + r.loot + "." : "Nothing is gone.") + " Tell the police.");
                life.Store(change);
            }
        }
    }
}
