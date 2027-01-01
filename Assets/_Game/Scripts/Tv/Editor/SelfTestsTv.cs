using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Characters;
using CityGame.Core.EditorTools;
using CityGame.Housing;
using CityGame.Companies.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Tv.EditorTools
{
    /// <summary>Channels, live shows, who is heard, recordings and what an admin can do. Cameras in homes are in the housing tests.</summary>
    public static partial class SelfTestsTv
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "television: " + what);
        }

        public static void Run()
        {
            Wire();
            Channels();
            LiveShow();
            Recordings();
            Limits();
            Reports();
            Videos();
            TenViewers();
        }

        private sealed class Sent
        {
            public ulong client;
            public TvPart part;
            public byte[] data;
        }

        private sealed class Studio
        {
            public LifeRig rig;
            public TvWorld tv;
            public TvChannel channel;
            public readonly List<Sent> sent = new List<Sent>();
            public string folder;

            public int Of(ulong client, TvPart part)
            {
                return sent.FindAll(s => s.client == client && s.part == part).Count;
            }
        }

        /// <summary>Ann has a channel and a video camera in the hand, outside. Steps are made up: where somebody stands comes from the test.</summary>
        private static Studio Make(Action<LifeConfig> change = null)
        {
            LifeConfig config = TestPrices.Make();
            change?.Invoke(config);
            LifeRig rig = new LifeRig(null, null, config).Join(Ann, Bob, Cor);
            Studio s = new Studio { rig = rig, tv = rig.life.Tv, folder = Path.Combine(Path.GetTempPath(), "citygame-tv-test-" + Guid.NewGuid().ToString("N")) };
            s.tv.UseMedia(new TvMedia(s.folder), 0d);
            s.tv.LookOf = c => Vector2.zero;
            s.tv.PlaceAt = at => 0;
            s.tv.Sample = Sample;
            s.tv.Send = (client, channel, part, data) => s.sent.Add(new Sent { client = client, part = part, data = data });
            rig.places[Ann] = new Vector3(0f, 0f, 0f);
            rig.places[Bob] = new Vector3(0f, 0f, 3f);
            rig.places[Cor] = new Vector3(0f, 0f, 500f);
            rig.Give(Ann, TvWorld.CameraItem);
            Hold(rig, Ann, TvWorld.CameraItem);
            string no = rig.Choose(Ann, "tvapp", "Make this channel", "Ann TV");
            s.channel = s.tv.Of(1)[0];
            Check(no != null && s.channel.name == "Ann TV", "a player makes a channel: " + no);
            return s;
        }

        private static void Hold(LifeRig rig, ulong who, string item)
        {
            LifePlayer p = rig.life.Player(who);
            Pack pack = rig.life.Items.PackOf(rig.owners[who]);
            for (int i = 0; i < Pack.Pockets; i++)
            {
                if (pack.ItemAt(i) == item)
                {
                    rig.life.Hold(who, i);
                }
            }
            SelfTests.Check(rig.life.Held(p)?.id == item, "television: the test holds " + item);
        }

        /// <summary>A scene and a step with one person in it, without the world of Unity.</summary>
        private static void Sample(TvWorld w, TvShow show)
        {
            if (!w.EyeOf(show, out TvEye eye))
            {
                return;
            }
            TvWriter b = new TvWriter();
            if (show.scene == null)
            {
                show.scene = new TvScene { serial = (byte)++show.serial, from = eye.at, hand = true, angle = 55f };
                show.scene.Write(b);
                show.hub.Part(TvPart.Scene, b.Copy());
                TvActor actor = new TvActor { id = show.NumberOf((long)Bob), kind = ActorKind.Person, looks = CharacterService.RandomLooks(new System.Random(4)) };
                b.Begin();
                actor.Write(b);
                show.hub.Part(TvPart.Actor, b.Copy());
                TvWorld.TellWho(show, actor.id, 2);
            }
            TvStep step = new TvStep { serial = show.scene.serial, time = (uint)((w.Life.Clock() - show.began) * 1000d), eye = eye.at - show.scene.from };
            step.people.Add(new TvPersonStep { id = show.NumberOf((long)Bob), at = new Vector3(0f, 0f, 3f) });
            b.Begin();
            step.Write(b);
            show.hub.Part(TvPart.Step, b.Copy());
        }

        private static void Wire()
        {
            TvWriter w = new TvWriter();
            TvScene scene = new TvScene { serial = 7, hand = true, place = 1042, from = new Vector3(812f, 3f, -455f), angle = 62f };
            scene.pieces.Add(new HomePiece { item = "f_chair", x = 1.25f, y = 0f, z = -2.5f, turn = 45, colour = 3, cloth = 2, on = true, picture = 12 });
            scene.pieces.Add(new HomePiece { item = "f_not_there", x = 1f });
            scene.Write(w);
            TvReader r = new TvReader(w.data, 0, w.length);
            TvScene back = TvScene.Read(ref r);
            Check(back != null && back.serial == 7 && back.hand && back.place == 1042 && back.from == scene.from && back.pieces.Count == 1 && Mathf.Abs(back.pieces[0].x - 1.25f) < 0.01f && back.pieces[0].turn == 45
                && back.pieces[0].on && back.pieces[0].picture == 12, "a scene comes back the same, without furniture that nobody knows");

            TvStep step = new TvStep { serial = 7, time = 123456, eye = new Vector3(1.5f, 1.6f, -3f), yaw = 271f, pitch = -12f };
            step.people.Add(new TvPersonStep { id = 9, at = new Vector3(-20.12f, 0f, 31.4f), yaw = 90f, flags = TvPersonStep.Seated, anim = 0x8001FF10, stance = 3, emote = 17, blow = 0x65, item = 4 });
            step.vehicles.Add(new TvVehicleStep { id = 11, at = new Vector3(5f, 0.2f, 9f), turn = Quaternion.Euler(2f, 180f, 359f), steer = -20, lamps = 3 });
            w.Begin();
            step.Write(w);
            int size = w.length;
            TvStep got = new TvStep();
            r = new TvReader(w.data, 0, w.length);
            Check(got.Read(ref r) && got.time == 123456 && Mathf.Abs(got.pitch + 12f) < 0.05f && got.people.Count == 1 && got.people[0].anim == 0x8001FF10 && got.people[0].blow == 0x65 && Mathf.Abs(got.people[0].at.x + 20.12f) < 0.011f
                && got.vehicles[0].steer == -20 && Quaternion.Angle(got.vehicles[0].turn, step.vehicles[0].turn) < 0.1f, "a step comes back the same: " + size + " bytes");
            Check(size <= 60, "one person is about 18 bytes in a step");
            for (int cut = 0; cut < size; cut++)
            {
                r = new TvReader(w.data, 0, cut);
                if (got.Read(ref r))
                {
                    Check(false, "a step that is cut off after " + cut + " bytes is refused");
                }
            }
            System.Random random = new System.Random(5);
            byte[] junk = new byte[400];
            for (int i = 0; i < 3000; i++)
            {
                random.NextBytes(junk);
                r = new TvReader(junk, 0, random.Next(junk.Length));
                TvScene.Read(ref r);
                r = new TvReader(junk, 0, random.Next(junk.Length));
                got.Read(ref r);
                r = new TvReader(junk, 0, random.Next(junk.Length));
                TvActor.Read(ref r, out _);
                r = new TvReader(junk, 0, random.Next(junk.Length));
                TvHead.Read(ref r, out _);
            }
            CharacterLooks looks = CharacterService.RandomLooks(new System.Random(8));
            looks.width = 110;
            looks.clothes.designsA = 77;
            w.Begin();
            LooksBytes.Write(w, looks);
            r = new TvReader(w.data, 0, w.length);
            CharacterLooks same = LooksBytes.Read(ref r);
            Check(same.PackBody() == looks.PackBody() && same.PackOutfit() == looks.PackOutfit() && same.clothes.Hash == looks.clothes.Hash && same.width == 110 && r.Left == 0, "somebody looks the same on television");
        }

        private static void Channels()
        {
            Studio s = Make();
            Check(s.rig.Choose(Bob, "tvapp", "Make this channel", "ann tv").StartsWith("There is a channel with that name", StringComparison.Ordinal), "two channels never have the same name");
            Check(s.rig.Choose(Bob, "tvapp", "Make this channel", "x").StartsWith("Type a name", StringComparison.Ordinal), "a name has at least two letters");
            s.rig.Choose(Ann, "tvapp", "Make this channel", "Second");
            s.rig.Choose(Ann, "tvapp", "Make this channel", "Third");
            Check(s.tv.Of(1).Count == 3 && s.rig.Read(Ann, "tvapp").Contains("That is the most") && s.tv.Make(1, "Fourth", out _) == null, "three channels for one player, not more");
            Check(s.rig.Read(Bob, "tvmine:" + s.channel.id).StartsWith("(closed)", StringComparison.Ordinal) && s.rig.Read(Bob, "tvshow:" + s.channel.id).StartsWith("(closed)", StringComparison.Ordinal), "nobody else has the controls");
            Check(s.rig.Read(Bob, "tvapp").Contains("Ann TV") && s.rig.Read(Bob, "tvabout:" + s.channel.id).Contains("Report"), "others see it in the list");
            s.rig.Choose(Ann, "tvmine:" + s.channel.id, "Change the name", "Ann Two");
            StoreReplay replay = new StoreReplay(s.rig);
            LifeRig again = new LifeRig(null, replay.data).Join(Ann);
            Check(again.life.Tv.Of(1).Count == 3 && again.life.Tv.Find(s.channel.id).name == "Ann Two", "a restart keeps the channels");
            s.rig.Choose(Ann, "tvmine:" + s.channel.id, "Throw this channel away");
            Check(s.tv.Of(1).Count == 2, "and one can be thrown away");
            Done(s);
        }

        private static void LiveShow()
        {
            Studio s = Make();
            string key = "tvshow:" + s.channel.id;
            Check(s.rig.Choose(Ann, key, "Go live").StartsWith("no row", StringComparison.Ordinal), "first a camera");
            s.rig.Choose(Ann, key, "Video camera of Ann");
            s.channel.hub.Watch(Cor, true);
            Check(s.Of(Cor, TvPart.Head) == 1 && s.Of(Cor, TvPart.Scene) == 0, "a television with nothing on only hears the name");
            s.rig.Choose(Ann, key, "Show as the title", "The first show");
            Check(string.IsNullOrEmpty(s.rig.Choose(Ann, key, "Go live")) && s.channel.show.live && s.tv.NowOn(s.channel) == "LIVE: The first show", "she goes live");
            Check(s.tv.SignOf(Bob, out string name) != TvSign.None && name == "Ann TV" && (s.tv.SignOf(Ann, out _) & TvSign.Live) != 0, "who is near gets the sign before anything is sent");
            Check(new List<ulong>(s.tv.Lenses).Contains(Ann), "the red light on the camera in her hand is on");
            Run(s, 1f);
            Check(s.Of(Cor, TvPart.Scene) == 1 && s.Of(Cor, TvPart.Actor) == 1 && s.Of(Cor, TvPart.Text) == 1 && s.Of(Cor, TvPart.Step) >= 8 && s.Of(Cor, TvPart.Step) <= 12, "the television gets the scene, the people, the title and about 10 steps a second: " + s.Of(Cor, TvPart.Step));
            Check(s.Of(Cor, TvPart.Who) == 0, "never which account somebody is");

            // Voices.
            byte[] packet = { 1, 2, 3, 4 };
            s.sent.Clear();
            s.channel.show.heard[Bob] = s.rig.clock;
            s.tv.Hear(Bob, 2, 5, packet, 4);
            Check(s.Of(Cor, TvPart.Voice) == 0, "somebody who only just came near is not heard yet");
            Run(s, 2f);
            s.sent.Clear();
            s.tv.Hear(Bob, 2, 6, packet, 4);
            Check(s.Of(Cor, TvPart.Voice) == 1, "after the sign was there for a moment they are");
            s.rig.places[Bob] = new Vector3(0f, 0f, 40f);
            Run(s, 0.5f);
            s.sent.Clear();
            s.tv.Hear(Bob, 2, 7, packet, 4);
            Check(s.Of(Cor, TvPart.Voice) == 0 && s.tv.SignOf(Bob, out _) == TvSign.None, "further away nobody listens, and the sign is gone");
            s.rig.places[Bob] = new Vector3(0f, 0f, 3f);
            Run(s, 2f);
            s.rig.Choose(Ann, key, "Switch the microphones off");
            s.sent.Clear();
            s.tv.Hear(Bob, 2, 8, packet, 4);
            Check(s.Of(Cor, TvPart.Voice) == 0 && (s.tv.SignOf(Bob, out _) & TvSign.Microphone) == 0 && (s.tv.SignOf(Bob, out _) & TvSign.Camera) != 0, "microphones off: seen and not heard, and the sign says so");
            s.rig.Choose(Ann, key, "Switch the microphones on");

            // Nobody looks.
            s.channel.hub.Watch(Cor, false);
            s.sent.Clear();
            Run(s, 2f);
            Check(s.sent.Count == 0, "without anybody who looks nothing is worked out or sent: " + s.sent.Count);
            s.tv.Hear(Bob, 2, 9, packet, 4);
            Check(s.Of(Cor, TvPart.Voice) == 1, "who only hears the television still gets the voices");
            s.channel.hub.Watch(Cor, true);
            Check(s.Of(Cor, TvPart.Scene) == 1 && s.Of(Cor, TvPart.Actor) == 1, "looking again: everything that is needed comes first");

            // Somebody else films.
            s.rig.Give(Bob, TvWorld.CameraItem);
            Hold(s.rig, Bob, TvWorld.CameraItem);
            Check(!s.rig.Read(Ann, key).Contains("Video camera of Bob"), "the camera of somebody else is not in the list");
            s.rig.Choose(Ann, key, "Let Bob");
            Check(s.rig.Read(Ann, key).Contains("Video camera of Bob"), "until they are asked to help");
            s.sent.Clear();
            s.rig.Choose(Ann, key, "Switch to: Video camera of Bob");
            Run(s, 0.3f);
            Check(s.Of(Cor, TvPart.Scene) == 1 && new List<ulong>(s.tv.Lenses).Contains(Bob) && !new List<ulong>(s.tv.Lenses).Contains(Ann), "switching cameras in a show moves the red light");
            s.rig.life.Hold(Bob, -1);
            Run(s, 7f);
            Check(s.channel.show != null && s.channel.show.camera.holder == 1, "he puts it away: the other camera takes over");
            s.rig.life.Hold(Ann, -1);
            Run(s, 30f);
            Check(s.channel.show == null && !s.tv.IsOn(s.channel) && s.tv.SignOf(Ann, out _) == TvSign.None, "without any camera the show stops by itself");
            Done(s);
        }

        /// <summary>Time passes with the frames that a show needs.</summary>
        private static void Run(Studio s, float seconds)
        {
            for (float t = 0f; t < seconds; t += 0.05f)
            {
                s.rig.clock += 0.05d;
                s.rig.now = s.rig.now.AddSeconds(0.05d);
                s.tv.Step();
                if ((int)((t + 0.05f) * 1.0001f) != (int)(t * 1.0001f))
                {
                    s.tv.Second();
                }
            }
        }

        private static void Done(Studio s)
        {
            s.tv.Close();
            Directory.Delete(s.folder, true);
        }
    }
}
