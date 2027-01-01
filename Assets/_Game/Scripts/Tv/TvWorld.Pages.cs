using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;
using CityGame.Pictures;
using UnityEngine;

namespace CityGame.Tv
{
    /// <summary>
    /// The TV app on the phone. "tvapp" is its first page, "tvmine:4" an own channel, "tvshow:4" the controls of a show, "tvlogo:4" choosing a logo, "tvabout:4" a channel
    /// of somebody else, "tvreport:0:4" reporting. Recordings and videos have their pages in TvWorld.Library.cs.
    /// </summary>
    public sealed partial class TvWorld
    {
        private const int ShownChannels = 60;

        private void AddMenus()
        {
            life.AddMenu("tvapp", null, (p, a) => HomePage(p), HomeAct);
            life.AddMenu("tvmine", (p, a) => Own(p, a) == null ? "That channel is not there any more." : null, (p, a) => MinePage(p, Own(p, a)), (p, a, act, t) => MineAct(p, Own(p, a), act, t));
            life.AddMenu("tvshow", (p, a) => Own(p, a) == null ? "That channel is not there any more." : null, (p, a) => ShowPage(p, Own(p, a)), (p, a, act, t) => ShowAct(p, Own(p, a), act, t));
            life.AddMenu("tvlogo", (p, a) => Own(p, a) == null ? "That channel is not there any more." : null, (p, a) => LogoPage(p, Own(p, a)), (p, a, act, t) => LogoAct(p, Own(p, a), act));
            life.AddMenu("tvabout", (p, a) => Find(NumberIn(a)) == null ? "That channel is not there any more." : null, (p, a) => AboutPage(Find(NumberIn(a))), (p, a, act, t) => Go(act));
            life.AddMenu("tvreport", null, ReportPage, ReportAct);
            AddLibraryMenus();
        }

        private static long NumberIn(string text)
        {
            return long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long id) ? id : 0;
        }

        /// <summary>The number after a word: "cam 12". -1 when it is another choice.</summary>
        private static long After(string act, string word)
        {
            return act.StartsWith(word + " ", StringComparison.Ordinal) ? NumberIn(act.Substring(word.Length + 1)) : -1;
        }

        private TvChannel Own(LifePlayer player, string arg)
        {
            TvChannel c = Find(NumberIn(arg));
            return c != null && c.owner == player.owner ? c : null;
        }

        private string Go(string act)
        {
            if (act.StartsWith("go ", StringComparison.Ordinal))
            {
                life.GoTo(act.Substring(3));
                return null;
            }
            return "That is not possible.";
        }

        // ---------------------------------------------------------------- the first page

