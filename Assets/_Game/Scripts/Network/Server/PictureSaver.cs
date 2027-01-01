#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.Threading.Tasks;
using CityGame.Pictures;
using CityGame.Server;

namespace CityGame.Network.Server
{
    /// <summary>The online server's store for the pictures of players: written in order with everything else, read one by one beside the game.</summary>
    public sealed class PictureSaver : IPictureVault
    {
        private const int WaitMs = 20000;
        private const double DiskEverySeconds = 30d;

        private readonly WriteQueue queue;
        private readonly IGameStore store;
        private readonly string folder;
        private DateTime lookedAt;
        private long freeMb = -1;

        public PictureSaver(WriteQueue queue, IGameStore store, string folder)
        {
            this.queue = queue;
            this.store = store;
            this.folder = folder;
        }

        public void Save(long id, byte[] data)
        {
            queue.Add(new PictureDataJob { id = id, data = data });
        }

        public void Delete(long id)
        {
            queue.Add(new PictureDataJob { id = id });
        }

        public Task<byte[]> Load(long id)
        {
            return Task.Run(() =>
            {
                byte[] data = store.LoadPictureData(id);
                if (data == null && queue.WaitUntilStored(WaitMs))
                {
                    // It was still on its way to the database.
                    data = store.LoadPictureData(id);
                }
                return data;
            });
        }

        public long FreeMb()
        {
            if ((DateTime.UtcNow - lookedAt).TotalSeconds > DiskEverySeconds)
            {
                lookedAt = DateTime.UtcNow;
                ServerHealth.Disk(folder, out long free, out long total);
                freeMb = total > 0 ? free : -1;
            }
            return freeMb;
        }
    }
}
#endif
