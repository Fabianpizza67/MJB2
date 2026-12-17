using System;
using Unity.Netcode;

namespace CityGame.Vehicles
{
    /// <summary>Who sits where in one car: a connection id per seat, seat 0 is the driver. Synced to everyone (late joiners too).</summary>
    public struct VehicleSeats : INetworkSerializable, IEquatable<VehicleSeats>
    {
        public const int Max = 5;
        public const ulong Empty = ulong.MaxValue;

        private ulong s0;
        private ulong s1;
        private ulong s2;
        private ulong s3;
        private ulong s4;

        public static VehicleSeats None => new VehicleSeats { s0 = Empty, s1 = Empty, s2 = Empty, s3 = Empty, s4 = Empty };

        public ulong this[int seat]
        {
            get
            {
                switch (seat)
                {
                    case 0: return s0;
                    case 1: return s1;
                    case 2: return s2;
                    case 3: return s3;
                    case 4: return s4;
                    default: return Empty;
                }
            }
            set
            {
                switch (seat)
                {
                    case 0: s0 = value; break;
                    case 1: s1 = value; break;
                    case 2: s2 = value; break;
                    case 3: s3 = value; break;
                    case 4: s4 = value; break;
                }
            }
        }

        public ulong Driver => s0;

        /// <summary>Seat of a connection, or -1.</summary>
        public int SeatOf(ulong clientId)
        {
            for (int i = 0; i < Max; i++)
            {
                if (this[i] == clientId)
                {
                    return i;
                }
            }
            return -1;
        }

        public int Count
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Max; i++)
                {
                    if (this[i] != Empty)
                    {
                        n++;
                    }
                }
                return n;
            }
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref s0);
            serializer.SerializeValue(ref s1);
            serializer.SerializeValue(ref s2);
            serializer.SerializeValue(ref s3);
            serializer.SerializeValue(ref s4);
        }

        public bool Equals(VehicleSeats other)
        {
            return s0 == other.s0 && s1 == other.s1 && s2 == other.s2 && s3 == other.s3 && s4 == other.s4;
        }

        public override bool Equals(object obj)
        {
            return obj is VehicleSeats other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (s0.GetHashCode() * 31 + s1.GetHashCode()) * 31 + s2.GetHashCode() ^ s3.GetHashCode() * 17 ^ s4.GetHashCode();
        }
    }
}
