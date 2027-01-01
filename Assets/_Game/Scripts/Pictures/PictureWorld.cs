using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Life;
using CityGame.Phones;

namespace CityGame.Pictures
{
    public enum PictureKind : byte
    {
        /// <summary>Uploaded by a player: for posters, rugs and stickers on clothes.</summary>
        Picture = 0,

        /// <summary>The finished cloth of a clothing design.</summary>
        Design = 1
    }

    public enum PictureState : byte
    {
        Shown = 0,

        /// <summary>Somebody reported it: nobody sees it until an admin has looked.</summary>
        Reported = 1,

        /// <summary>An admin has looked and it may stay. It cannot be reported again.</summary>
        Kept = 2,

        /// <summary>An admin took it away. Only its hash stays, so it cannot come back.</summary>
        Removed = 3
    }

    /// <summary>What the server knows of a picture, without the picture itself.</summary>
    public sealed class Picture
    {
        public long id;
        public long owner;
        public PictureKind kind;
        public string name = string.Empty;
        public int width;
        public int height;
        public int bytes;
        public string hash = string.Empty;
        public PictureState state;
        public DateTime at;
        public long reporter;
        public DateTime? reportedAt;

        public bool Visible => state == PictureState.Shown || state == PictureState.Kept;
    }

    /// <summary>Where the pictures themselves are kept. In host mode there is none, and they stay in memory.</summary>
    public interface IPictureVault
    {
        void Save(long id, byte[] data);

        void Delete(long id);

        /// <summary>On another thread. Null when it is not there.</summary>
        Task<byte[]> Load(long id);

        /// <summary>Free room on the disk, below 0 when it is not known.</summary>
        long FreeMb();
    }

    /// <summary>
    /// Server: pictures of players. They come in as a file, are read and made anew here, and get a number; posters, rugs and clothes only name that number. Part of
    /// <see cref="LifeWorld"/> and stored with it. This file: who has what, adding and throwing away. Reports: PictureWorld.Reports.cs.
    /// </summary>
    public sealed partial class PictureWorld
    {
        public const int LongestName = 40;
        public const int DesignWidth = 1024;
        public const int DesignHeight = 512;

        private readonly LifeWorld life;
        private readonly Dictionary<long, Picture> pictures = new Dictionary<long, Picture>();
        private readonly Dictionary<long, Queue<DateTime>> added = new Dictionary<long, Queue<DateTime>>();
        private readonly Dictionary<long, byte[]> ready = new Dictionary<long, byte[]>();
        private readonly LinkedList<long> readyOrder = new LinkedList<long>();
        private long readyBytes;
        private long totalBytes;
        private long nextPicture = 1;

        /// <summary>Null in host mode and in most tests.</summary>
        public IPictureVault Vault { get; set; }

        /// <summary>A picture can be seen now (true) or not any more (false). Everybody hears it.</summary>
        public event Action<long, bool> Changed;

        /// <summary>A new report waits for an admin.</summary>
        public event Action Reported;

