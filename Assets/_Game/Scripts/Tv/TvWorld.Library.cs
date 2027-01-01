using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Tv
{
    /// <summary>The pages of recordings: "tvtapes" is the list, "tvtape:3" one of them. Those of web videos are in TvWorld.Videos.cs.</summary>
    public sealed partial class TvWorld
    {
        private void AddLibraryMenus()
        {
            life.AddMenu("tvtapes", null, (p, a) => TapesPage(p), (p, a, act, t) => Go(act));
            life.AddMenu("tvtape", (p, a) => OwnTape(p, a) == null ? "That recording is not there any more." : null, (p, a) => TapePage(p, OwnTape(p, a)), (p, a, act, t) => TapeAct(p, OwnTape(p, a), act, t));
            AddVideoMenus();
        }

        private TvRecording OwnTape(LifePlayer player, string arg)
        {
            TvRecording r = Recording(NumberIn(arg));
            return r != null && r.owner == player.owner ? r : null;
        }

        private MenuPage TapesPage(LifePlayer player)
        {
            List<TvRecording> mine = RecordingsOf(player.owner);
            MenuPage page = new MenuPage { title = "Your recordings", text = mine.Count + " of at most " + Rules.recordings_per_player + ", " + Mb(RecordingBytes(player.owner)) + " of " + Rules.recordings_mb_per_player + " MB. They keep movements, actions and voices. They play on your own channels." };
            for (int i = 0; i < mine.Count; i++)
            {
                page.Button(mine[i].name + " (" + Minutes(mine[i].seconds) + ", " + Short(mine[i].at) + ")", "go tvtape:" + mine[i].id);
            }
            if (mine.Count == 0)
            {
                page.Line("Nothing yet. Choose \"Record it\" when you make a show.");
            }
            return page.Button("Back", "go tvapp");
        }

        /// <summary>A button for every own channel to play something on, once or again and again.</summary>
        private void PlayRows(LifePlayer player, MenuPage page, TvKind kind, long id)
        {
            List<TvChannel> mine = Of(player.owner);
            for (int i = 0; i < mine.Count; i++)
            {
                TvChannel c = mine[i];
                if (c.playKind == kind && c.playId == id)
                {
                    page.Button("Stop it on " + c.name, "stop " + c.id);
                }
                else if (!c.cut)
                {
                    page.Button("Play it on " + c.name, "once " + c.id);
                    page.Button("Play it on " + c.name + ", again and again", "loop " + c.id);
                }
            }
            if (mine.Count == 0)
            {
                page.Line("Make a channel first.");
            }
        }

        private string PlayAct(LifePlayer player, string act, TvKind kind, long id)
        {
            long once = After(act, "once");
            long loop = After(act, "loop");
            long stop = After(act, "stop");
            TvChannel c = Find(once > 0 ? once : loop > 0 ? loop : stop);
            if (c == null || c.owner != player.owner)
            {
                return Go(act);
            }
            if (stop > 0)
            {
                StopPlaying(c);
                return null;
            }
            string no = BanText(player.owner) ?? (c.cut ? "An admin stopped this channel." : null);
            if (no == null)
            {
                Play(c, kind, id, loop > 0);
            }
            return no ?? "It is on " + c.name + " now" + (c.show != null && c.show.live ? ", as soon as your show is over." : ".");
        }

        private MenuPage TapePage(LifePlayer player, TvRecording r)
        {
            MenuPage page = new MenuPage { title = r.name, text = Minutes(r.seconds) + ", " + Mb(r.bytes) + ", made " + Short(r.at) + "." };
            PlayRows(player, page, TvKind.Recording, r.id);
            page.input = "Another name";
            page.Button("Change the name", "typed name");
            page.Button("Throw it away", "away", true);
            return page.Button("Back", "go tvtapes");
        }

        private string TapeAct(LifePlayer player, TvRecording r, string act, string typed)
        {
            switch (act)
            {
                case "typed name":
                    RenameRecording(r, typed);
                    return null;
                case "away":
                    DeleteRecording(r);
                    life.GoTo("tvtapes");
                    return "The recording is gone.";
                default: return PlayAct(player, act, TvKind.Recording, r.id);
            }
        }
    }
}
