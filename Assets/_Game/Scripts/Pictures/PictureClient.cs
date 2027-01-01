using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CityGame.Core;
using CityGame.Life;
using CityGame.Settings;
using UnityEngine;

namespace CityGame.Pictures
{
    public enum PictureAnswer : byte
    {
        /// <summary>It follows in parts.</summary>
        Comes = 0,

        /// <summary>The copy on this computer is the right one.</summary>
        Same = 1,

        /// <summary>Reported: nobody sees it now.</summary>
        Hidden = 2,
        Gone = 3
    }

    /// <summary>
    /// The pictures of players on this computer. Ask for one by its number and it comes: from memory, from the disk, or from the server. What nobody looks at any more is
    /// thrown out of memory. Everything that hangs in the world shares one material for every picture.
    /// </summary>
    public static class PictureClient
    {
        /// <summary>A file on the disk may be this large; designs are wider than pictures.</summary>
        public const int MostSide = 1024;
        private const float AskEvery = 0.15f;
        private const float AskAgain = 30f;
        private const float KeepSeconds = 20f;
        private const long MostDiskBytes = 300L * 1048576L;
        private const int MostAtOnce = 24;

        private sealed class Entry
        {
            public long id;
            public Texture2D texture;
            public Material material;
            public int users;
            public float used;
            public float askedAt = -1000f;
            public bool coming;
            public bool over;
            public bool hidden;
            public byte[] data;
            public int got;
            public uint copy;
            public Task<PictureFile> work;
        }

        private static readonly Dictionary<long, Entry> Entries = new Dictionary<long, Entry>();
        private static readonly List<long> Asking = new List<long>();
        private static readonly List<long> Old = new List<long>();
        private static Dictionary<long, uint> onDisk;
        private static Material source;
        private static Texture2D waiting;
        private static Texture2D hiddenPicture;
        private static float nextAsk;
        private static float nextClean;

        /// <summary>A picture came, changed or went.</summary>
        public static event Action<long> Came;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Came = null;
            onDisk = null;
            Entries.Clear();
        }

        private static string Folder => Path.Combine(Application.persistentDataPath, "Pictures");

        private static Entry Of(long id)
        {
            if (!Entries.TryGetValue(id, out Entry e))
            {
                Entries.Add(id, e = new Entry { id = id });
            }
            e.used = Time.unscaledTime;
            return e;
        }

        /// <summary>To draw in a window. Until it is here a plain grey one; never null.</summary>
        public static Texture Get(long id)
        {
            return ShownBy(Of(id));
        }

        /// <summary>Null until it is here, and when it is hidden.</summary>
        public static Texture2D Loaded(long id)
        {
            Entry e = Of(id);
            return e.hidden ? null : e.texture;
        }

        public static bool IsHidden(long id)
        {
            return Of(id).hidden;
        }

        private static Texture ShownBy(Entry e)
        {
            return e.hidden ? HiddenPicture() : e.texture != null ? e.texture : Waiting();
        }

        /// <summary>Keeps one in memory without a material (a design on clothes). Call <see cref="Release"/> when it is not needed any more.</summary>
        public static void Keep(long id)
        {
            Of(id).users++;
        }

        /// <summary>For something in the world. Call <see cref="Release"/> when it goes.</summary>
        public static Material Hold(long id)
        {
            Entry e = Of(id);
            e.users++;
            if (e.material == null)
            {
                if (source == null)
                {
                    source = Resources.Load<Material>("World/Picture");
                }
                e.material = new Material(source) { name = "Picture " + id, hideFlags = HideFlags.DontSave, mainTexture = ShownBy(e) };
            }
            return e.material;
        }

        public static void Release(long id)
        {
            if (Entries.TryGetValue(id, out Entry e))
            {
                e.users = Mathf.Max(0, e.users - 1);
                e.used = Time.unscaledTime;
            }
        }

