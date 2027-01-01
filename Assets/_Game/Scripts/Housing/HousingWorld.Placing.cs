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
            life.AddMenu("furnish", MayFurnish, (p, a) => FurnishPage(p, Look(NumberIn(a))), (p, a, act, t) => FurnishAct(p, Look(NumberIn(a)), act));
            AddKitchenMenus();
            AddBreakMenu();
            AddBoxMenus();
            ConnectPictures();
        }

        private string MayFurnish(LifePlayer player, string arg)
        {
            Home h = Look(NumberIn(arg));
            return h == null || !h.Lives(player.owner) ? "You do not live there." : !IsInside(player, h.number) ? "Go inside first." : life.Blocked(player.client);
        }

        private MenuPage FurnishPage(LifePlayer player, Home h)
        {
            MenuPage page = new MenuPage { title = "Furniture at " + h.Address };
            int most = TypeOf(h).most_pieces;
            page.text = h.pieces.Count + " of at most " + most + " pieces. Furniture is sold by furniture companies and at the harbour.";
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
            return page.Button("Back", "go homemine:" + h.number);
        }

        private static string WhereIn(Home h, HomePiece p)
        {
            Vector3 middle = h.Spot.inside.center;
            return (p.z > middle.z ? "front" : "back") + (p.x < middle.x ? " left" : " right");
        }

        private string FurnishAct(LifePlayer player, Home h, string act)
        {
            return act == "unpack" ? Unpack(player) : Go(act);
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
                    return "Choose a place on the floor.";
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
            p.state = PieceState.Boxed;
            p.tune = 0;
            Write(change, p);
            life.Store(change);
            PiecesChanged?.Invoke(p.number);
            life.GoTo("furnish:" + p.number);
            return "It is in its box" + (p.HasThings ? ", with everything that was in it." : ".");
        }

        /// <summary>A player says where a piece goes. Everything is checked again. Null when it was done.</summary>
        public string Place(ulong client, long id, float x, float z, int turn)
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
            no = HomeSeats.InUse(p) ? "Somebody sits on it." : HomeFloor.WhyNot(h.Spot, h.pieces, d, x, z, turn, p.id) ?? SomebodyAt(h, d, x, z, turn);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            p.x = x;
            p.z = z;
            p.turn = turn;
            p.state = PieceState.Placed;
            Write(change, p);
            life.Store(change);
            PiecesChanged?.Invoke(p.number);
            return null;
        }

        /// <summary>Nobody gets a closet on top of them.</summary>
        private string SomebodyAt(Home h, FurnitureDesign d, float x, float z, int turn)
        {
            FloorBox foot = HomeFloor.Foot(d, x, z, turn);
            for (int i = 0; i < life.Players.Count; i++)
            {
                Vector3? at = life.Where(life.Players[i].client);
                if (at.HasValue && HomeBook.At(at.Value) == h.number)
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
            else
            {
                page.text = d.kind == "lamp" ? "It gives a warm light in the room." : "It looks nice here.";
            }
            return OwnRow(player, p, page);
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
