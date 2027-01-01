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

        /// <summary>A home camera goes on air only when its owner wants it, and a television shows a channel.</summary>
        private static void Channels()
        {
            Rig r = Make(1000000);
            int home = First(HomeType.Row);
            Take(r, Ann, home, "Rent this home");
            HomePiece screen = PutUp(r, Ann, home, "f_tv_wall");
            HomePiece camera = PutUp(r, Ann, home, "f_camera");
            LifeWorld life = r.rig.life;
            Tv.TvWorld tv = life.Tv;
            tv.LookOf = c => Vector2.zero;
            tv.Sample = (w, s) => { };
            GoIn(r, Ann, home);
            GoIn(r, Bob, home);
            r.rig.Choose(Bob, "tvapp", "Make this channel", "Bob TV");
            r.rig.Choose(Ann, "tvapp", "Make this channel", "Ann TV");
            Tv.TvChannel bobs = tv.Of(r.rig.owners[Bob])[0];
            Tv.TvChannel anns = tv.Of(r.rig.owners[Ann])[0];
            Check(!r.rig.Read(Bob, "tvshow:" + bobs.id).Contains("Camera 1"), "a visitor does not see the cameras of this home in a show");
            MenuPage page = life.Open(Bob, "tvshow:" + bobs.id, out _);
            page.rows.Add(new MenuRow { text = "trick", act = "cam " + camera.id });
            life.Choose(Bob, page.key, page.serial, "cam " + camera.id, string.Empty, out string no);
            Check(no == "You cannot put that camera on air." && !bobs.show.camera.IsSet, "and cannot put one on air with a trick either: " + no);
            Check(string.IsNullOrEmpty(r.rig.Choose(Ann, "tvshow:" + anns.id, "Camera 1")) && string.IsNullOrEmpty(r.rig.Choose(Ann, "tvshow:" + anns.id, "Go live")) && anns.show.live, "the owner can");
            Check(tv.SignOf(Bob, out string name) == (Tv.TvSign.Camera | Tv.TvSign.Live) && name == "Ann TV", "everybody in the room gets the sign, at once: " + tv.SignOf(Bob, out _));
            Check(new List<long>(tv.Lights).Contains(camera.id) && new List<long>(tv.Lights).Contains(-home), "the red light of the camera and the sign on the wall go on");
            HomePiece mic = PutUp(r, Ann, home, "f_mic_stand");
            mic.on = true;
            r.rig.places[Bob] = Under(mic);
            tv.CheckSigns();
            Check((tv.SignOf(Bob, out _) & Tv.TvSign.Microphone) != 0, "a microphone on a stand is on the sign");
            r.rig.places[Bob] = Vector3.zero;
            tv.CheckSigns();
            Check(tv.SignOf(Bob, out _) == Tv.TvSign.None, "outside the sign is gone");

            r.rig.places[Ann] = Under(screen);
            string answer = r.rig.Choose(Ann, "tv:" + screen.id, "Ann TV");
            HomePiece seen = HomePieces.Of(r.World.HomeAt(home).pieces).Pieces(home).Find(p => p.id == screen.id);
            Check(screen.channel == anns.id && screen.link == 0 && seen.channel == anns.id && seen.link == 0, "a television shows a channel, and everybody near hears which: " + answer);
            int parts = 0;
            tv.Send = (client, channel, part, data) => parts += client == Ann ? 1 : 0;
            tv.Watch(Ann, new[] { screen.id }, new[] { true });
            Check(parts > 0 && anns.hub.Viewers.Count == 1, "who is near it gets the show");
            tv.Watch(Cor, new[] { screen.id }, new[] { true });
            Check(anns.hub.Viewers.Count == 1, "who says to watch it from far away does not");
            r.rig.places[Ann] = Vector3.zero;
            r.rig.Pass(1.1f, 0.1f);
            Check(anns.hub.Viewers.Count == 0, "who walks away does not get it any more");
            r.rig.places[Ann] = Under(screen);
            r.rig.Choose(Ann, "tv:" + screen.id, "Camera 1");
            Check(screen.link == camera.id && screen.channel == 0, "back to an own camera");
            r.rig.Choose(Ann, "tv:" + screen.id, "Ann TV");
            StoreReplay replay = new StoreReplay(r.rig);
            Check(Make(0, replay.data, r).World.Piece(screen.id).channel == anns.id, "a restart keeps the channel");
            tv.Cut("admin", anns.id, true);
            Check(anns.show == null && tv.Lights.Count == 0 && tv.SignOf(Ann, out _) == Tv.TvSign.None, "cut by an admin: no light, no sign, no show");
            tv.Delete(anns);
            Check(screen.channel == 0, "a channel that is gone leaves the televisions");
        }

        private static void Cameras()
        {
            Channels();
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
            Check(r.World.Switch(Bob, camera.id) == "That is not yours to switch." && camera.on, "a visitor does not switch a camera off");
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
