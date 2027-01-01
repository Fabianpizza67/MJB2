using System.Collections.Generic;
using CityGame.Freight;
using CityGame.Freight.Scene;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>A crate on the ground as it is sent: a number, a place and what it looks like.</summary>
    public struct CrateLook : INetworkSerializable
    {
        public long id;
        public float x;
        public float z;

        /// <summary>Centimetres.</summary>
        public short y;

        /// <summary>Steps of two degrees.</summary>
        public byte yaw;

        /// <summary>A flat carton with furniture instead of a wooden crate.</summary>
        public bool flat;

        public Vector3 At => new Vector3(x, y * 0.01f, z);

        public CrateLook(Crate c)
        {
            id = c.id;
            x = c.at.x;
            z = c.at.z;
            y = (short)Mathf.Clamp(Mathf.RoundToInt(c.at.y * 100f), short.MinValue, short.MaxValue);
            yaw = (byte)(Mathf.RoundToInt(Mathf.Repeat(c.yaw, 360f) * 0.5f) % 180);
            flat = FreightWorld.IsFlat(c.item);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref id);
            serializer.SerializeValue(ref x);
            serializer.SerializeValue(ref z);
            serializer.SerializeValue(ref y);
            serializer.SerializeValue(ref yaw);
            serializer.SerializeValue(ref flat);
        }
    }

    /// <summary>
    /// Crates that stand on the ground. There can be thousands, so everybody only hears of those in the squares of the map around them: a whole square at once
    /// when they come near, and after that only what changes there.
    /// </summary>
    public sealed partial class LifeNet
    {
        /// <summary>Squares to each side that somebody knows.</summary>
        private const int CellsAround = 2;
        private const int CratesAtOnce = 48;

        private readonly Dictionary<ulong, HashSet<long>> knownCells = new Dictionary<ulong, HashSet<long>>();
        private readonly Dictionary<ulong, long> lastCell = new Dictionary<ulong, long>();
        private readonly Dictionary<long, long> crateCells = new Dictionary<long, long>();
        private readonly HashSet<long> wantedCells = new HashSet<long>();
        private readonly List<long> leftCells = new List<long>();
        private readonly List<ulong> leftClients = new List<ulong>();
        private int crateTick;

        private void BeginFreight()
        {
            life.Freight.CrateChanged += OnCrate;
            VehicleService.Removed += life.Freight.OnVehicleGone;
            foreach (Crate c in life.Freight.Crates)
            {
                if (c.place == CratePlace.Ground)
                {
                    crateCells[c.id] = FreightWorld.CellOf(c.at);
                }
            }
        }

        private void EndFreight()
        {
            life.Freight.CrateChanged -= OnCrate;
            VehicleService.Removed -= life.Freight.OnVehicleGone;
            knownCells.Clear();
            lastCell.Clear();
            crateCells.Clear();
        }

        /// <summary>Once a second: who came to other squares hears what stands there.</summary>
        private void TickFreight()
        {
            crateTick = (crateTick + 1) % 4;
            if (crateTick != 0)
            {
                return;
            }
            foreach (ulong id in here)
            {
                Vector3? at = life.Where(id);
                if (at.HasValue)
                {
                    TellCells(id, at.Value);
                }
            }
            leftClients.Clear();
            foreach (ulong id in knownCells.Keys)
            {
                if (!here.Contains(id))
                {
                    leftClients.Add(id);
                }
            }
            for (int i = 0; i < leftClients.Count; i++)
            {
                knownCells.Remove(leftClients[i]);
                lastCell.Remove(leftClients[i]);
            }
        }

        private void TellCells(ulong id, Vector3 at)
        {
            if (!knownCells.TryGetValue(id, out HashSet<long> known))
            {
                knownCells.Add(id, known = new HashSet<long>());
            }
            int x = Mathf.FloorToInt(at.x / FreightWorld.CellMetres);
            int z = Mathf.FloorToInt(at.z / FreightWorld.CellMetres);
            if (known.Count > 0 && lastCell.TryGetValue(id, out long last) && last == FreightWorld.CellKey(x, z))
            {
                return;
            }
            lastCell[id] = FreightWorld.CellKey(x, z);
            wantedCells.Clear();
            for (int i = -CellsAround; i <= CellsAround; i++)
            {
                for (int k = -CellsAround; k <= CellsAround; k++)
                {
                    wantedCells.Add(FreightWorld.CellKey(x + i, z + k));
                }
            }
            leftCells.Clear();
            foreach (long cell in known)
            {
                if (!wantedCells.Contains(cell))
                {
                    leftCells.Add(cell);
                }
            }
            for (int i = 0; i < leftCells.Count; i++)
            {
                known.Remove(leftCells[i]);
                if (life.Freight.InCell(leftCells[i]).Count > 0)
                {
                    CellGoneRpc(leftCells[i], RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
            foreach (long cell in wantedCells)
            {
                if (known.Add(cell))
                {
                    SendCell(id, cell);
                }
            }
        }

        private void SendCell(ulong id, long cell)
        {
            IReadOnlyList<Crate> list = life.Freight.InCell(cell);
            for (int from = 0; from < list.Count; from += CratesAtOnce)
            {
                CrateLook[] part = new CrateLook[Mathf.Min(CratesAtOnce, list.Count - from)];
                for (int i = 0; i < part.Length; i++)
                {
                    part[i] = new CrateLook(list[from + i]);
                }
                CratesRpc(cell, part, RpcTarget.Single(id, RpcTargetUse.Temp));
            }
        }

        /// <summary>One crate came, moved or went away.</summary>
        private void OnCrate(long id, Crate c)
        {
            bool stands = c != null && c.place == CratePlace.Ground;
            long now = stands ? FreightWorld.CellOf(c.at) : 0;
            bool stood = crateCells.TryGetValue(id, out long before);
            if (stands)
            {
                crateCells[id] = now;
            }
            else
            {
                crateCells.Remove(id);
            }
            CrateLook[] one = null;
            foreach (KeyValuePair<ulong, HashSet<long>> who in knownCells)
            {
                if (stands && who.Value.Contains(now))
                {
                    one = one ?? new[] { new CrateLook(c) };
                    CratesRpc(now, one, RpcTarget.Single(who.Key, RpcTargetUse.Temp));
                }
                else if (stood && who.Value.Contains(before))
                {
                    CrateGoneRpc(id, RpcTarget.Single(who.Key, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CratesRpc(long cell, CrateLook[] crates, RpcParams to)
        {
            for (int i = 0; i < crates.Length; i++)
            {
                CrateScene.Set(crates[i].id, cell, crates[i].At, crates[i].yaw * 2f, crates[i].flat);
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CrateGoneRpc(long id, RpcParams to)
        {
            CrateScene.Remove(id);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CellGoneRpc(long cell, RpcParams to)
        {
            CrateScene.RemoveCell(cell);
        }
    }
}