        public PictureWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(PictureTables.Pictures))
            {
                Picture p = new Picture
                {
                    id = r.Long(0), owner = r.Long(1), kind = (PictureKind)r.Int(2), name = r.Text(3), width = r.Int(4), height = r.Int(5), bytes = r.Int(6), hash = r.Text(7),
                    state = (PictureState)r.Int(8), at = r.Time(9) ?? life.Now(), reporter = r.Long(10), reportedAt = r.Time(11)
                };
                pictures[p.id] = p;
                nextPicture = Math.Max(nextPicture, p.id + 1);
                totalBytes += p.state != PictureState.Removed ? p.bytes : 0;
            }
            LoadReporters(data);
            AddMenus();
        }

        public PictureRules Rules => life.config.pictures;
        public long TotalBytes => totalBytes;

        public Picture Find(long id)
        {
            return pictures.TryGetValue(id, out Picture p) ? p : null;
        }

        /// <summary>True when somebody may use this picture on things of their own.</summary>
        public bool MayUse(long owner, long id)
        {
            Picture p = Find(id);
            return p != null && p.owner == owner && p.kind == PictureKind.Picture && p.Visible;
        }

        /// <summary>The newest first.</summary>
        public List<Picture> Of(long owner, PictureKind kind)
        {
            List<Picture> list = new List<Picture>();
            foreach (Picture p in pictures.Values)
            {
                if (p.owner == owner && p.kind == kind && p.state != PictureState.Removed)
                {
                    list.Add(p);
                }
            }
            list.Sort((a, b) => b.id.CompareTo(a.id));
            return list;
        }

        private static void Write(LifeChange change, Picture p)
        {
            change.Write(PictureTables.Pictures, p.id, p.owner, (int)p.kind, p.name, p.width, p.height, p.bytes, p.hash, (int)p.state, p.at, p.reporter, p.reportedAt);
        }

        public static string CleanName(string name, string without)
        {
            name = PhoneText.Clean(name ?? string.Empty, LongestName, false).Trim();
            return name.Length > 0 ? name : without;
        }

        // ---------------------------------------------------------------- adding

        /// <summary>Before anything is sent. Null when somebody may add one of this size, else why not.</summary>
        public string WhyNotAdd(long owner, PictureKind kind, int bytes)
        {
            PictureRules r = Rules;
            if (bytes <= 0 || bytes > r.most_upload_kb * 1024)
            {
                return "That picture is too large.";
            }
            if (kind == PictureKind.Picture && Of(owner, kind).Count >= r.most_per_player)
            {
                return r.most_per_player == 0 ? "Pictures are switched off on this server." : "You have " + r.most_per_player + " pictures. Throw one away first.";
            }
            if (!added.TryGetValue(owner, out Queue<DateTime> times))
            {
                added.Add(owner, times = new Queue<DateTime>());
            }
            while (times.Count > 0 && (life.Now() - times.Peek()).TotalHours >= 1d)
            {
                times.Dequeue();
            }
            if (times.Count >= r.uploads_per_hour)
            {
                return "You added a lot of pictures. Try again in " + Math.Max(1, (int)Math.Ceiling(60d - (life.Now() - times.Peek()).TotalMinutes)) + " minutes.";
            }
            long free = Vault != null ? Vault.FreeMb() : -1;
            if (totalBytes + bytes > r.most_total_mb * 1048576L || free >= 0 && free < r.least_free_disk_mb)
            {
                return "There is no room for more pictures on the server now.";
            }
            return null;
        }

        /// <summary>A picture that was read and made anew, with what goes wrong in <see cref="problem"/>.</summary>
        public sealed class Made
        {
            public PictureFile file;
            public byte[] data;
            public string hash;
            public string problem;
        }

        /// <summary>The slow part, for another thread: reads what a player sent and makes the blocks of it. Uses nothing of the game.</summary>
        public static Made Make(byte[] png, PictureKind kind, int mostSide)
        {
            bool design = kind == PictureKind.Design;
            RawPicture dots = PngReader.Read(png, design ? DesignWidth : mostSide, design ? DesignHeight : mostSide, out string problem);
            if (dots == null)
            {
                return new Made { problem = problem };
            }
            if (dots.width < 4 || dots.height < 4 || dots.width % 4 != 0 || dots.height % 4 != 0 || design && (dots.width != DesignWidth || dots.height != DesignHeight))
            {
                return new Made { problem = "This picture has a size that the game cannot use." };
            }
            if (design && !Drawn(dots))
            {
                return new Made { problem = "There is nothing drawn on it." };
            }
            PictureFile file = PictureFile.Make(dots, design);
            return new Made { file = file, data = file.Save(), hash = file.Hash() };
        }

        private static bool Drawn(RawPicture p)
        {
            for (int i = 3; i < p.rgba.Length; i += 4)
            {
                if (p.rgba[i] > 8)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Keeps it. Null with the reason in <paramref name="no"/> when it may not be there.</summary>
        public Picture Add(long owner, PictureKind kind, string name, Made made, out string no)
        {
            no = made.problem ?? WhyNotAdd(owner, kind, made.data.Length);
            if (no == null && kind == PictureKind.Design && nextPicture >= CityGame.Characters.ClothesMark.MostDesign)
            {
                no = "There are too many designs on this server.";
            }
            if (no != null)
            {
                return null;
            }
            foreach (Picture other in pictures.Values)
            {
                if (other.hash != made.hash)
                {
                    continue;
                }
                if (other.state == PictureState.Removed)
                {
                    no = "An admin took this picture away before. It cannot be used.";
                    return null;
                }
                if (kind == PictureKind.Picture && other.kind == kind && other.owner == owner)
                {
                    no = "You have this picture already: " + other.name + ".";
                    return null;
                }
                if (other.kind == PictureKind.Design && other.owner != owner)
                {
                    no = "This is the design of somebody else.";
                    return null;
                }
            }
            Picture p = new Picture
            {
                id = nextPicture++, owner = owner, kind = kind, name = CleanName(name, "Picture"), width = made.file.width, height = made.file.height, bytes = made.data.Length, hash = made.hash,
                at = life.Now()
            };
            pictures.Add(p.id, p);
            totalBytes += p.bytes;
            added[owner].Enqueue(life.Now());
            LifeChange change = new LifeChange();
            Write(change, p);
            life.Store(change);
            Vault?.Save(p.id, made.data);
            Keep(p.id, made.data);
            return p;
        }

        /// <summary>The owner throws it away: it is gone everywhere. Null when it was done.</summary>
        public string Delete(long owner, long id)
        {
            Picture p = Find(id);
            if (p == null || p.owner != owner || p.state == PictureState.Removed)
            {
                return "That picture is not there any more.";
            }
            if (p.state == PictureState.Reported)
            {
                return "Somebody reported it. Wait until an admin has looked at it.";
            }
            LifeChange change = new LifeChange();
            change.Delete(PictureTables.Pictures, p.id);
            life.Store(change);
            pictures.Remove(id);
            Forget(p);
            Changed?.Invoke(id, false);
            return null;
        }

        private void Forget(Picture p)
        {
            totalBytes -= p.bytes;
            Vault?.Delete(p.id);
            if (ready.TryGetValue(p.id, out byte[] data))
            {
                readyBytes -= data.Length;
                ready.Remove(p.id);
                readyOrder.Remove(p.id);
            }
        }

        public void Rename(long owner, long id, string name)
        {
            Picture p = Find(id);
            if (p != null && p.owner == owner && p.state != PictureState.Removed)
            {
                p.name = CleanName(name, p.name);
                LifeChange change = new LifeChange();
                Write(change, p);
                life.Store(change);
            }
        }

        // ---------------------------------------------------------------- the pictures themselves

        private void Keep(long id, byte[] data)
        {
            if (ready.ContainsKey(id))
            {
                return;
            }
            ready.Add(id, data);
            readyOrder.AddLast(id);
            readyBytes += data.Length;
            // Without a store this is the only place where they are.
            while (Vault != null && readyBytes > Rules.memory_mb * 1048576L && readyOrder.Count > 1)
            {
                long oldest = readyOrder.First.Value;
                readyOrder.RemoveFirst();
                readyBytes -= ready[oldest].Length;
                ready.Remove(oldest);
            }
        }

        /// <summary>Null when it has to come from the store first: see <see cref="Fetch"/>.</summary>
        public byte[] Ready(long id)
        {
            if (!ready.TryGetValue(id, out byte[] data))
            {
                return null;
            }
            readyOrder.Remove(id);
            readyOrder.AddLast(id);
            return data;
        }

        private readonly Dictionary<long, Task<byte[]>> fetching = new Dictionary<long, Task<byte[]>>();

        /// <summary>Gets a picture out of the store. True when that is over: then <see cref="Ready"/> has it, or there is none.</summary>
        public bool Fetch(long id)
        {
            if (ready.ContainsKey(id) || Vault == null)
            {
                return true;
            }
            if (!fetching.TryGetValue(id, out Task<byte[]> task))
            {
                fetching.Add(id, task = Vault.Load(id));
            }
            if (!task.IsCompleted)
            {
                return false;
            }
            fetching.Remove(id);
            if (task.IsFaulted)
            {
                LifeWorld.Log("WARNING: picture " + id + " could not be read: " + task.Exception.GetBaseException().Message);
            }
            else if (task.Result != null && Find(id) != null)
            {
                Keep(id, task.Result);
            }
            return true;
        }
    }
}
