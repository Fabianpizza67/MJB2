using System;
using System.Collections.Generic;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Life;
using CityGame.Phones;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>Live shows: which cameras there are, going live, switching, words on the screen and stopping.</summary>
    public sealed partial class TvWorld
    {
        public const string CameraItem = "video_camera";
        public const string MicItem = "microphone";
        public const int LongestWords = 60;
        private const int MostCrew = 12;
        private const float CrewMetres = 8f;
        private const double AloneSeconds = 60d;
        private const double LostSeconds = 20d;

        /// <summary>Makes the next step of a show. The self-tests put something else here: it reads the world of Unity.</summary>
        internal Action<TvWorld, TvShow> Sample = TvSampler.Take;

        /// <summary>Where somebody looks: yaw and pitch. Replaceable for the self-tests.</summary>
        internal Func<ulong, Vector2> LookOf = TvSampler.LookOf;

        /// <summary>The shows that are live or recorded now.</summary>
        public int OnAirCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < order.Count; i++)
                {
                    n += order[i].show != null && order[i].show.OnAir ? 1 : 0;
                }
                return n;
            }
        }

        private TvShow ShowOf(TvChannel c)
        {
            return c.show ?? (c.show = new TvShow(c) { lastSeen = life.Clock() });
        }

        // ---------------------------------------------------------------- cameras

        /// <summary>Somebody who holds a video camera right now.</summary>
        internal LifePlayer Filming(long account)
        {
            LifePlayer player = life.Player(life.ClientOf(account));
            return player != null && Shows(player, CameraItem) ? player : null;
        }

        private bool Shows(LifePlayer player, string item)
        {
            return life.Held(player)?.id == item && life.StatusOf(player).item != 0;
        }

        /// <summary>
        /// Null when this camera can be used for a show of this player now, else why not. A camera in a home only when it is their own: others who live there cannot put it on air.
        /// In the building of a company everybody who runs the company can.
        /// </summary>
        internal string WhyNoCamera(TvShow show, TvCamera camera)
        {
            if (camera.holder != 0)
            {
                return !show.IsCrew(camera.holder) ? "That person does not help with this show." : Filming(camera.holder) == null ? "Nobody holds that video camera now." : null;
            }
            HomePiece p = life.Housing.Piece(camera.piece);
            return p == null || p.state != PieceState.Placed || FurnitureBook.Of(p.item).kind != "camera" || HomeBook.Of(p.number) == null ? "That camera is not there any more."
                : !life.Housing.MayBroadcast(show.owner, p) ? "You cannot put that camera on air." : !p.on ? "That camera is switched off." : null;
        }

        /// <summary>Everything that this show can film with now.</summary>
        internal List<TvCamera> CamerasOf(TvShow show)
        {
            List<TvCamera> list = new List<TvCamera>();
            for (int i = 0; i < life.Players.Count; i++)
            {
                TvCamera hand = new TvCamera { holder = life.Players[i].owner };
                if (show.IsCrew(hand.holder) && WhyNoCamera(show, hand) == null)
                {
                    list.Add(hand);
                }
            }
            List<HomePiece> fixedOnes = life.Housing.CamerasFor(show.owner);
            for (int i = 0; i < fixedOnes.Count; i++)
            {
                TvCamera wall = new TvCamera { piece = fixedOnes[i].id };
                if (WhyNoCamera(show, wall) == null)
                {
                    list.Add(wall);
                }
            }
            return list;
        }

        internal string NameOf(TvCamera camera)
        {
            if (camera.holder != 0)
            {
                return "Video camera of " + life.NameOf(camera.holder);
            }
            HomePiece p = life.Housing.Piece(camera.piece);
            return p == null ? "A camera" : life.Housing.CameraText(p);
        }

        /// <summary>Where the camera of a show is now. False when it cannot film.</summary>
        internal bool EyeOf(TvShow show, out TvEye eye)
        {
            eye = new TvEye { carrier = ulong.MaxValue };
            if (!show.camera.IsSet || WhyNoCamera(show, show.camera) != null)
            {
                return false;
            }
            if (show.camera.holder != 0)
            {
                LifePlayer player = Filming(show.camera.holder);
                Vector3? feet = life.Where(player.client);
                if (!feet.HasValue)
                {
                    return false;
                }
                Vector2 look = LookOf(player.client);
                eye.carrier = player.client;
                eye.yaw = look.x;
                eye.pitch = Mathf.Clamp(look.y, -70f, 70f);
                eye.angle = 55f;
                eye.at = feet.Value + Quaternion.Euler(0f, look.x, 0f) * new Vector3(0.2f, 1.58f, 0.3f);
                eye.place = PlaceOf(player.client, feet.Value);
                return true;
            }
            HomePiece p = life.Housing.Piece(show.camera.piece);
            Pictures.Scene.CameraFeeds.EyeOf(p, HomeBook.Of(p.number), out eye.at, out Quaternion way, out eye.angle);
            Vector3 turned = way.eulerAngles;
            eye.yaw = turned.y;
            eye.pitch = Mathf.DeltaAngle(0f, turned.x);
            eye.place = p.number;
            return true;
        }

        // ---------------------------------------------------------------- what the maker can do

        /// <summary>Null when this player may broadcast and record on this channel now.</summary>
        internal string WhyNoShow(TvShow show)
        {
            return BanText(show.owner) ?? (show.channel.cut ? "An admin stopped this channel." : !show.camera.IsSet ? "Choose a camera first." : WhyNoCamera(show, show.camera)
                ?? (!show.OnAir && OnAirCount >= Rules.shows_at_once ? "There are " + OnAirCount + " shows on air already. Try again later." : null));
        }

        internal string GoLive(TvShow show)
        {
            string no = show.live ? "You are on air already." : WhyNoShow(show);
            if (no != null)
            {
                return no;
            }
            Start(show);
            show.live = true;
            // What the channel was playing goes on by itself after the show.
            PausePlaying(show.channel);
            show.hub.on = true;
            show.channel.hub.Over = show.hub;
            TellHead(show.channel);
            // The screens know nothing yet: the next step tells them everything.
            show.scene = null;
            TellWords(show);
            LifeWorld.Log("Television: channel " + show.channel.id + " of " + life.Person(show.owner).username + " is live.");
            // Everybody near knows it before the first step is sent.
            CheckSigns();
            return null;
        }

        private void Start(TvShow show)
        {
            if (!show.OnAir)
            {
                show.began = life.Clock();
                show.scene = null;
                show.lostSince = -1d;
                show.heard.Clear();
                show.seen.Clear();
            }
        }

        /// <summary>The show goes on being recorded when it was.</summary>
        internal void StopLive(TvShow show)
        {
            if (!show.live)
            {
                return;
            }
            show.live = false;
            show.hub.on = false;
            show.channel.hub.Over = null;
            ResumePlaying(show.channel);
            TellHead(show.channel);
            LifeWorld.Log("Television: channel " + show.channel.id + " is not live any more.");
        }

        internal string Use(TvShow show, TvCamera camera)
        {
            string no = WhyNoCamera(show, camera);
            if (no == null && !show.camera.Equals(camera))
            {
                show.camera = camera;
                show.lostSince = -1d;
                show.scene = null;
                CheckSigns();
            }
            return no;
        }

        internal string Words(TvShow show, string title, string text)
        {
            show.title = title != null ? PhoneText.Clean(title, LongestWords, false).Trim() : show.title;
            show.text = text != null ? PhoneText.Clean(text, LongestWords, false).Trim() : show.text;
            TellWords(show);
            return null;
        }

        private static void TellWords(TvShow show)
        {
            if (show.OnAir)
            {
                TvWriter w = new TvWriter();
                w.Text(show.title);
                w.Text(show.text);
                show.hub.Part(TvPart.Text, w.Copy());
            }
        }

        /// <summary>People who stand close, to ask for help with the show.</summary>
        internal List<LifePlayer> CloseTo(LifePlayer maker, TvShow show)
        {
            List<LifePlayer> list = new List<LifePlayer>();
            Vector3? me = life.Where(maker.client);
            for (int i = 0; me.HasValue && i < life.Players.Count && show.crew.Count < MostCrew; i++)
            {
                LifePlayer p = life.Players[i];
                Vector3? at = life.Where(p.client);
                if (!show.IsCrew(p.owner) && at.HasValue && (at.Value - me.Value).sqrMagnitude < CrewMetres * CrewMetres)
                {
                    list.Add(p);
                }
            }
            return list;
        }

        /// <summary>Everything of a show is over: not live, not recorded, nothing chosen.</summary>
        internal void End(TvChannel c, string why)
        {
            TvShow show = c.show;
            if (show == null)
            {
                return;
            }
            bool was = show.OnAir;
            StopRecording(show);
            StopLive(show);
            c.show = null;
            CheckSigns();
            if (was && why != null)
            {
                life.TellOwner(show.owner, c.name + ": " + why);
            }
        }

        // ---------------------------------------------------------------- the clock

        private double nextCheck;

        /// <summary>Every frame of the server.</summary>
        public void Step()
        {
            double now = life.Clock();
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                if (show == null || !show.OnAir || now < show.nextStep)
                {
                    continue;
                }
                show.nextStep = Math.Max(show.nextStep + 1d / Rules.steps_per_second, now);
                // Without anybody who looks there is nothing to work out, except for a recording.
                if (show.Recording || show.live && order[i].hub.Seen)
                {
                    Sample(this, show);
                }
            }
            StepReplays(now);
            if (now >= nextCheck)
            {
                nextCheck = now + 0.25d;
                CheckSigns();
            }
        }

        internal void Second()
        {
            double now = life.Clock();
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                if (show == null)
                {
                    continue;
                }
                show.lastSeen = life.Online(show.owner) ? now : show.lastSeen;
                if (now - show.lastSeen > AloneSeconds)
                {
                    End(order[i], null);
                    continue;
                }
                if (!show.OnAir)
                {
                    continue;
                }
                if (now - show.began > Rules.show_minutes * 60d)
                {
                    End(order[i], "the show was " + Minutes(Rules.show_minutes * 60d) + " long. That is the longest, so it stopped.");
                    continue;
                }
                CheckCamera(show, now);
            }
            SecondWatching();
            SecondRecordings();
            SecondVideos();
        }

        /// <summary>The camera of a show went away: another one takes over, and without any the show stops.</summary>
        private void CheckCamera(TvShow show, double now)
        {
            string no = WhyNoCamera(show, show.camera);
            if (no == null)
            {
                show.lostSince = -1d;
                return;
            }
            if (show.lostSince < 0d)
            {
                show.lostSince = now;
                return;
            }
            // First some time for somebody who only puts the camera away for a moment.
            if (now - show.lostSince < LostSeconds * 0.25d)
            {
                return;
            }
            List<TvCamera> others = CamerasOf(show);
            if (others.Count > 0)
            {
                Use(show, others[0]);
                life.TellOwner(show.owner, show.channel.name + " shows " + NameOf(others[0]) + " now.");
            }
            else if (now - show.lostSince > LostSeconds)
            {
                End(show.channel, "there is no camera any more, so the show stopped.");
            }
        }

        /// <summary>Furniture was moved, or a camera was switched: the screens have to build the room again.</summary>
        internal void PiecesChanged(int number)
        {
            for (int i = 0; i < order.Count; i++)
            {
                TvShow show = order[i].show;
                if (show?.scene != null && show.scene.place == number)
                {
                    show.piecesChanged = true;
                }
            }
        }
    }
}
