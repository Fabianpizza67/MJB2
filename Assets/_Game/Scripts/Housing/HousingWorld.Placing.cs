using System;
using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    /// <summary>Putting furniture down, moving it and packing it in, and the music player.</summary>
    public sealed partial class HousingWorld
    {
        /// <summary>The music a player can have, in the order of the numbers from 1.</summary>
        private static readonly string[] Tunes = { "Slow jazz", "Light pop" };

        /// <summary>Somebody wants to put a piece somewhere: their screen shows where it would stand.</summary>
        public event Action<ulong, HomePiece> PlacingWanted;

        private void AddLivingMenus()
        {
            life.AddMenu("furnish", MayFurnish, (p, a) => FurnishPage(p, Room(NumberIn(a))), (p, a, act, t) => FurnishAct(p, Room(NumberIn(a)), act));
            AddPaintMenu();
            AddCameraMenus();
            AddKitchenMenus();
            AddBreakMenu();
            AddBoxMenus();
            ConnectPictures();
        }

        private string MayFurnish(LifePlayer player, string arg)
        {
            Home h = Room(NumberIn(arg));
            return h == null || !h.Lives(player.owner) ? HomeBook.IsWork(NumberIn(arg)) ? "That is not your company." : "You do not live there." : !IsInside(player, h.number) ? "Go inside first." : life.Blocked(player.client);
        }

        /// <summary>This player can move the furniture of that home.</summary>
        public bool MayDecorate(ulong client, int number)
        {
            LifePlayer player = life.Player(client);
            Home h = player != null ? Room(number) : null;
            return h != null && h.Lives(player.owner);
        }

        private MenuPage FurnishPage(LifePlayer player, Home h)
        {
            MenuPage page = new MenuPage { title = "Furniture at " + h.Address };
            int most = MostPieces(h);
            bool work = HomeBook.IsWork(h.number);
            page.text = h.pieces.Count + " of at most " + most + " pieces. Furniture is sold by furniture companies, in the Meubelhal and at the harbour." + (work ? " What you bring stays yours." : string.Empty);
            int stored = work ? StoredBy(player.owner).Count : 0;
            if (stored > 0)
            {
                page.Button("Bring your " + stored + " things from the storage of the town here" + (PersonOf(player.owner).storeOwed ? ", " + Economy.Money.Format(Rules.storage_fee_cents) : string.Empty), "fetch");
            }
            if (CanUnpack(player) == null)
            {
                page.Button("Unpack the " + FurnitureBook.NameOf(life.Freight.CarriedBy(player.owner).item).ToLowerInvariant() + " that you carry", "unpack");
            }
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < h.pieces.Count; i++)
                {
                    HomePiece p = h.pieces[i];
                    if (p.state == PieceState.Placed != (pass == 1) || p.state == PieceState.Coming)
                    {
                        continue;
                    }
                    string name = FurnitureBook.NameOf(p.item) + (p.owner != player.owner ? ", of " + life.NameOf(p.owner) : string.Empty);
                    page.Item((pass == 0 ? "Put down: " : "Move or pack: ") + name + (pass == 1 ? " (" + WhereIn(h, p) + ")" : string.Empty), "go own:" + p.id, Items.Find(p.item));
                }
            }
            foreach (HomePiece p in h.pieces)
            {
                if (p.state == PieceState.Coming && p.due.HasValue)
                {
                    page.Line("On its way: " + FurnitureBook.NameOf(p.item) + ", about " + DutchTime.FromUtc(p.due.Value).ToString("H:mm") + ".");
                }
            }
            return page.Button("Back", work ? "go co:" + h.company.id : "go homemine:" + h.number);
        }

        private static string WhereIn(Home h, HomePiece p)
        {
            Vector3 middle = h.Spot.inside.center;
            return (p.z > middle.z ? "front" : "back") + (p.x < middle.x ? " left" : " right");
        }

        private string FurnishAct(LifePlayer player, Home h, string act)
        {
            return act == "unpack" ? Unpack(player) : act == "fetch" && HomeBook.IsWork(h.number) ? Fetch(player, h.number) : Go(act);
        }

        // ---------------------------------------------------------------- one piece: "own:<id>"

        private string MayMove(LifePlayer player, HomePiece p)
        {
            return p == null || p.number < HomeBook.First || p.state == PieceState.Coming ? "That is not here any more." : MayFurnish(player, p.number.ToString());
        }

        private MenuPage OwnPage(LifePlayer player, HomePiece p)
        {
            FurnitureDesign d = FurnitureBook.Of(p.item);
            MenuPage page = new MenuPage { title = FurnitureBook.NameOf(p.item), text = Mathf.RoundToInt(d.width * 100f) + " by " + Mathf.RoundToInt(d.depth * 100f) + " centimetres." };
            page.Button(p.state == PieceState.Placed ? "Put it somewhere else" : "Put it down", "place");
            if (p.state == PieceState.Placed)
            {
                page.Button("Pack it in its box", "pack");
                CameraRows(p, d, page);
                PaintRows(p, d, page);
                if (ShowsPicture(p))
                {
                    page.Button(p.picture == 0 ? "Put one of your pictures on it" : "Another picture on it", "go piecepicture:" + p.id);
                }
            }
            BoxRows(player, p, page);
            return page.Button("Back", "go furnish:" + p.number);
        }

        private string OwnAct(LifePlayer player, HomePiece p, string act)
        {
            switch (act)
            {
                case "place":
                    life.GoTo(string.Empty);
                    PlacingWanted?.Invoke(player.client, p);
                    return WhereText(FurnitureBook.Of(p.item));
                case "pack": return PackIn(player, p);
                default: return BoxAct(player, p, act) ?? Go(act);
            }
        }

        private string PackIn(LifePlayer player, HomePiece p)
        {
            string no = MayMove(player, p) ?? (p.state != PieceState.Placed ? "It is packed already." : HomeSeats.InUse(p) ? "Somebody sits on it." : p.only != 0 && p.only != player.owner ? "This is the private closet of " + life.NameOf(p.only) + "." : null);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            int more = TakeOff(p, change);
            p.state = PieceState.Boxed;
            p.tune = 0;
            Write(change, p);
            life.Store(change);
            PiecesChanged?.Invoke(p.number);
            life.GoTo("furnish:" + p.number);
            return "It is in its box" + (p.HasThings ? ", with everything that was in it." : ".") + (more > 0 ? " What stood on it is in its own boxes." : string.Empty);
        }

        /// <summary>What stands on a piece goes in its boxes. How many that were.</summary>
        private int TakeOff(HomePiece host, LifeChange change)
        {
            List<HomePiece> on = OnTopOf(host);
            for (int i = 0; i < on.Count; i++)
            {
                on[i].state = PieceState.Boxed;
                on[i].tune = 0;
                Write(change, on[i]);
            }
            return on.Count;
        }

        private List<HomePiece> OnTopOf(HomePiece host)
        {
            List<HomePiece> list = new List<HomePiece>();
            if (host.state == PieceState.Placed && host.number >= HomeBook.First && HomeFloor.LevelsOf(FurnitureBook.Of(host.item)) > 0)
            {
                foreach (HomePiece o in HomeAt(host.number).pieces)
                {
                    if (o != host && HomeFloor.StandsOn(o, host))
                    {
                        list.Add(o);
                    }
                }
            }
            return list;
        }

        /// <summary>For something on the floor.</summary>
        public string Place(ulong client, long id, float x, float z, int turn)
        {
            return Place(client, id, x, 0f, z, turn);
        }

        /// <summary>A player says where a piece goes. Everything is checked again. What stands on it goes along. Null when it was done.</summary>
        public string Place(ulong client, long id, float x, float y, float z, int turn)
        {
            LifePlayer player = life.Player(client);
            HomePiece p = Piece(id);
            if (player == null)
            {
                return null;
            }
            string no = MayMove(player, p);
            if (no != null)
            {
                return no;
            }
            Home h = HomeAt(p.number);
            FurnitureDesign d = FurnitureBook.Of(p.item);
            no = HomeSeats.InUse(p) ? "Somebody sits on it." : WhyNoCamera(h, p, d) ?? HomeFloor.WhyNot(h.Spot, h.pieces, d, x, y, z, turn, p.id) ?? SomebodyAt(h, d, x, y, z, turn);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            List<HomePiece> on = OnTopOf(p);
            FloorBox before = HomeFloor.Foot(d, p.x, p.z, p.turn);
            FloorBox after = HomeFloor.Foot(d, x, z, turn);
            for (int i = 0; i < on.Count; i++)
            {
                Vector2 at = after.From(before.To(new Vector2(on[i].x, on[i].z)));
                on[i].x = HomeFloor.Steps(at.x) * HomeFloor.Step;
                on[i].z = HomeFloor.Steps(at.y) * HomeFloor.Step;
                on[i].y += y - p.y;
                on[i].turn = (on[i].turn + turn - p.turn + 360) % 360;
                Write(change, on[i]);
            }
            p.x = x;
            p.y = y;
            p.z = z;
            p.turn = turn;
            p.state = PieceState.Placed;
            Write(change, p);
            life.Store(change);
            PiecesChanged?.Invoke(p.number);
            return null;
        }

        /// <summary>Nobody gets a closet on top of them.</summary>
        private string SomebodyAt(Home h, FurnitureDesign d, float x, float y, float z, int turn)
        {
            if (d.Flat || d.Small || y > 1.5f || d.OnWall && d.depth < 0.2f)
            {
                return null;
            }
            FloorBox foot = HomeFloor.Foot(d, x, z, turn);
            for (int i = 0; i < life.Players.Count; i++)
            {
                Vector3? at = life.Where(life.Players[i].client);
                if (at.HasValue && HomeBook.PlaceAt(at.Value) == h.number)
                {
                    Vector3 local = h.Spot.building.Local(at.Value);
                    if (foot.Cuts(new FloorBox(local.x, local.z, 0.6f, 0.6f, 0f)))
                    {
                        return "Somebody stands there.";
                    }
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- what is not a closet

        /// <summary>The page of a lamp, a plant or a music player.</summary>
        private MenuPage PlainPage(LifePlayer player, HomePiece p, FurnitureDesign d)
        {
            MenuPage page = new MenuPage { title = FurnitureBook.NameOf(p.item) };
            if (d.kind == "picture")
            {
                PictureRows(player, p, page);
            }
            else if (d.kind == "music")
            {
                page.text = p.tune > 0 ? "You hear: " + Tunes[p.tune - 1] + "." : "It is quiet.";
                for (int i = 0; i < Tunes.Length; i++)
                {
                    if (p.tune != i + 1)
                    {
                        page.Button("Play: " + Tunes[i], "tune " + (i + 1));
                    }
                }
                if (p.tune > 0)
                {
                    page.Button("Stop the music", "tune 0");
                }
            }
            else if (d.Switches)
            {
                page.text = PieceTalk.State(d, p.on);
                page.Button(PieceTalk.Verb(d, p.on), "switch");
            }
            else
            {
                page.text = "It looks nice here.";
            }
            return OwnRow(player, p, page);
        }

        /// <summary>What a player reads before they point at a place.</summary>
        private static string WhereText(FurnitureDesign d)
        {
            return d.OnWall ? "Point at a place on a wall." : d.OnCeiling ? "Point at the ceiling." : d.Small ? "Choose a place on a table, a shelf or the floor." : "Choose a place on the floor.";
        }

        /// <summary>A lamp on or off, curtains open or shut. Everybody who is there can do that.</summary>
        public string Switch(ulong client, long id)
        {
            LifePlayer player = life.Player(client);
            HomePiece p = Piece(id);
            FurnitureDesign d = FurnitureBook.Of(p?.item);
            if (player == null || d == null || !d.Switches || p.state != PieceState.Placed)
            {
                return null;
            }
            string no = life.Blocked(client) ?? (Near(player, p) ? (d.kind == "camera" || d.kind == "mic") && !HomeAt(p.number).Lives(player.owner) ? "That is not yours to switch." : null : "Stand next to it first.");
            if (no != null)
            {
                return no;
            }
            p.on = !p.on;
            LifeChange change = new LifeChange();
            Write(change, p);
            life.Store(change);
            PiecesChanged?.Invoke(p.number);
            return null;
        }

        private MenuPage OwnRow(LifePlayer player, HomePiece p, MenuPage page)
        {
            return p.number >= HomeBook.First && HomeAt(p.number).Lives(player.owner) ? page.Button("Move it or pack it", "go own:" + p.id) : page;
        }

        private string Play(HomePiece p, long tune)
        {
            if (tune < 0 || tune > Tunes.Length || FurnitureBook.Of(p.item).kind != "music")
            {
                return null;
            }
            p.tune = (int)tune;
            PiecesChanged?.Invoke(p.number);
            return null;
        }
    }
}
