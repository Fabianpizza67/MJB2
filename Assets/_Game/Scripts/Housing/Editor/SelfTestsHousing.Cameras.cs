using System.Collections.Generic;
using CityGame.Companies.EditorTools;
using CityGame.Furniture;
using CityGame.Life;
using CityGame.Pictures.Scene;
using CityGame.Settings;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Housing.EditorTools
{
    /// <summary>Cameras, and the televisions that show them.</summary>
    public static partial class SelfTestsHousing
    {
        private static bool Live(Rig r, int home, HomePiece camera)
        {
            List<HomePiece> seen = HomePieces.Of(r.World.HomeAt(home).pieces).Pieces(home);
            HousingWorld.MarkLive(seen);
            HomePiece p = seen.Find(o => o.id == camera.id);
            return p != null && p.live;
        }

        /// <summary>On the floor below something that hangs.</summary>
        private static Vector3 Under(HomePiece p)
        {
            return HousingWorld.PlaceOf(p) + Vector3.down * p.y;
        }

        private static void Cameras()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            Home h = r.World.Look(home);
            HomePiece screen = PutUp(r, Ann, home, "f_tv_wall");
            HomePiece camera = PutUp(r, Ann, home, "f_camera");
            GoIn(r, Ann, home);
            Check(screen.link == 0 && !Live(r, home, camera), "a new camera is not watched by anybody: no red light");
            string answer = r.rig.Choose(Ann, "tv:" + screen.id, "Camera 1");
            Check(screen.link == camera.id && Live(r, home, camera), "the television shows the camera, and its red light shines: " + answer);
            HomePiece seen = HomePieces.Of(h.pieces).Pieces(home).Find(p => p.id == screen.id);
            Check(seen.link == camera.id, "everybody near hears which camera");
            r.rig.places[Ann] = Under(screen);
            r.World.Switch(Ann, screen.id);
            Check(!Live(r, home, camera), "television off: the light goes out");
            r.World.Switch(Ann, screen.id);
            r.rig.places[Bob] = Under(camera);
            Check(r.World.Switch(Bob, camera.id) == "That is not your camera." && camera.on, "a visitor does not switch a camera off");
            r.rig.places[Ann] = Under(camera);
            Check(r.World.Switch(Ann, camera.id) == null && !camera.on && !Live(r, home, camera), "who lives there does, and then it is not live");
            r.World.Switch(Ann, camera.id);
            Check(r.rig.Read(Bob, "tv:" + screen.id).StartsWith("(closed)", System.StringComparison.Ordinal), "a visitor does not choose what it shows");

            // Another home.
            int other = First(HomeType.Detached);
            Take(r, Cor, other, "Rent this home");
            HomePiece far = PutUp(r, Cor, other, "f_camera_dome");
            LifePlayer ann = r.rig.life.Player(Ann);
            GoIn(r, Ann, home);
            MenuPage page = r.rig.life.Open(Ann, "tv:" + screen.id, out _);
            page.rows.Add(new MenuRow { text = "trick", act = "show " + far.id });
            r.rig.life.Choose(Ann, page.key, page.serial, "show " + far.id, string.Empty, out _);
            Check(screen.link == camera.id && ann != null, "a television never shows the home of somebody else");

            r.rig.Choose(Ann, "cam:" + camera.id, "Stop showing");
            Check(screen.link == 0, "from the camera the same can be done");
            r.rig.Choose(Ann, "cam:" + camera.id, "Show it on");
            StoreReplay replay = new StoreReplay(r.rig);
            Check(screen.link == camera.id && Make(0, replay.data, r).World.Piece(screen.id).link == camera.id, "and a restart keeps it");

            for (int i = 1; i < r.rig.life.config.furniture.most_cameras; i++)
            {
                PutUp(r, Ann, home, "f_camera");
            }
            HomePiece many = r.World.TestPiece(1, home, "f_camera", null, r.rig.life);
            GoIn(r, Ann, home);
            HomeFill.Find(h.Spot, h.pieces, FurnitureBook.Of("f_camera"), out Vector3 at, out int turn);
            answer = r.World.Place(Ann, many.id, at.x, at.y, at.z, turn);
            Check(answer != null && answer.StartsWith("At most 4 cameras", System.StringComparison.Ordinal), "a limit on cameras in one home: " + answer);
            r.rig.Choose(Ann, "own:" + camera.id, "Pack it");
            Check(!Live(r, home, camera) && screen.link == camera.id, "a packed camera shows nothing, and comes back on the same television when it hangs again");
            r.rig.Choose(Ann, "own:" + camera.id, "Pick up the box");
            Check(r.World.Piece(camera.id) == null && screen.link == 0, "a camera that leaves the home is forgotten: " + screen.link);

            CameraFeeds.Limits low = CameraFeeds.LimitsOf(GraphicsPreset.Low);
            CameraFeeds.Limits ultra = CameraFeeds.LimitsOf(GraphicsPreset.Ultra);
            Check(low.cameras == 1 && low.rate <= 6 && low.wide <= 192 && ultra.cameras <= 4, "on Low one small picture, a few times a second");
        }
    }
}
