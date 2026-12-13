using System;
using Unity.Netcode;

namespace CityGame.Shop
{
    /// <summary>
    /// One shelf slot, synced to everyone. A slot holds one good. "reserved" counts items taken into
    /// baskets but not paid yet: they still belong to this slot and come back if the customer leaves.
    /// </summary>
    public struct SlotState : INetworkSerializable, IEquatable<SlotState>
    {
        public byte item;
        public byte count;
        public byte reserved;
        public int price;
        public int unitCost;

        public static SlotState Empty => new SlotState { item = ItemCatalog.None };

        public bool IsFree => count + reserved == 0;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref item);
            serializer.SerializeValue(ref count);
            serializer.SerializeValue(ref reserved);
            serializer.SerializeValue(ref price);
            serializer.SerializeValue(ref unitCost);
        }

        public bool Equals(SlotState other)
        {
            return item == other.item && count == other.count && reserved == other.reserved
                   && price == other.price && unitCost == other.unitCost;
        }

        public override bool Equals(object obj)
        {
            return obj is SlotState other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(item, count, reserved, price, unitCost);
        }
    }
}
