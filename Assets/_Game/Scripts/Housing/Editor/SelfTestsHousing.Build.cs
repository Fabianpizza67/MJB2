using CityGame.Companies.EditorTools;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Freight.EditorTools;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life.EditorTools;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using System.Collections.Generic;
using System;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Build mode: who may, what is shut meanwhile, undo, copying colours, fittings out of crates, and where a thing ends up when somebody points.</summary>
    public static partial class SelfTestsHousing
    {
        private static void Building()
        {
            WhoBuilds();
            TakingBack();
            CopiedLooks();
            CrateInTheWay();
            FittingsInCrates();
            Pointing();
            Snapping();
        }

        private static void WhoBuilds()
        {
            Rig r = Make(1000000);
            LifeWorld life = r.rig.life;
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            HomePiece closet = PutDown(r, Ann, home, "f_dresser");
            HomePiece lamp = PutDown(r, Ann, home, "f_lamp");
            List<int> said = new List<int>();
            r.World.BuildChanged += (who, number) => said.Add(number);
            r.rig.places[Ann] = Vector3.zero;
            Check(r.World.Build(Ann, true) != null && life.Player(Ann).building == 0, "not on the street");
            GoIn(r, Bob, home);
            Check(r.World.Build(Bob, true) != null && said.Count == 0, "a guest does not build");
            GoIn(r, Ann, home);
            string no = r.World.Build(Ann, true);
            Check(no == null && life.Player(Ann).building == home && said.Count == 1 && said[0] == home, "who lives there does: " + no);
            r.rig.places[Ann] = HousingWorld.PlaceOf(closet);
            Check(r.rig.Read(Ann, "piece:" + closet.id).Contains("Leave build mode"), "a closet stays shut while somebody builds");
            r.rig.places[Ann] = HousingWorld.PlaceOf(lamp);
            bool on = lamp.on;
            Check(r.World.Switch(Ann, lamp.id) == LifeWorld.InBuildMode && lamp.on == on, "and a lamp stays as it is");
            r.World.Build(Ann, false);
            Check(life.Player(Ann).building == 0 && said.Count == 2 && said[1] == 0 && r.World.Switch(Ann, lamp.id) == null, "afterwards all works again");
            r.World.Build(Ann, true);
            r.rig.places[Ann] = r.World.Look(home).Spot.building.World(new Vector3(0f, 0f, 30f));
            r.rig.Pass(3f);
            Check(life.Player(Ann).building == 0 && said[said.Count - 1] == 0, "going out ends it");
        }

        private static void TakingBack()
        {
            Rig r = Make(1000000);
            LifeWorld life = r.rig.life;
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            Home h = r.World.Look(home);
            HomePiece sofa = PutDown(r, Ann, home, "f_sofa");
            r.World.PackIn(Ann, sofa.id);
            Crate crate = life.Freight.CarriedBy(1);
            GoIn(r, Ann, home);
            r.World.Build(Ann, true);
            Check(r.World.Undo(Ann) == "There is nothing to undo.", "nothing was done yet");
            HomeFloor.Find(h.Spot, h.pieces, FurnitureBook.Of("f_sofa"), 0, out float x, out float z);
            string no = r.World.Place(Ann, -crate.id, x, z, 0);
            HomePiece p = h.pieces.Count == 1 ? h.pieces[0] : null;
            Check(no == null && p != null, "out of the crate: " + no);
            bool moved = false;
            float x2 = 0f, z2 = 0f;
            for (float a = h.Spot.inside.min.x; a < h.Spot.inside.max.x && !moved; a += 0.25f)
            {
                for (float b = h.Spot.inside.min.z; b < h.Spot.inside.max.z && !moved; b += 0.25f)
                {
                    x2 = HomeFloor.Round(a, true);
                    z2 = HomeFloor.Round(b, true);
                    moved = new Vector2(x2 - x, z2 - z).magnitude > 1f && r.World.Place(Ann, p.id, x2, z2, 90) == null;
                }
            }
            r.rig.Choose(Ann, "look:" + p.id, "Colour");
            string painted = r.rig.Choose(Ann, "paint:" + p.id + ".c", "Dark green");
            Check(moved && p.colour == 19, "moved and painted: " + painted);
            long bank = r.Bank(Ann);
            no = r.World.PackIn(Ann, p.id);
            Check(no == null && h.pieces.Count == 0 && life.Freight.CarriedBy(1) != null && CratesNow(r) == 1, "and packed again: " + no);

            no = r.World.Undo(Ann);
            p = h.pieces.Count == 1 ? h.pieces[0] : null;
            Check(no == null && p != null && p.colour == 19 && p.turn == 90 && Mathf.Abs(p.x - x2) < 0.001f && CratesNow(r) == 0, "undo: it stands where it was, in its colour: " + no);
            no = r.World.Undo(Ann);
            Check(no == null && p.colour == 0 && r.Bank(Ann) == bank, "undo: the colour: " + no);
            no = r.World.Undo(Ann);
            Check(no == null && p.turn == 0 && Mathf.Abs(p.x - x) < 0.001f && Mathf.Abs(p.z - z) < 0.001f, "undo: the place: " + no);
            no = r.World.Undo(Ann);
            Check(no == null && h.pieces.Count == 0 && CratesNow(r) == 1 && life.Freight.CarriedBy(1)?.item == "f_sofa", "undo: back in a crate: " + no);
            Check(r.World.Undo(Ann) == "There is nothing to undo." && CratesNow(r) == 1, "and no further");

            // What somebody else changed meanwhile is not turned back in a wrong way.
            r.World.Place(Ann, -life.Freight.CarriedBy(1).id, x, z, 0);
            p = h.pieces[0];
            r.World.PackIn(Ann, p.id);
            life.Freight.PutDown(life.Player(Ann));
            no = r.World.Undo(Ann);
            Check(no != null && no.Contains("in your arms") && h.pieces.Count == 0 && CratesNow(r) == 1, "a crate that was put down is taken up first: " + no);
            r.World.Build(Ann, false);
            Check(r.World.Undo(Ann) == "There is nothing to undo.", "afterwards there is no undo");
        }

        private static void CopiedLooks()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            HomePiece sofa = PutDown(r, Ann, home, "f_sofa");
            HomePiece chair = PutDown(r, Ann, home, "f_armchair");
            GoIn(r, Ann, home);
            r.World.Build(Ann, true);
            r.rig.Choose(Ann, "paint:" + sofa.id + ".c", "Dark green");
            r.rig.Choose(Ann, "paint:" + sofa.id + ".m", "Leather");
            long bank = r.Bank(Ann);
            FurnitureRules rules = r.rig.life.config.furniture;
            string no = r.World.PaintLike(Ann, sofa.id, chair.id);
            Check(no == null && chair.colour == sofa.colour && chair.cloth == sofa.cloth && r.Bank(Ann) == bank - rules.paint_cents - rules.material_cents, "the chair looks like the sofa, for the normal price: " + no);
            Check(r.World.PaintLike(Ann, sofa.id, chair.id) != null && r.Bank(Ann) == bank - rules.paint_cents - rules.material_cents, "twice costs nothing");
            GoIn(r, Bob, home);
            Check(r.World.PaintLike(Bob, chair.id, sofa.id) != null, "a guest does not paint");
            r.World.Undo(Ann);
            Check(chair.colour == 0 && chair.cloth == 0, "undo takes both back");
        }

        private static void CrateInTheWay()
        {
            Rig r = Make(1000000);
            LifeWorld life = r.rig.life;
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            Home h = r.World.Look(home);
            HomePiece stool = PutDown(r, Ann, home, "f_stool");
            HomePiece box = PutDown(r, Ann, home, "f_chair");
            r.World.PackIn(Ann, box.id);
            HomeFloor.Find(h.Spot, h.pieces, FurnitureBook.Of("f_table"), 0, out float x, out float z);
            r.rig.places[Ann] = h.Spot.building.World(new Vector3(x, 0f, z));
            string down = life.Freight.PutDown(life.Player(Ann));
            List<Crate> all = new List<Crate>(life.Freight.Crates);
            Vector3 at = h.Spot.building.Local(all[0].at);
            GoIn(r, Ann, home);
            string no = r.World.Place(Ann, stool.id, HomeFloor.Round(at.x, false), HomeFloor.Round(at.z, false), 0);
            Check(all.Count == 1 && all[0].inside == home && no == "A crate is in the way.", "nothing goes down in a crate that stands there: " + no + " / " + down);
        }

        private static void FittingsInCrates()
        {
            Rig r = Workshop(out Company c);
            LifeWorld life = r.rig.life;
            CompanyWorld all = life.Companies;
            LifePlayer ann = life.Player(Ann);
            int number = HomeBook.Work + Hall;
            HomeSpot spot = HomeBook.Of(number);
            int stood = c.fittings.Count;
            string answer = all.BuyFitting(ann, c, FittingKind.Shelf);
            Crate crate = LooseCrates.Standing(r.rig, c).Find(x => FittingItem.Is(x.item));
            Check(crate != null && crate.Outside && c.fittings.Count == stood, "a shelf comes in a crate outside the door: " + answer);
            r.rig.places[Ann] = crate.at;
            life.Freight.PickUp(ann, crate.id);
            long shown = 0;
            FittingKind kind = FittingKind.Register;
            r.World.HeldChanged += (who, piece, id, k) =>
            {
                shown = id;
                kind = k;
            };
            GoIn(r, Ann, number);
            string no = r.World.Build(Ann, true);
            Check(no == null && shown == -crate.id && kind == FittingKind.Shelf, "who builds sees what is in it: " + no);
            float fx = 0f, fz = -6f;
            ShopFloor.Find(ShopFloor.Of(Hall), c.fittings, FittingKind.Shelf, ref fx, ref fz, 0);
            Check(all.Place(Bob, -crate.id, fx, fz, 0) != null, "only who carries it puts it down");
            no = all.Place(Ann, -crate.id, fx, fz, 0);
            Fitting f = c.fittings.Find(o => o.kind == FittingKind.Shelf);
            Check(no == null && f != null && f.placed && life.Freight.CarriedBy(1) == null && c.fittings.Count == stood + 1 && shown == 0, "the crate becomes a shelf: " + no);
            Check(all.Place(Ann, -crate.id, fx, fz + 2f, 0) != null && c.fittings.Count == stood + 1, "once");
            no = r.World.Undo(Ann);
            Check(no == null && c.fittings.Count == stood && life.Freight.CarriedBy(1)?.item == crate.item, "undo: a crate again: " + no);
            no = all.Place(Ann, -life.Freight.CarriedBy(1).id, fx, fz, 180);
            f = c.fittings.Find(o => o.kind == FittingKind.Shelf);
            Check(no == null && f != null && f.turn == 180, "and down again, turned: " + no);
            if (f == null)
            {
                return;
            }
            no = all.PickUp(Ann, f.id);
            Check(no == null && c.fittings.Count == stood, "packed: " + no);
            no = r.World.Undo(Ann);
            f = c.fittings.Find(o => o.kind == FittingKind.Shelf);
            Check(no == null && f != null && f.turn == 180 && Mathf.Abs(f.x - fx) < 0.001f && life.Freight.CarriedBy(1) == null, "undo: it stands again: " + no);
            Rig next = Make(0, new StoreReplay(r.rig).data, r);
            Company again = next.rig.life.Companies.Find(c.id);
            Check(again.fittings.Count == c.fittings.Count && again.fittings.Exists(o => o.id == f.id && o.placed && o.turn == 180), "and a restart keeps it");
            RentedRooms.Set(spot.building, false);
        }

        // ---------------------------------------------------------------- where it ends up

        /// <summary>Somebody looks around with every kind of thing in the hands: what the preview makes of it is nearly always a good place, and never outside or in something.</summary>
        private static void Pointing()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            foreach (string item in new[] { "f_sofa", "f_table", "f_wardrobe", "f_bed" })
            {
                PutDown(r, Ann, home, item);
            }
            Home h = r.World.Look(home);
            HomePiece table = h.pieces.Find(p => p.item == "f_table");
            Bounds room = h.Spot.inside;
            Dictionary<string, int> reasons = new Dictionary<string, int>();
            System.Random dice = new System.Random(34);
            int aims = 0, good = 0, outside = 0, other = 0, high = 0;
            foreach (bool snap in new[] { true, false })
            {
                foreach (string item in new[] { "f_chair", "f_sofa", "f_dresser", "f_lamp", "f_wardrobe", "f_vase", "f_painting", "f_wall_clock", "f_fridge" })
                {
                    FurnitureDesign d = FurnitureBook.Of(item);
                    for (int i = 0; d != null && i < 250; i++)
                    {
                        Vector3 eye = new Vector3(Mathf.Lerp(room.min.x + 0.4f, room.max.x - 0.4f, (float)dice.NextDouble()), 1.65f, Mathf.Lerp(room.min.z + 0.4f, room.max.z - 0.4f, (float)dice.NextDouble()));
                        Vector3 along = Quaternion.Euler(d.OnWall ? dice.Next(-10, 20) : dice.Next(15, 65), dice.Next(0, 360), 0f) * Vector3.forward;
                        int turn = dice.Next(0, 4) * 90;
                        Vector3 at = HomeFloor.Fit(h.Spot, h.pieces, d, eye, along, snap, 0, true, ref turn);
                        string no = HomeFloor.WhyNot(h.Spot, h.pieces, d, at.x, at.y, at.z, turn, 0);
                        aims++;
                        good += no == null ? 1 : 0;
                        high += no == null && d.Small && at.y > 0.1f ? 1 : 0;
                        FloorBox foot = HomeFloor.Foot(d, at.x, at.z, turn);
                        bool isOut = foot.at.x - foot.ReachX < room.min.x - 0.02f || foot.at.x + foot.ReachX > room.max.x + 0.02f || foot.at.y - foot.ReachZ < room.min.z - 0.02f || foot.at.y + foot.ReachZ > room.max.z + 0.02f;
                        outside += isOut ? 1 : 0;
                        if (no != null)
                        {
                            reasons.TryGetValue(no, out int n);
                            reasons[no] = n + 1;
                        }
                        // The same aim again gives the same place: nothing trembles.
                        int again = turn;
                        Vector3 twice = HomeFloor.Fit(h.Spot, h.pieces, d, eye, along, snap, 0, true, ref again);
                        other += (twice - at).sqrMagnitude > 0.0001f || again != turn ? 1 : 0;
                    }
                }
            }
            string why = string.Empty;
            foreach (KeyValuePair<string, int> e in reasons)
            {
                why += " " + e.Value + "x " + e.Key;
            }
            Check(outside == 0, outside + " of " + aims + " places go through a wall");
            Check(other == 0, other + " places change while somebody holds still");
            Check(good > aims * 0.8f, good + " of " + aims + " places are good at once;" + why);
            Check(table != null && high > 0, "small things end up on tables: " + high);
        }

        private static void Snapping()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            Home h = r.World.Look(home);
            HomePiece one = PutDown(r, Ann, home, "f_dresser");
            FurnitureDesign d = FurnitureBook.Of("f_dresser");
            Bounds room = h.Spot.inside;
            // Looking at the floor by the back wall: its back is against that wall, without a gap.
            int best = 0, turned = 0, tried = 0;
            for (float x = room.min.x + 1.2f; x < room.max.x - 1.2f; x += 0.17f)
            {
                Vector3 eye = new Vector3(x, 1.65f, room.min.z + 2.2f);
                Vector3 along = (new Vector3(x, 0f, room.min.z + d.depth * 0.5f + 0.08f) - eye).normalized;
                int turn = 90;
                Vector3 at = HomeFloor.Fit(h.Spot, new List<HomePiece>(), d, eye, along, true, 0, true, ref turn);
                if (HomeFloor.WhyNot(h.Spot, new List<HomePiece>(), d, at.x, at.y, at.z, turn, 0) == null)
                {
                    tried++;
                    turned += turn == 0 ? 1 : 0;
                    best += Mathf.Abs(at.z - d.depth * 0.5f - room.min.z) < 0.011f ? 1 : 0;
                }
            }
            Check(tried > 0 && turned == tried && best == tried, "against the back wall: " + best + " and turned to the room " + turned + " of " + tried);
            // Beside another one: side against side, and their backs in one line.
            int beside = 0;
            tried = 0;
            foreach (int side in new[] { -1, 1 })
            {
                for (float off = -0.06f; off < 0.07f; off += 0.02f)
                {
                    Vector3 wanted = new Vector3(one.x + side * (d.width + off), 0f, one.z + off * 0.5f);
                    Vector3 eye = new Vector3(room.center.x, 1.65f, room.center.z);
                    int turn = one.turn;
                    Vector3 at = HomeFloor.Fit(h.Spot, h.pieces, d, eye, (wanted - eye).normalized, true, 0, false, ref turn);
                    if ((wanted - eye).magnitude < 5f && HomeFloor.WhyNot(h.Spot, h.pieces, d, at.x, at.y, at.z, turn, 0) == null)
                    {
                        tried++;
                        beside += Mathf.Abs(Mathf.Abs(at.x - one.x) - d.FootWide) < 0.016f && Mathf.Abs(at.z - one.z) < 0.011f ? 1 : 0;
                    }
                }
            }
            Check(tried > 0 && beside == tried, "two closets side by side in one line: " + beside + " of " + tried);
        }
    }
}
