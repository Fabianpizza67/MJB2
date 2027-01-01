namespace CityGame.Tv.Videos
{
    /// <summary>What an admin wants to be fetched, and how much of it at most.</summary>
    public sealed class VideoOrder
    {
        public string link;

        /// <summary>Where it has to be, without an ending.</summary>
        public string file;
        public long mostBytes;
        public double mostSeconds;
        public int seconds;
    }

    /// <summary>What came of it: a file that was looked into, or the reason why not.</summary>
    public sealed class VideoFetched
    {
        public string problem;
        public string ending = string.Empty;
        public int seconds;
        public long bytes;
        public string hash = string.Empty;
    }
}
