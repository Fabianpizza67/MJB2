using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Tv
{
    public sealed class TvVideo
    {
        public long id;
        public long owner;
        public string name;
        public int seconds;
    }

    public sealed partial class TvWorld
    {
        private static bool HasVideos => false;
        private void LoadVideos(LifeData data) { }
        private void AddVideoMenus() { }
        private void KnownVideos(TvMedia media, HashSet<string> known) { }
        private void SecondVideos() { }
        private void CloseVideos() { }
        public TvVideo Video(long id) { return null; }
        public List<TvVideo> VideosOf(long owner) { return new List<TvVideo>(); }
        private string VideoRows(long owner) { return ""; }
        private string VideoCommand(string by, string name, long id, string rest) { return ""; }
        private void FillPlaying(TvChannel c, ref TvHead head) { head.kind = c.playKind; }
    }
}
