using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Core.EditorTools;
using CityGame.Housing;
using CityGame.Housing.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Clothing.EditorTools
{
    /// <summary>Clothes as things: the list, what somebody starts with, the wardrobe at home, outfits, and wearing out.</summary>
    public static partial class SelfTestsClothes
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "clothes: " + what);
        }

        public static void Run()
        {
            Catalog();
            Starting();
            AtHome();
            Outfits();
            Wearing();
            SelfTestsDesigns.Run();
        }

        internal static string Item(ClothesSlot slot, int number, int colour = 0)
        {
            ClothesKind kind = ClothesCatalog.At(slot, number);
            return ClothesCatalog.ItemOf(kind, kind.colours[colour]);
        }

        /// <summary>Everybody can dress, and what others would see is kept.</summary>
        private static Dictionary<ulong, WornClothes> Watch(LifeRig rig)
        {
            Dictionary<ulong, WornClothes> seen = new Dictionary<ulong, WornClothes>();
            rig.life.Clothing.LooksOf = client => new CharacterLooks { top = 7, bottom = 3 };
            rig.life.Clothing.Show = (client, look) => seen[client] = look;
            foreach (ulong who in new[] { Ann, Bob })
            {
                if (rig.life.Player(who) != null)
                {
                    rig.life.Clothing.Join(rig.life.Player(who));
                }
            }
            return seen;
        }

        private static void Catalog()
        {
            int[] kinds = new int[ClothesCatalog.SlotNames.Length];
            HashSet<string> names = new HashSet<string>();
            string bad = string.Empty;
            foreach (ClothesKind kind in ClothesCatalog.Kinds)
            {
                kinds[(int)kind.slot]++;
                foreach (int colour in kind.colours)
                {
                    string id = ClothesCatalog.ItemOf(kind, colour);
                    ItemDef def = Items.Find(id);
                    bool good = def != null && def.clothes == kind && ClothesCatalog.Of(id) == kind && ClothesCatalog.ColourOf(id) == colour && id.Length <= 40 && def.stack == 1 && !def.big && names.Add(def.name);
                    bad += good ? string.Empty : " " + id;
                }
                bad += kind.colours.Length >= 3 ? string.Empty : " few colours:" + kind.id;
            }
            Check(bad.Length == 0, "every kind in every colour is an item with its own name:" + bad);
            Check(Array.TrueForAll(kinds, n => n == 10), "ten kinds for each of the eight places");
            Check(ClothesCatalog.Of("bread") == null && ClothesCatalog.Of("wear_") == null && ClothesCatalog.Of("wear_x_c1") == null && ClothesCatalog.Of(null) == null, "other things are no clothes");
            int mark = ClothesMark.Make(700, 12345);
            Check(ClothesMark.Wear(mark) == 700 && ClothesMark.Design(mark) == 12345 && ClothesMark.Design(ClothesMark.WithWear(mark, 5)) == 12345 && ClothesMark.State(0) == 0 && ClothesMark.State(mark) == 2
                && mark > 0, "wear and the place for an own design stay apart in the mark");

            ClothesRules rules = JsonUtility.FromJson<ClothesRules>("{\"kinds\":[{\"item\":\"wear_nothing\",\"cents\":5,\"hours\":1},{\"item\":\"" + ClothesCatalog.Kinds[3].id + "\",\"cents\":7,\"hours\":2}]}");
            rules.Limit();
            Check(rules.kinds.Length == ClothesCatalog.Kinds.Length && rules.Of(ClothesCatalog.Kinds[3]).cents == 7 && rules.Of(ClothesCatalog.Kinds[4]).cents == ClothesCatalog.Kinds[4].cents, "a file with only some kinds gets the others from the game");
            string dear = string.Empty;
            foreach (ClothesKind a in ClothesCatalog.Kinds)
            {
                foreach (ClothesKind b in ClothesCatalog.Kinds)
                {
                    dear += a.slot == b.slot && a.cents < b.cents && a.hours > b.hours ? " " + a.id + ">" + b.id : string.Empty;
                }
            }
            Check(dear.Length == 0, "what is cheaper never lasts longer:" + dear);
        }

        private static void Starting()
        {
            LifeRig rig = new LifeRig();
            rig.Join(Ann);
            Dictionary<ulong, WornClothes> seen = Watch(rig);
            CharacterLooks looks = new CharacterLooks { top = 7, bottom = 3 };
            Wardrobe w = rig.life.Clothing.Of(1);
            Check(w.pieces.Count == 3 && seen[Ann].Equals(ClothesCatalog.Old(looks)), "what somebody wore becomes a top, trousers and shoes that look the same");
            rig.life.Leave(Ann);
            rig.Join(Ann);
            Check(w.pieces.Count == 3, "only once");
            foreach (ClothesPiece piece in w.pieces.ToArray())
            {
                piece.worn = true;
                piece.wear = 999.9d;
            }
            rig.life.config.clothes.wear_speed = 100f;
            rig.Pass(61f);
            rig.life.Leave(Ann);
            rig.Join(Ann);
            Check(w.pieces.Count == 0 && seen[Ann].Equals(new WornClothes { Dressed = true }), "somebody whose clothes fell apart gets no new ones");
        }

        private static void AtHome()
        {
            SelfTestsHousing.Rig r = SelfTestsHousing.Make(100000);
            Dictionary<ulong, WornClothes> seen = Watch(r.rig);
            string hat = Item(ClothesSlot.Hat, 1);
            string second = Item(ClothesSlot.Hat, 2);
            r.rig.Give(Ann, hat);
            r.rig.Give(Ann, second);
            Check(r.rig.life.Items.Use(Ann, 0).Contains("closet"), "clothes do not go on in the street");
            Check(r.rig.life.Clothing.Of(1).On(ClothesSlot.Hat) == null && r.rig.Count(Ann, hat) == 1, "and stay in the pocket");
            Check(r.rig.life.Housing.WhyNoWardrobe(r.rig.life.Player(Ann), "box") != null, "the wardrobe is not reached from outside");
            r.rig.life.Act(r.rig.life.Player(Ann));
            r.rig.desk = DeskKind.FlatInside;
            int flat = r.homes.OfOwner(1).number;
            r.homes.InsideOf = id => flat;
            FlatRooms.BedSpot(flat, out Vector3 bed, out _);
            r.rig.places[Ann] = bed;
            Check(r.rig.Read(Ann, "piece:box").Contains("Change your clothes"), "the box in the starter apartment is a wardrobe too");
            string answer = r.rig.Choose(Ann, "clothes:box.s0", "From your pocket: " + Items.Find(hat).name);
            Check(r.rig.life.Clothing.Of(1).On(ClothesSlot.Hat)?.item == hat && r.rig.Count(Ann, hat) == 0 && seen[Ann].Kind(ClothesSlot.Hat) == 1, "a hat from the pocket goes on: " + answer);
            r.rig.Choose(Ann, "clothes:box.s0", "From your pocket: " + Items.Find(second).name);
            Check(seen[Ann].Kind(ClothesSlot.Hat) == 2 && r.rig.life.Clothing.Of(1).pieces.Count == 5, "another one takes its place, and the first hangs in the wardrobe");
            r.rig.Choose(Ann, "clothes:box.s0", "Put in your pocket: " + Items.Find(hat).name);
            Check(r.rig.Count(Ann, hat) == 1 && r.rig.life.Clothing.Of(1).pieces.Count == 4, "and can go in a pocket again");
            r.rig.Choose(Ann, "clothes:box.s2", "Take it off");
            Check(seen[Ann].Kind(ClothesSlot.Top) == 0 && seen[Ann].Dressed && r.rig.Read(Ann, "clothes:box").Contains("only underwear"), "without a top there is underwear");
            r.homes.InsideOf = id => 0;
            r.rig.desk = null;
            r.rig.places[Ann] = Vector3.zero;
            r.rig.Choose(Ann, "clothes:box.s0", "Take it off");
            Check(seen[Ann].Kind(ClothesSlot.Hat) == 2, "from the street nothing changes");
            LifeDatabase.Same("clothes", r.rig);
        }

        private static void Outfits()
        {
            SelfTestsHousing.Rig r = SelfTestsHousing.Make(100000);
            Dictionary<ulong, WornClothes> seen = Watch(r.rig);
            int flat = r.homes.OfOwner(1).number;
            r.rig.desk = DeskKind.FlatInside;
            r.homes.InsideOf = id => flat;
            FlatRooms.BedSpot(flat, out Vector3 bed, out _);
            r.rig.places[Ann] = bed;
            ClothingWorld all = r.rig.life.Clothing;
            string coat = Item(ClothesSlot.Jacket, 6, 1);
            WornClothes first = seen[Ann];
            r.rig.Choose(Ann, "clothes:box.o", "Save what you wear now", "Every day <b>");
            r.rig.Give(Ann, coat);
            r.rig.Choose(Ann, "clothes:box.s3", "From your pocket");
            r.rig.Choose(Ann, "clothes:box.o", "Save what you wear now", "Winter");
            WornClothes winter = seen[Ann];
            r.rig.Choose(Ann, "clothes:box.o", "Wear \"Every day b\"");
            Check(seen[Ann].Equals(first) && !first.Equals(winter), "an outfit goes on with one choice");
            r.rig.Choose(Ann, "clothes:box.o", "Wear \"Winter\"");
            Check(seen[Ann].Equals(winter), "and the other one");
            r.rig.Choose(Ann, "clothes:box.o", "Forget \"Every day b\"");
            Check(all.Of(1).outfits.Count == 1 && all.Of(1).pieces.Count == 4 && all.Of(1).pieces.TrueForAll(p => p.outfits == 2), "forgetting one keeps the clothes");
            r.rig.life.config.clothes.most_outfits = 1;
            Check(!r.rig.Read(Ann, "clothes:box.o").Contains("Save what"), "there is a limit");
            LifeDatabase.Same("outfits", r.rig);
        }

        private static void Wearing()
        {
            LifeRig rig = new LifeRig();
            rig.Join(Ann, Bob);
            Dictionary<ulong, WornClothes> seen = Watch(rig);
            ClothingWorld all = rig.life.Clothing;
            ClothesPiece top = all.Of(1).On(ClothesSlot.Top);
            double hours = rig.life.config.clothes.Of(top.Kind).hours;
            Pass(rig, 3600);
            // Saving rounds up or down by chance, so everything that the two wear is counted together: 20 is more than four times the usual difference.
            double wear = 0d;
            double part = 0d;
            foreach (ClothesPiece p in all.Of(1).pieces)
            {
                wear += p.worn ? p.wear : 0d;
                part += p.worn ? 1000d / rig.life.config.clothes.Of(p.Kind).hours : 0d;
            }
            foreach (ClothesPiece p in all.Of(2).pieces)
            {
                wear += p.worn ? p.wear : 0d;
                part += p.worn ? 1000d / rig.life.config.clothes.Of(p.Kind).hours : 0d;
            }
            Check(part > 100d && Math.Abs(wear - part) < 20d, "an hour of wearing costs its part: " + wear.ToString("0.0") + " and not " + part.ToString("0.0"));
            Check(ClothesMark.Wear(top.mark) > 0 && Math.Abs(ClothesMark.Wear(top.mark) - top.wear) <= 6d, "and is stored now and then");
            double before = top.wear;
            rig.life.Player(Ann).uniform = 1;
            Pass(rig, 1200);
            Check(top.wear == before, "not under work clothes");
            rig.life.Player(Ann).uniform = 0;
            rig.life.Player(Ann).idle = 500f;
            rig.life.config.clothes.wear_speed = 0f;
            Pass(rig, 600);
            Check(top.wear == before, "speed 0 is never");
            rig.life.config.clothes.wear_speed = 100f;
            rig.told.Clear();
            int most = 0;
            for (int i = 0; i < 200 && all.Of(1).On(ClothesSlot.Top) != null; i++)
            {
                Pass(rig, 60);
                most = Math.Max(most, seen[Ann].State(ClothesSlot.Top));
            }
            Check(most == 3 && all.Of(1).On(ClothesSlot.Top) == null && seen[Ann].Kind(ClothesSlot.Top) == 0, "it gets shabby, then torn, and then falls apart");
            Check(rig.told.Exists(t => t.Contains("shabby")) && rig.told.Exists(t => t.Contains("torn")) && rig.told.Exists(t => t.Contains("fell apart")), "with a message for each");
            LifeDatabase.Same("worn clothes", rig);
        }

        /// <summary>Time in which everybody keeps playing.</summary>
        private static void Pass(LifeRig rig, int seconds)
        {
            for (int i = 0; i < seconds; i++)
            {
                foreach (LifePlayer player in rig.life.Players)
                {
                    player.idle = 0f;
                }
                rig.life.Clothing.Second();
            }
        }
    }
}
