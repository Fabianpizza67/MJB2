using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Core;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The market over the network: everybody hears how each stall looks, and again when it changes, and who of the town walks up to one.</summary>
    public sealed partial class LifeNet
    {
        private readonly HashSet<ulong> toldStalls = new HashSet<ulong>();
        private readonly bool[] stallChanged = new bool[MarketPlan.Count];
        private readonly bool[] stallHelped = new bool[MarketPlan.Count];
        private float nextStalls;

        private void BeginMarket()
        {
            life.Companies.StallChanged += OnStall;
            life.Companies.VisitChanged += OnStallVisit;
        }

        private void EndMarket()
        {
            life.Companies.StallChanged -= OnStall;
            life.Companies.VisitChanged -= OnStallVisit;
            toldStalls.Clear();
        }

        private void OnStall(int stall)
        {
            stallChanged[stall] = true;
        }

        private void OnStallVisit(ShopVisit visit, bool comes)
        {
            if (visit.stall != null)
            {
                StallVisitRpc(visit.id, (byte)visit.stall.index, (short)visit.seed, comes);
            }
        }

        private void TickMarket()
        {
            if (Time.unscaledTime < nextStalls)
            {
                return;
            }
            nextStalls = Time.unscaledTime + 0.5f;
            for (int i = 0; i < stallChanged.Length; i++)
            {
                // The clock sends town workers home too.
                bool helped = life.Companies.Helped(i);
                if (stallChanged[i] || helped != stallHelped[i])
                {
                    stallChanged[i] = false;
                    stallHelped[i] = helped;
                    StallRpc(life.Companies.LookOf(i), RpcTarget.ClientsAndHost);
                }
            }
            foreach (ulong id in here)
            {
                if (toldStalls.Add(id))
                {
                    for (int i = 0; i < MarketPlan.Count; i++)
                    {
                        StallRpc(life.Companies.LookOf(i), RpcTarget.Single(id, RpcTargetUse.Temp));
                    }
                }
            }
            toldStalls.IntersectWith(here);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void StallRpc(StallLook look, RpcParams rpcParams)
        {
            if (!HeadlessMode.Active)
            {
                MarketScene.Set(look);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void StallVisitRpc(int id, byte stall, short seed, bool comes)
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            if (comes)
            {
                MarketScene.Come(id, stall, seed);
            }
            else
            {
                MarketScene.TurnAround(id);
            }
        }
    }
}
