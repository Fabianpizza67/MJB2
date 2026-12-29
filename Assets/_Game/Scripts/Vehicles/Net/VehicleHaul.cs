using System;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What can be seen of the things in or on a vehicle.</summary>
    public enum LoadLook : byte
    {
        None = 0,
        Pallets = 1,
        Food = 2,
        Container = 3,
        Machine = 4,
        Liquid = 5
    }

    /// <summary>
    /// What a vehicle carries and what it is coupled to, synced on change. A truck has the model and the load of its trailer here too, so the driver's
    /// computer can work with the weight before it knows the trailer itself.
    /// </summary>
    public struct VehicleHaul : INetworkSerializable, IEquatable<VehicleHaul>
    {
        private const float Unit = 10f;

        /// <summary>The network number of the trailer behind a truck, or of the truck in front of a trailer. 0 = loose.</summary>
        public ulong partner;
        public byte model;
        private ushort load;
        private ushort behind;
        public LoadLook look;
        public byte count;

        /// <summary>The cooling of a fridge trailer runs.</summary>
        public bool cooling;

        public float LoadKg
        {
            get => load * Unit;
            set => load = (ushort)Mathf.Clamp(Mathf.RoundToInt(value / Unit), 0, ushort.MaxValue);
        }

        /// <summary>Only on a truck: the load of its trailer.</summary>
        public float BehindKg
        {
            get => behind * Unit;
            set => behind = (ushort)Mathf.Clamp(Mathf.RoundToInt(value / Unit), 0, ushort.MaxValue);
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref partner);
            serializer.SerializeValue(ref model);
            serializer.SerializeValue(ref load);
            serializer.SerializeValue(ref behind);
            serializer.SerializeValue(ref look);
            serializer.SerializeValue(ref count);
            serializer.SerializeValue(ref cooling);
        }

        public bool Equals(VehicleHaul other)
        {
            return partner == other.partner && model == other.model && load == other.load && behind == other.behind && look == other.look && count == other.count && cooling == other.cooling;
        }

        public override bool Equals(object obj)
        {
            return obj is VehicleHaul other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)partner ^ model << 24 ^ load << 8 ^ behind ^ (int)look << 28 ^ count << 16 ^ (cooling ? 1 << 30 : 0);
        }
    }
}
