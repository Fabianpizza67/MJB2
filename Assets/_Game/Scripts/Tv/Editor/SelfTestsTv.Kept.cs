using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using CityGame.Companies.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Tv.EditorTools
{
    /// <summary>Recordings, their limits, reports and what an admin does.</summary>
    public static partial class SelfTestsTv
    {
        /// <summary>A show of some seconds, recorded. Returns the recording.</summary>
        private static TvRecording Record(Studio s, float seconds, string title)
        {
            string key = "tvshow:" + s.channel.id;
            s.rig.Choose(Ann, key, "Video camera of Ann");
            s.rig.Choose(Ann, key, "Show as the title", title);
            string no = s.rig.Choose(Ann, key, "Record it");
            Check(string.IsNullOrEmpty(no), "recording begins: " + no);
            Run(s, seconds * 0.5f);
            s.tv.Hear(Bob, 2, 1, new byte[] { 9, 8, 7 }, 3);
            Run(s, seconds * 0.5f);
            s.rig.Choose(Ann, key, "Stop recording");
            Wait(s, () => s.tv.RecordingsOf(1).Exists(r => r.name == title));
            return s.tv.RecordingsOf(1).Find(r => r.name == title);
        }

        /// <summary>Work on other threads gets a few seconds.</summary>
        private static void Wait(Studio s, Func<bool> until)
        {
            for (int i = 0; i < 200 && !until(); i++)
            {
                Thread.Sleep(20);
                Run(s, 1.01f);
            }
        }

        private static void Recordings()
        {
            Studio s = Make();
            s.channel.hub.Watch(Cor, true);
            s.sent.Clear();
            TvRecording r = Record(s, 20f, "Evening news");
            Check(s.Of(Cor, TvPart.Scene) == 0 && s.Of(Cor, TvPart.Step) == 0 && s.Of(Cor, TvPart.Voice) == 0, "what is only recorded does not reach the televisions");
            Check((s.tv.SignOf(Bob, out _) & TvSign.Recorded) == 0, "the sign is gone when it stops");
            Check(r != null && r.seconds >= 19 && r.seconds <= 21 && File.Exists(s.tv.Media.RecordingFile(r.id)) && new FileInfo(s.tv.Media.RecordingFile(r.id)).Length == r.bytes, "the recording is kept: " + r?.seconds + " s, " + r?.bytes + " bytes");
            Check(r.bytes < 20 * 1024, "twenty seconds are small: " + r.bytes);

            // Again on the channel.
            s.sent.Clear();
            s.tv.Play(s.channel, TvKind.Recording, r.id, false);
            Check(s.tv.NowOn(s.channel) == "recording: Evening news", "the channel says what it plays");
            for (int i = 0; i < 100 && s.Of(Cor, TvPart.Scene) == 0; i++)
            {
                Thread.Sleep(10);
                s.tv.Step();
            }
            s.sent.Clear();
            Run(s, 5f);
            int steps = s.Of(Cor, TvPart.Step);
            Check(steps > 40 && steps < 60 && s.Of(Cor, TvPart.Who) == 0, "it is played at its own speed: " + steps + " steps in 5 s");
            Run(s, 8f);
            Check(s.Of(Cor, TvPart.Voice) == 1, "with the voices");
            Check(s.tv.SignOf(Bob, out _) == TvSign.None && s.tv.Lights.Count == 0, "a replay puts on no red light");

            // Somebody who comes in the middle.
            s.sent.Clear();
            s.channel.hub.Watch(Bob, true);
            Check(s.Of(Bob, TvPart.Scene) == 1 && s.Of(Bob, TvPart.Actor) == 1, "who switches on in the middle gets the whole scene");
            Run(s, 12f);
            Check(s.channel.playKind == TvKind.Nothing && !s.tv.IsOn(s.channel), "at the end it is over");

            // Round and round, with a live show between.
            s.tv.Play(s.channel, TvKind.Recording, r.id, true);
            Run(s, 30f);
            Check(s.channel.playKind == TvKind.Recording, "again and again when asked");
            s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Video camera of Ann");
            s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Go live");
            Check(s.tv.NowOn(s.channel).StartsWith("LIVE", StringComparison.Ordinal), "live goes first");
            Run(s, 2f);
            s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Stop broadcasting");
            Check(s.tv.NowOn(s.channel) == "recording: Evening news", "and then the recording goes on");

            StoreReplay replay = new StoreReplay(s.rig);
            LifeRig later = new LifeRig(null, replay.data).Join(Ann);
            later.life.Tv.UseMedia(new TvMedia(s.folder), 0d);
            Check(later.life.Tv.Recording(r.id) != null && File.Exists(s.tv.Media.RecordingFile(r.id)) && later.life.Tv.Find(s.channel.id).playId == r.id, "a restart keeps the recording, its file and what was on");
            Check(s.rig.Choose(Bob, "tvtape:" + r.id, "Throw").Length > 0 && s.tv.Recording(r.id) != null, "somebody else cannot throw it away");

            // A file that is broken, and one that nobody knows.
            File.WriteAllBytes(Path.Combine(s.folder, "recordings", "999.show"), new byte[] { 1, 2, 3 });
            File.WriteAllBytes(Path.Combine(s.folder, "recordings", "998.show.part"), new byte[] { 1 });
            later.life.Tv.UseMedia(new TvMedia(s.folder), 0d);
            Check(!File.Exists(Path.Combine(s.folder, "recordings", "999.show")) && !File.Exists(Path.Combine(s.folder, "recordings", "998.show.part")) && File.Exists(s.tv.Media.RecordingFile(r.id)), "files that belong to nothing are tidied up at the start");
            File.WriteAllBytes(s.tv.Media.RecordingFile(r.id), new byte[] { 67, 71, 84, 86, 49, 200, 1, 2, 3 });
            Check((TvReplay.Load(s.tv.Media.RecordingFile(r.id), 1000000)?.Length ?? 0) == 0, "a broken file is not played");

            File.WriteAllBytes(Path.Combine(s.folder, "recordings", "55.show"), new byte[] { 1 });
            s.tv.UseMedia(s.tv.Media, 14d);
            TvRecording next = Record(s, 5f, "Next one");
            Check(next != null && next.id == 56, "a new recording never gets the number of a file that is there already: " + next?.id);

            s.rig.Choose(Ann, "tvtape:" + r.id, "Throw");
            Check(s.tv.Recording(r.id) == null && !File.Exists(s.tv.Media.RecordingFile(r.id)) && s.channel.playKind == TvKind.Nothing, "thrown away: the file is gone and the channel stops");
            Done(s);
        }

        private static void Limits()
        {
            Studio s = Make(c => { c.tv.recordings_per_player = 1; c.tv.recording_minutes = 1; c.tv.shows_at_once = 1; });
            string key = "tvshow:" + s.channel.id;
            s.rig.Choose(Ann, key, "Video camera of Ann");
            s.rig.Choose(Ann, key, "Show as the title", "Long");
            s.rig.Choose(Ann, key, "Record it");
            Run(s, 65f);
            Wait(s, () => s.tv.RecordingsOf(1).Count == 1);
            TvRecording r = s.tv.RecordingsOf(1)[0];
            Check(r.seconds >= 59 && r.seconds <= 62, "a recording stops by itself after its longest time: " + r.seconds);
            string no = s.rig.Choose(Ann, key, "Record it");
            Check(no != null && no.StartsWith("You have 1 recordings", StringComparison.Ordinal), "a limit on how many one player keeps: " + no);
            s.tv.DeleteRecording(r);

            s.tv.Media.Free = () => 1000;
            no = s.rig.Choose(Ann, key, "Record it");
            Check(no != null && no.StartsWith("There is no room", StringComparison.Ordinal), "with a disk that is nearly full nothing is recorded: " + no);
            s.tv.Media.Free = () => 100000;

            // One show at a time here.
            s.rig.Choose(Ann, key, "Go live");
            s.rig.Give(Bob, TvWorld.CameraItem);
            Hold(s.rig, Bob, TvWorld.CameraItem);
            s.rig.Choose(Bob, "tvapp", "Make this channel", "Bob TV");
            long bobs = s.tv.Of(2)[0].id;
            s.rig.Choose(Bob, "tvshow:" + bobs, "Video camera of Bob");
            no = s.rig.Choose(Bob, "tvshow:" + bobs, "Go live");
            Check(no != null && no.StartsWith("There are 1 shows", StringComparison.Ordinal), "a limit on shows at the same time: " + no);
            Done(s);

            TvRules wild = new TvRules { steps_per_second = 1000, recordings_total_mb = -4, most_people = 9999 };
            wild.Limit();
            Check(wild.steps_per_second <= 20 && wild.recordings_total_mb >= 0 && wild.most_people <= 64, "wild numbers in the config file are made sensible");
        }

        private static void Reports()
        {
            Studio s = Make();
            TvRecording r = Record(s, 4f, "Bad show");
            s.tv.Play(s.channel, TvKind.Recording, r.id, true);
            string told = null;
            s.tv.AdminNeeded += text => told = text;
            Check(s.rig.Choose(Bob, "tvreport:0:" + s.channel.id, "Report it", "rude").StartsWith("Thank you", StringComparison.Ordinal) && told != null && s.tv.Reports.Count == 1, "a channel is reported, and the admin hears it");
            Check(s.tv.Report(2, TvAbout.Channel, s.channel.id, "again").StartsWith("You reported this", StringComparison.Ordinal), "only once by the same person");
            Check(s.tv.Report(1, TvAbout.Channel, s.channel.id, "own").StartsWith("This is your own", StringComparison.Ordinal), "not your own");
            s.tv.Report(3, TvAbout.Recording, r.id, "bad words\tand\nlines");
            string list = s.tv.Admin("admin", "tvreports", new List<string>());
            Check(list.StartsWith("2 reports", StringComparison.Ordinal) && list.Split('\n').Length == 3 && list.Contains("Bad show"), "the admin sees both: " + list.Replace('\n', '/'));
            StoreReplay replay = new StoreReplay(s.rig);
            Check(new LifeRig(null, replay.data).Join(Ann).life.Tv.Reports.Count == 2, "a restart keeps them");

            Check(s.tv.Admin("admin", "deleterecording", new List<string> { r.id.ToString() }) == "Recording " + r.id + " is deleted." && s.tv.Recording(r.id) == null && s.channel.playKind == TvKind.Nothing && s.tv.Reports.Count == 1,
                "deleting a recording stops it everywhere and ends its report");
            s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Go live");
            Check(s.channel.show != null && s.channel.show.live, "she is live");
            s.channel.hub.Watch(Cor, true);
            s.sent.Clear();
            s.tv.Admin("admin", "cutchannel", new List<string> { s.channel.id.ToString() });
            Check(s.channel.show == null && s.channel.cut && s.tv.Reports.Count == 0 && s.Of(Cor, TvPart.Head) > 0, "cutting a channel stops it at once, and every television hears it");
            Run(s, 1f);
            Check(s.Of(Cor, TvPart.Step) == 0, "nothing more is sent");
            s.tv.Use(new TvShow(s.channel), default);
            Check(string.IsNullOrEmpty(s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Use: Video camera of Ann")) && s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Go live") == "An admin stopped this channel.", "she cannot start it again");
            s.tv.Admin("admin", "openchannel", new List<string> { s.channel.id.ToString() });
            Check(string.IsNullOrEmpty(s.rig.Choose(Ann, "tvshow:" + s.channel.id, "Go live")), "until the admin opens it");

            LifePerson ann = s.rig.life.Person(1);
            s.tv.Admin("admin", "tvban", new List<string> { ann.username, "3" });
            string no = s.rig.Choose(Ann, "tvapp", "Make this channel", "New one");
            Check(s.channel.show == null && s.tv.Make(1, "Another", out string why) == null && why.Contains("cannot broadcast until"), "a ban stops what is on, and no new channel: " + no);
            s.rig.now = s.rig.now.AddDays(3.1d);
            Check(s.tv.BanText(1) == null, "after three days it is over");
            Check(s.tv.Admin("admin", "channels", new List<string>()).Contains("Ann TV") && s.tv.Admin("admin", "items", new List<string>()) == null, "the lists of the admin work");
            Done(s);
        }
    }
}