        private MenuPage HomePage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "TV", text = "Your own channels, and what is on now. Watch on any television." };
            List<TvChannel> mine = Of(player.owner);
            for (int i = 0; i < mine.Count; i++)
            {
                page.Button(mine[i].name + " (yours): " + NowOn(mine[i]), "go tvmine:" + mine[i].id);
            }
            string no = WhyNoChannel(player.owner);
            if (no == null)
            {
                page.input = "Name of a new channel";
                page.Button("Make this channel", "typed new");
            }
            else
            {
                page.Line(no);
            }
            page.Button("Your recordings (" + RecordingsOf(player.owner).Count + ")", "go tvtapes");
            if (HasVideos)
            {
                page.Button("Your web videos (" + VideosOf(player.owner).Count + ")", "go tvvideos");
            }
            int shown = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < order.Count && shown < ShownChannels; i++)
                {
                    if (order[i].owner != player.owner && IsOn(order[i]) == (pass == 0))
                    {
                        shown++;
                        page.Button(order[i].name + ": " + NowOn(order[i]), "go tvabout:" + order[i].id);
                    }
                }
            }
            return page;
        }

        private string HomeAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act != "typed new")
            {
                return Go(act);
            }
            TvChannel c = Make(player.owner, typed, out string no);
            if (c == null)
            {
                return no;
            }
            life.GoTo("tvmine:" + c.id);
            return c.name + " is ready. Give it a logo, and make your first show.";
        }

        // ---------------------------------------------------------------- an own channel

        private MenuPage MinePage(LifePlayer player, TvChannel c)
        {
            MenuPage page = new MenuPage { title = c.name, text = "Now: " + NowOn(c) + ". " + WatchedBy(c) + " on.", picture = LogoOf(c) };
            if (c.cut)
            {
                page.Line("An admin stopped this channel. Ask an admin when you do not know why.");
            }
            else
            {
                page.Button(c.show != null && c.show.OnAir ? "The show that is on air" : "Make a show", "go tvshow:" + c.id);
            }
            if (c.playKind != TvKind.Nothing)
            {
                page.Button("Stop what it plays", "quiet");
            }
            page.Button("Play one of your recordings", "go tvtapes");
            if (HasVideos)
            {
                page.Button("Play one of your web videos", "go tvvideos");
            }
            page.Button("Choose a logo", "go tvlogo:" + c.id);
            page.input = "Another name";
            page.Button("Change the name", "typed name");
            page.Button("Throw this channel away", "away", true);
            return page.Button("Back", "go tvapp");
        }

        private static string WatchedBy(TvChannel c)
        {
            int n = c.hub.Viewers.Count;
            return n == 0 ? "Nobody has it" : n == 1 ? "1 person has it" : n + " people have it";
        }

        private string MineAct(LifePlayer player, TvChannel c, string act, string typed)
        {
            switch (act)
            {
                case "quiet":
                    StopPlaying(c);
                    return null;
                case "typed name": return Rename(c, typed);
                case "away":
                    Delete(c);
                    life.GoTo("tvapp");
                    return "The channel " + c.name + " is gone. Your recordings and videos are still there.";
                default: return Go(act);
            }
        }

        private MenuPage LogoPage(LifePlayer player, TvChannel c)
        {
            List<Picture> mine = life.Pictures.Of(player.owner, PictureKind.Picture);
            MenuPage page = new MenuPage { title = "Logo of " + c.name, text = mine.Count > 0 ? "Choose one of your pictures." : "Add a picture in the Pictures app first.", picture = LogoOf(c) };
            for (int i = 0; i < mine.Count; i++)
            {
                if (mine[i].Visible)
                {
                    page.rows.Add(new MenuRow { text = mine[i].name, act = "logo " + mine[i].id, picture = mine[i].id });
                }
            }
            if (c.picture != 0)
            {
                page.Button("No logo", "logo 0");
            }
            return page.Button("Back", "go tvmine:" + c.id);
        }

        private string LogoAct(LifePlayer player, TvChannel c, string act)
        {
            long id = After(act, "logo");
            if (id < 0)
            {
                return Go(act);
            }
            if (id != 0 && !life.Pictures.MayUse(player.owner, id))
            {
                return "That picture is not there any more.";
            }
            SetLogo(c, id);
            life.GoTo("tvmine:" + c.id);
            return null;
        }

        // ---------------------------------------------------------------- the controls of a show

        private MenuPage ShowPage(LifePlayer player, TvChannel c)
        {
            TvShow show = ShowOf(c);
            MenuPage page = new MenuPage { title = c.name, refresh = 2f };
            string state = show.live ? "You are LIVE" + (show.Recording ? " and it is being recorded" : string.Empty) : show.Recording ? "It is being RECORDED, nobody sees it yet" : "Not on air";
            page.text = state + (show.OnAir ? ", " + Clock(life.Clock() - show.began) + ". " + WatchedBy(c) + " on." : ".") + "\nCamera: " + (show.camera.IsSet ? NameOf(show.camera) + (WhyNoCamera(show, show.camera) != null ? " (not ready)" : string.Empty) : "choose one below")
                + ".\nMicrophones: " + (show.sound ? "on" : "off") + (show.title.Length > 0 ? ".\nTitle: " + show.title : string.Empty) + (show.text.Length > 0 ? ".\nText: " + show.text : string.Empty);
            if (show.camera.IsSet)
            {
                page.Button(show.live ? "Stop broadcasting" : "Go live now", show.live ? "off" : "live", !show.live);
                page.Button(show.Recording ? "Stop recording" : "Record it", show.Recording ? "keep" : "record");
            }
            List<TvCamera> cameras = CamerasOf(show);
            for (int i = 0; i < cameras.Count; i++)
            {
                if (!cameras[i].Equals(show.camera))
                {
                    page.Button((show.OnAir ? "Switch to: " : "Use: ") + NameOf(cameras[i]), cameras[i].holder != 0 ? "hand " + cameras[i].holder : "cam " + cameras[i].piece);
                }
            }
            if (cameras.Count == 0)
            {
                page.Line("You need a camera: take a video camera in your hand (the electronics shelf of a supermarket has them), or hang a camera at home or in your company. A camera at home only works here when it is yours.");
            }
            page.Button(show.sound ? "Switch the microphones off" : "Switch the microphones on", "sound");
            page.input = "Words for the screen";
            page.Button("Show as the title", "typed title");
            page.Button("Show as a line of text", "typed text");
            if (show.title.Length > 0 || show.text.Length > 0)
            {
                page.Button("Take the words off the screen", "clear");
            }
            CrewRows(player, show, page);
            return page.Button("Back", "go tvmine:" + c.id);
        }

        private void CrewRows(LifePlayer player, TvShow show, MenuPage page)
        {
            foreach (long helper in show.crew)
            {
                page.Button("Helps you: " + life.NameOf(helper) + ". Send away", "minus " + helper);
            }
            List<LifePlayer> close = CloseTo(player, show);
            for (int i = 0; i < close.Count; i++)
            {
                page.Button("Let " + life.NameOf(close[i].owner) + " film for you", "plus " + close[i].owner);
            }
        }

        private static string Clock(double seconds)
        {
            int s = Math.Max(0, (int)seconds);
            return s / 60 + ":" + (s % 60).ToString("00", CultureInfo.InvariantCulture);
        }

        private string ShowAct(LifePlayer player, TvChannel c, string act, string typed)
        {
            TvShow show = ShowOf(c);
            long piece = After(act, "cam");
            long holder = After(act, "hand");
            long plus = After(act, "plus");
            long minus = After(act, "minus");
            if (piece > 0 || holder > 0)
            {
                return Use(show, new TvCamera { piece = Math.Max(0, piece), holder = Math.Max(0, holder) });
            }
            if (plus > 0)
            {
                LifePlayer helper = CloseTo(player, show).Find(p => p.owner == plus);
                if (helper == null)
                {
                    return "That person has to stand near you.";
                }
                show.crew.Add(plus);
                life.Tell(helper.client, life.NameOf(player.owner) + " asks you to film for " + c.name + ". Hold a video camera and they can put it on air.");
                return null;
            }
            if (minus > 0)
            {
                show.crew.Remove(minus);
                return null;
            }
            switch (act)
            {
                case "live": return GoLive(show);
                case "off":
                    StopLive(show);
                    CheckSigns();
                    return null;
                case "record":
                    string no = StartRecording(show);
                    CheckSigns();
                    return no;
                case "keep":
                    StopRecording(show);
                    CheckSigns();
                    return null;
                case "sound":
                    show.sound = !show.sound;
                    CheckSigns();
                    return null;
                case "typed title": return Words(show, typed ?? string.Empty, null);
                case "typed text": return Words(show, null, typed ?? string.Empty);
                case "clear": return Words(show, string.Empty, string.Empty);
                default: return Go(act);
            }
        }

        // ---------------------------------------------------------------- somebody else's channel, and reporting

        private MenuPage AboutPage(TvChannel c)
        {
            MenuPage page = new MenuPage { title = c.name, text = "Of " + life.NameOf(c.owner) + ". Now: " + NowOn(c) + ".\nTo watch: aim at a television at home, press {Placing/Change}, and choose \"What it shows\".", picture = LogoOf(c) };
            page.Button("Report this channel", "go tvreport:0:" + c.id);
            if (!c.cut && c.playKind != TvKind.Nothing && (c.show == null || !c.show.live))
            {
                bool video = c.playKind == TvKind.Video;
                page.Button(video ? "Report this video" : "Report this recording", "go tvreport:" + (video ? 2 : 1) + ":" + c.playId);
            }
            return page.Button("Back", "go tvapp");
        }

        private bool ReadAbout(string arg, out TvAbout kind, out long id)
        {
            string[] parts = (arg ?? string.Empty).Split(':');
            kind = (TvAbout)Mathf.Clamp((int)NumberIn(parts[0]), 0, 2);
            id = parts.Length > 1 ? NumberIn(parts[1]) : 0;
            return Describe(kind, id, out _, out _);
        }

        private MenuPage ReportPage(LifePlayer player, string arg)
        {
            bool there = ReadAbout(arg, out TvAbout kind, out long id);
            Describe(kind, id, out long owner, out string seen);
            MenuPage page = new MenuPage { title = "Report", text = there ? "You report the " + WhatIs(kind) + " \"" + seen + "\" of " + life.NameOf(owner) + ". An admin looks at it." : "That is not there any more." };
            if (there)
            {
                page.input = "What is wrong with it?";
                page.Button("Report it", "typed report");
            }
            return page.Button("Back", "go tvapp");
        }

        private string ReportAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act != "typed report" || !ReadAbout(arg, out TvAbout kind, out long id))
            {
                return Go(act);
            }
            life.GoTo("tvapp");
            return Report(player.owner, kind, id, typed);
        }

        // ---------------------------------------------------------------- a television

        /// <summary>The channels to choose from on a television: what is on first.</summary>
        internal void ScreenRows(MenuPage page, long now)
        {
            int shown = 0;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < order.Count && shown < ShownChannels; i++)
                {
                    TvChannel c = order[i];
                    if (IsOn(c) == (pass == 0) && c.id != now)
                    {
                        shown++;
                        page.Button(c.name + " of " + life.NameOf(c.owner) + ": " + NowOn(c), "channel " + c.id);
                    }
                }
            }
            if (Find(now) != null)
            {
                page.Button("Report " + Find(now).name, "go tvreport:0:" + now);
            }
        }

        /// <summary>The left mouse button with a video camera in the hand: the controls of the show that it belongs to.</summary>
        internal string UseCamera(LifePlayer player)
        {
            TvChannel first = null;
            for (int i = 0; i < order.Count; i++)
            {
                TvChannel c = order[i];
                if (c.owner == player.owner && (first == null || c.show != null && c.show.OnAir))
                {
                    first = c;
                }
                else if (c.show != null && c.show.crew.Contains(player.owner))
                {
                    return "You film for " + c.name + ". " + life.NameOf(c.owner) + " chooses when you are on air.";
                }
            }
            if (first != null && first.show == null && !first.cut)
            {
                ShowOf(first).camera = new TvCamera { holder = player.owner };
            }
            life.ShowPage(player.client, first == null ? "tvapp" : first.cut ? "tvmine:" + first.id : "tvshow:" + first.id);
            return null;
        }

        /// <summary>The same with a microphone: only says what it does now.</summary>
        internal string UseMic(LifePlayer player)
        {
            TvSign sign = SignOf(player.client, out string channel);
            return (sign & TvSign.Microphone) != 0 ? "This microphone is on. " + channel + " hears you and people beside you." : "It works by itself when you hold it near a camera that is on air.";
        }
    }
}
