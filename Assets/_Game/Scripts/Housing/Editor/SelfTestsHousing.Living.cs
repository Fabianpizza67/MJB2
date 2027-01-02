using System.Collections.Generic;
using CityGame.Characters.Seats;
using CityGame.Companies.EditorTools;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    public static partial class SelfTestsHousing
    {
        private static void Living()
        {
            FloorSums();
            EveryHomeFits();
            Placing();
            Decorating();
            Painting();
            Cameras();
            Windows();
            Building();
            Lying();
            Storing();
            Cooking();
            Burgling();
        }

        internal static void GoIn(Rig r, ulong who, int number)
        {
            HomeBook.ArrivalSpot(number, out Vector3 at, out _);
            r.rig.places[who] = at;
        }

        /// <summary>Puts a piece on the first free place, and stands next to it.</summary>
        internal static HomePiece PutDown(Rig r, ulong who, int number, string item)
        {
            HomePiece p = r.World.TestPiece(r.rig.owners[who], number, item, null, r.rig.life);
            Home h = r.World.HomeAt(number);
            GoIn(r, who, number);
            h.Spot.crates = r.rig.life.Freight.StandingIn(h.Spot);
            bool found = HomeFloor.Find(h.Spot, h.pieces, FurnitureBook.Of(item), 0, out float x, out float z);
            h.Spot.crates = null;
            string no = r.World.Place(who, p.id, x, z, 0);
            Check(found && no == null && p.state == PieceState.Placed, item + " is put down in " + number + (no != null ? ": " + no : string.Empty));
            r.rig.places[who] = HousingWorld.PlaceOf(p) + Vector3.right * 0.5f;
            return p;
        }

        private static void FloorSums()
        {
            FloorBox a = new FloorBox(0f, 0f, 2f, 1f, 0f);
            Check(a.Cuts(new FloorBox(1.2f, 0f, 1f, 1f, 0f)) && !a.Cuts(new FloorBox(1.6f, 0f, 1f, 1f, 0f)), "boxes side by side");
            Check(!a.Cuts(new FloorBox(1.45f, 0.95f, 1f, 1f, 45f)) && a.Cuts(new FloorBox(1.2f, 0.5f, 1f, 1f, 45f)), "a turned box");
            Check(new FloorBox(0f, 0f, 2f, 1f, 90f).Cuts(new FloorBox(0f, 0.9f, 0.2f, 0.2f, 0f)) && !new FloorBox(0f, 0f, 2f, 1f, 90f).Cuts(new FloorBox(0.9f, 0f, 0.2f, 0.2f, 0f)), "a quarter turn swaps width and depth");
        }

        /// <summary>In every home there is room for a normal set of furniture, and somebody can still stand inside the front door.</summary>
        private static void EveryHomeFits()
        {
            Rig r = Make(100);
            string[] set = { "f_sofa", "f_bed", "f_wardrobe", "f_table", "f_chair", "f_lamp", "f_fridge" };
            int bad = 0;
            string first = string.Empty;
            HashSet<string> seen = new HashSet<string>();
            foreach (HomeSpot spot in HomeBook.All)
            {
                // Mirrored plans and sizes: every different one once.
                if (!seen.Add(spot.type + "/" + spot.building.kind + "/" + spot.building.width + "/" + spot.building.depth + "/" + spot.building.door + "/" + spot.side + "/" + spot.building.seed % 3))
                {
                    continue;
                }
                HomeLooks.Set(spot.number, new HomeLook(true, 0, 0, 0));
                List<HomePiece> list = new List<HomePiece>();
                for (int i = 0; i < set.Length; i++)
                {
                    FurnitureDesign d = FurnitureBook.Of(set[i]);
                    bool found = false;
                    for (int turn = 0; turn < 180 && !found; turn += 90)
                    {
                        found = HomeFloor.Find(spot, list, d, turn, out float x, out float z);
                        if (found)
                        {
                            list.Add(new HomePiece { id = i + 1, item = set[i], x = x, z = z, turn = turn, state = PieceState.Placed });
                        }
                    }
                }
                HomeBook.ArrivalSpot(spot.number, out Vector3 at, out _);
                Vector3 local = spot.building.Local(at);
                if (list.Count < set.Length || !HomeFloor.Free(spot, list, local.x, local.z))
                {
                    bad++;
                    first = first.Length > 0 ? first : spot.address + " (" + spot.building.kind + ") has " + list.Count;
                }
            }
            Check(bad == 0, seen.Count + " kinds of homes fit a set of furniture; " + bad + " do not" + (bad > 0 ? ", like " + first : string.Empty));
        }

        private static void Placing()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            Take(r, Ann, flat, "Rent this home");
            Home h = r.World.Look(flat);
            HomePiece sofa = PutDown(r, Ann, flat, "f_sofa");
            Check(HomeFloor.WhyNot(h.Spot, h.pieces, FurnitureBook.Of("f_chair"), sofa.x, sofa.z, 0, 0) != null, "not in each other");
            HomePiece chair = r.World.TestPiece(1, flat, "f_chair", null, r.rig.life);
            Check(r.World.Place(Ann, chair.id, sofa.x, sofa.z, 0) != null && chair.state == PieceState.Boxed, "the server says no too");
            Check(r.World.Place(Ann, chair.id, 500f, 0f, 0) != null && r.World.Place(Ann, chair.id, float.NaN, 0f, 0) != null && r.World.Place(Ann, chair.id, 0f, 0f, 7) != null, "nor somewhere strange");
            DoorSpec door = DoorPlan.Flat(flat);
            Check(HomeFloor.WhyNot(h.Spot, h.pieces, FurnitureBook.Of("f_stool"), door.local.x, door.local.z - 0.5f, 0, 0) != null, "the front door stays free");
            HomeFloor.Find(h.Spot, h.pieces, FurnitureBook.Of("f_chair"), 15, out float x, out float z);
            GoIn(r, Bob, flat);
            Check(r.World.Place(Bob, chair.id, x, z, 0) != null, "a guest does not move things");
            r.rig.places[Bob] = h.Spot.building.World(new Vector3(x, 0.05f, z));
            Check(r.World.Place(Ann, chair.id, x, z, 15) == "Somebody stands there.", "not on top of somebody");
            GoIn(r, Bob, flat);
            Check(r.World.Place(Ann, chair.id, x, z, 15) == null, "a small turn is fine");

            HomePieces view = HomePieces.Of(h.pieces);
            List<HomePiece> again = view.Pieces(flat);
            Check(again.Count == 2 && again[1].item == chair.item && Mathf.Abs(again[1].x - chair.x) < 0.001f && Mathf.Abs(again[0].z - sofa.z) < 0.001f && again[1].turn == 15, "clients see the same furniture");
            HomeSeats.Set(flat, h.pieces);
            Check(SeatRegistry.TryGet(HomeSeats.Number(sofa.id, 1), out SeatInfo seat) && (seat.position - HousingWorld.PlaceOf(sofa)).magnitude < 1f && HomeBook.At(seat.standSpot) == flat, "two people can sit on a sofa");
            SeatRegistry.TryGet(HomeSeats.Number(sofa.id, 0), out seat);
            string sits = SeatService.TrySit(Bob, HomeSeats.Number(sofa.id, 0), seat.standSpot);
            string packs = r.World.PackIn(Ann, sofa.id);
            Check(sits == null && packs == "Somebody sits on it.", "nobody packs a sofa with somebody on it: " + sits + " / " + packs);
            SeatService.Free(Bob);
            Check(r.World.PackIn(Ann, sofa.id) == null && r.rig.life.Freight.CarriedBy(1).item == "f_sofa" && HomePieces.Of(h.pieces).ids.Length == 1, "and now it is packed");
            HomeSeats.Clear();
            r.rig.life.Freight.PutDown(r.rig.life.Player(Ann));

            HomePiece music = PutDown(r, Ann, flat, "f_player");
            r.rig.places[Bob] = r.rig.places[Ann];
            r.rig.Choose(Bob, "piece:" + music.id, "Play: Light pop");
            Check(music.tune == 2 && HomePieces.Of(h.pieces).Pieces(flat).Exists(p => p.tune == 2), "a friend chooses the music");
            r.rig.places[Bob] = Vector3.zero;
            Check(r.rig.Read(Bob, "piece:" + music.id).StartsWith("(closed)"), "not from the other side of the city");
        }

        private static void Storing()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            Take(r, Ann, flat, "Rent this home");
            HomePiece closet = PutDown(r, Ann, flat, "f_dresser");
            r.rig.Give(Ann, "water", 5);
            Check(r.rig.Choose(Ann, "piece:" + closet.id, "Put in 5").StartsWith("You put") && r.rig.Count(Ann, "water") == 0 && closet.things[0].amount == 5, "things go in a closet");
            r.rig.places[Bob] = r.rig.places[Ann];
            Check(r.rig.Read(Bob, "piece:" + closet.id).Contains("not yours"), "a guest does not open it");
            r.rig.Choose(Ann, "piece:" + closet.id, "Take 5");
            MenuPage page = r.rig.life.Open(Ann, "piece:" + closet.id, out _);
            Check(r.rig.Count(Ann, "water") == 5 && closet.things[0] == null && page != null, "and out again");
            r.rig.life.Choose(Ann, page.key, page.serial, "take 0 water", string.Empty, out _);
            Check(r.rig.Count(Ann, "water") == 5, "nothing comes out twice");
            HomePiece table = PutDown(r, Ann, flat, "f_coffee_table");
            r.rig.Choose(Ann, "piece:" + table.id, "Put in 5");
            r.rig.places[Bob] = r.rig.places[Ann];
            r.rig.Choose(Bob, "piece:" + table.id, "Take 5");
            Check(r.rig.Count(Bob, "water") == 5 && r.rig.Count(Ann, "water") == 0, "a friend takes a drink from the table");
            HomePiece fridge = PutDown(r, Ann, flat, "f_fridge");
            r.rig.Give(Ann, "sandwich");
            r.rig.Choose(Ann, "piece:" + fridge.id, "Put in 1");
            r.rig.now = r.rig.now.AddHours(72);
            r.rig.Choose(Ann, "piece:" + fridge.id, "Take 1");
            Check(r.rig.Count(Ann, "sandwich") == 1, "food stays good longer in a fridge");
            ItemDef sofa = Items.Find("f_sofa");
            Check(sofa != null && sofa.big && r.rig.life.Items.PackOf(1).Room(sofa) == 0 && Items.WithStars("f_sofa", 3).big, "a sofa does not go in a pocket");
            r.rig.desk = DeskKind.FlatInside;
            r.homes.InsideOf = id => 102;
            FlatRooms.BedSpot(102, out Vector3 bed, out _);
            r.rig.places[Bob] = bed;
            Check(r.rig.Choose(Bob, "piece:box", "Put in 5").StartsWith("You put") && r.World.StarterBox(2).things[0].amount == 5, "a starter apartment has a box for your things");
        }

        private static void Cooking()
        {
            Rig r = Make(100000);
            int flat = First(HomeType.Flat);
            Take(r, Ann, flat, "Rent this home");
            HomePiece fridge = PutDown(r, Ann, flat, "f_fridge");
            r.rig.Give(Ann, "potato.3", 2);
            r.rig.Choose(Ann, "piece:" + fridge.id, "Put in 2");
            r.rig.Give(Ann, "potato.3", 1);
            r.rig.desk = DeskKind.HomeKitchen;
            r.rig.Choose(Ann, "homecook:" + flat, "Fries (2)");
            void Perfect()
            {
                for (int step = 0; step < 2; step++)
                {
                    r.rig.Choose(Ann, "homecook:" + flat, "Start");
                    r.rig.clock += step == 0 ? r.rig.life.config.kitchen.cut_seconds : r.rig.life.config.kitchen.cook_seconds;
                    r.rig.Choose(Ann, "homecook:" + flat, "Now!");
                }
            }
            Perfect();
            Check(r.rig.Count(Ann, "fries.2") == 2 && r.rig.Count(Ann, "fries.3") == 0 && !fridge.HasThings && r.rig.Count(Ann, "potato.3") == 0, "perfect cooking at home with fresh potatoes gives two stars, never three, from the fridge and the pockets");
            r.rig.Give(Ann, "potato", 3);
            Check(!r.rig.Read(Ann, "homecook:" + flat).Contains(")   with fresh ingredients"), "plain ones are not fresh");
            r.rig.Choose(Ann, "homecook:" + flat, "Fries (2)");
            Perfect();
            Check(r.rig.Count(Ann, "fries") == 2 && r.rig.Count(Ann, "fries.2") == 2, "and with plain potatoes one star");
            Check(!r.rig.Read(Ann, "homecook:" + flat).Contains("Apple pie"), "only recipes she knows");
            r.rig.desk = DeskKind.HomeBath;
            r.rig.Choose(Ann, "homebath:" + flat, "Take a shower");
            Check(r.World.NeedsSpeed(1) < 1f && r.World.NeedsSpeed(2) == 1f, "a shower helps for a while");
            r.rig.now = r.rig.now.AddDays(1);
            Check(r.World.NeedsSpeed(1) == 1f, "and then it is over");
        }

        /// <summary>Picks the lock without a mistake. What the last push said.</summary>
        private static string PickLock(Rig r, ulong who, int number, double late = 0d)
        {
            string answer = null;
            for (int i = 0; i < 6 && r.rig.life.Open(who, "break:" + number, out _) != null; i++)
            {
                r.rig.Choose(who, "break:" + number, "Feel");
                r.rig.clock += 3d + late;
                answer = r.rig.Choose(who, "break:" + number, "Push");
                if (answer != "Click!" && answer != "It slips back.")
                {
                    break;
                }
            }
            return answer;
        }

        /// <summary>One number of a safe, this many seconds off the right place.</summary>
        private static string Dial(Rig r, ulong who, long safe, double late)
        {
            r.rig.Choose(who, "safe:" + safe, "Turn");
            MenuPage page = r.rig.life.Open(who, "safe:" + safe, out _);
            r.rig.clock += (page != null ? page.bar * 0.5d : 0d) + late;
            return r.rig.Choose(who, "safe:" + safe, "Stop");
        }

        private static void Burgling()
        {
            Rig r = Make(500000);
            int row = First(HomeType.Row);
            Take(r, Ann, row, "Buy it for");
            HomePiece closet = PutDown(r, Ann, row, "f_wardrobe");
            r.rig.Give(Ann, "water", 5);
            r.rig.Choose(Ann, "piece:" + closet.id, "Put in 5");
            r.rig.Give(Ann, "soda", 5);
            r.rig.Choose(Ann, "piece:" + closet.id, "Put in 5");
            HomePiece safe = PutDown(r, Ann, row, "f_safe");
            r.rig.Give(Ann, "cheese", 3);
            r.rig.Choose(Ann, "piece:" + safe.id, "Put in 3");
            Vector3 door = HousingWorld.Outside(row, out _);
            r.rig.places[Bob] = door;
            r.rig.places[Ann] = Vector3.zero;
            foreach (long owner in new[] { 1L, 2L, 3L })
            {
                r.rig.life.Of(owner).onlineSeconds = owner == 1 ? 0d : 1e6;
            }
            Check(r.rig.Read(Bob, "break:" + row).Contains("are new in the city"), "and new players are left alone");
            r.rig.life.Of(1).onlineSeconds = 1e6;
            Check(PickLock(r, Bob, row, 1.5d).Contains("breaks") && r.homes.WhyShut(Bob, row) != null, "three mistakes and it is over");
            Check(r.rig.Read(Bob, "break:" + row).Contains("shaking"), "not again at once");
            r.rig.now = r.rig.now.AddMinutes(11);
            Check(PickLock(r, Bob, row).StartsWith("The door is open") && r.homes.WhyShut(Bob, row) == null, "the lock gives way while Ann is in the city");
            r.rig.places[Bob] = HousingWorld.PlaceOf(safe) + Vector3.right * 0.5f;
            Check(r.rig.Read(Bob, "piece:" + safe.id).Contains("It is locked"), "a safe is locked, also for a burglar");
            for (int i = 0; i < 2; i++)
            {
                Dial(r, Bob, safe.id, 0.3d);
            }
            Check(r.rig.Read(Bob, "safe:" + safe.id).Contains("blocked"), "two mistakes and its lock is blocked for hours");
            r.rig.life.Crime.SetWait("safe:" + safe.id, 0f, new LifeChange());
            string open = null;
            int numbers = r.rig.life.config.crime.safe_numbers;
            for (int i = 0; i < numbers; i++)
            {
                open = Dial(r, Bob, safe.id, 0.02d);
            }
            Check(open != null && open.Contains("swings open"), "with " + numbers + " numbers in a row right it opens (" + open + ")");
            for (int i = 0; i < 4; i++)
            {
                r.rig.Choose(Bob, "piece:" + safe.id, "Take");
            }
            Check(r.rig.Count(Bob, "cheese") == 2 && safe.things[0].amount == 1, "and only a part of what is in it goes along (" + r.rig.Count(Bob, "cheese") + ")");
            r.rig.places[Bob] = HousingWorld.PlaceOf(closet) + Vector3.right * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                r.rig.Choose(Bob, "piece:" + closet.id, "Take");
            }
            int most = r.rig.life.config.housing.burglary_most_things;
            int left = 0;
            foreach (Companies.StockPlace s in closet.things)
            {
                left += s?.amount ?? 0;
            }
            Check(r.rig.Count(Bob, "water") + r.rig.Count(Bob, "soda") == most && left == 10 - most, "no more than " + most + " things, and they are gone from the closet");
            r.rig.told.Clear();
            r.rig.Pass(r.rig.life.config.housing.burglary_minutes * 60f + 5f, 5f);
            Check(HomeBook.At(r.rig.places[Bob]) == 0 && r.rig.told.Exists(t => t.Contains("There was a burglar")), "then he is outside and she hears it");
            r.rig.places[Bob] = door;
            r.rig.now = r.rig.now.AddHours(8);
            Check(r.rig.Read(Bob, "break:" + row).Contains("before you"), "the home is left alone for a while");

            Check(Take(r, Cor, First(HomeType.Flat), "Rent this home") == null, "Cor rents a flat");
            int flat = First(HomeType.Flat);
            HomePiece his = PutDown(r, Cor, flat, "f_dresser");
            r.rig.Give(Cor, "water", 3);
            r.rig.Choose(Cor, "piece:" + his.id, "Put in 3");
            r.rig.life.Leave(Cor);
            r.rig.places[Bob] = HousingWorld.Outside(flat, out _);
            int weak = 0;
            int days = 400;
            for (int i = 0; i < days; i++)
            {
                weak += r.World.WeakToday(flat, "2027-01-" + i) ? 1 : 0;
            }
            Check(weak > days * 0.05f && weak < days * 0.2f, "while somebody is away it is rarely possible: " + weak + " of " + days + " days");
            for (int i = 0; i < 60 && r.rig.life.Open(Bob, "break:" + flat, out _) == null; i++)
            {
                r.rig.now = r.rig.now.AddHours(24);
            }
            PickLock(r, Bob, flat);
            r.rig.places[Bob] = HousingWorld.PlaceOf(his) + Vector3.right * 0.5f;
            int before = r.rig.Count(Bob, "water");
            r.rig.Choose(Bob, "piece:" + his.id, "Take");
            r.rig.Choose(Bob, "piece:" + his.id, "Take");
            Check(r.rig.Count(Bob, "water") == before + 1, "and then only for one thing");

            StoreReplay replay = new StoreReplay(r.rig);
            Rig back = Make(0, replay.data, r);
            back.rig.life.Of(1).onlineSeconds = back.rig.life.Of(2).onlineSeconds = back.rig.life.Of(3).onlineSeconds = 1e6;
            back.rig.places[Bob] = HousingWorld.Outside(flat, out _);
            Check(back.rig.Read(Bob, "break:" + flat).Contains("before you"), "a restart does not forget a burglary");
            Check(back.World.Piece(closet.id).things[0] != null && back.World.Piece(his.id).things[0].amount == 2 && back.World.Piece(safe.id).things[0].amount == 1, "nor what is in the closets");
        }
    }
}
