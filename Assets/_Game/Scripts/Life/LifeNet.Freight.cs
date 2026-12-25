using System.Collections.Generic;
using CityGame.Freight;
using CityGame.Freight.Scene;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Crates that stand on the ground: everybody sees the same ones.</summary>
    public sealed partial class LifeNet
    {
        private readonly HashSet<ulong> toldCrates = new HashSet<ulong>();

        private void BeginFreight()
        {
            life.Freight.CrateChanged += OnCrate;
            VehicleService.Removed += life.Freight.OnVehicleGone;
        }

        private void EndFreight()
        {
            life.Freight.CrateChanged -= OnCrate;
            VehicleService.Removed -= life.Freight.OnVehicleGone;
            toldCrates.Clear();
        }

        /// <summary>Who just came hears of all of them once.</summary>
        private void TickFreight()
        {
            foreach (ulong id in here)
            {
                if (toldCrates.Add(id))
                {
                    foreach (Crate c in life.Freight.Crates)
                    {
                        if (c.place == CratePlace.Ground)
                        {
                            CrateRpc(c.id, true, c.at, c.yaw, FreightWorld.IsFurniture(c.item), RpcTarget.Single(id, RpcTargetUse.Temp));
                        }
                    }
                }
            }
            toldCrates.IntersectWith(here);
        }

        private void OnCrate(long id, Crate c)
        {
            bool stands = c != null && c.place == CratePlace.Ground;
            CrateRpc(id, stands, stands ? c.at : Vector3.zero, stands ? c.yaw : 0f, stands && FreightWorld.IsFurniture(c.item), RpcTarget.ClientsAndHost);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CrateRpc(long id, bool stands, Vector3 at, float yaw, bool flat, RpcParams to)
        {
            CrateScene.Set(id, stands, at, yaw, flat);
        }
    }
}
