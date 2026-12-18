#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using CityGame.Phones;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>The online server's phone persistence: every change becomes one PhoneJob in the current frame.</summary>
    public sealed class PhoneSaver : IPhonePersistence
    {
        private readonly WriteQueue queue;

        public PhoneSaver(WriteQueue queue)
        {
            this.queue = queue;
        }

        public void Store(PhoneChange change)
        {
            queue.Add(new PhoneJob { change = change });
        }
    }
}
#endif
