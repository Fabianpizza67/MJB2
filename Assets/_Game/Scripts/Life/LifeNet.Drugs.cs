using System.Collections.Generic;
using CityGame.Core;
using CityGame.Drugs;
using CityGame.Drugs.Scene;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// The plant tents and lab tables over the network. A computer only hears of the ones close to its player: whoever changes the game to look through walls
    /// still cannot make a list of every lab in the city.
    /// </summary>
    public sealed partial class LifeNet
    {
        private const float LabSeen = 40f;
        private const float LabGone = 55f;

        /// <summary>For everybody who is here: the pieces that they were told about, and how those looked then.</summary>
        private readonly Dictionary<ulong, Dictionary<long, byte>> toldLabs = new Dictionary<ulong, Dictionary<long, byte>>();
        private readonly List<long> goneLabs = new List<long>();
        private readonly List<ulong> goneViewers = new List<ulong>();
        private float nextLabs;

        private void EndDrugs()
        {
            toldLabs.Clear();
        }

        private void TickDrugs()
        {
            if (Time.unscaledTime < nextLabs)
            {
                return;
            }
            nextLabs = Time.unscaledTime + 0.5f;
            foreach (ulong id in here)
            {
                Vector3? at = life.Where(id);
                if (at.HasValue)
                {
                    TellLabs(id, at.Value);
                }
            }
            goneViewers.Clear();
            foreach (ulong id in toldLabs.Keys)
            {
                if (!here.Contains(id))
                {
                    goneViewers.Add(id);
                }
            }
            for (int i = 0; i < goneViewers.Count; i++)
            {
                toldLabs.Remove(goneViewers[i]);
            }
        }

        private void TellLabs(ulong id, Vector3 eyes)
        {
            toldLabs.TryGetValue(id, out Dictionary<long, byte> told);
            IReadOnlyList<LabPiece> all = life.Drugs.Pieces;
            if (told == null && all.Count == 0)
            {
                return;
            }
            if (told == null)
            {
                toldLabs[id] = told = new Dictionary<long, byte>();
            }
            goneLabs.Clear();
            foreach (KeyValuePair<long, byte> pair in told)
            {
                goneLabs.Add(pair.Key);
            }
            for (int i = 0; i < all.Count; i++)
            {
                LabPiece p = all[i];
                bool knows = told.TryGetValue(p.id, out byte look);
                float far = (p.at - eyes).sqrMagnitude;
                if (far > (knows ? LabGone * LabGone : LabSeen * LabSeen))
                {
                    continue;
                }
                goneLabs.Remove(p.id);
                if (!knows || look != p.look)
                {
                    told[p.id] = p.look;
                    LabRpc(p.id, p.look, p.at, p.yaw, RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
            for (int i = 0; i < goneLabs.Count; i++)
            {
                told.Remove(goneLabs[i]);
                LabGoneRpc(goneLabs[i], RpcTarget.Single(id, RpcTargetUse.Temp));
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void LabRpc(long id, byte look, Vector3 at, float yaw, RpcParams to)
        {
            if (!HeadlessMode.Active)
            {
                LabScene.Set(id, look, at, yaw);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void LabGoneRpc(long id, RpcParams to)
        {
            LabScene.Remove(id);
        }
    }
}
