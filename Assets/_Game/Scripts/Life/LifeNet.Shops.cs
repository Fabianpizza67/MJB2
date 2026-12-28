using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Companies.UI;
using CityGame.Core;
using CityGame.Network;
using CityGame.Player;
using CityGame.World.Interiors;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// The shops of companies over the network: the boards outside go to everybody, what stands inside only to people near, and town people who come
    /// to buy. Also the lock on the front door.
    /// </summary>
    public sealed partial class LifeNet
    {
        private const float FloorFrom = 45f;

        private sealed class ShopLocks : IDoorLocks
        {
            public CompanyWorld companies;

            public string WhyShut(ulong clientId, DoorSpec door)
            {
                return companies.WhyShut(clientId, door.building);
            }
        }

        private struct DoorCall
        {
            public double at;
            public int building;
        }

        private readonly Dictionary<int, bool> toldOpen = new Dictionary<int, bool>();
        private readonly Dictionary<int, int> versions = new Dictionary<int, int>();
        private readonly HashSet<int> changedFloors = new HashSet<int>();
        private readonly HashSet<ulong> toldFronts = new HashSet<ulong>();
        private readonly Dictionary<(ulong, int), int> toldFloors = new Dictionary<(ulong, int), int>();
        private readonly List<DoorCall> doorCalls = new List<DoorCall>();
        private readonly List<int> shut = new List<int>();

        private void BeginShops()
        {
            CompanyWorld w = life.Companies;
            w.FrontChanged += OnFront;
            w.FloorChanged += OnFloor;
            w.VisitChanged += OnVisit;
            w.GuestMoved += OnGuest;
            w.PlacingWanted += OnPlacing;
            CityDoorsNet.ShopLocks = new ShopLocks { companies = w };
            foreach (Company c in w.All)
            {
                if (c.premises != null)
                {
                    OnFront(c.premises.building);
                }
            }
        }

        private void EndShops()
        {
            CompanyWorld w = life.Companies;
            w.FrontChanged -= OnFront;
            w.FloorChanged -= OnFloor;
            w.VisitChanged -= OnVisit;
            w.GuestMoved -= OnGuest;
            w.PlacingWanted -= OnPlacing;
            CityDoorsNet.ShopLocks = null;
            toldOpen.Clear();
            versions.Clear();
            changedFloors.Clear();
            toldFronts.Clear();
            toldFloors.Clear();
            doorCalls.Clear();
        }

        /// <summary>On every computer when the connection ends.</summary>
        private static void ForgetShops()
        {
            ShopVisitors.Clear();
            ShopPeople.Clear();
            ShopFronts.Clear();
            CarTrade.Scene.StationPosts.Clear();
            CarTrade.Scene.ChopYardView.Clear();
            CityGame.Drugs.Scene.DealerView.Clear();
            CityGame.Drugs.Scene.LabScene.Clear();
            Boats.BoatPlaces.ClearUses();
            CityGame.Freight.Scene.CrateScene.Clear();
            Bikes.BikePlaces.ClearUses();
            Transit.BusPlaces.ClearUses();
            Races.RaceScene.Clear();
            MarketScene.Clear();
            CityGame.Housing.Scene.HomeScene.Clear();
            CityGame.Housing.Scene.HomeSigns.Clear();
            HomeLooks.Clear();
        }

        // ---------------------------------------------------------------- server

        private void OnFront(int building)
        {
            Company c = life.Companies.At(building);
            if (c == null)
            {
                toldOpen.Remove(building);
                ShopFronts.Remove(building);
            }
            else
            {
                bool open = life.Companies.IsOpen(c);
                toldOpen[building] = open;
                ShopFronts.Set(building, FrontOf(c, open));
                if (!open)
                {
                    shut.Add(building);
                }
            }
            OnFloor(building);
            SendFront(building, c, RpcTarget.NotServer);
        }

        private static ShopFront FrontOf(Company c, bool open)
        {
            return new ShopFront
            {
                name = c.name, icon = (byte)c.icon, colour = (byte)c.colour, colourB = (byte)c.colourB, open = open, sign = c.Has(FittingKind.Sign, false),
                from = (byte)c.premises.from, until = (byte)c.premises.until
            };
        }

        private void SendFront(int building, Company c, RpcParams to)
        {
            ShopFront f = c != null ? FrontOf(c, toldOpen[building]) : new ShopFront { name = string.Empty };
            FrontRpc((short)building, c != null, f.name, f.icon, f.colour, f.colourB, (byte)((f.open ? 1 : 0) | (f.sign ? 2 : 0)), f.from, f.until, to);
        }

        private void OnFloor(int building)
        {
            versions[building] = (versions.TryGetValue(building, out int v) ? v : 0) + 1;
            changedFloors.Add(building);
        }

        private void OnPlacing(ulong client, Company c, Fitting f)
        {
            PlacingRpc((short)c.premises.building, f.id, (byte)f.kind, (short)f.turn, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        private void OnVisit(ShopVisit visit, bool comes)
        {
            if (visit.stall != null)
            {
                // See LifeNet.Market.cs.
                return;
            }
            int building = visit.company.premises != null ? visit.company.premises.building : -1;
            VisitRpc(visit.id, (short)building, visit.shelf.id, visit.register.id, (short)visit.seed, comes);
            if (building >= 0)
            {
                // Somebody of the shop holds the door: once to come in and once to go out.
                doorCalls.Add(new DoorCall { at = Time.unscaledTimeAsDouble + (comes ? 2d : 0.5d), building = building });
                if (comes)
                {
                    doorCalls.Add(new DoorCall { at = Time.unscaledTimeAsDouble + System.Math.Max(4d, visit.paysAt - life.Clock() + 0.5d), building = building });
                }
            }
        }

        /// <summary>Somebody holds the door for a guest too, when they come in and when they have walked back to it.</summary>
        private void OnGuest(Company c, Fitting table, bool comes)
        {
            if (c.premises != null)
            {
                IslandBuilding b = ShopFloor.Of(c.premises.building);
                float far = new Vector2(table.x - b.door, table.z).magnitude;
                doorCalls.Add(new DoorCall { at = Time.unscaledTimeAsDouble + (comes ? 2d : System.Math.Max(0.5d, far / 1.3d - 1d)), building = c.premises.building });
            }
        }

        private void TickShops()
        {
            CompanyWorld w = life.Companies;
            foreach (Company c in w.All)
            {
                // The clock opens and closes shops too.
                if (c.premises != null && toldOpen.TryGetValue(c.premises.building, out bool told) && told != w.IsOpen(c))
                {
                    OnFront(c.premises.building);
                }
            }
            foreach (int building in changedFloors)
            {
                Company c = w.At(building);
                if (c != null)
                {
                    FloorView view = FloorView.Of(c, w.IsOpen(c));
                    ShopScene.Set(building, c.id, view.Fittings(), view.workers);
                }
            }
            changedFloors.Clear();
            Doors();
            foreach (ulong id in here)
            {
                if (id == NetworkManager.LocalClientId && IsHost)
                {
                    continue;
                }
                if (toldFronts.Add(id))
                {
                    foreach (int building in toldOpen.Keys)
                    {
                        SendFront(building, w.At(building), RpcTarget.Single(id, RpcTargetUse.Temp));
                    }
                }
                SendFloor(id);
            }
            if (toldFronts.Count > here.Count)
            {
                ForgetGone();
            }
        }

        private void ForgetGone()
        {
            toldFronts.IntersectWith(here);
            List<(ulong, int)> old = new List<(ulong, int)>();
            foreach ((ulong, int) key in toldFloors.Keys)
            {
                if (!here.Contains(key.Item1))
                {
                    old.Add(key);
                }
            }
            for (int i = 0; i < old.Count; i++)
            {
                toldFloors.Remove(old[i]);
            }
        }

        /// <summary>At most one shop per player and round, only what they have not seen yet.</summary>
        private void SendFloor(ulong id)
        {
            NetworkObject body = PlayerRegistry.Get(id);
            if (body == null)
            {
                return;
            }
            Vector3 at = body.transform.position;
            foreach (int building in toldOpen.Keys)
            {
                int now = versions[building];
                if (toldFloors.TryGetValue((id, building), out int told) && told == now || (ShopFloor.Of(building).Origin - at).sqrMagnitude > FloorFrom * FloorFrom)
                {
                    continue;
                }
                toldFloors[(id, building)] = now;
                Company c = life.Companies.At(building);
                FloorRpc((short)building, FloorView.Of(c, life.Companies.IsOpen(c)), RpcTarget.Single(id, RpcTargetUse.Temp));
                return;
            }
        }

        private void Doors()
        {
            CityDoorsNet doors = CityDoorsNet.Instance;
            for (int i = shut.Count - 1; i >= 0; i--)
            {
                DoorSpec door = Entrance(shut[i]);
                if (doors == null || door == null || life.Companies.At(shut[i]) == null || life.Companies.IsOpen(life.Companies.At(shut[i])) || !CityDoors.IsOpen(door) || doors.Close(door))
                {
                    shut.RemoveAt(i);
                }
            }
            for (int i = doorCalls.Count - 1; i >= 0; i--)
            {
                if (Time.unscaledTimeAsDouble >= doorCalls[i].at)
                {
                    DoorSpec door = Entrance(doorCalls[i].building);
                    if (doors != null && door != null && !CityDoors.IsOpen(door))
                    {
                        doors.ServerOpen(door);
                    }
                    doorCalls.RemoveAt(i);
                }
            }
        }

        private static DoorSpec Entrance(int building)
        {
            IslandBuilding b = ShopFloor.Of(building);
            IReadOnlyList<DoorSpec> all = DoorPlan.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].building == b && all[i].kind == DoorKind.Entrance)
                {
                    return all[i];
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- clients

        [Rpc(SendTo.SpecifiedInParams)]
        private void FrontRpc(short building, bool rented, string name, byte icon, byte colour, byte colourB, byte flags, byte from, byte until, RpcParams rpcParams)
        {
            if (rented)
            {
                ShopFronts.Set(building, new ShopFront
                {
                    name = name, icon = icon, colour = colour, colourB = colourB, open = (flags & 1) != 0, sign = (flags & 2) != 0, from = from, until = until
                });
            }
            else
            {
                ShopFronts.Remove(building);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void FloorRpc(short building, FloorView view, RpcParams rpcParams)
        {
            ShopScene.Set(building, view.company, view.Fittings(), view.workers);
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void VisitRpc(int id, short building, long shelf, long register, short seed, bool comes)
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            if (comes)
            {
                ShopVisitors.Come(id, building, shelf, register, seed);
            }
            else
            {
                ShopVisitors.TurnAround(id);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void PlacingRpc(short building, long fitting, byte kind, short turn, RpcParams rpcParams)
        {
            ShopPlacing.Begin(building, fitting, (FittingKind)kind, turn);
        }
    }
}
