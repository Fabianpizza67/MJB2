using System.Collections.Generic;
using CityGame.Core;
using CityGame.Farms;
using CityGame.Farms.Scene;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The fields of the polder over the network: everybody hears how each of the fifteen looks, and again when it changes.</summary>
    public sealed partial class LifeNet
    {
        private readonly HashSet<ulong> toldFields = new HashSet<ulong>();
        private readonly bool[] fieldChanged = new bool[PolderPlan.Count];
        private float nextFields;

        private void BeginFarms()
        {
            life.Farms.Changed += OnField;
        }

        private void EndFarms()
        {
            life.Farms.Changed -= OnField;
            toldFields.Clear();
        }

        private void OnField(int field)
        {
            fieldChanged[field] = true;
        }

        private void TickFarms()
        {
            life.Farms.Step(Time.deltaTime);
            if (Time.unscaledTime < nextFields)
            {
                return;
            }
            nextFields = Time.unscaledTime + 0.5f;
            for (int i = 0; i < fieldChanged.Length; i++)
            {
                if (fieldChanged[i])
                {
                    fieldChanged[i] = false;
                    FieldRpc(life.Farms.Look(i), RpcTarget.ClientsAndHost);
                }
            }
            foreach (ulong id in here)
            {
                if (toldFields.Add(id))
                {
                    for (int i = 0; i < PolderPlan.Count; i++)
                    {
                        FieldRpc(life.Farms.Look(i), RpcTarget.Single(id, RpcTargetUse.Temp));
                    }
                }
            }
            toldFields.IntersectWith(here);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void FieldRpc(FieldLook look, RpcParams rpcParams)
        {
            if (!HeadlessMode.Active)
            {
                PolderScenery.Set(look);
            }
        }
    }
}
