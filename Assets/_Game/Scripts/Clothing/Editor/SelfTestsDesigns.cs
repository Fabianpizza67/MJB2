using System.IO;
using CityGame.Characters;
using CityGame.Characters.Body;
using CityGame.Clothing.Drawing;
using CityGame.Core.EditorTools;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Clothing.EditorTools
{
    /// <summary>The clothes designer without its window: painting flat and on a body, stickers, steps back, layers, and keeping unfinished designs.</summary>
    public static class SelfTestsDesigns
    {
        private static readonly Color32 Red = new Color32(220, 30, 30, 255);
        private static readonly Color32 Blue = new Color32(30, 60, 220, 255);

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "designs: " + what);
        }

        public static void Run()
        {
            Numbers();
            Painting();
            Stickers();
            OnBody();
            Drafts();
        }

        private static void Numbers()
        {
            WornClothes worn = new WornClothes { Dressed = true };
            for (int i = 0; i < WornClothes.Slots; i++)
            {
                worn.SetDesign((ClothesSlot)i, 1000000 + i);
            }
            bool right = true;
            for (int i = 0; i < WornClothes.Slots; i++)
            {
                right &= worn.Design((ClothesSlot)i) == 1000000 + i;
            }
            worn.SetDesign(ClothesSlot.Bottom, 0);
            Check(right && worn.Design(ClothesSlot.Bottom) == 0 && worn.Design(ClothesSlot.Shoes) == 1000005 && worn.Design(ClothesSlot.Jacket) == 1000003, "every part of the body keeps its own design");
            string item = ClothesCatalog.ItemOf(ClothesCatalog.At(ClothesSlot.Top, 1), ClothesCatalog.At(ClothesSlot.Top, 1).colours[0]);
            string key = DesignItem.With(item, 77);
            Check(DesignItem.Of(key) == 77 && DesignItem.Plain(key) == item && DesignItem.Of(item) == 0 && ClothesCatalog.Of(key) == ClothesCatalog.Of(item) && Life.Items.Find(key)?.id == item && key.Length <= 40, "a shop knows a design by its key: " + key);
            Check(DesignItem.Mark(key, 0) == ClothesMark.Make(0, 77) && DesignItem.Mark(item, 5) == 5 && ClothesMark.Design(ClothesMark.WithWear(DesignItem.Mark(key, 0), 400)) == 77, "and it stays on it when it wears out");
        }

        private static Color32 At(ClothCanvas c, int x, int y)
        {
            c.Compose();
            return c.Result[y * ClothCanvas.Width + x];
        }

        private static void Painting()
        {
            ClothCanvas c = new ClothCanvas(ClothesSlot.Top);
            c.Remember(true);
            c.Dab(new Vector2(180f, 250f), 0.03f, Red, 1f, 0f, false);
            c.EndStroke();
            Check(At(c, 180, 250).r == 220 && At(c, 180, 250).a == 255 && At(c, 180, 400).a == 0 && !c.Empty, "a dab is there, and only there");
            c.Fill(0, Red);
            c.Cloth();
            Check(!c.Empty && c.Compose().width > 0, "asking whether it is empty leaves the change for the window to show");
            c.Undo();
            int border = Mathf.CeilToInt(c.Charts[0].to * ClothCanvas.Width);
            c.Remember(true);
            c.Dab(new Vector2(border - 4f, 250f), 0.05f, Red, 1f, 0f, false);
            c.EndStroke();
            Check(At(c, border - 3, 250).a == 255 && At(c, border + 3, 250).a == 0, "flat paint does not run onto the next piece of the pattern");
            c.Undo();
            Check(At(c, border - 3, 250).a == 0 && At(c, 180, 250).a == 255, "one step back");
            c.Redo();
            Check(At(c, border - 3, 250).a == 255, "and forward again");
            c.Remember(true);
            for (int i = 0; i < 10; i++)
            {
                c.Dab(new Vector2(100f, 120f), 0.02f, Blue, 0.5f, 0f, false);
            }
            c.EndStroke();
            Check(Mathf.Abs(At(c, 100, 120).a - 128) <= 2, "going over the same place in one line does not make it stronger: " + At(c, 100, 120).a);
            c.Remember(true);
            c.Dab(new Vector2(180f, 250f), 0.03f, Red, 1f, 0f, true);
            c.EndStroke();
            Check(At(c, 180, 250).a == 0, "rubbed out");
            c.AddPaint();
            c.Fill(1, Blue);
            Check(At(c, border + 20, 30).b == 220 && At(c, border - 20, 30).a == 0, "one side filled, on a layer of its own");
            c.Active.visible = false;
            c.Touch();
            Check(At(c, border + 20, 30).a == 0, "a hidden layer is not seen");
            for (int i = 0; i < 40; i++)
            {
                c.Remember(true);
                c.Dab(new Vector2(20f + i, 20f), 0.01f, Red, 1f, 0.5f, false);
                c.EndStroke();
            }
            int back = 0;
            while (c.CanUndo)
            {
                c.Undo();
                back++;
            }
            Check(back == 24, "the last 24 steps are kept: " + back);
            while (c.AddPaint() == null)
            {
            }
            Check(c.layers.Count == ClothCanvas.MostLayers, "there is a most number of layers");
        }

        private static RawPicture Flag()
        {
            // The left half red, the right half blue, and nothing in the lower quarter.
            RawPicture p = new RawPicture(64, 32);
            for (int i = 0; i < 64 * 32; i++)
            {
                Color32 colour = i % 64 < 32 ? Red : Blue;
                p.rgba[i * 4] = colour.r;
                p.rgba[i * 4 + 1] = colour.g;
                p.rgba[i * 4 + 2] = colour.b;
                p.rgba[i * 4 + 3] = (byte)(i / 64 < 24 ? 255 : 0);
            }
            return p;
        }

        private static void Stickers()
        {
            ClothCanvas c = new ClothCanvas(ClothesSlot.Top);
            c.AddSticker(5, "flag", Flag());
            ClothLayer l = c.Active;
            l.wide = 0.1f;
            l.at = new Vector2(184f, 256f);
            c.Touch();
            int reach = Mathf.RoundToInt(0.04f / c.Size.x);
            Check(At(c, 184 - reach, 262).r == 220 && At(c, 184 + reach, 262).b == 220, "a picture stands upright and is not mirrored");
            Check(At(c, 184, 256 + Mathf.RoundToInt(0.02f / c.Size.y)).a == 255 && At(c, 184, 256 - Mathf.RoundToInt(0.02f / c.Size.y)).a == 0, "what is see-through in it stays see-through");
            l.mirrored = true;
            c.TouchActive();
            Check(At(c, 184 - reach, 262).b == 220, "mirrored");
            l.mirrored = false;
            l.turn = 90f;
            c.Touch();
            int up = Mathf.RoundToInt(0.04f / c.Size.y);
            Check(At(c, 180, 256 - up).r == 220 && At(c, 180, 256 + up).b == 220, "a quarter turn to the left, and it stays as wide");
            l.turn = 0f;
            l.at = new Vector2(c.Charts[0].to * ClothCanvas.Width - 4f, 256f);
            c.Touch();
            Check(At(c, (int)l.at.x - 10, 262).a == 255 && At(c, Mathf.CeilToInt(c.Charts[0].to * ClothCanvas.Width) + 8, 262).a == 0, "it ends at the seam");
            l.repeat = true;
            l.gap = 0f;
            c.Touch();
            int seen = 0;
            for (int x = 0; x < ClothCanvas.Width; x += 8)
            {
                seen += At(c, x, 262).a > 200 ? 1 : 0;
            }
            Check(seen == ClothCanvas.Width / 8, "repeated it goes all around: " + seen);
            c.AddPaint();
            c.Fill(-1, Red);
            c.Move(-1);
            Check(At(c, (int)l.at.x + 10, 262).b == 220, "moved under the picture");
            c.Undo();
            Check(At(c, (int)l.at.x + 10, 262).r == 220 && At(c, (int)l.at.x + 10, 262).b == 30, "and over it again");

            // What was asked before the picture came.
            ClothCanvas later = new ClothCanvas(ClothesSlot.Shoes);
            later.AddSticker(9, "late", null);
            Check(later.Empty, "a picture that has not come is not there");
            later.Came(9, Flag());
            Check(!later.Empty, "and then it is");
        }

        private static void OnBody()
        {
            foreach (ClothesSlot slot in new[] { ClothesSlot.Top, ClothesSlot.Shoes, ClothesSlot.Hat, ClothesSlot.Bag })
            {
                CharacterLooks looks = CharacterLooks.Default;
                WornClothes worn = new WornClothes { Dressed = true };
                worn.Set(slot, 1, ClothesCatalog.At(slot, 1).colours[0], 0);
                worn.SetDesign(slot, DesignTextures.Drawing);
                looks.clothes = worn;
                Mesh mesh = CharacterMeshCache.Acquire(looks, CharacterMeshCache.Finest);
                ClothSurface surface = new ClothSurface(mesh);
                int covered = 0;
                for (int i = 0; i < surface.covered.Length; i++)
                {
                    covered += surface.covered[i] == 1 ? 1 : 0;
                }
                Vector3 middle = surface.Room.center;
                // From the front, a bit beside the middle: the feet and a bag are not in the middle themselves.
                bool met = false;
                ClothSurface.Hit hit = default;
                for (int i = 0; i < 21 && !met; i++)
                {
                    met = surface.Ray(new Vector3(surface.Room.min.x + surface.Room.size.x * (i + 0.5f) / 21f, middle.y, 3f), Vector3.back, out hit);
                }
                Check(covered > 20000 && met && hit.normal.z > 0f, slot + ": a line from the front meets it (" + covered + " dots on the body)");
                if (!met)
                {
                    CharacterMeshCache.Release(looks, CharacterMeshCache.Finest);
                    continue;
                }
                ClothCanvas c = new ClothCanvas(slot);
                c.Remember(true);
                c.DabOn(surface, hit.place, hit.normal, 0.02f, Red, 1f, 0f, false);
                c.EndStroke();
                c.Compose();
                int painted = 0;
                int far = 0;
                for (int i = 0; i < c.Result.Length; i++)
                {
                    if (c.Result[i].a > 0)
                    {
                        painted++;
                        far += (surface.places[i] - hit.place).magnitude > 0.021f ? 1 : 0;
                    }
                }
                Check(painted > 10 && far == 0 && At(c, (int)hit.flat.x, (int)hit.flat.y).a == 255, slot + ": paint is where it was put, and nowhere else (" + painted + " dots)");
                CharacterMeshCache.Release(looks, CharacterMeshCache.Finest);
            }
        }

        private static void Drafts()
        {
            string folder = Path.Combine(Path.GetTempPath(), "citygame-designs-" + System.Guid.NewGuid().ToString("N"));
            ClothDraft.Folder = folder;
            try
            {
                string item = ClothesCatalog.ItemOf(ClothesCatalog.At(ClothesSlot.Shoes, 2), ClothesCatalog.At(ClothesSlot.Shoes, 2).colours[0]);
                ClothCanvas c = new ClothCanvas(ClothesSlot.Shoes);
                c.Fill(2, Blue);
                c.AddSticker(12, "flag", Flag());
                c.Active.turn = 33f;
                c.Active.repeat = true;
                c.Active.at = new Vector2(70f, 80f);
                c.Active.solid = 0.5f;
                c.Compose();
                string file = ClothDraft.NewFile();
                string no = ClothDraft.Save(file, item, "Blue shoes", c);
                Check(no == null && ClothDraft.All().Count == 1 && ClothDraft.All()[0].name == "Blue shoes" && ClothDraft.All()[0].item == item, "an unfinished design is kept: " + no);
                ClothCanvas again = ClothDraft.Load(file, out string what, out string name);
                again?.Came(12, Flag());
                again?.Compose();
                bool same = again != null && what == item && name == "Blue shoes" && again.layers.Count == 2 && again.active == 1;
                for (int i = 0; same && i < c.Result.Length; i += 7)
                {
                    same = c.Result[i].Equals(again.Result[i]);
                }
                Check(same, "and is the same again, with its layers");
                byte[] half = File.ReadAllBytes(file);
                System.Array.Resize(ref half, half.Length / 2);
                File.WriteAllBytes(file, half);
                Check(ClothDraft.Load(file, out _, out _) == null, "a damaged file is refused");
                ClothDraft.Delete(file);
                Check(ClothDraft.All().Count == 0, "thrown away");
            }
            finally
            {
                ClothDraft.Folder = null;
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }
    }
}
