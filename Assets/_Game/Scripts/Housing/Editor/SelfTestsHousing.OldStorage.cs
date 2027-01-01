using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing.EditorTools
{
    /// <summary>What was in the storage of the town before there were real crates.</summary>
    public static partial class SelfTestsHousing
    {
        private static void OldStorage()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Bob, home, "Rent this home");
            LifeChange old = new LifeChange();
            void Row(long id, int number, long owner, string item, PieceState state, int colour = 0, System.DateTime? due = null)
            {
                old.Write(HousingTables.Pieces, id, number, owner, item, 0.0, 0.0, 0, (int)state, 0L, due, 0.0, colour, 0, 0L, 0L, true, 0L);
            }
            // Ann has only a starter apartment; Bob has a home.
            Row(501, 0, 1, "f_wardrobe", PieceState.Boxed);
            old.Write(HousingTables.Things, 501L, 0, "apple", 5, 0);
            old.Write(HousingTables.Things, 501L, 2, "water", 2, 0);
            Row(502, 0, 1, "f_chair", PieceState.Boxed);
            Row(503, 0, 1, "f_chair", PieceState.Boxed, 0x123456);
            Row(504, 0, 1, FurnitureBook.MovingBox, PieceState.Boxed);
            Row(505, 0, 2, "f_bed", PieceState.Boxed);
            Row(506, home, 2, "f_lamp", PieceState.Boxed);
            Row(507, home, 2, "f_table", PieceState.Coming, 0, r.rig.now.AddMinutes(20));
            Row(508, home, 2, "f_stool", PieceState.Placed);
            Row(509, 0, 3, FurnitureBook.MovingBox, PieceState.Boxed);
            old.Write(HousingTables.Things, 509L, 1, "apple", 7, 0);
            old.Delete(LifeTables.TownRules, FreightWorld.OnceName);
            r.rig.life.Store(old);
            Rig next = Make(0, new StoreReplay(r.rig).data, r);
            next.rig.now = r.rig.now;
            next.rig.Pass(1f);
            FreightWorld freight = next.rig.life.Freight;
            Check(freight.CountOf(1) == 3 && freight.CountOf(2) == 2 && freight.CountOf(3) == 1, "every piece is in one crate of its owner, and an empty box in none: " + freight.CountOf(1) + ", " + freight.CountOf(2) + ", " + freight.CountOf(3));
            Crate closet = Only(next, 1, "f_wardrobe");
            Check(closet != null && closet.piece == 501 && next.World.Piece(501).things[0].amount == 5 && next.World.Piece(501).things[2].item == "water", "a closet keeps what is in it");
            bool coloured = false;
            int chairs = 0;
            foreach (Crate c in freight.Crates)
            {
                chairs += c.item == "f_chair" ? 1 : 0;
                coloured |= c.item == "f_chair" && c.piece == 503 && next.World.Piece(503).colour == 0x123456;
                Check(c.Outside && (c.at - freight.DoorOf(FreightWorld.OwnerOf(c)).Place).magnitude < 15f, FurnitureBook.NameOf(c.item) + " stands at the front door");
            }
            Check(chairs == 2 && coloured && next.World.Piece(502) == null, "a chair with a colour keeps it");
            Home h = next.World.Look(home);
            Check(h.pieces.Count == 2 && h.pieces.Exists(p => p.item == "f_stool" && p.state == PieceState.Placed) && h.pieces.Exists(p => p.state == PieceState.Coming), "what stands in a home stays, and a delivery is still on its way");
            StoreReplay stored = new StoreReplay(r.rig, next.rig);
            Check(Things(stored, "apple") == 12 && Things(stored, "water") == 2, "nothing in them is lost or doubled");

            Rig again = Make(0, stored.data, r);
            again.rig.now = r.rig.now.AddMinutes(30);
            again.rig.Pass(7f);
            Check(again.rig.life.Freight.CountOf(1) == 3 && again.rig.life.Freight.CountOf(2) == 3 && again.rig.life.Freight.CountOf(3) == 1 && Only(again, 2, "f_table") != null, "a second start makes no new ones; the delivery came");
        }

        private static int Things(StoreReplay stored, string item)
        {
            int n = 0;
            foreach (LifeRow row in new List<LifeRow>(stored.Rows(HousingTables.Things)))
            {
                n += row.Text(2) == item ? row.Int(3) : 0;
            }
            return n;
        }
    }
}
