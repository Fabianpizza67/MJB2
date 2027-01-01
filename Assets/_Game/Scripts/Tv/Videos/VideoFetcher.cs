#if UNITY_EDITOR || UNITY_SERVER || CITY_SERVER
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Threading;
using System.Threading.Tasks;
using CityGame.Radio;

namespace CityGame.Tv.Videos
{
    /// <summary>
    /// Gets a web video when an admin asks for it, on another thread. Only in the server program: the game of a player has no code that opens such a link. Every address is
    /// checked by <see cref="VideoLink"/>, also after a redirect, and the number that was checked is the one that is connected to. It stops at once when the file is too
    /// large, takes too long or does not begin like a video. What comes is only a file with another name until <see cref="VideoCheck"/> has looked in it.
    /// </summary>
    public static class VideoFetcher
    {
        private const int MostRedirects = 3;
        private const int Buffer = 64 * 1024;

        /// <summary>For tests: which addresses count as public.</summary>
        internal static Func<IPAddress, bool> IsPublic = VideoLink.IsPublic;
        internal static Func<Uri, bool> MayAsk = VideoLink.MayAsk;

        public static Task<VideoFetched> Fetch(VideoOrder order)
        {
            return Task.Run(() => Get(order));
        }

        private static VideoFetched Get(VideoOrder order)
        {
            VideoFetched result = new VideoFetched();
            string part = TvMedia.PartOf(order.file);
            bool late = false;
            WebConnection web = new WebConnection { MostRedirects = MostRedirects, MayConnect = IsPublic };
            // Waiting for a slow website ends here, wherever it hangs.
            using (Timer clock = new Timer(_ =>
            {
                late = true;
                web.Close();
            }, null, order.seconds * 1000, Timeout.Infinite))
            using (web)
            {
                try
                {
                    web.Open(new Uri(order.link), 0, MayAsk);
                    result.problem = web.Status != 200 ? "The website does not give the whole file." : web.Length > order.mostBytes ? TooLarge(order) : web.ContentType.StartsWith("text/", StringComparison.Ordinal)
                        ? "The link is a web page and not a video file. Use the link of the file itself." : null;
                    if (result.problem == null)
                    {
                        result.problem = Save(web, order, part);
                    }
                }
                catch (WebAnswerException e)
                {
                    result.problem = e.Status >= 400 ? "The website says: " + e.Status + ". The file is not there, or not for everybody." : e.Status >= 300 ? "The link is sent on too often." : "That address is not allowed, or it does not answer like a website.";
                }
                catch (AuthenticationException)
                {
                    result.problem = "The website has no good certificate.";
                }
                catch (Exception e) when (e is IOException || e is SocketException || e is ObjectDisposedException || e is InvalidOperationException || e is UnauthorizedAccessException || e is ArgumentException)
                {
                    result.problem = late ? "It took too long." : "The website does not answer, or the connection broke.";
                }
            }
            if (result.problem == null)
            {
                VideoFacts facts = VideoCheck.Look(part);
                result.problem = facts.problem ?? (facts.seconds > order.mostSeconds + 1d ? "It is " + Math.Ceiling(facts.seconds / 60d) + " minutes long. At most " + Math.Floor(order.mostSeconds / 60d) + "." : null);
                result.ending = facts.ending;
                result.seconds = (int)Math.Ceiling(facts.seconds);
            }
            try
            {
                if (result.problem == null)
                {
                    result.bytes = new FileInfo(part).Length;
                    result.hash = TvMedia.HashOf(part);
                    File.Delete(order.file + "." + result.ending);
                    File.Move(part, order.file + "." + result.ending);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                result.problem = "The server could not keep the file.";
            }
            if (result.problem != null)
            {
                TvMedia.Remove(part);
            }
            return result;
        }

        private static string TooLarge(VideoOrder order)
        {
            return "The file is too large. At most " + order.mostBytes / 1048576 + " MB.";
        }

        private static string Save(WebConnection web, VideoOrder order, string part)
        {
            byte[] buffer = new byte[Buffer];
            long all = 0;
            bool known = false;
            using (FileStream file = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                int at = 0;
                while (true)
                {
                    int n = web.Read(buffer, at, buffer.Length - at);
                    if (n == 0)
                    {
                        break;
                    }
                    at += n;
                    all += n;
                    if (all > order.mostBytes)
                    {
                        return TooLarge(order);
                    }
                    if (!known)
                    {
                        // The first bytes can come in small pieces.
                        if (at < 12)
                        {
                            continue;
                        }
                        if (!VideoCheck.Begins(buffer, at))
                        {
                            return "It is not a video file that we can use. Use MP4 with H.264, or WebM with VP8.";
                        }
                        known = true;
                    }
                    file.Write(buffer, 0, at);
                    at = 0;
                }
            }
            return known ? null : "The file is empty.";
        }
    }
}
#endif
