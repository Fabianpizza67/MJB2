using System;

namespace CityGame.Life
{
    /// <summary>Television of players: the "tv" block of life.config.json.</summary>
    [Serializable]
    public sealed class TvRules
    {
        [Rule(0d, 50d, "Television: channels that one player may have; 0 = nobody can make one")] public int channels_per_player = 3;
        [Rule(0d, 2000d, "Television: channels of all players together")] public int channels_total = 200;
        [Rule(0d, 50d, "Television: shows that can be live or recorded at the same moment")] public int shows_at_once = 6;
        [Rule(1d, 1440d, "Television: minutes until a show stops by itself")] public float show_minutes = 180f;

        /// <summary>How often a show is sent, and how many people and vehicles a camera can see at once: the nearest ones win.</summary>
        [Rule(2d, 20d, "Television: how often in a second the movements of a show are sent")] public int steps_per_second = 10;
        public int most_people = 24;
        public int most_vehicles = 8;
        public float film_metres = 35f;

        /// <summary>From how close voices are heard: by the microphone in a video camera, one in the hand (also of whoever holds it) and one on a stand.</summary>
        public float camera_mic_metres = 5f;
        public float hand_mic_metres = 2f;
        public float stand_mic_metres = 4f;

        /// <summary>Within this distance of a camera on air everybody sees the sign, also behind the camera.</summary>
        public float sign_metres = 10f;

        [Rule(0d, 200d, "Television: recordings that one player may keep; 0 = nobody can record")] public int recordings_per_player = 10;
        [Rule(1d, 240d, "Television: the longest recording, in minutes")] public float recording_minutes = 30f;
        [Rule(1d, 200d, "Television: the largest recording, in MB")] public int recording_mb = 12;
        [Rule(1d, 100000d, "Television: room for the recordings of one player together, in MB")] public int recordings_mb_per_player = 60;
        [Rule(1d, 1000000d, "Television: room for all recordings together, in MB")] public int recordings_total_mb = 2000;

        [Rule(0d, 200d, "Television: web videos that one player may have, with the ones that wait for an admin; 0 = nobody can send one")] public int videos_per_player = 5;
        [Rule(0d, 50d, "Television: web videos of one player that may wait for an admin at the same time")] public int videos_waiting = 2;
        [Rule(1d, 500d, "Television: the largest web video, in MB")] public int video_mb = 60;
        [Rule(1d, 240d, "Television: the longest web video, in minutes")] public float video_minutes = 15f;
        [Rule(10d, 1800d, "Television: seconds that fetching a web video may take")] public int video_seconds_to_fetch = 180;
        [Rule(1d, 1000000d, "Television: room for all web videos together, in MB")] public int videos_total_mb = 2000;
        [Rule(16d, 20000d, "Television: how fast a web video goes to one player, in KB each second")] public int video_kb_per_second = 400;
        [Rule(16d, 200000d, "Television: how fast web videos go to all players together, in KB each second")] public int video_all_kb_per_second = 2000;

        [Rule(0d, 1000000d, "Television: what must stay free on the disk of the server, in MB")] public int least_free_disk_mb = 3000;
        [Rule(0d, 1000d, "Television: how often somebody may report something on a day")] public int reports_per_day = 10;

        public void Limit()
        {
            RuleFields.Limit(this);
            most_people = Math.Max(1, Math.Min(40, most_people));
            most_vehicles = Math.Max(0, Math.Min(16, most_vehicles));
            film_metres = Math.Max(5f, Math.Min(45f, film_metres));
            camera_mic_metres = Math.Max(0.5f, Math.Min(15f, camera_mic_metres));
            hand_mic_metres = Math.Max(0.5f, Math.Min(15f, hand_mic_metres));
            stand_mic_metres = Math.Max(0.5f, Math.Min(15f, stand_mic_metres));
            sign_metres = Math.Max(2f, Math.Min(45f, sign_metres));
        }
    }

    /// <summary>Migration 047: channels, recordings, web videos, reports, and who may not broadcast. The recordings and videos themselves are files, not rows.</summary>
    public static class TvTables
    {
        /// <summary>play_kind: 0 nothing, 1 a recording, 2 a web video. cut: an admin stopped it.</summary>
        public static readonly LifeTable Channels = new LifeTable("tv_channels", 1, false, 0,
            "id", "account_id", "name", "picture_id", "made_at", "play_kind", "play_id", "play_again", "play_since", "cut");

        public static readonly LifeTable Recordings = new LifeTable("tv_recordings", 1, false, 0,
            "id", "account_id", "channel_id", "name", "seconds", "bytes", "hash", "made_at");

        /// <summary>state: see TvVideoState. link: only text, no computer of a player ever opens it.</summary>
        public static readonly LifeTable Videos = new LifeTable("tv_videos", 1, false, 0,
            "id", "account_id", "name", "link", "state", "ending", "seconds", "bytes", "hash", "note", "sent_at", "decided_at");

        /// <summary>kind: 0 a channel, 1 a recording, 2 a web video.</summary>
        public static readonly LifeTable Reports = new LifeTable("tv_reports", 1, false, 0,
            "id", "at", "reporter_id", "kind", "about_id", "owner_id", "reason", "seen", "is_open");

        public static readonly LifeTable People = new LifeTable("tv_people", 1, false, 0,
            "account_id", "banned_until", "day", "reports");

        public static readonly LifeTable[] All = { Channels, Recordings, Videos, Reports, People };
    }
}
