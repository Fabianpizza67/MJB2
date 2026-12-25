using System.Collections.Generic;
using CityGame.Homes;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.World.Interiors;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Homes of players over the network: how they look and what is offered goes to everybody, the furniture only to who is near.</summary>
    public sealed partial class LifeNet
    {
        private readonly HashSet<ulong> toldHomes = new HashSet<ulong>();
        private readonly HashSet<int> changedHomes = new HashSet<int>();
        private float nextHomes;
        private CityGame.Economy.IWalletService homeWallets;

        private void BeginHomes()
        {
            life.Housing.Connect(HomeService.Current);
            life.Housing.HomeChanged += OnHome;
            homeWallets = CityGame.Economy.Wallets.Service;
            homeWallets.Moved += life.Housing.OnMoney;
        }

        private void EndHomes()
        {
            life.Housing.HomeChanged -= OnHome;
            homeWallets.Moved -= life.Housing.OnMoney;
            toldHomes.Clear();
            changedHomes.Clear();
        }

        private void OnHome(int number)
        {
            changedHomes.Add(number);
        }

        private void TickHomes()
        {
            if (Time.unscaledTime < nextHomes)
            {
                return;
            }
            nextHomes = Time.unscaledTime + 0.5f;
            if (changedHomes.Count > 0)
            {
                HomeStatesRpc(life.Housing.StatesOf(changedHomes, false), RpcTarget.ClientsAndHost);
                changedHomes.Clear();
            }
            foreach (ulong id in here)
            {
                if (toldHomes.Add(id))
                {
                    HousingRules r = life.config.housing;
                    HomePricesRpc(new[] { r.flat.rent_cents, r.row_house.rent_cents, r.detached.rent_cents }, new[] { r.flat.price_cents, r.row_house.price_cents, r.detached.price_cents },
                        RpcTarget.Single(id, RpcTargetUse.Temp));
                    HomeStatesRpc(life.Housing.StatesOf(null, true), RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
            toldHomes.IntersectWith(here);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HomePricesRpc(int[] rents, int[] prices, RpcParams rpcParams)
        {
            HomeSigns.Clear();
            HomeSigns.SetTown(rents, prices);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void HomeStatesRpc(HomeStates states, RpcParams rpcParams)
        {
            if (states.first)
            {
                HomeLooks.SetAll(states.numbers, states.looks);
            }
            for (int i = 0; i < states.numbers.Length; i++)
            {
                HomeLooks.Set(states.numbers[i], HomeLook.Unpack(states.looks[i]));
                HomeSigns.Set(states.numbers[i], states.rents[i], states.prices[i]);
            }
        }
    }
}
