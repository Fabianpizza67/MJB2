using System;

namespace CityGame.Life
{
    /// <summary>Pictures of players: the "pictures" block of life.config.json.</summary>
    [Serializable]
    public sealed class PictureRules
    {
        [Rule(0d, 500d, "Pictures: how many one player may have on the server; 0 = nobody can add one")] public int most_per_player = 30;
        [Rule(0d, 200d, "Pictures: how many one player may add in an hour")] public int uploads_per_hour = 15;

        /// <summary>The longest side in dots. Larger pictures are made smaller on the computer of the player.</summary>
        [Rule(64d, 1024d, "Pictures: the longest side, in dots")] public int most_side = 512;

        /// <summary>A file that is sent may not be larger than this.</summary>
        [Rule(100d, 8000d, "Pictures: the largest file that a player may send, in KB")] public int most_upload_kb = 3000;

        /// <summary>All pictures and designs together, and what has to stay free on the disk of the server. Nobody can add anything beyond it.</summary>
        [Rule(1d, 100000d, "Pictures: room for all pictures together, in MB")] public int most_total_mb = 500;
        [Rule(0d, 1000000d, "Pictures: what must stay free on the disk of the server, in MB")] public int least_free_disk_mb = 3000;

        /// <summary>How fast pictures go to one player, and to all together. The rest of the game goes first.</summary>
        [Rule(16d, 20000d, "Pictures: how fast they are sent to one player, in KB each second")] public int send_kb_per_second = 200;
        [Rule(16d, 200000d, "Pictures: how fast they are sent to all players together, in KB each second")] public int send_all_kb_per_second = 3000;

        /// <summary>Pictures that the server keeps ready in memory.</summary>
        public int memory_mb = 32;

        [Rule(0d, 1000d, "Pictures: how many somebody may report on a day")] public int reports_per_day = 10;

        /// <summary>So many reports within so many days that turned out to be wrong, and somebody cannot report for some days.</summary>
        [Rule(1d, 100d, "Pictures: wrong reports until somebody cannot report for a while")] public int wrong_reports = 3;
        [Rule(1d, 1000d, "Pictures: wrong reports are forgotten after this many days")] public float wrong_report_days = 30f;
        [Rule(0d, 1000d, "Pictures: days without reporting after too many wrong reports")] public float report_ban_days = 7f;

        public void Limit()
        {
            RuleFields.Limit(this);
            memory_mb = Math.Max(1, Math.Min(2000, memory_mb));
            most_side = most_side / 4 * 4;
        }
    }

    /// <summary>Migration 046: pictures of players. The pictures themselves are in the table picture_data, which is never read as a whole.</summary>
    public static class PictureTables
    {
        public static readonly LifeTable Pictures = new LifeTable("pictures", 1, false, 0,
            "id", "account_id", "kind", "name", "width", "height", "bytes", "hash", "state", "made_at", "reporter_id", "reported_at");

        /// <summary>Who reported a lot, and whether that was right.</summary>
        public static readonly LifeTable Reporters = new LifeTable("picture_reporters", 1, false, 0,
            "account_id", "day", "reports", "wrong", "wrong_since", "banned_until");
    }
}
