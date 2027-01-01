using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>Who may come in: viewings, visits of the landlord, roommates, better locks. And how a home looks: paint, floors and dirt.</summary>
    public sealed partial class HousingWorld
    {
        private const float DoorMetres = 6f;
        private const float AskSeconds = 120f;
        private const double CleanSeconds = 4.0;
        private const double CleanBy = 20.0;

        /// <summary>Somebody who may come in without a key for a while.</summary>
        private sealed class Pass
        {
            public long account;
            public int number;
            public DateTime from;
            public DateTime until;
            public bool visit;

            /// <summary>What somebody hears who is still inside when the time is over; null for the normal words.</summary>
            public string over;
        }

        private sealed class Request
        {
            public long account;
            public int number;
            public DateTime until;
        }

        private readonly List<Pass> passes = new List<Pass>();

        /// <summary>People at a door who want to see the home.</summary>
        private readonly List<Request> viewers = new List<Request>();

        /// <summary>People who were asked to come and live somewhere.</summary>
        private readonly List<Request> invites = new List<Request>();
        private readonly Dictionary<long, double> cleanUntil = new Dictionary<long, double>();

        /// <summary>Which home somebody walks to, for the marker in the world.</summary>
        private readonly Dictionary<long, int> ways = new Dictionary<long, int>();

        public bool MayEnter(ulong client, int number)
        {
            long account = life.OwnerOf(client);
            DateTime now = life.Now();
            for (int i = 0; i < passes.Count; i++)
            {
                if (passes[i].account == account && passes[i].number == number && passes[i].from <= now && passes[i].until > now)
                {
                    return true;
                }
            }
            return false;
        }

        private bool AtDoor(LifePlayer player, int number)
        {
            Vector3? at = life.Where(player.client);
            DoorSpec door = DoorPlan.Flat(number);
            return at.HasValue && door != null && (at.Value - door.World).sqrMagnitude < DoorMetres * DoorMetres;
        }

        private bool IsInside(LifePlayer player, int number)
        {
            Vector3? at = life.Where(player.client);
            return at.HasValue && HomeBook.PlaceAt(at.Value) == number;
        }

        /// <summary>A place on the street side of a front door.</summary>
        public static Vector3 Outside(int number, out float yaw)
        {
            DoorSpec door = DoorPlan.Flat(number);
            HomeSpot spot = HomeBook.Of(number);
            float way = spot != null ? spot.inward + 180f : door.turn;
            yaw = door.building.yaw + way;
            return door.building.World(door.local + Quaternion.Euler(0f, way, 0f) * Vector3.forward * 1.3f + Vector3.up * 0.05f);
        }

        private void StepOut(ulong client, int number)
        {
            Vector3 at = Outside(number, out float yaw);
            life.Place(client, at, yaw);
        }

        private void PutStrangersOut(Home h)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (IsInside(life.Players[i], h.number) && !h.Lives(life.Players[i].owner))
                {
                    StepOut(life.Players[i].client, h.number);
                    life.Tell(life.Players[i].client, "This home has other people now.");
                }
            }
        }

        // ---------------------------------------------------------------- viewings

        /// <summary>Somebody at the door wants to see a home. The agent of the town is always there; an owner, agent or tenant has to say yes.</summary>
        private string AskViewing(LifePlayer player, Home h)
        {
            if (!AtDoor(player, h.number))
            {
                return "Walk to the front door first.";
            }
            if (RentOf(h) <= 0 && PriceOf(h) <= 0)
            {
                return "This home is not for rent or for sale.";
            }
            if (h.Empty)
            {
                LetIn(player.owner, h.number, Rules.viewing_minutes, false);
                return "The agent of the town opens the door for you. You have " + Minutes(Rules.viewing_minutes) + " to look around.";
            }
            viewers.RemoveAll(v => v.account == player.owner);
            viewers.Add(new Request { account = player.owner, number = h.number, until = life.Now().AddSeconds(AskSeconds) });
            string text = life.NameOf(player.owner) + " stands at " + h.Address + " and wants to look inside. Let them in with the Homes app on your phone.";
            bool somebody = false;
            foreach (long account in Hosts(h))
            {
                somebody |= life.Online(account);
                life.TellOwner(account, text);
                life.Notify(account, LifeView.Phone);
            }
            return somebody ? "You asked to look inside. Wait at the door." : "Nobody who can let you in is in the city now. Come back later.";
        }

        /// <summary>Who can let people in: who lives there, and without a tenant also the agent.</summary>
        private static List<long> Hosts(Home h)
        {
            List<long> hosts = new List<long> { h.Head };
            hosts.AddRange(h.mates);
            if (h.agent != 0 && h.let == null)
            {
                hosts.Add(h.agent);
            }
            return hosts;
        }

        private string Admit(LifePlayer player, Home h, long account)
        {
            Request asked = viewers.Find(v => v.account == account && v.number == h.number && v.until > life.Now());
            if (asked == null || !Hosts(h).Contains(player.owner))
            {
                return "They are not waiting any more.";
            }
            viewers.Remove(asked);
            LetIn(account, h.number, Rules.viewing_minutes, false);
            life.TellOwner(account, "You can go in at " + h.Address + ". You have " + Minutes(Rules.viewing_minutes) + ".");
            return life.NameOf(account) + " can go in for " + Minutes(Rules.viewing_minutes) + ".";
        }

        private void LetIn(long account, int number, float minutes, bool visit, float after = 0f)
        {
            passes.RemoveAll(p => p.account == account && p.number == number);
            DateTime from = life.Now().AddMinutes(after);
            passes.Add(new Pass { account = account, number = number, from = from, until = from.AddMinutes(minutes), visit = visit });
            if (!visit)
            {
                DoorOpened?.Invoke(number);
            }
        }

        /// <summary>The police may go in for a while: a dog smelled a drug lab.</summary>
        public void PoliceIn(long officer, int number, float minutes)
        {
            LetIn(officer, number, minutes, false);
            Pass pass = passes.Find(p => p.account == officer && p.number == number);
            pass.over = "The time for the search is over.";
        }

        /// <summary>The landlord wants to come in, as far as the agreement allows.</summary>
        private string AskVisit(LifePlayer player, Home h)
        {
            if (h.owner != player.owner || h.let == null)
            {
                return "That is not yours to visit.";
            }
            if (h.let.access == LandlordAccess.Never)
            {
                return "The agreement says that you do not come in. Ask the tenant.";
            }
            Pass now = passes.Find(p => p.account == player.owner && p.number == h.number && p.visit);
            if (now != null)
            {
                return now.from > life.Now() ? "Your visit is at " + DutchTime.FromUtc(now.from).ToString("H:mm") + "." : "You can go in now.";
            }
            float after = h.let.access == LandlordAccess.Always ? 0f : Rules.visit_after_minutes;
            LetIn(player.owner, h.number, Rules.visit_minutes, true, after);
            string when = after > 0f ? "at " + DutchTime.FromUtc(life.Now().AddMinutes(after)).ToString("H:mm") : "now";
            LifeChange change = new LifeChange();
            Say(change, h.let.tenant, h.number, "visit", 0, "Your landlord comes for a visit " + when + ".");
            life.Store(change);
            return "The tenant knows that you come " + when + ". The door opens for you for " + Minutes(Rules.visit_minutes) + ".";
        }

        private void VisitsSecond()
        {
            DateTime now = life.Now();
            for (int i = passes.Count - 1; i >= 0; i--)
            {
                Pass p = passes[i];
                if (p.until > now)
                {
                    continue;
                }
                passes.RemoveAt(i);
                LifePlayer player = life.Player(life.ClientOf(p.account));
                Home h = Look(p.number);
                if (player != null && h != null && !h.Lives(p.account) && IsInside(player, p.number))
                {
                    StepOut(player.client, p.number);
                    life.Tell(player.client, p.over ?? (p.visit ? "Your visit is over." : "The viewing is over. Rent or buy the home with the Homes app on your phone."));
                }
            }
            viewers.RemoveAll(v => v.until <= now);
            invites.RemoveAll(v => v.until <= now);
        }

        /// <summary>The marker to a home that somebody chose in the app.</summary>
        public void FillTask(LifePlayer player, TaskView view)
        {
            if (view.marker || !ways.TryGetValue(player.owner, out int number))
            {
                return;
            }
            if (AtDoor(player, number))
            {
                ways.Remove(player.owner);
                return;
            }
            Vector3 at = Outside(number, out _);
            view.marker = true;
            view.x = at.x;
            view.y = at.y;
            view.z = at.z;
            view.Todo("Go to " + HomeBook.Address(number) + ".");
        }

        public void Leave(LifePlayer player)
        {
            ways.Remove(player.owner);
            cleanUntil.Remove(player.owner);
            cooks.Remove(player.owner);
            picks.Remove(player.owner);
            viewers.RemoveAll(v => v.account == player.owner);
        }

        // ---------------------------------------------------------------- roommates

        private string Invite(LifePlayer player, Home h)
        {
            LifePlayer other = life.Player(life.InFrontOf(player.client));
            string no = h.Head != player.owner ? "Only the one who " + (h.let != null ? "rents" : "owns") + " this home can ask somebody."
                : other == null || other == player ? "Stand in front of the person you want to ask."
                : h.mates.Contains(other.owner) ? "They live here already."
                : other.owner == h.owner ? "They are the landlord."
                : h.mates.Count >= Rules.most_mates ? "No more than " + Rules.most_mates + " roommates fit in here." : null;
            if (no != null)
            {
                return no;
            }
            invites.RemoveAll(i => i.account == other.owner);
            invites.Add(new Request { account = other.owner, number = h.number, until = life.Now().AddSeconds(AskSeconds) });
            life.Tell(other.client, life.NameOf(player.owner) + " asks you to come and live at " + h.Address + ". Say yes or no in the Homes app on your phone.");
            life.Notify(other.owner, LifeView.Phone);
            return "You asked " + life.NameOf(other.owner) + ".";
        }

        private long ShareWithOneMore(Home h)
        {
            return h.let != null ? h.let.rent / (h.mates.Count + 2) : 0;
        }

        private string MoveIn(LifePlayer player, Home h)
        {
            if (!invites.Exists(i => i.account == player.owner && i.number == h.number) || h.Empty || h.Lives(player.owner) || h.mates.Count >= Rules.most_mates)
            {
                return "That is over.";
            }
            invites.RemoveAll(i => i.account == player.owner);
            LifeChange change = new LifeChange();
            h.mates.Add(player.owner);
            change.Write(HousingTables.Mates, h.number, player.owner, life.Now());
            CheckStarter(player.owner, change);
            Say(change, player.owner, h.number, "mate", 0, "You live at " + h.Address + " now. Your key is in your pocket.");
            Say(change, h.Head, h.number, "mate", 0, life.NameOf(player.owner) + " lives at " + h.Address + " now.");
            life.Store(change);
            locks?.GiveKey(h.number, player.owner);
            Changed(h);
            return null;
        }

        /// <summary>A roommate goes, by choice or because the head of the home says so. What is theirs goes in crates to their door.</summary>
        private string MoveOut(Home h, long account, string why)
        {
            if (!h.mates.Remove(account))
            {
                return "They do not live here.";
            }
            LifeChange change = new LifeChange();
            change.Delete(HousingTables.Mates, h.number, account);
            for (int i = h.pieces.Count - 1; i >= 0; i--)
            {
                HomePiece p = h.pieces[i];
                if (p.owner == account)
                {
                    Out(p, change, h.number);
                }
                else if (p.only == account)
                {
                    BoxUp(p, change, h.number);
                }
            }
            life.Freight.HomeLeft(change, h.number, account);
            CheckStarter(account, change);
            Say(change, account, h.number, "mate", 0, why);
            life.Store(change);
            locks?.TakeKeys(h.number, account);
            pendingPieces.Add(h.number);
            Changed(h);
            BackToStarter(account);
            return null;
        }

        // ---------------------------------------------------------------- locks, paint and cleaning

        /// <summary>The head of a home pays for something about it. Null when that is done.</summary>
        private string PayFor(LifePlayer player, Home h, long cents, string what, Action set)
        {
            LifeChange change = new LifeChange();
            string no = life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.External, what + " " + h.Address, change, out _);
            if (no != null)
            {
                return no;
            }
            set();
            Write(change, h);
            life.Store(change);
            Refresh(h);
            return null;
        }

        private string BetterLock(LifePlayer player, Home h)
        {
            int next = h.lockLevel + 1;
            if (h.Head != player.owner || next > 3)
            {
                return next > 3 ? "There is no better lock." : "Only the head of the home does that.";
            }
            return PayFor(player, h, next == 2 ? Rules.lock2_cents : Rules.lock3_cents, "Lock", () => h.lockLevel = next) ?? "A lock of level " + next + " is in the door. Your keys fit.";
        }

        private string BuyAlarm(LifePlayer player, Home h)
        {
            return h.Head != player.owner || h.alarm ? "That does nothing now."
                : PayFor(player, h, Rules.alarm_cents, "Alarm", () => h.alarm = true) ?? "The alarm works. When somebody breaks in, the police and you hear it.";
        }

        public bool MayPaint(Home h, long account)
        {
            return h.let != null ? h.let.tenant == account && h.let.paintOk : h.owner == account && account != 0;
        }

        private string Paint(LifePlayer player, Home h, string what, int choice)
        {
            string[] names = what == "floor" ? HomeStyle.FloorNames : what == "wall" ? HomeStyle.PaintNames : what == "paper" ? HomeStyle.PaperNames : null;
            if (names == null || choice < 0 || choice > names.Length)
            {
                return null;
            }
            if (!MayPaint(h, player.owner))
            {
                return "You need permission of the landlord for that.";
            }
            if (choice == (what == "floor" ? h.floor : what == "wall" ? h.wall : h.paper))
            {
                return "It looks like that already.";
            }
            return PayFor(player, h, what == "floor" ? Rules.floor_cents : what == "wall" ? Rules.paint_cents : Rules.paper_cents, what == "floor" ? "Floor" : what == "wall" ? "Paint" : "Wallpaper", () =>
            {
                h.floor = what == "floor" ? choice : h.floor;
                h.wall = what == "wall" ? choice : h.wall;
                h.paper = what == "paper" ? choice : h.paper;
            }) ?? "It looks new.";
        }

        private string Clean(LifePlayer player, Home h)
        {
            if (!h.Lives(player.owner) || !IsInside(player, h.number))
            {
                return "Go home first.";
            }
            if (cleanUntil.TryGetValue(player.owner, out double until) && life.Clock() < until)
            {
                return "You are still busy.";
            }
            if (h.dirt <= 0.0)
            {
                return "It is clean.";
            }
            cleanUntil[player.owner] = life.Clock() + CleanSeconds;
            h.dirt = Math.Max(0.0, h.dirt - CleanBy);
            LifeChange change = new LifeChange();
            Write(change, h);
            life.Store(change);
            life.Act(player);
            return h.dirt <= 0.0 ? "Everything is clean." : "That looks better.";
        }
    }
}
