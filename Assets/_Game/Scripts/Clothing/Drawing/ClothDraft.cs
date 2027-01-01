using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
using CityGame.Life;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Clothing.Drawing
{
    /// <summary>
    /// Designs that are not finished, with all their layers. They are files on the computer of the player and the server never sees them: only the finished cloth
    /// is sent. So somebody can stop, and go on another day.
    /// </summary>
    public static class ClothDraft
    {
        private const int Version = 1;
        private const string End = ".cloth";
        private const int MostFileBytes = 64 * 1048576;

        /// <summary>One in the list, without its layers.</summary>
        public sealed class Head
        {
            public string file;
            public string item;
            public string name;
            public DateTime at;
        }

        /// <summary>Replaceable for the self-tests.</summary>
        public static string Folder { get; set; }

        private static string Place => Folder ?? Path.Combine(Application.persistentDataPath, "Designs");

        public static string NewFile()
        {
            return Path.Combine(Place, Guid.NewGuid().ToString("N") + End);
        }

        /// <summary>The newest first.</summary>
        public static List<Head> All()
        {
            List<Head> list = new List<Head>();
            try
            {
                if (!Directory.Exists(Place))
                {
                    return list;
                }
                foreach (string file in Directory.GetFiles(Place, "*" + End))
                {
                    Head head = ReadHead(file);
                    if (head != null)
                    {
                        list.Add(head);
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("The designs on this computer cannot be read: " + e.Message);
            }
            list.Sort((a, b) => b.at.CompareTo(a.at));
            return list;
        }

        private static Head ReadHead(string file)
        {
            try
            {
                using (BinaryReader r = new BinaryReader(File.OpenRead(file)))
                {
                    if (r.ReadInt32() != Version)
                    {
                        return null;
                    }
                    Head head = new Head { file = file, item = r.ReadString(), name = r.ReadString(), at = File.GetLastWriteTime(file) };
                    return ClothesCatalog.Of(head.item) != null && Items.Find(head.item) != null ? head : null;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>Null when it is kept, else what went wrong.</summary>
        public static string Save(string file, string item, string name, ClothCanvas canvas)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string half = file + ".new";
                using (BinaryWriter w = new BinaryWriter(File.Create(half)))
                {
                    w.Write(Version);
                    w.Write(item);
                    w.Write(name);
                    w.Write(canvas.active);
                    w.Write(canvas.layers.Count);
                    foreach (ClothLayer l in canvas.layers)
                    {
                        w.Write(l.name);
                        w.Write(l.visible);
                        w.Write(l.solid);
                        w.Write(l.Sticker);
                        if (l.Sticker)
                        {
                            w.Write(l.picture);
                            w.Write(l.at.x);
                            w.Write(l.at.y);
                            w.Write(l.wide);
                            w.Write(l.turn);
                            w.Write(l.mirrored);
                            w.Write(l.repeat);
                            w.Write(l.gap);
                        }
                        else
                        {
                            byte[] png = PngWriter.Write(Raw(l.dots));
                            w.Write(png.Length);
                            w.Write(png);
                        }
                    }
                }
                // Only when all of it is there the old one goes.
                if (File.Exists(file))
                {
                    File.Delete(file);
                }
                File.Move(half, file);
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                return "It cannot be saved on this computer: " + e.Message;
            }
        }

        /// <summary>Null when the file is damaged. The pictures of stickers still have to come.</summary>
        public static ClothCanvas Load(string file, out string item, out string name)
        {
            item = name = null;
            try
            {
                if (new FileInfo(file).Length > MostFileBytes)
                {
                    return null;
                }
                using (BinaryReader r = new BinaryReader(File.OpenRead(file)))
                {
                    if (r.ReadInt32() != Version)
                    {
                        return null;
                    }
                    item = r.ReadString();
                    name = r.ReadString();
                    ClothesKind kind = ClothesCatalog.Of(item);
                    int active = r.ReadInt32();
                    int count = r.ReadInt32();
                    if (kind == null || count < 1 || count > ClothCanvas.MostLayers)
                    {
                        return null;
                    }
                    ClothCanvas canvas = new ClothCanvas(kind.slot);
                    canvas.layers.Clear();
                    for (int i = 0; i < count; i++)
                    {
                        ClothLayer l = new ClothLayer { name = r.ReadString(), visible = r.ReadBoolean(), solid = Mathf.Clamp01(r.ReadSingle()) };
                        if (r.ReadBoolean())
                        {
                            l.picture = r.ReadInt64();
                            l.at = new Vector2(r.ReadSingle(), r.ReadSingle());
                            l.wide = Mathf.Clamp(r.ReadSingle(), ClothCanvas.LeastWide, ClothCanvas.MostWide);
                            l.turn = r.ReadSingle();
                            l.mirrored = r.ReadBoolean();
                            l.repeat = r.ReadBoolean();
                            l.gap = Mathf.Clamp(r.ReadSingle(), 0f, ClothCanvas.MostGap);
                        }
                        else
                        {
                            RawPicture dots = PngReader.Read(r.ReadBytes(r.ReadInt32()), ClothCanvas.Width, ClothCanvas.Height, out _);
                            if (dots == null || dots.width != ClothCanvas.Width || dots.height != ClothCanvas.Height)
                            {
                                return null;
                            }
                            l.dots = Dots(dots);
                        }
                        canvas.layers.Add(l);
                    }
                    canvas.active = Mathf.Clamp(active, 0, count - 1);
                    canvas.Touch();
                    return canvas;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException)
            {
                return null;
            }
        }

        /// <summary>The player throws an unfinished design away.</summary>
        public static void Delete(string file)
        {
            try
            {
                File.Delete(file);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("The design cannot be deleted: " + e.Message);
            }
        }

        // The dots of a layer start at the bottom, those of a picture at the top.

        internal static RawPicture Raw(Color32[] dots)
        {
            RawPicture p = new RawPicture(ClothCanvas.Width, dots.Length / ClothCanvas.Width);
            for (int y = 0; y < p.height; y++)
            {
                for (int x = 0; x < p.width; x++)
                {
                    Color32 c = dots[(p.height - 1 - y) * p.width + x];
                    int i = (y * p.width + x) * 4;
                    p.rgba[i] = c.r;
                    p.rgba[i + 1] = c.g;
                    p.rgba[i + 2] = c.b;
                    p.rgba[i + 3] = c.a;
                }
            }
            return p;
        }

        private static Color32[] Dots(RawPicture p)
        {
            Color32[] dots = new Color32[p.width * p.height];
            for (int y = 0; y < p.height; y++)
            {
                for (int x = 0; x < p.width; x++)
                {
                    int i = (y * p.width + x) * 4;
                    dots[(p.height - 1 - y) * p.width + x] = new Color32(p.rgba[i], p.rgba[i + 1], p.rgba[i + 2], p.rgba[i + 3]);
                }
            }
            return dots;
        }
    }
}
