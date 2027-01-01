using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Housing.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Pictures.EditorTools
{
    /// <summary>Pictures of players: reading files of strangers, the limits, and what happens with a report.</summary>
    public static class SelfTestsPictures
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "pictures: " + what);
        }

        public static void Run()
        {
            Files();
            Blocks();
            Limits();
            Reports();
            Easel();
        }

        /// <summary>A soft picture with sharp shapes in it. Every number gives another one.</summary>
        internal static RawPicture Draw(int width, int height, int number, bool seeThrough = false)
        {
            RawPicture p = new RawPicture(width, height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int at = (y * width + x) * 4;
                    float fx = (float)x / width;
                    float fy = (float)y / height;
                    float ring = (fx - 0.5f) * (fx - 0.5f) + (fy - 0.45f) * (fy - 0.45f);
                    bool sun = ring < 0.05f;
                    bool hill = fy > 0.7f + 0.08f * Mathf.Sin(fx * 9f + number);
                    p.rgba[at] = (byte)(hill ? 70 : sun ? 250 : 120 + 100f * fy);
                    p.rgba[at + 1] = (byte)(hill ? 130 : sun ? 200 : 150 + 40f * fx);
                    p.rgba[at + 2] = (byte)(hill ? 60 : sun ? 80 : 230 - 90f * fy);
                    p.rgba[at + 3] = (byte)(seeThrough && ring > 0.2f ? 0 : 255);
                }
            }
            return p;
        }

        internal static PictureWorld.Made Made(int number, int side = 64)
        {
            return PictureWorld.Make(PngWriter.Write(Draw(side, side, number)), PictureKind.Picture, 512);
        }

        private static void Files()
        {
            RawPicture drawn = Draw(64, 48, 1, true);
            byte[] png = PngWriter.Write(drawn);
            RawPicture back = PngReader.Read(png, 512, 512, out string problem);
            Check(back != null && problem == null && back.width == 64 && back.height == 48 && Same(back.rgba, drawn.rgba), "what was written is read again");
            Texture2D t = new Texture2D(64, 48, TextureFormat.RGB24, false);
            Color32[] colours = new Color32[64 * 48];
            for (int i = 0; i < colours.Length; i++)
            {
                colours[i] = new Color32((byte)(i % 251), (byte)(i / 13), (byte)(i * 7), 255);
            }
            t.SetPixels32(colours);
            RawPicture unity = PngReader.Read(t.EncodeToPNG(), 512, 512, out problem);
            UnityEngine.Object.DestroyImmediate(t);
            Check(unity != null && unity.rgba[0] == colours[47 * 64].r && unity.rgba[(47 * 64 + 5) * 4 + 1] == colours[5].g, "a file of the game itself is read: " + problem);
            Check(PngReader.Read(png, 32, 512, out problem) == null && problem != null, "too wide is refused");

            // Nothing that is broken may throw, hang or eat memory.
            System.Random dice = new System.Random(4);
            int thrown = 0;
            int read = 0;
            for (int i = 0; i < 1500; i++)
            {
                byte[] bad = (byte[])png.Clone();
                int changes = 1 + dice.Next(6);
                for (int c = 0; c < changes; c++)
                {
                    bad[dice.Next(i % 3 == 0 ? 60 : bad.Length)] = (byte)dice.Next(256);
                }
                if (i % 5 == 0)
                {
                    Array.Resize(ref bad, dice.Next(bad.Length));
                }
                try
                {
                    read += PngReader.Read(bad, 512, 512, out _) != null ? 1 : 0;
                }
                catch (Exception e)
                {
                    thrown++;
                    if (thrown == 1)
                    {
                        Debug.LogException(e);
                    }
                }
            }
            Check(thrown == 0 && read < 60, "1500 damaged files: none throws, " + read + " could be read");
            Check(PngReader.Read(null, 512, 512, out _) == null && PngReader.Read(new byte[0], 512, 512, out _) == null && PngReader.Read(System.Text.Encoding.ASCII.GetBytes("<html><script>alert(1)</script></html>"), 512, 512, out _) == null,
                "nothing, and something else, is no picture");
        }

        private static bool Same(byte[] a, byte[] b)
        {
            bool same = a.Length == b.Length;
            for (int i = 0; same && i < a.Length; i++)
            {
                same = a[i] == b[i];
            }
            return same;
        }

        private static void Blocks()
        {
            foreach (bool seeThrough in new[] { false, true })
            {
                RawPicture drawn = Draw(128, 64, 2, seeThrough);
                PictureFile file = PictureFile.Make(drawn);
                byte[] data = file.Save();
                PictureFile back = PictureFile.Load(data, 512);
                Check(back != null && back.width == 128 && back.height == 64 && back.solid == !seeThrough && Same(back.blocks, file.blocks) && back.Hash() == file.Hash(), "saved and loaded again");
                RawPicture dots = back.Dots(128);
                double wrong = 0d;
                int seen = 0;
                for (int i = 0; i < dots.rgba.Length; i += 4)
                {
                    if (drawn.rgba[i + 3] > 0)
                    {
                        seen++;
                        wrong += Math.Abs(dots.rgba[i] - drawn.rgba[i]) + Math.Abs(dots.rgba[i + 1] - drawn.rgba[i + 1]) + Math.Abs(dots.rgba[i + 2] - drawn.rgba[i + 2]);
                    }
                    wrong += Math.Abs(dots.rgba[i + 3] - drawn.rgba[i + 3]) > 40 ? 100 : 0;
                }
                Check(wrong / seen / 3d < 5d, "it still looks the same: " + (wrong / seen / 3d).ToString("0.0") + " of 255 off on average");
                Check(data.Length < 128 * 64, "and is small: " + data.Length + " bytes");
                Check(PictureFile.Load(data, 64) == null, "a file that is larger than asked for is refused");
                int thrown = 0;
                System.Random dice = new System.Random(5);
                for (int i = 0; i < 300; i++)
                {
                    byte[] bad = (byte[])data.Clone();
                    bad[dice.Next(i % 2 == 0 ? 8 : bad.Length)] ^= (byte)(1 + dice.Next(255));
                    Array.Resize(ref bad, i % 3 == 0 ? dice.Next(bad.Length) : bad.Length);
                    try
                    {
                        PictureFile.Load(bad, 512);
                    }
                    catch (Exception e)
                    {
                        thrown++;
                        Debug.LogException(e);
                    }
                }
                Check(thrown == 0, "300 damaged copies: none throws");
            }
            Texture2D shown = PictureClient.TextureOf(PictureFile.Make(Draw(256, 128, 3)), "Test", 128);
            Check(shown.width == 128 && shown.height == 64 && shown.mipmapCount > 3, "a weak computer gets the smaller size");
            UnityEngine.Object.DestroyImmediate(shown);
        }

        private static void Limits()
        {
            LifeConfig config = new LifeConfig();
            config.pictures.most_per_player = 3;
            config.pictures.uploads_per_hour = 4;
            LifeRig rig = new LifeRig(null, null, config);
            rig.Join(Ann, Bob);
            PictureWorld w = rig.life.Pictures;
            Picture first = w.Add(1, PictureKind.Picture, "  My <b>cat</b>\n", Made(1), out string no);
            Check(first != null && no == null && first.name.Length > 0 && first.name.IndexOf('\n') < 0 && w.Ready(first.id) != null, "a picture is added: " + first?.name);
            Check(w.Add(1, PictureKind.Picture, "again", Made(1), out no) == null && no.Contains("already"), "not twice the same");
            Check(w.Add(2, PictureKind.Picture, "mine", Made(1), out no) != null, "somebody else may have the same");
            Check(w.Add(1, PictureKind.Picture, "bad", PictureWorld.Make(new byte[100], PictureKind.Picture, 512), out no) == null && no != null, "something that is no picture is refused: " + no);
            Check(w.WhyNotAdd(1, PictureKind.Picture, 50000000) != null, "a huge file is refused");
            w.Add(1, PictureKind.Picture, "b", Made(2), out no);
            w.Add(1, PictureKind.Picture, "c", Made(3), out no);
            Check(w.Add(1, PictureKind.Picture, "d", Made(4), out no) == null && no.Contains("3 pictures"), "not more than the limit: " + no);
            Check(w.Delete(2, first.id) != null && w.Delete(1, first.id) == null && w.Find(first.id) == null && w.Ready(first.id) == null, "only the owner throws it away");
            Check(w.Add(1, PictureKind.Picture, "e", Made(5), out no) != null, "and then there is room again");
            w.Delete(1, w.Of(1, PictureKind.Picture)[0].id);
            Check(w.Add(1, PictureKind.Picture, "f", Made(6), out no) == null && no.Contains("minutes"), "not more in an hour than allowed: " + no);
            rig.now = rig.now.AddHours(1.1d);
            Check(w.Add(1, PictureKind.Picture, "f", Made(6), out no) != null, "an hour later it goes on");
            config.pictures.most_total_mb = 0;
            Check(w.WhyNotAdd(2, PictureKind.Picture, 1000) != null, "a full server says no");
            Check(w.MayUse(1, w.Of(1, PictureKind.Picture)[0].id) && !w.MayUse(2, w.Of(1, PictureKind.Picture)[0].id), "only the owner uses a picture");
            Check(rig.Read(Ann, "pictures").Contains("3 of at most 3"), "the phone shows them");
        }

        private static void Reports()
        {
            LifeConfig config = new LifeConfig();
            LifeRig rig = new LifeRig(null, null, config);
            rig.Join(Ann, Bob, Cor);
            PictureWorld w = rig.life.Pictures;
            List<Picture> all = new List<Picture>();
            for (int i = 0; i < 6; i++)
            {
                all.Add(w.Add(1, PictureKind.Picture, "p" + i, Made(10 + i), out _));
            }
            Dictionary<long, bool> seen = new Dictionary<long, bool>();
            w.Changed += (id, visible) => seen[id] = visible;
            int told = 0;
            w.Reported += () => told++;
            Check(w.WhyNotReport(1, all[0]) != null, "nobody reports their own picture");
            Check(rig.Read(Bob, "picture:" + all[0].id + ":world").Contains("Report it"), "a visitor sees the button");
            rig.Choose(Bob, "picture:" + all[0].id + ":world", "Report it");
            Check(!all[0].Visible && !seen[all[0].id] && told == 1 && w.Waiting().Count == 1, "a report hides it at once, and the admin hears it");
            Check(w.Report(3, all[0].id).Contains("already") && w.Delete(1, all[0].id) != null, "once is enough, and the owner cannot make it disappear now");
            Check(w.KeepIt("admin", all[0].id) == null && all[0].Visible && seen[all[0].id] && w.WhyNotReport(3, all[0]) != null, "an admin puts it back, and then it stays");
            for (int i = 1; i < config.pictures.wrong_reports; i++)
            {
                w.Report(2, all[i].id);
                w.KeepIt("admin", all[i].id);
            }
            Check(w.WhyNotReport(2, all[4]).Contains("days") && w.WhyNotReport(3, all[4]) == null, "who is wrong too often cannot report for a while; others can");
            rig.now = rig.now.AddDays(config.pictures.report_ban_days + 0.1d);
            Check(w.WhyNotReport(2, all[4]) == null, "after that it is over");
            w.Report(3, all[4].id);
            Check(w.Remove("admin", all[4].id) == null && w.Ready(all[4].id) == null && w.Of(1, PictureKind.Picture).Count == 5, "an admin takes one away");
            Check(w.Add(2, PictureKind.Picture, "again", Made(14), out string no) == null && no.Contains("admin"), "and it cannot come back: " + no);
            config.pictures.reports_per_day = 1;
            Check(w.WhyNotReport(3, all[5]).Contains("tomorrow"), "not too many on a day");
            Check(w.Admin("admin", "pictures", new List<string>()).StartsWith("0 reported") && w.Admin("admin", "picture", new List<string> { rig.life.Person(1).username }).Contains("p5"), "the F10 panel lists them");
            Check(w.Admin("admin", "reportban", new List<string> { rig.life.Person(3).username, "2" }).Contains("2 days") && w.WhyNotReport(3, all[5]).Contains("2 days"), "an admin stops somebody from reporting");
            Check(w.Admin("admin", "deletepictures", new List<string> { rig.life.Person(1).username }).StartsWith("5") && w.Of(1, PictureKind.Picture).Count == 0, "and takes everything of somebody away");
        }

        /// <summary>A picture on a piece of furniture at home.</summary>
        private static void Easel()
        {
            SelfTestsHousing.Rig r = SelfTestsHousing.Make(100000);
            int flat = SelfTestsHousing.First(CityGame.World.Interiors.HomeType.Flat);
            SelfTestsHousing.Take(r, Ann, flat, "Rent this home");
            HomePiece easel = SelfTestsHousing.PutDown(r, Ann, flat, "f_easel");
            PictureWorld w = r.rig.life.Pictures;
            Picture mine = w.Add(1, PictureKind.Picture, "my dog", Made(20), out _);
            Picture other = w.Add(2, PictureKind.Picture, "not yours", Made(21), out _);
            r.rig.Choose(Ann, "piecepicture:" + easel.id, "my dog");
            Check(easel.picture == mine.id, "the picture is on the easel");
            HomePiece seen = HomePieces.Of(r.World.Look(flat).pieces).Pieces(flat)[0];
            Check(seen.picture == mine.id && seen.item == "f_easel" && seen.on, "and everybody near hears which one");
            MenuPage page = r.rig.life.Open(Ann, "piecepicture:" + easel.id, out _);
            r.rig.life.Choose(Ann, page.key, page.serial, "show " + other.id, string.Empty, out _);
            Check(easel.picture == mine.id, "nobody hangs a picture of somebody else");
            Check(FurnitureBook.Of("f_easel").index >= FurnitureBook.Early && Items.Find("f_easel").index > Array.FindLastIndex(Items.All, i => i.clothes != null), "new furniture comes after everything that was there");
            r.World.Look(flat);
            w.Delete(1, mine.id);
            Check(easel.picture == 0, "a picture that is thrown away goes from the wall");
        }
    }
}
