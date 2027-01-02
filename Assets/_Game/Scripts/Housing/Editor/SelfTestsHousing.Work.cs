using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Colours and materials of furniture, and furniture in the rooms of companies.</summary>
    public static partial class SelfTestsHousing
    {
        private static void Painting()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            HomePiece sofa = PutDown(r, Ann, home, "f_sofa");
            GoIn(r, Ann, home);
            long had = r.Bank(Ann);
            string answer = r.rig.Choose(Ann, "paint:" + sofa.id + ".c", "Dark green");
            Check(sofa.colour == 19 && r.Bank(Ann) == had - 1500, "a sofa gets another colour for a small price: " + answer);
            r.rig.Choose(Ann, "paint:" + sofa.id + ".m", "Leather");
            Check(sofa.cloth == 5 && r.Bank(Ann) == had - 5500, "and another material");
            string own = r.rig.Read(Ann, "look:" + sofa.id);
            Check(own.Contains("Colour: dark green") && own.Contains("Material: leather"), "the page says how it is now");
            HomePiece seen = HomePieces.Of(r.World.HomeAt(home).pieces).Pieces(home).Find(p => p.id == sofa.id);
            Check(seen.colour == 19 && seen.cloth == 5, "others see it");
            Check(r.rig.Read(Bob, "paint:" + sofa.id + ".c").StartsWith("(closed)", System.StringComparison.Ordinal), "nobody paints the sofa of somebody else");
            r.rig.Choose(Ann, "paint:" + sofa.id + ".c", "As it was made");
            Check(sofa.colour == 0 && r.Bank(Ann) == had - 5500, "back to how it was is free");
            string plain = string.Empty;
            int colours = 0;
            int materials = 0;
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                colours += FurnitureLooks.Changes(d, 1, false) ? 1 : 0;
                materials += FurnitureLooks.Changes(d, 1, true) ? 1 : 0;
                plain += FurnitureLooks.Changes(d, 1, false) ? string.Empty : " " + d.id;
            }
            Check(colours > FurnitureBook.All.Length * 0.8f, colours + " of " + FurnitureBook.All.Length + " designs have a colour to choose, " + materials + " a material; not:" + plain);
            StoreReplay replay = new StoreReplay(r.rig);
            Check(Make(0, replay.data, r).World.Piece(sofa.id).cloth == 5, "a restart keeps it");
        }

        /// <summary>A shop, an office and a warehouse: every design has a place, and nothing is in the way of the door.</summary>
        private static void EveryBusinessRoom()
        {
            foreach (string kind in new[] { "Shop", "Office", "Warehouse" })
            {
                int building = new List<int>(ShopFloor.Rentable).Find(b => ShopFloor.TypeOf(b) == kind);
                IslandBuilding b = ShopFloor.Of(building);
                RentedRooms.Set(b, true);
                HomeSpot spot = HomeBook.Of(HomeBook.Work + building);
                spot.fittings = null;
                List<HomePiece> room = new List<HomePiece> { new HomePiece { id = 1, item = "f_table", state = PieceState.Placed } };
                HomeFloor.Find(spot, new List<HomePiece>(), FurnitureBook.Of("f_table"), 0, out room[0].x, out room[0].z);
                string bad = string.Empty;
                foreach (FurnitureDesign d in FurnitureBook.All)
                {
                    bad += HomeFill.Find(spot, room, d, out _, out _) ? string.Empty : " " + d.id;
                }
                Check(bad.Length == 0, kind + ": every design fits:" + bad);
                Check(HomeFloor.WhyNot(spot, room, FurnitureBook.Of("f_stool"), b.door, 0f, -0.8f, 0, 0) == "Keep the doors free.", kind + ": the door stays free");
                HomeBook.ArrivalSpot(spot.number, out Vector3 inside, out _);
                Check(HomeBook.PlaceAt(inside) == spot.number && HomeBook.At(inside) == 0, kind + ": somebody inside is in that room, and in no home");
                RentedRooms.Set(b, false);
            }
        }

        private static void DecoratedShop()
        {
            Rig r = Workshop(out Company c);
            CompanyWorld all = r.rig.life.Companies;
            IslandBuilding b = ShopFloor.Of(Hall);
            RentedRooms.Set(b, true);
            int number = HomeBook.Work + Hall;
            Home room = r.World.HomeAt(number);
            Check(r.World.Look(number) == null && r.rig.Read(Ann, "home:" + number).StartsWith("(closed)", System.StringComparison.Ordinal), "a building of a company is never sold as a home");
            Check(r.World.MayDecorate(Ann, number) && !r.World.MayDecorate(Bob, number), "who runs the company decorates");

            HomePiece sofa = PutDown(r, Ann, number, "f_sofa");
            HomePiece clock = PutUp(r, Ann, number, "f_wall_clock");
            HomePiece spots = PutUp(r, Ann, number, "f_spots");
            Check(clock.y > 0.5f && spots.y > 1.5f, "a clock on the wall and a lamp under the ceiling of the company");
            Fitting till = PartOf(c, FittingKind.Register);
            GoIn(r, Ann, number);
            Check(r.World.Place(Ann, sofa.id, till.x, till.z, 0) == "A fitting of the shop is in the way.", "furniture does not stand in a register");
            float x = ShopFloor.Snap(sofa.x);
            float z = ShopFloor.Snap(sofa.z);
            string no = all.Place(Ann, till.id, x, z, 0);
            Check(no != null && no.StartsWith("Furniture is in the way", System.StringComparison.Ordinal), "and a register not in a sofa: " + no);

            Fitting shelf = new Fitting { id = 9001, kind = FittingKind.Shelf, placed = true, places = new StockPlace[ShopFloor.ShelfPlaces] };
            shelf.x = shelf.z = -3f;
            bool found = false;
            for (float a = -6f; a < 6f && !found; a += 0.5f)
            {
                shelf.x = a;
                shelf.z = -6f;
                found = ShopFloor.WhyNot(b, c.fittings, FittingKind.Shelf, a, -6f, 0, 0) == null && HomeFloor.WhyNoFitting(room.pieces, FittingKind.Shelf, a, -6f, 0) == null;
            }
            c.fittings.Add(shelf);
            HomePiece vase = r.World.TestPiece(1, number, "f_vase", null, r.rig.life);
            no = r.World.Place(Ann, vase.id, shelf.x, WorkRooms.TopOf(FittingKind.Shelf), shelf.z, 0);
            Check(found && no == null, "a vase on top of a shelf of the shop: " + no);
            Vector2 from = new Vector2(shelf.x, shelf.z);
            no = "no place";
            for (float a = -7f; a < 7f && no != null; a += 0.5f)
            {
                for (float e = -2.5f; e > -b.depth && no != null; e -= 0.5f)
                {
                    no = (new Vector2(a, e) - from).magnitude > 2f ? all.Place(Ann, shelf.id, a, e, 0) : no;
                }
            }
            Crate aside = Only(r, 1, "f_vase");
            Check(no == null && !room.pieces.Contains(vase) && aside != null && aside.inside == number, "the shelf moves, and the vase goes in a crate in the same room: " + no);

            r.rig.places[Ann] = HousingWorld.PlaceOf(sofa);
            Check(r.rig.Read(Ann, "co:" + c.id).Contains("Decorate") && r.rig.Read(Ann, "furnish:" + number).Contains("of at most " + r.rig.life.config.furniture.business_pieces), "the Company app leads to it");
            Check(r.World.WhyNotBring(1, number) == null && r.World.WhyNotBring(2, number) != null, "furniture can be brought to the company");
            r.rig.desk = DeskKind.FurnitureStore;
            Check(r.rig.Read(Ann, "furniturestore:f_lamp").Contains(c.name), "also from the store");

            // Somebody of the staff who may run the company brings a chair, and leaves.
            c.staff.Add(new Staff { account = 2, state = StaffState.Works, rights = Rights.Manage });
            HomePiece chair = PutDown(r, Bob, number, "f_chair");
            r.World.WorkSecond();
            Check(chair.number == number && r.World.MayDecorate(Bob, number), "staff with that right decorate too");
            c.staff.Clear();
            r.World.WorkSecond();
            Check(!room.pieces.Contains(chair) && Only(r, 2, "f_chair").Outside && sofa.number == number, "who leaves gets the own things back in a crate at the own door");

            StoreReplay replay = new StoreReplay(r.rig);
            Rig back = Make(0, replay.data, r);
            HomePiece same = back.World.Piece(sofa.id);
            Check(same.number == number && same.state == PieceState.Placed && back.World.HomeAt(number).pieces.Count == room.pieces.Count, "after a restart everything stands where it was");

            int worth = r.rig.life.Freight.CountOf(1);
            int pieces = room.pieces.Count;
            r.rig.places[Ann] = HousingWorld.PlaceOf(sofa);
            all.EndRent(r.rig.life.Player(Ann), c);
            Check(c.premises == null && room.pieces.Count == 0 && r.rig.life.Freight.CountOf(1) == worth + pieces && Only(r, 1, "f_sofa").Outside, "the company leaves the building: all " + pieces + " pieces are in crates at her door");
            RentedRooms.Set(b, false);
        }
    }
}