        private static Texture2D Plain(string name, Color32 a, Color32 b)
        {
            Texture2D t = new Texture2D(16, 16, TextureFormat.RGBA32, false) { name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
            Color32[] dots = new Color32[256];
            for (int i = 0; i < 256; i++)
            {
                int x = i & 15;
                int y = i >> 4;
                dots[i] = x == y || x == 15 - y ? b : a;
            }
            t.SetPixels32(dots);
            t.Apply(false, true);
            return t;
        }

        private static Texture2D Waiting()
        {
            return waiting != null ? waiting : waiting = Plain("PictureWaiting", new Color32(196, 192, 184, 255), new Color32(196, 192, 184, 255));
        }

        private static Texture2D HiddenPicture()
        {
            return hiddenPicture != null ? hiddenPicture : hiddenPicture = Plain("PictureHidden", new Color32(150, 148, 144, 255), new Color32(112, 110, 106, 255));
        }

        // ---------------------------------------------------------------- every frame

        public static void Tick()
        {
            PictureUpload.Tick();
            if (HeadlessMode.Active || Entries.Count == 0)
            {
                return;
            }
            float now = Time.unscaledTime;
            Entry made = null;
            foreach (Entry e in Entries.Values)
            {
                if (e.work != null && e.work.IsCompleted && made == null)
                {
                    made = e;
                }
                else if (e.users > 0)
                {
                    e.used = now;
                }
            }
            if (made != null)
            {
                Finish(made);
            }
            if (now >= nextAsk && LifeNet.Instance != null && LifeNet.Instance.IsSpawned)
            {
                nextAsk = now + AskEvery;
                AskForMore(now);
            }
            if (now >= nextClean)
            {
                nextClean = now + 5f;
                Clean(now);
            }
        }

        private static void AskForMore(float now)
        {
            Asking.Clear();
            foreach (Entry e in Entries.Values)
            {
                if (e.texture == null && !e.over && !e.coming && e.work == null && now - e.askedAt > AskAgain && Asking.Count < MostAtOnce)
                {
                    e.askedAt = now;
                    Asking.Add(e.id);
                }
            }
            if (Asking.Count == 0)
            {
                return;
            }
            long[] ids = Asking.ToArray();
            uint[] copies = new uint[ids.Length];
            for (int i = 0; i < ids.Length; i++)
            {
                copies[i] = Disk().TryGetValue(ids[i], out uint copy) ? copy : 0;
            }
            LifeNet.Instance.AskPictures(ids, copies);
        }

        private static void Clean(float now)
        {
            long most = QualityTier.Current == GraphicsPreset.Low ? 16L * 1048576L : 64L * 1048576L;
            long total = 0;
            foreach (Entry e in Entries.Values)
            {
                total += e.texture != null ? (long)e.texture.width * e.texture.height : 0;
            }
            Old.Clear();
            foreach (Entry e in Entries.Values)
            {
                if (e.users == 0 && !e.coming && e.work == null && now - e.used > KeepSeconds && (e.texture == null || total > most))
                {
                    total -= e.texture != null ? (long)e.texture.width * e.texture.height : 0;
                    Old.Add(e.id);
                }
            }
            for (int i = 0; i < Old.Count; i++)
            {
                Free(Entries[Old[i]]);
                Entries.Remove(Old[i]);
            }
        }

        private static void Free(Entry e)
        {
            if (e.texture != null)
            {
                UnityEngine.Object.Destroy(e.texture);
                e.texture = null;
            }
            if (e.material != null)
            {
                UnityEngine.Object.Destroy(e.material);
                e.material = null;
            }
        }

        /// <summary>The connection is over: on another server the numbers mean something else.</summary>
        public static void Clear()
        {
            foreach (Entry e in Entries.Values)
            {
                Free(e);
            }
            Entries.Clear();
            PictureUpload.Stop();
        }

        // ---------------------------------------------------------------- what the server says

        public static void OnHead(long id, PictureAnswer answer, int bytes, uint copy)
        {
            if (!Entries.TryGetValue(id, out Entry e))
            {
                return;
            }
            e.hidden = answer == PictureAnswer.Hidden;
            e.over = answer == PictureAnswer.Gone || e.hidden;
            if (answer == PictureAnswer.Comes && bytes > 0 && bytes < 16 * 1048576)
            {
                e.coming = true;
                e.data = new byte[bytes];
                e.got = 0;
                e.copy = copy;
            }
            else if (answer == PictureAnswer.Same)
            {
                string path = PathOf(id, Disk().TryGetValue(id, out uint own) ? own : 0);
                e.work = Task.Run(() => PictureFile.Load(File.ReadAllBytes(path), MostSide));
            }
            Show(e);
        }

        public static void OnPart(long id, byte[] part)
        {
            if (!Entries.TryGetValue(id, out Entry e) || e.data == null || e.got + part.Length > e.data.Length)
            {
                return;
            }
            Buffer.BlockCopy(part, 0, e.data, e.got, part.Length);
            e.got += part.Length;
            if (e.got < e.data.Length)
            {
                return;
            }
            byte[] data = e.data;
            e.data = null;
            e.coming = false;
            string folder = Folder;
            string path = PathOf(id, e.copy);
            Disk()[id] = e.copy;
            e.work = Task.Run(() =>
            {
                PictureFile file = PictureFile.Load(data, MostSide);
                if (file != null)
                {
                    try
                    {
                        Directory.CreateDirectory(folder);
                        File.WriteAllBytes(path, data);
                    }
                    catch (Exception e2) when (e2 is IOException || e2 is UnauthorizedAccessException)
                    {
                        // A full or locked disk: then it is only in memory.
                    }
                }
                return file;
            });
        }

        /// <summary>Somebody reported or removed it, or an admin put it back.</summary>
        public static void OnChanged(long id, bool visible)
        {
            if (!Entries.TryGetValue(id, out Entry e))
            {
                return;
            }
            e.hidden = !visible;
            e.over = false;
            e.askedAt = visible ? -1000f : Time.unscaledTime - AskAgain + 2f;
            Show(e);
        }

        /// <summary>For the pictures that the editor takes: no server has to send it.</summary>
        internal static void Put(long id, PictureFile file)
        {
            Entry e = Of(id);
            e.texture = TextureOf(file, "Picture " + id, MostSide);
            Show(e);
        }

        private static void Finish(Entry e)
        {
            Task<PictureFile> work = e.work;
            e.work = null;
            PictureFile file = work.IsFaulted ? null : work.Result;
            if (file == null)
            {
                // The copy on the disk is damaged or gone: the server sends it again.
                Disk().Remove(e.id);
                e.askedAt = -1000f;
                return;
            }
            if (e.texture != null)
            {
                UnityEngine.Object.Destroy(e.texture);
            }
            bool design = file.width == PictureWorld.DesignWidth && file.height == PictureWorld.DesignHeight;
            e.texture = TextureOf(file, "Picture " + e.id, design ? Characters.Body.DesignTextures.Side : QualityTier.Current == GraphicsPreset.Low ? 256 : MostSide);
            Show(e);
        }

        private static void Show(Entry e)
        {
            if (e.material != null)
            {
                e.material.mainTexture = ShownBy(e);
            }
            Came?.Invoke(e.id);
        }

        /// <summary>Straight to the graphics card. The largest size is left out when no side may be longer than <paramref name="side"/>.</summary>
        public static Texture2D TextureOf(PictureFile file, string name, int side)
        {
            int skip = 0;
            while (Mathf.Max(file.width >> skip, file.height >> skip) > side && (file.width >> skip) % 8 == 0 && (file.height >> skip) % 8 == 0)
            {
                skip++;
            }
            int w = file.width >> skip;
            int h = file.height >> skip;
            TextureFormat format = file.solid ? TextureFormat.DXT1 : TextureFormat.DXT5;
            if (!SystemInfo.SupportsTextureFormat(format))
            {
                RawPicture dots = file.Dots(Mathf.Max(w, h));
                Texture2D plain = new Texture2D(dots.width, dots.height, TextureFormat.RGBA32, true) { name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp };
                Color32[] colours = new Color32[dots.width * dots.height];
                for (int i = 0; i < colours.Length; i++)
                {
                    int at = ((dots.height - 1 - i / dots.width) * dots.width + i % dots.width) * 4;
                    colours[i] = new Color32(dots.rgba[at], dots.rgba[at + 1], dots.rgba[at + 2], dots.rgba[at + 3]);
                }
                plain.SetPixels32(colours);
                plain.Apply(true, true);
                return plain;
            }
            Texture2D t = new Texture2D(w, h, format, file.levels - skip, false) { name = name, hideFlags = HideFlags.DontSave, wrapMode = TextureWrapMode.Clamp, anisoLevel = 4 };
            int start = PictureFile.StartOf(file.width, file.height, file.solid, skip);
            byte[] blocks = file.blocks;
            if (start > 0)
            {
                blocks = new byte[file.blocks.Length - start];
                Buffer.BlockCopy(file.blocks, start, blocks, 0, blocks.Length);
            }
            t.LoadRawTextureData(blocks);
            t.Apply(false, true);
            return t;
        }

        // ---------------------------------------------------------------- copies on the disk

        private static string PathOf(long id, uint copy)
        {
            return Path.Combine(Folder, id.ToString(CultureInfo.InvariantCulture) + "-" + copy.ToString("x8", CultureInfo.InvariantCulture) + ".pic");
        }

        /// <summary>Which pictures are on this computer. Read once; the oldest go when there are too many.</summary>
        private static Dictionary<long, uint> Disk()
        {
            if (onDisk != null)
            {
                return onDisk;
            }
            onDisk = new Dictionary<long, uint>();
            try
            {
                if (!Directory.Exists(Folder))
                {
                    return onDisk;
                }
                FileInfo[] files = new DirectoryInfo(Folder).GetFiles("*.pic");
                Array.Sort(files, (a, b) => b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc));
                long total = 0;
                for (int i = 0; i < files.Length; i++)
                {
                    total += files[i].Length;
                    string[] parts = Path.GetFileNameWithoutExtension(files[i].Name).Split('-');
                    if (total > MostDiskBytes || parts.Length != 2 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long id)
                        || !uint.TryParse(parts[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint copy) || onDisk.ContainsKey(id))
                    {
                        files[i].Delete();
                        continue;
                    }
                    onDisk.Add(id, copy);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // Then every picture comes from the server.
            }
            return onDisk;
        }
    }
}
