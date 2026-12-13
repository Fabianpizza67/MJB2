using System;
using Unity.Netcode;

namespace CityGame.Shop
{
    public enum BasketState : byte
    {
        InBasket = 0,
        OnCounter = 1,
        Scanned = 2
    }

    /// <summary>
    /// One item a customer took from a shelf and has not paid for yet. The server reserved it: it is no longer
    /// on the shelf but still counts for its slot, and it goes back there if the customer leaves.
    /// The price is fixed when the item is taken.
    /// </summary>
    public struct BasketEntry : INetworkSerializable, IEquatable<BasketEntry>
    {
        public ulong customer;
        public byte item;
        public byte slot;
        public int price;
        public BasketState state;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref customer);
            serializer.SerializeValue(ref item);
            serializer.SerializeValue(ref slot);
            serializer.SerializeValue(ref price);
            serializer.SerializeValue(ref state);
        }

        public bool Equals(BasketEntry other)
        {
            return customer == other.customer && item == other.item && slot == other.slot
                   && price == other.price && state == other.state;
        }

        public override bool Equals(object obj)
        {
            return obj is BasketEntry other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(customer, item, slot, price, (byte)state);
        }
    }
}
