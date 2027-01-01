using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Life;

namespace CityGame.Housing
{
    /// <summary>
    /// Cameras and what televisions show: "tv:12" is the page of a television, "cam:12" that of a camera. A television has the number of the camera that it
    /// shows in <see cref="HomePiece.link"/>, and both have to be in the same home or building. Nothing of the picture passes the server: every computer
    /// draws it itself, and nothing is kept.
    /// </summary>
    public sealed partial class HousingWorld
    {
        private void AddCameraMenus()
        {
            life.AddMenu("tv", (p, a) => WhyNoScreen(p, a, "screen"), ScreenPage, ScreenAct);
            life.AddMenu("cam", (p, a) => WhyNoScreen(p, a, "camera"), CameraPage, CameraAct);
        }

        private string WhyNoScreen(LifePlayer player, string arg, string kind)
        {
            HomePiece p = PieceIn(player, arg);
            return MayMove(player, p) ?? (FurnitureBook.Of(p.item).kind != kind || p.state != PieceState.Placed ? "Put it down first." : null);
        }

        /// <summary>Everything of a kind that is put down in a room, in the order in which it came.</summary>
        private static List<HomePiece> PlacedOf(Home h, string kind)
        {
            List<HomePiece> list = h.pieces.FindAll(p => p.state == PieceState.Placed && FurnitureBook.Of(p.item).kind == kind);
            list.Sort((a, b) => a.id.CompareTo(b.id));
            return list;
        }

        private static string CameraName(Home h, List<HomePiece> cameras, int i)
        {
            return "Camera " + (i + 1) + " (" + WhereIn(h, cameras[i]) + (cameras[i].on ? ")" : ", switched off)");
        }

        private string WhyNoCamera(Home h, HomePiece p, FurnitureDesign d)
        {
            return d.kind == "camera" && p.state != PieceState.Placed && PlacedOf(h, "camera").Count >= Trade.most_cameras ? "At most " + Trade.most_cameras + " cameras can hang here." : null;
        }

        private static void CameraRows(HomePiece p, FurnitureDesign d, MenuPage page)
        {
            if (d.kind == "screen")
            {
                page.Button("What it shows", "go tv:" + p.id);
            }
            else if (d.kind == "camera")
            {
                page.Button("Which televisions show it", "go cam:" + p.id);
            }
        }

        private MenuPage ScreenPage(LifePlayer player, string arg)
        {
            HomePiece p = PieceIn(player, arg);
            Home h = HomeAt(p.number);
            List<HomePiece> cameras = PlacedOf(h, "camera");
            int now = cameras.FindIndex(c => c.id == p.link);
            MenuPage page = new MenuPage { title = FurnitureBook.NameOf(p.item), text = "It shows: " + (now >= 0 ? CameraName(h, cameras, now) : "the channel of the town") + "." + (p.on ? string.Empty : " It is switched off now.") };
            if (now >= 0)
            {
                page.Button("The channel of the town", "show 0");
            }
            for (int i = 0; i < cameras.Count; i++)
            {
                if (i != now)
                {
                    page.Button(CameraName(h, cameras, i), "show " + cameras[i].id);
                }
            }
            if (cameras.Count == 0)
            {
                page.Line("Hang up a camera here, and the television can show what it sees. Cameras are sold where furniture is sold.");
            }
            return page.Button("Back", "go own:" + p.id);
        }

        private string ScreenAct(LifePlayer player, string arg, string act, string typed)
        {
            long camera = NumberAfter(act, "show");
            return camera < 0 ? Go(act) : Link(PieceIn(player, arg), camera);
        }

        private MenuPage CameraPage(LifePlayer player, string arg)
        {
            HomePiece p = PieceIn(player, arg);
            Home h = HomeAt(p.number);
            List<HomePiece> screens = PlacedOf(h, "screen");
            MenuPage page = new MenuPage
            {
                title = FurnitureBook.NameOf(p.item), text = (p.on ? "It is on." : "It is switched off.") + " Its red light shines while a television shows it. Only pictures, no sound, and nothing is recorded."
            };
            for (int i = 0; i < screens.Count; i++)
            {
                string name = FurnitureBook.NameOf(screens[i].item).ToLowerInvariant() + " (" + WhereIn(h, screens[i]) + ")";
                page.Button(screens[i].link == p.id ? "Stop showing it on the " + name : "Show it on the " + name, "on " + screens[i].id);
            }
            if (screens.Count == 0)
            {
                page.Line("There is no television here yet.");
            }
            return page.Button("Back", "go own:" + p.id);
        }

        private string CameraAct(LifePlayer player, string arg, string act, string typed)
        {
            long id = NumberAfter(act, "on");
            if (id < 0)
            {
                return Go(act);
            }
            HomePiece camera = PieceIn(player, arg);
            HomePiece screen = Piece(id);
            return screen == null || screen.number != camera.number ? "That television is not here." : Link(screen, screen.link == camera.id ? 0 : camera.id);
        }

        /// <summary>A television shows a camera of the same home from now on, or the channel of the town (0).</summary>
        private string Link(HomePiece screen, long camera)
        {
            HomePiece c = camera != 0 ? Piece(camera) : null;
            if (FurnitureBook.Of(screen.item).kind != "screen" || screen.state != PieceState.Placed || camera != 0 && (c == null || c.number != screen.number || c.state != PieceState.Placed || FurnitureBook.Of(c.item).kind != "camera"))
            {
                return "That is not possible.";
            }
            screen.link = camera;
            LifeChange change = new LifeChange();
            Write(change, screen);
            life.Store(change);
            PiecesChanged?.Invoke(screen.number);
            return camera == 0 ? "It shows the channel of the town." : screen.on ? null : "Switch the television on to see it.";
        }

        /// <summary>A television or a camera leaves the room: what was linked forgets it.</summary>
        private void Unlink(HomePiece p, LifeChange change)
        {
            p.link = 0;
            if (p.number < World.Interiors.HomeBook.First || FurnitureBook.Of(p.item).kind != "camera")
            {
                return;
            }
            foreach (HomePiece o in HomeAt(p.number).pieces)
            {
                if (o.link == p.id)
                {
                    o.link = 0;
                    Write(change, o);
                }
            }
        }

        /// <summary>Which cameras somebody can be watching now: on, and shown by a television that is on. Done on every computer from what it knows.</summary>
        public static void MarkLive(List<HomePiece> pieces)
        {
            for (int i = 0; i < pieces.Count; i++)
            {
                HomePiece c = pieces[i];
                c.live = false;
                for (int s = 0; c.on && !c.live && s < pieces.Count; s++)
                {
                    c.live = pieces[s].link == c.id && pieces[s].on && FurnitureBook.Of(c.item).kind == "camera";
                }
            }
        }
    }
}
