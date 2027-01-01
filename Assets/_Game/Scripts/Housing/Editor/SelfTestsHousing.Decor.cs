using System;
using System.Collections.Generic;
using CityGame.Characters.Seats;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Things on walls, ceilings, tables and shelves, switches, beds, the furniture store and imports.</summary>
    public static partial class SelfTestsHousing
    {
        private static HomePiece PutUp(Rig r, ulong who, int number, string item)
        {
            HomePiece p = r.World.TestPiece(r.rig.owners[who], number, item, null, r.rig.life);
            Home h = r.World.HomeAt(number);
            GoIn(r, who, number);
            bool found = HomeFill.Find(h.Spot, h.pieces, FurnitureBook.Of(item), out Vector3 at, out int turn);
            string no = r.World.Place(who, p.id, at.x, at.y, at.z, turn);
            Check(found && no == null && p.state == PieceState.Placed, item + " is put up at " + at + " turned " + turn + (no != null ? ": " + no : string.Empty));
            r.rig.places[who] = HousingWorld.PlaceOf(p) + Vector3.right * 0.3f;
            return p;
        }

        private static HomePiece OnTable(Rig r, int number, HomePiece table, string item, float side)
        {
            HomePiece p = r.World.TestPiece(table.owner, number, item, null, r.rig.life);
            string no = r.World.Place(Ann, p.id, table.x + side, table.y + FurnitureBook.Of(table.item).top, table.z, 0);
            Check(no == null, item + " on the table" + (no != null ? ": " + no : string.Empty));
            return p;
        }

        private static void Decorating()
        {
            bool same = true;
            foreach (Vector3 v in new[] { new Vector3(-12.34f, 0f, 9.99f), new Vector3(0.01f, 2.55f, -14.07f), new Vector3(20f, 1.4f, 0f) })
            {
                HomeFloor.Pack(v.x, v.y, v.z, 355, out int b, out int c);
                HomeFloor.Unpack(b, c, out float x, out float y, out float z, out int turn);
                same &= (new Vector3(x, y, z) - v).magnitude < 0.002f && turn == 355;
            }
            Check(same, "a place goes over the line and back");

            // Every design has a place somewhere in a detached house, and what hangs or stands on something is refused in the air.
            HomeSpot villa = HomeBook.Of(First(HomeType.Detached));
            HomeLooks.Set(villa.number, new HomeLook(true, 0, 0, 0));
            List<HomePiece> room = new List<HomePiece> { new HomePiece { id = 1, item = "f_table", state = PieceState.Placed } };
            HomeFloor.Find(villa, new List<HomePiece>(), FurnitureBook.Of("f_table"), 0, out room[0].x, out room[0].z);
            string bad = string.Empty;
            string floats = string.Empty;
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                bool found = HomeFill.Find(villa, room, d, out Vector3 at, out int turn);
                bad += found ? string.Empty : " " + d.id;
                if (found && !d.OnCeiling && !d.OnWall)
                {
                    floats += HomeFloor.WhyNot(villa, room, d, at.x, at.y + 0.2f, at.z, turn, 0) == null ? " " + d.id : string.Empty;
                }
                else if (found)
                {
                    Vector3 ahead = Quaternion.Euler(0f, turn, 0f) * Vector3.forward * 0.3f;
                    floats += HomeFloor.WhyNot(villa, room, d, at.x + (d.OnWall ? ahead.x : 0f), at.y - (d.OnCeiling ? 0.3f : 0f), at.z + (d.OnWall ? ahead.z : 0f), turn, 0) == null ? " " + d.id : string.Empty;
                }
            }
            Check(bad.Length == 0, "every design fits in a large house:" + bad);
            Check(floats.Length == 0, "nothing floats in the air:" + floats);

            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            Home h = r.World.Look(home);
            HomePiece table = PutDown(r, Ann, home, "f_table");
            HomePiece vase = OnTable(r, home, table, "f_vase", -0.4f);
            Check(Mathf.Abs(vase.y - 0.76f) < 0.001f && HomeFloor.StandsOn(vase, table), "a vase stands on the table at " + vase.y);
            HomePiece lamp = OnTable(r, home, table, "f_lamp_table", 0.4f);
            Check(PutUp(r, Ann, home, "f_books").y > 0.3f, "books find a table or worktop by pointing");
            HomePiece rug = PutDown(r, Ann, home, "f_rug");
            HomePiece clock = PutUp(r, Ann, home, "f_wall_clock");
            HomePiece spots = PutUp(r, Ann, home, "f_spots");
            Check(rug.y == 0f && clock.y > 0.5f && Mathf.Abs(spots.y + 0.25f - h.Spot.inside.max.y) < 0.02f, "a rug under it, a clock on the wall, a lamp under the ceiling");

            // The table moves, and what stands on it goes along.
            Vector2 apart = new Vector2(vase.x - table.x, vase.z - table.z);
            bool moved = false;
            GoIn(r, Ann, home);
            for (float a = h.Spot.inside.min.x; a < h.Spot.inside.max.x && !moved; a += 0.25f)
            {
                for (float c = h.Spot.inside.min.z; c < h.Spot.inside.max.z && !moved; c += 0.25f)
                {
                    float x = HomeFloor.Round(a, true);
                    float z = HomeFloor.Round(c, true);
                    moved = new Vector2(x - table.x, z - table.z).magnitude > 1f && r.World.Place(Ann, table.id, x, z, 90) == null;
                }
            }
            Vector2 now = new Vector2(vase.x - table.x, vase.z - table.z);
            Check(moved && Mathf.Abs(now.x - apart.y) < 0.02f && Mathf.Abs(now.y + apart.x) < 0.02f && HomeFloor.StandsOn(vase, table) && HomeFloor.StandsOn(lamp, table) && vase.turn == (lamp.turn + 360) % 360,
                "a table takes its things along: from " + apart + " to " + now);

            List<HomePiece> seen = HomePieces.Of(h.pieces).Pieces(home);
            HomePiece far = seen.Find(p => p.id == vase.id);
            Check(far != null && Mathf.Abs(far.y - vase.y) < 0.001f && Mathf.Abs(far.x - vase.x) < 0.006f && seen.Find(p => p.id == lamp.id).on, "others see it at the same height");

            r.rig.places[Ann] = HousingWorld.PlaceOf(table);
            // Switches: for everybody who is there.
            r.rig.places[Bob] = HousingWorld.PlaceOf(lamp);
            Check(r.World.Switch(Bob, lamp.id) == null && !lamp.on && !HomePieces.Of(h.pieces).Pieces(home).Find(p => p.id == lamp.id).on, "a guest switches the lamp off");
            r.rig.places[Bob] = Vector3.zero;
            Check(r.World.Switch(Bob, lamp.id) != null && !lamp.on, "not from far away");
            Check(r.World.Switch(Ann, table.id) == null && !table.on == !table.on, "a table has no switch");

            GoIn(r, Ann, home);
            r.rig.places[Ann] = HousingWorld.PlaceOf(table);
            r.rig.Choose(Ann, "own:" + table.id, "Pack it");
            Check(table.state == PieceState.Placed && h.pieces.Contains(vase) && r.rig.life.Freight.CarriedBy(1) == null, "a table with things on it is not packed");
            foreach (HomePiece small in new[] { vase, lamp })
            {
                string item = small.item;
                r.rig.Choose(Ann, "own:" + small.id, "Pack it");
                Check(r.rig.life.Freight.CarriedBy(1)?.item == item && !h.pieces.Contains(small), "first what stands on it: " + item);
                r.rig.life.Freight.PutDown(r.rig.life.Player(Ann));
            }
            r.rig.Choose(Ann, "own:" + table.id, "Pack it");
            Check(r.rig.life.Freight.CarriedBy(1)?.item == table.item && h.pieces.Contains(clock) && !h.pieces.Contains(table), "then the table");
            r.rig.life.Freight.PutDown(r.rig.life.Player(Ann));
            Check(r.World.MayDecorate(Ann, home) && !r.World.MayDecorate(Bob, home), "only who lives there gets the key to change things");
        }

        private static void Lying()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            HomePiece bed = PutDown(r, Ann, home, "f_bed");
            HomePiece stool = PutDown(r, Ann, home, "f_bar_stool");
            HomeSeats.Set(home, r.World.Look(home).pieces);
            bool there = SeatRegistry.TryGet(HomeSeats.Number(bed.id, 0), out SeatInfo left) & SeatRegistry.TryGet(HomeSeats.Number(bed.id, 1), out SeatInfo right);
            Vector3 floor = HousingWorld.PlaceOf(bed);
            Check(there && left.lies && right.lies && left.position.y - floor.y > 0.4f && (left.position - right.position).magnitude > 0.5f, "two people lie in a bed");
            Check(HomeBook.At(left.standSpot) == home && left.standSpot.y - floor.y < 0.2f, "and get out on the floor beside it");
            Check(SeatRegistry.TryGet(HomeSeats.Number(stool.id, 0), out SeatInfo high) && !high.lies && high.position.y - floor.y > 0.2f, "a bar stool is high");
            HomeSeats.Clear();
        }

        /// <summary>The store loads what somebody buys into the vehicle that they parked outside; the harbour does not.</summary>
        private static void LoadedOutside(Rig r)
        {
            CityGame.Freight.FreightWorld freight = r.rig.life.Freight;
            CityGame.Freight.CargoSpace van = new CityGame.Freight.CargoSpace { vehicle = 77, name = "van", room = 2, open = false, hasKey = true };
            bool there = false;
            Vector3 asked = Vector3.zero;
            freight.VehicleHealth = id => 100f;
            freight.ParkedNear = (p, door) =>
            {
                asked = door;
                return there && p.client == Bob ? van : (CityGame.Freight.CargoSpace?)null;
            };
            long bob = r.Bank(Bob);
            Check(r.rig.Read(Bob, "furniturestore:f_lamp").Contains("outside: OFF") && !r.rig.Read(Bob, "furniturestore:f_lamp").Contains("straight into"), "the store asks first");
            r.rig.Choose(Bob, "furniturestore", "Load what I buy");
            Check(r.rig.Read(Bob, "furniturestore:f_lamp").Contains("outside: ON") && r.rig.Read(Bob, "furniturestore:f_lamp").Contains("No vehicle of yours") && !r.rig.Read(Bob, "furniturestore:f_lamp").Contains("straight into"), "it says when there is no vehicle");
            there = true;
            string answer = r.rig.Choose(Bob, "furniturestore:f_lamp", "Buy it, straight into van");
            long price = bob - r.Bank(Bob);
            Check(freight.InVehicle(77) == 1 && freight.CarriedBy(2) == null && price == r.World.StorePrice(FurnitureBook.Of("f_lamp")) && freight.CountOf(2) == 2, "one lamp is paid and in the van: " + answer);
            r.rig.Choose(Bob, "furniturestore:f_lamp", "Buy it, straight into van");
            Check(freight.InVehicle(77) == 2 && r.rig.Read(Bob, "furniturestore:f_lamp").Contains("Full: van (2 of 2"), "until it is full");
            bob = r.Bank(Bob);
            Check(r.rig.Choose(Bob, "furniturestore:f_lamp", "Buy it, straight into").StartsWith("no row", StringComparison.Ordinal) && r.Bank(Bob) == bob, "then not one more");
            van.room = 3;
            MenuPage page = r.rig.life.Open(Bob, "furniturestore:f_lamp", out _);
            MenuRow row = page.rows.Find(o => o.text.Contains("straight into"));
            there = false;
            r.rig.life.Choose(Bob, page.key, page.serial, row.act, string.Empty, out answer);
            Check(answer.Contains("No vehicle") && r.Bank(Bob) == bob && freight.InVehicle(77) == 2, "a van that just drove off costs nothing: " + answer);
            there = true;
            r.rig.desk = DeskKind.Wholesale;
            Check(!r.rig.Read(Bob, "harbourhome:f_stool").Contains("straight into"), "the harbour does not load");
            r.rig.desk = DeskKind.FurnitureStore;
            Check((asked - CityGame.World.Island.CityPlaces.Named(CityGame.World.Island.CityPlaces.FurnitureStore).World(Vector3.zero)).magnitude < 20f, "it looks at the door of the store");
        }

        private static void StoreOfTheTown()
        {
            Rig r = Make(1000000);
            LifeWorld life = r.rig.life;
            Check(r.rig.Read(Bob, "furniturestore").StartsWith("(closed)", StringComparison.Ordinal), "the store is only open at its counter");
            r.rig.desk = DeskKind.FurnitureStore;
            string wrong = string.Empty;
            foreach (FurnitureDesign d in FurnitureBook.All)
            {
                long store = r.World.StorePrice(d);
                long company = life.Companies.WholesalePrice(d.id);
                long town = life.Companies.MarketPrice(d.id);
                long makes = d.wood * life.Companies.WholesalePrice("wood") + d.metal * life.Companies.WholesalePrice("metal");
                bool ok = !FurnitureBook.Made(d) || store > 0 && company < town && makes < town * 0.76f && town < store && r.World.HarbourPrice(d) < store && life.Freight.HarbourPrice(d.id) < company && Array.IndexOf(FurnitureBook.Groups, d.group) >= 0;
                wrong += ok ? string.Empty : " " + d.id;
            }
            Check(wrong.Length == 0, "the store has everything and is the dearest, a furniture shop can always be cheaper:" + wrong);
            r.rig.Choose(Bob, "furniturestore", "Bathroom");
            string list = r.rig.Read(Bob, "furniturestore");
            Check(list.Contains("Bathtub") && !list.Contains("Jukebox") && list.Contains("Other furniture"), "things are found by room");
            long bob = r.Bank(Bob);
            string answer = r.rig.Choose(Bob, "furniturestore:f_toilet", "Take the crate along");
            Check(r.Bank(Bob) == bob - 12400 && life.Freight.CarriedBy(2)?.item == "f_toilet", "Bob buys a toilet: " + answer);
            life.Freight.PutDown(life.Player(Bob));
            LoadedOutside(r);
            Check(!ShopFloor.CanRent(CityGame.World.Island.CityPlaces.NumberOf(CityGame.World.Island.CityPlaces.Named(CityGame.World.Island.CityPlaces.FurnitureStore))), "nobody rents the store");
        }

        private static void ImportedPieces()
        {
            Rig r = Workshop(out Company c);
            CompanyWorld all = r.rig.life.Companies;
            r.rig.desk = DeskKind.Wholesale;
            string page = "importpieces:" + c.id + ".a";
            r.rig.Choose(Ann, page, "Televisions");
            long had = r.wallet.GetBank(c.Account);
            all.PutIn(r.rig.life.Player(Ann), c, 200000);
            had = r.wallet.GetBank(c.Account);
            string answer = r.rig.Choose(Ann, page, "Television:");
            Check(had - r.wallet.GetBank(c.Account) == 2 * 15840 && CityGame.Freight.EditorTools.LooseCrates.Of(r.rig, c, "f_tv") == 2, "a furniture company brings in two televisions: " + answer);
            Check(!r.rig.Read(Ann, "wholesale:" + c.id).Contains("Bar with"), "the normal list stays short");
            Check(r.rig.Read(Bob, page).Contains("only brings finished furniture"), "nobody else");
            Check(all.BuyCrate(r.rig.life.Player(Ann), c, "f_tv.3", false).Contains("not sold here"), "and never with stars");
        }
    }
}
