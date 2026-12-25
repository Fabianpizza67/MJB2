using Unity.Netcode;

namespace CityGame.Housing
{
    /// <summary>What everybody hears about homes that are not simply homes of the town: how they look and what they cost. One entry per home.</summary>
    public struct HomeStates : INetworkSerializable
    {
        public int[] numbers;

        /// <summary>See HomeLook.Packed.</summary>
        public int[] looks;

        /// <summary>Cents, 0 = not offered.</summary>
        public int[] rents;
        public int[] prices;

        /// <summary>This is everything: what the client knew before is gone.</summary>
        public bool first;

        public HomeStates(int count)
        {
            numbers = new int[count];
            looks = new int[count];
            rents = new int[count];
            prices = new int[count];
            first = false;
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref numbers);
            serializer.SerializeValue(ref looks);
            serializer.SerializeValue(ref rents);
            serializer.SerializeValue(ref prices);
            serializer.SerializeValue(ref first);
        }
    }
}
