using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Freight;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing
{
    public enum BuildKind : byte
    {
        Moved,
        Placed,
        Packed,
        Painted
    }

    /// <summary>One thing that somebody did in build mode, with how it was before.</summary>
    public struct BuildStep
    {
        public BuildKind kind;
        public bool fitting;
        public long id;
        public float x;
        public float y;
        public float z;
        public int turn;
        public int colour;
        public int cloth;

        /// <summary>The crate that it came out of or went into.</summary>
        public long crate;
    }

    /// <summary>
    /// Build mode: somebody changes their own home, or the room of a company that they run. The server remembers who does that, so that nobody uses a closet
    /// or a kitchen at the same time, and what they did, for undo. It ends by itself when they go out or may not do it any more.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private const int MostSteps = 40;

        /// <summary>Pages of things in a room: not while somebody builds.</summary>
        private static readonly HashSet<string> Used = new HashSet<string>(StringComparer.Ordinal)
        {
            "piece", "own", "tv", "cam", "homecook", "homebath", "safe", "break", "table", "till", "scan", "fitroom", "ownmade", "shelf", "place", "recipes", "station", "lab"
        };

        private readonly Dictionary<long, List<BuildStep>> steps = new Dictionary<long, List<BuildStep>>();
        private bool undoing;

        /// <summary>Somebody starts to build in the home or room with this number, or stops (0).</summary>
        public event Action<ulong, int> BuildChanged;

        /// <summary>What somebody who builds carries: a piece of furniture (with a number below zero), a fitting, or neither.</summary>
        public event Action<ulong, HomePiece, long, FittingKind> HeldChanged;

        public static bool IsUse(string menu)
        {
            return Used.Contains(menu);
        }

        /// <summary>Starts or stops build mode. Null when it worked.</summary>
        public string Build(ulong client, bool on)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return null;
            }
            if (!on)
            {
                StopBuilding(player);
                return null;
            }
            Vector3? at = life.Where(client);
            int number = at.HasValue ? HomeBook.PlaceAt(at.Value) : 0;
            string no = number < HomeBook.First ? "You can build in your own home or your own company." : MayFurnish(player, number.ToString());
            if (no != null)
            {
                return no;
            }
            player.building = number;
            steps.Remove(player.owner);
            BuildChanged?.Invoke(client, number);
            ShowHeld(player);
            return null;
        }

        private void StopBuilding(LifePlayer player)
        {
            if (player.building != 0)
            {
                player.building = 0;
                steps.Remove(player.owner);
                BuildChanged?.Invoke(player.client, 0);
            }
        }

        /// <summary>Every second: who went out, was caught or does not live there any more is not building.</summary>
        private void BuildSecond()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].building != 0 && MayFurnish(life.Players[i], life.Players[i].building.ToString()) != null)
                {
                    StopBuilding(life.Players[i]);
                }
            }
        }

        /// <summary>Tells who builds what they carry now: their screen shows where it would stand.</summary>
        internal void ShowHeld(LifePlayer player)
        {
            if (player.building == 0)
            {
                return;
            }
            Crate c = life.Freight.CarriedBy(player.owner);
            HomePiece shown = null;
            if (c != null && Carried(player, out _, out _) == null)
            {
                HomePiece was = Piece(c.piece);
                shown = new HomePiece { id = -c.id, number = player.building, owner = player.owner, item = c.item, colour = was?.colour ?? 0, cloth = was?.cloth ?? 0, picture = was?.picture ?? 0 };
            }
            bool fits = FittingItem.Is(c?.item, out FittingKind kind) && HomeBook.IsWork(player.building);
            HeldChanged?.Invoke(player.client, shown, fits ? -c.id : 0, kind);
        }

        // ---------------------------------------------------------------- undo

        /// <summary>Somebody who builds did something: it can be undone.</summary>
        internal void Did(LifePlayer player, BuildStep step)
        {
            if (player.building == 0 || undoing)
            {
                return;
            }
            if (!steps.TryGetValue(player.owner, out List<BuildStep> list))
            {
                steps.Add(player.owner, list = new List<BuildStep>());
            }
            list.Add(step);
            if (list.Count > MostSteps)
            {
                list.RemoveAt(0);
            }
        }

        /// <summary>The last thing that somebody did in build mode back to how it was, with the same rules as doing it.</summary>
        public string Undo(ulong client)
        {
            LifePlayer player = life.Player(client);
            if (player == null || player.building == 0 || !steps.TryGetValue(player.owner, out List<BuildStep> list) || list.Count == 0)
            {
                return "There is nothing to undo.";
            }
            int last = list.Count - 1;
            BuildStep s = list[last];
            if (s.kind != BuildKind.Packed && (s.fitting ? life.Companies.FittingStands(s.id) : Piece(s.id)?.state == PieceState.Placed) == false)
            {
                list.RemoveAt(last);
                return "That is not here any more.";
            }
            undoing = true;
            string no;
            try
            {
                no = Undo(player, s, list);
            }
            finally
            {
                undoing = false;
            }
            if (no == null)
            {
                list.RemoveAt(last);
            }
            return no != null ? "Undo: " + no : null;
        }

        private string Undo(LifePlayer player, BuildStep s, List<BuildStep> list)
        {
            switch (s.kind)
            {
                case BuildKind.Moved: return s.fitting ? life.Companies.Place(player.client, s.id, s.x, s.z, s.turn) : Place(player.client, s.id, s.x, s.y, s.z, s.turn);
                case BuildKind.Painted: return Paint(player, Piece(s.id), s.colour, s.cloth, false);
                case BuildKind.Placed:
                {
                    string no = s.fitting ? life.Companies.PickUp(player.client, s.id) : PackIn(player, Piece(s.id));
                    Crate now = no == null ? life.Freight.CarriedBy(player.owner) : null;
                    for (int i = 0; now != null && i < list.Count; i++)
                    {
                        // Something that was packed before this: it is in another crate now.
                        BuildStep o = list[i];
                        o.crate = o.kind == BuildKind.Packed && o.crate == s.crate ? now.id : o.crate;
                        list[i] = o;
                    }
                    return no;
                }
                default:
                {
                    Crate c = life.Freight.CarriedBy(player.owner);
                    if (c == null || c.id != s.crate)
                    {
                        return life.Freight.Find(s.crate) == null ? "that crate is gone." : "take the crate in your arms first.";
                    }
                    string no = s.fitting ? life.Companies.Place(player.client, -c.id, s.x, s.z, s.turn) : Place(player.client, -c.id, s.x, s.y, s.z, s.turn);
                    long now = no == null ? s.fitting ? life.Companies.LastFitting : lastPlaced : 0;
                    for (int i = 0; now != 0 && i < list.Count; i++)
                    {
                        BuildStep o = list[i];
                        o.id = o.id == s.id && o.fitting == s.fitting ? now : o.id;
                        list[i] = o;
                    }
                    return no;
                }
            }
        }

        /// <summary>The number of the piece that came out of a crate last.</summary>
        private long lastPlaced;

        // ---------------------------------------------------------------- back into a crate

        /// <summary>A piece goes in a crate, in the arms of who packs it. It keeps its colours and what is in it. Null when it was done.</summary>
        public string PackIn(ulong client, long id)
        {
            LifePlayer player = life.Player(client);
            return player == null ? null : PackIn(player, Piece(id));
        }

        private string PackIn(LifePlayer player, HomePiece p)
        {
            string no = MayMove(player, p) ?? (p.state != PieceState.Placed ? "It is packed already." : HomeSeats.InUse(p) ? "Somebody sits on it." : p.only != 0 && p.only != player.owner ? "This is the private closet of " + life.NameOf(p.only) + "."
                : OnTopOf(p).Count > 0 ? "Take away what stands on it first." : life.Freight.WhyNoBox(player));
            if (no != null)
            {
                return no;
            }
            BuildStep step = StepOf(p, BuildKind.Packed);
            LifeChange change = new LifeChange();
            life.Freight.GiveBox(player, p.item, 1, 0, change, Pack(p, change), p.owner);
            life.Store(change);
            step.crate = life.Freight.CarriedBy(player.owner).id;
            Did(player, step);
            TellRooms();
            return null;
        }

        private static BuildStep StepOf(HomePiece p, BuildKind kind)
        {
            return new BuildStep { kind = kind, id = p.id, x = p.x, y = p.y, z = p.z, turn = p.turn, colour = p.colour, cloth = p.cloth };
        }

        // ---------------------------------------------------------------- colours

        /// <summary>Another colour and material. Back to how it was made is free, and so is undo. Null when it was done.</summary>
        private string Paint(LifePlayer player, HomePiece p, int colour, int cloth, bool pays)
        {
            long cents = !pays ? 0 : (colour != p.colour && colour != 0 ? Trade.paint_cents : 0) + (cloth != p.cloth && cloth != 0 ? Trade.material_cents : 0);
            LifeChange change = new LifeChange();
            string no = cents > 0 ? life.Companies.PlayerPays(player, cents, player.payCash, WalletAccounts.External, (colour != p.colour ? "Paint for a " : "New material for a ") + FurnitureBook.NameOf(p.item).ToLowerInvariant(), change, out _) : null;
            if (no != null)
            {
                return no;
            }
            Did(player, StepOf(p, BuildKind.Painted));
            p.colour = colour;
            p.cloth = cloth;
            Write(change, p);
            life.Store(change);
            PiecesChanged?.Invoke(p.number);
            return null;
        }

        /// <summary>The colour and the material of one piece on another one, as far as that can have them.</summary>
        public string PaintLike(ulong client, long from, long to)
        {
            LifePlayer player = life.Player(client);
            HomePiece a = Piece(from);
            HomePiece p = Piece(to);
            string no = player == null ? "Not now." : MayMove(player, p) ?? (a == null || a.number != p.number || a.state != PieceState.Placed || p.state != PieceState.Placed ? "That is not here any more." : null);
            if (no != null)
            {
                return no;
            }
            FurnitureDesign d = FurnitureBook.Of(p.item);
            int star = FurnitureBook.StarOf(p.item);
            int colour = FurnitureLooks.Changes(d, star, false) ? a.colour : p.colour;
            int cloth = FurnitureLooks.Changes(d, star, true) ? a.cloth : p.cloth;
            if (colour == p.colour && cloth == p.cloth)
            {
                return FurnitureLooks.Changes(d, star, false) || FurnitureLooks.Changes(d, star, true) ? "It looks like that already." : "That cannot be changed on this one.";
            }
            return Paint(player, p, colour, cloth, true);
        }
    }
}
