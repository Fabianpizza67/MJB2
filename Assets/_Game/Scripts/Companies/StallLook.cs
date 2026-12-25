using Unity.Netcode;

namespace CityGame.Companies
{
    /// <summary>How a stall of the market looks: free, or with the name, the colours and the goods of who rents it.</summary>
    public struct StallLook : INetworkSerializable
    {
        public byte stall;
        public bool rented;

        /// <summary>Town workers stand behind it.</summary>
        public bool helped;
        public string name;
        public byte icon;
        public byte colour;
        public byte colourB;

        /// <summary>For each place: the item plus one (0 is empty), how many can be bought, and the price.</summary>
        public short[] items;
        public short[] amounts;
        public int[] prices;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref stall);
            serializer.SerializeValue(ref rented);
            serializer.SerializeValue(ref helped);
            serializer.SerializeValue(ref name);
            serializer.SerializeValue(ref icon);
            serializer.SerializeValue(ref colour);
            serializer.SerializeValue(ref colourB);
            serializer.SerializeValue(ref items);
            serializer.SerializeValue(ref amounts);
            serializer.SerializeValue(ref prices);
        }
    }
}
