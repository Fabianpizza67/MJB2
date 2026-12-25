using System;
using CityGame.Vehicles;
using Unity.Netcode;

namespace CityGame.Boats
{
    /// <summary>
    /// Who is where on one boat: a connection id per place. Place 0 is the helm, then the seats, then the people who walk around on deck. Only places that
    /// are taken go over the network.
    /// </summary>
    public struct BoatCrew : INetworkSerializable, IEquatable<BoatCrew>
    {
        public const int Max = 20;
        public const ulong Empty = VehicleSeats.Empty;

        private VehicleSeats a;
        private VehicleSeats b;
        private VehicleSeats c;
        private VehicleSeats d;

        public static BoatCrew None => new BoatCrew { a = VehicleSeats.None, b = VehicleSeats.None, c = VehicleSeats.None, d = VehicleSeats.None };

        public ulong this[int place]
        {
            get
            {
                int i = place % VehicleSeats.Max;
                switch (place / VehicleSeats.Max)
                {
                    case 0: return a[i];
                    case 1: return b[i];
                    case 2: return c[i];
                    case 3: return d[i];
                    default: return Empty;
                }
            }
            set
            {
                int i = place % VehicleSeats.Max;
                switch (place / VehicleSeats.Max)
                {
                    case 0: a[i] = value; break;
                    case 1: b[i] = value; break;
                    case 2: c[i] = value; break;
                    case 3: d[i] = value; break;
                }
            }
        }

        /// <summary>Whoever is at the helm.</summary>
        public ulong Driver => a[0];

        public int Count => a.Count + b.Count + c.Count + d.Count;

        /// <summary>The place of a connection, or -1.</summary>
        public int SeatOf(ulong client)
        {
            for (int i = 0; client != Empty && i < Max; i++)
            {
                if (this[i] == client)
                {
                    return i;
                }
            }
            return -1;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            uint taken = 0;
            for (int i = 0; serializer.IsWriter && i < Max; i++)
            {
                taken |= this[i] != Empty ? 1u << i : 0u;
            }
            serializer.SerializeValue(ref taken);
            if (serializer.IsReader)
            {
                this = None;
            }
            for (int i = 0; i < Max; i++)
            {
                if ((taken & 1u << i) != 0)
                {
                    ulong id = this[i];
                    serializer.SerializeValue(ref id);
                    this[i] = id;
                }
            }
        }

        public bool Equals(BoatCrew other)
        {
            return a.Equals(other.a) && b.Equals(other.b) && c.Equals(other.c) && d.Equals(other.d);
        }
    }
}
