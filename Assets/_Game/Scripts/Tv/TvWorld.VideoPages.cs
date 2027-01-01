using System.Collections.Generic;
using CityGame.Life;
using CityGame.Tv.Videos;

namespace CityGame.Tv
{
    /// <summary>The pages of web videos: "tvvideos" is the list, "tvvideo:3" one of them. And the list and commands of the admin.</summary>
    public sealed partial class TvWorld
    {
        private void AddVideoMenus()
        {
            life.AddMenu("tvvideos", null, (p, a) => VideosPage(p), VideosAct);
            life.AddMenu("tvvideo", (p, a) => OwnVideo(p, a) == null ? "That video is not there any more." : null, (p, a) => VideoPage(p, OwnVideo(p, a)), (p, a, act, t) => VideoAct(p, OwnVideo(p, a), act, t));
        }

        private TvVideo OwnVideo(LifePlayer player, string arg)
        {
            TvVideo v = Video(NumberIn(arg));
            return v != null && v.owner == player.owner ? v : null;
        }

        private static string StateOf(TvVideo v)
        {
            switch (v.state)
            {
                case TvVideoState.Sent: return "waits for an admin";
                case TvVideoState.Fetching: return "is being fetched";
                case TvVideoState.Waiting: return "an admin is looking at it";
                case TvVideoState.Approved: return "approved";
                case TvVideoState.Rejected: return "not allowed" + (v.note.Length > 0 ? ": " + v.note : string.Empty);
                default: return "could not be used: " + v.note;
            }
        }

        private MenuPage VideosPage(LifePlayer player)
        {
            List<TvVideo> mine = VideosOf(player.owner);
            MenuPage page = new MenuPage
            {
                title = "Your web videos", inputMost = VideoLink.Longest,
                text = "Send in the link of a video file, like https://.../film.mp4. An admin looks at it first. If it is fine, the server keeps its own copy and you can play it on your channels. MP4 with H.264 or WebM with VP8, at most "
                    + Rules.video_mb + " MB and " + Rules.video_minutes.ToString("0") + " minutes. Only send what you made yourself or may use."
            };
            for (int i = 0; i < mine.Count; i++)
            {
                page.Button(mine[i].name + ": " + StateOf(mine[i]), "go tvvideo:" + mine[i].id);
            }
            string no = WhyNoVideo(player.owner);
            if (no == null)
            {
                page.input = "Link of the video file";
                page.Button("Send it in", "typed send");
            }
            else
            {
                page.Line(no);
            }
            return page.Button("Back", "go tvapp");
        }

        private string VideosAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act != "typed send")
            {
                return Go(act);
            }
            return SendVideo(player.owner, typed, out string no) == null ? no : "Sent. You get a message when an admin has looked at it.";
        }

        private MenuPage VideoPage(LifePlayer player, TvVideo v)
        {
            MenuPage page = new MenuPage { title = v.name, text = "This video " + (v.state == TvVideoState.Approved ? "is approved. " + Minutes(v.seconds) + ", " + Mb(v.bytes) + "." : StateOf(v) + ".") };
            if (v.state == TvVideoState.Approved)
            {
                PlayRows(player, page, TvKind.Video, v.id);
            }
            page.input = "Another name";
            page.Button("Change the name", "typed name");
            page.Button("Throw it away", "away", true);
            return page.Button("Back", "go tvvideos");
        }

        private string VideoAct(LifePlayer player, TvVideo v, string act, string typed)
        {
            switch (act)
            {
                case "typed name":
                    RenameVideo(v, typed);
                    return null;
                case "away":
                    DeleteVideo(v);
                    life.GoTo("tvvideos");
                    return "The video is gone.";
                default: return v.state == TvVideoState.Approved ? PlayAct(player, act, TvKind.Video, v.id) : Go(act);
            }
        }

        // ---------------------------------------------------------------- the admin

        private static int Order(TvVideo v)
        {
            return v.state == TvVideoState.Waiting ? 0 : v.state == TvVideoState.Fetching ? 1 : v.state == TvVideoState.Sent ? 2 : v.state == TvVideoState.Failed ? 3 : v.state == TvVideoState.Approved ? 4 : 5;
        }

        /// <summary>For an admin: what there is to decide first.</summary>
        public List<TvVideo> VideosToShow(long owner)
        {
            List<TvVideo> all = VideosOf(owner);
            all.Sort((a, b) => Order(a) != Order(b) ? Order(a).CompareTo(Order(b)) : a.id.CompareTo(b.id));
            return all;
        }

        private string VideoRows(long owner)
        {
            List<TvVideo> all = VideosToShow(owner);
            List<string> lines = new List<string> { VideosWaiting + " web videos wait for you. The copies take " + Mb(VideoBytes()) + " of " + Rules.videos_total_mb + " MB." };
            for (int i = 0; i < all.Count && i < MostRows; i++)
            {
                TvVideo v = all[i];
                lines.Add(v.id + "\t" + life.Person(v.owner).username + "\t" + Cell(v.name) + "\t" + (v.state == TvVideoState.Sent ? "only a link" : v.state == TvVideoState.Fetching ? "is being fetched" : v.state == TvVideoState.Waiting ? "WATCH IT NOW"
                    : v.state == TvVideoState.Approved ? "approved" : v.state == TvVideoState.Rejected ? "rejected" : "did not work") + "\t" + (v.HasCopy ? Minutes(v.seconds) + ", " + Mb(v.bytes) + "  " : string.Empty)
                    + (v.note.Length > 0 ? Cell(v.note) + "  " : string.Empty) + Cell(v.link));
            }
            return string.Join("\n", lines);
        }

        private string VideoCommand(string by, string name, long id, string rest)
        {
            return name == "fetchvideo" ? FetchVideo(by, id) : name == "approvevideo" ? ApproveVideo(by, id) : RejectVideo(by, id, rest);
        }
    }
}
