using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>What everybody hears about shops and workplaces: customers, a nod, who has the counter.</summary>
    public sealed partial class LifeNet
    {
        /// <summary>One bit per job in <see cref="Jobs.All"/> that a player is doing now.</summary>
        private readonly NetworkVariable<byte> staffed = new NetworkVariable<byte>();
        /// <summary>The start lights (high byte) and those of the drag strip.</summary>
        private readonly NetworkVariable<ushort> raceLights = new NetworkVariable<ushort>();
        private readonly NetworkVariable<FixedString512Bytes> raceBoard = new NetworkVariable<FixedString512Bytes>();
        private readonly HashSet<ulong> toldCustomers = new HashSet<ulong>();
        private LawLinks links;
        private byte shownStaff;
        private string boardText = string.Empty;
        private int boardSent = -1;
        private float nextLook;

        partial void BeginParts()
        {
            life.CustomerChanged += OnCustomer;
            life.Served += OnServed;
            life.RideWanted += OnRide;
            links = new LawLinks(life);
            links.Begin();
            BeginShops();
            BeginPapers();
            BeginFarms();
            BeginFreight();
            BeginMarket();
            BeginHomes();
            BeginCrime();
            BeginPictures();
            BeginTv();
        }

        partial void EndParts()
        {
            life.CustomerChanged -= OnCustomer;
            life.Served -= OnServed;
            life.RideWanted -= OnRide;
            links.End();
            EndShops();
            EndPapers();
            EndFarms();
            EndFreight();
            EndMarket();
            EndHomes();
            EndDrugs();
            EndCrime();
            EndPictures();
            EndTv();
            EndVideos();
            toldCustomers.Clear();
        }

        partial void FrameParts()
        {
            // A tractor crosses a square in less than a second.
            life.Farms.Step(Time.deltaTime);
            life.Crime.Step();
            life.Tv.Step();
            TickPictures();
            TickVideos();
        }

        partial void TickParts()
        {
            links.Tick();
            TickShops();
            TickFarms();
            TickFreight();
            TickMarket();
            TickHomes();
            TickDrugs();
            TickCrime();
            TickTv();
            byte now = 0;
            for (int i = 0; i < life.Players.Count; i++)
            {
                for (int j = 0; j < Jobs.All.Length; j++)
                {
                    now |= life.Players[i].duty == Jobs.All[j].id ? (byte)(1 << j) : (byte)0;
                }
            }
            if (staffed.Value != now)
            {
                staffed.Value = now;
            }
            foreach (ulong id in here)
            {
                if (toldCustomers.Add(id))
                {
                    for (int i = 0; i < life.Customers.Count; i++)
                    {
                        ShopCustomer c = life.Customers[i];
                        CustomerRpc(c.id, c.shop == Jobs.Cafe, (short)c.seed, true, RpcTarget.Single(id, RpcTargetUse.Temp));
                    }
                }
            }
            toldCustomers.IntersectWith(here);
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || life == null)
            {
                return;
            }
            life.Races.Step(life.Clock());
            ushort lights = (ushort)(life.Races.Lights << 8 | life.Races.StripLights);
            if (raceLights.Value != lights)
            {
                raceLights.Value = lights;
            }
            if (boardSent != life.Races.BoardVersion)
            {
                boardSent = life.Races.BoardVersion;
                FixedString512Bytes text = default;
                text.CopyFromTruncated(life.Races.Board);
                raceBoard.Value = text;
            }
        }

        private void LateUpdate()
        {
            if (IsClient && !HeadlessMode.Active)
            {
                Races.RaceScene.Show((byte)(raceLights.Value >> 8), (byte)raceLights.Value, boardText);
            }
            CityGame.Pictures.PictureClient.Tick();
            CityGame.Tv.Scene.TvClient.Tick();
            Companies.Scene.ShopScene.Tick();
            Housing.Scene.HomeScene.Tick();
            Companies.Scene.ShopVisitors.Tick();
            Companies.Scene.ShopPeople.Tick();
            Companies.Scene.MarketScene.Tick();
            Housing.Scene.HomeSigns.Tick();
            if (!IsClient || HeadlessMode.Active || Time.unscaledTime < nextLook && staffed.Value == shownStaff)
            {
                return;
            }
            // Also now and then: the rooms come and go.
            nextLook = Time.unscaledTime + 1f;
            CarTrade.Scene.StationPosts.Make();
            CarTrade.Scene.ChopYardView.Make();
            Drugs.Scene.DealerView.Make();
            Farms.Scene.PolderScenery.Make();
            Companies.Scene.MarketScene.Make();
            Boats.BoatPlaces.MakeUses();
            Bikes.BikePlaces.MakeUses();
            Transit.BusPlaces.MakeUses();
            if (!raceBoard.Value.Equals(boardText))
            {
                boardText = raceBoard.Value.ToString();
            }
            CarTrade.Scene.Examiners.Tick();
            shownStaff = staffed.Value;
            for (int j = 0; j < Jobs.All.Length; j++)
            {
                Scene.Clerks.Staffed(Jobs.All[j].id, (shownStaff & 1 << j) != 0);
            }
        }

        private void OnRide(ulong client)
        {
            RideRpc(RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void RideRpc(RpcParams rpcParams)
        {
            UI.ArrivalRide.Play(true);
        }

        private void OnCustomer(ShopCustomer customer, bool comes)
        {
            CustomerRpc(customer.id, customer.shop == Jobs.Cafe, (short)customer.seed, comes, RpcTarget.ClientsAndHost);
        }

        private void OnServed(string shop)
        {
            NodRpc((byte)(shop == Jobs.Cafe ? 0 : shop == Jobs.Market ? 1 : 2));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CustomerRpc(int id, bool cafe, short seed, bool comes, RpcParams rpcParams)
        {
            if (!HeadlessMode.Active)
            {
                Scene.Clerks.Customer(id, cafe ? Jobs.Cafe : Jobs.Market, seed, comes);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void NodRpc(byte shop)
        {
            if (!HeadlessMode.Active)
            {
                Scene.Clerks.Nod(shop == 0 ? Jobs.Cafe : shop == 1 ? Jobs.Market : "foodbank");
            }
        }
    }
}
