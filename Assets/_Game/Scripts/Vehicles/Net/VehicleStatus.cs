using System;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Lamps and horn as the driver switched them; synced to everyone, also late joiners.</summary>
    public static class VehicleLamps
    {
        public const ushort Headlights = 1;
        public const ushort HighBeam = 2;
        public const ushort IndicatorLeft = 4;
        public const ushort IndicatorRight = 8;
        public const ushort Hazards = 16;
        public const ushort Horn = 32;
        public const ushort All = Headlights | HighBeam | IndicatorLeft | IndicatorRight | Hazards | Horn;

        /// <summary>The light switch: off, dipped, high beam, off. The other lamps stay as they are.</summary>
        public static ushort NextLights(ushort lamps)
        {
            bool on = (lamps & Headlights) != 0;
            bool high = (lamps & HighBeam) != 0;
            int rest = lamps & ~(Headlights | HighBeam);
            return (ushort)(!on ? rest | Headlights : !high ? rest | Headlights | HighBeam : rest);
        }

        /// <summary>Indicators blink on the server's clock, so every computer blinks in step: 0.36 s on, 0.36 s off.</summary>
        public static bool BlinkOn(double serverTime)
        {
            return serverTime % 0.72d < 0.36d;
        }
    }

    /// <summary>
    /// What the server decided about a car, synced on change (about 18 bytes): what the engine may do, fuel and charge, the handling level
    /// of the current driver and the health of every part group.
    /// </summary>
    public struct VehicleStatus : INetworkSerializable, IEquatable<VehicleStatus>
    {
        /// <summary>0..255 = 0..1 engine power allowed.</summary>
        public byte power;
        /// <summary>-127..127 = -1..1 steering pull.</summary>
        public sbyte pull;
        /// <summary>0..255 = 0..1 of the top speed.</summary>
        public byte topSpeed;
        /// <summary>Fuel and battery in percent.</summary>
        public byte fuel;
        public byte charge;
        public byte level;
        /// <summary>1 = the engine is broken until a garage repairs it.</summary>
        private byte faults;
        private ulong partsLow;
        private uint partsHigh;

        public bool EngineBroken
        {
            get => (faults & 1) != 0;
            set => faults = (byte)(value ? faults | 1 : faults & ~1);
        }

        public VehicleCondition Condition => new VehicleCondition { power = power / 255f, pull = pull / 127f, topSpeed = topSpeed / 255f };

        public byte Part(int index)
        {
            if (index < 8)
            {
                return (byte)(partsLow >> (index * 8));
            }
            return (byte)(partsHigh >> ((index - 8) * 8));
        }

        /// <summary>The part group with the least health (the first one of equals).</summary>
        public int Worst(out byte health)
        {
            int worst = 0;
            health = 100;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                byte h = Part(i);
                if (h < health)
                {
                    health = h;
                    worst = i;
                }
            }
            return worst;
        }

        public void SetPart(int index, byte value)
        {
            if (index < 8)
            {
                int shift = index * 8;
                partsLow = (partsLow & ~(0xFFUL << shift)) | ((ulong)value << shift);
            }
            else if (index < 12)
            {
                int shift = (index - 8) * 8;
                partsHigh = (partsHigh & ~(0xFFu << shift)) | ((uint)value << shift);
            }
        }

        public void SetParts(byte[] parts)
        {
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                SetPart(i, parts != null && i < parts.Length ? parts[i] : (byte)100);
            }
        }

        public static VehicleStatus Make(VehicleCondition condition, float fuelFraction, float chargeFraction, int level, byte[] parts)
        {
            VehicleStatus s = new VehicleStatus
            {
                power = (byte)Mathf.RoundToInt(Mathf.Clamp01(condition.power) * 255f),
                pull = (sbyte)Mathf.RoundToInt(Mathf.Clamp(condition.pull, -1f, 1f) * 127f),
                topSpeed = (byte)Mathf.RoundToInt(Mathf.Clamp01(condition.topSpeed) * 255f),
                fuel = (byte)Mathf.RoundToInt(Mathf.Clamp01(fuelFraction) * 100f),
                charge = (byte)Mathf.RoundToInt(Mathf.Clamp01(chargeFraction) * 100f),
                level = (byte)Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel)
            };
            s.SetParts(parts);
            return s;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref power);
            serializer.SerializeValue(ref pull);
            serializer.SerializeValue(ref topSpeed);
            serializer.SerializeValue(ref fuel);
            serializer.SerializeValue(ref charge);
            serializer.SerializeValue(ref level);
            serializer.SerializeValue(ref faults);
            serializer.SerializeValue(ref partsLow);
            serializer.SerializeValue(ref partsHigh);
        }

        public bool Equals(VehicleStatus other)
        {
            return power == other.power && pull == other.pull && topSpeed == other.topSpeed && fuel == other.fuel && charge == other.charge
                && level == other.level && faults == other.faults && partsLow == other.partsLow && partsHigh == other.partsHigh;
        }

        public override bool Equals(object obj)
        {
            return obj is VehicleStatus other && Equals(other);
        }

        public override int GetHashCode()
        {
            return (int)(partsLow ^ (partsLow >> 32)) ^ (int)partsHigh ^ (power << 8) ^ (fuel << 16) ^ (charge << 24) ^ level ^ (faults << 4);
        }
    }
}
