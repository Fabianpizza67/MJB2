using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Network;
using CityGame.Tv;
using CityGame.Tv.Scene;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Web videos that an admin approved, from the server to who stands near a television that plays one. The player's computer asks for a piece at a time, so there is never
    /// more under way than the game can have beside everything else. It never hears where the video came from.
    /// </summary>
    public sealed partial class LifeNet
    {
        private const int VideoPart = 8 * 1024;

        /// <summary>How much one question asks for.</summary>
        public const int VideoPiece = 64 * 1024;

        private sealed class Showing
        {
            public long id;
            public FileStream file;
            public long at;
            public long to;
            public float room;
            public float last;
        }

        private readonly Dictionary<ulong, Showing> showings = new Dictionary<ulong, Showing>();
        private readonly List<ulong> showingGone = new List<ulong>();
        private readonly byte[] videoPart = new byte[VideoPart];
        private float videoRoom;

        private void EndVideos()
        {
            foreach (Showing s in showings.Values)
            {
                s.file?.Dispose();
            }
            showings.Clear();
        }

        /// <summary>Client, an admin: what is the copy of this video? The answer goes to <see cref="TvReview"/>.</summary>
        public void AskVideo(long id)
        {
            VideoAskRpc(id);
        }

        /// <summary>Client: the next piece of a copy, from this byte.</summary>
        public void WantVideo(long id, long from)
        {
            VideoWantRpc(id, from);
        }

        [Rpc(SendTo.Server)]
        private void VideoAskRpc(long id, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || !IsPictureAdmin(sender))
            {
                return;
            }
            TvVideo v = life.Tv.Video(id);
            bool may = life.Tv.MayHave(sender, v, true);
            VideoHeadRpc(id, may ? v.hash : string.Empty, may ? v.ending : string.Empty, may ? v.bytes : 0, RpcTarget.Single(sender, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server)]
        private void VideoWantRpc(long id, long from, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Picture) || life == null || !here.Contains(sender))
            {
                return;
            }
            TvVideo v = life.Tv.Video(id);
            if (!life.Tv.MayHave(sender, v, IsPictureAdmin(sender)) || from < 0 || from >= v.bytes)
            {
                StopShowing(sender);
                return;
            }
            if (!showings.TryGetValue(sender, out Showing s))
            {
                showings.Add(sender, s = new Showing());
            }
            if (s.id != id || s.file == null)
            {
                s.file?.Dispose();
                s.file = null;
                s.id = id;
                try
                {
                    s.file = new FileStream(life.Tv.FileOf(v), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    LifeWorld.Log("Television: web video " + id + " cannot be read (" + e.GetType().Name + ").");
                    return;
                }
            }
            s.at = from;
            s.to = Math.Min(Math.Min(from + VideoPiece, v.bytes), s.file.Length);
            s.last = Time.unscaledTime;
        }

        private void StopShowing(ulong client)
        {
            if (showings.TryGetValue(client, out Showing s))
            {
                s.file?.Dispose();
                showings.Remove(client);
            }
        }

        private void TickVideos()
        {
            if (showings.Count == 0)
            {
                return;
            }
            float dt = Time.unscaledDeltaTime;
            TvRules r = life.config.tv;
            videoRoom = Mathf.Min(videoRoom + dt * r.video_all_kb_per_second * 1024f, Mathf.Max(VideoPart, r.video_all_kb_per_second * 256f));
            foreach (KeyValuePair<ulong, Showing> pair in showings)
            {
                Showing s = pair.Value;
                if (!here.Contains(pair.Key) || Time.unscaledTime - s.last > 30f || s.file == null)
                {
                    showingGone.Add(pair.Key);
                    continue;
                }
                s.room = Mathf.Min(s.room + dt * r.video_kb_per_second * 1024f, 3f * VideoPart);
                while (s.at < s.to && s.room >= VideoPart && videoRoom >= VideoPart)
                {
                    s.file.Position = s.at;
                    int n = s.file.Read(videoPart, 0, (int)Math.Min(VideoPart, s.to - s.at));
                    if (n <= 0)
                    {
                        showingGone.Add(pair.Key);
                        break;
                    }
                    byte[] part = new byte[n];
                    Buffer.BlockCopy(videoPart, 0, part, 0, n);
                    VideoPartRpc(s.id, s.at, part, RpcTarget.Single(pair.Key, RpcTargetUse.Temp));
                    TvBytes += n;
                    s.at += n;
                    s.room -= n;
                    videoRoom -= n;
                }
            }
            for (int i = 0; i < showingGone.Count; i++)
            {
                StopShowing(showingGone[i]);
            }
            showingGone.Clear();
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void VideoHeadRpc(long id, string hash, string ending, long bytes, RpcParams rpcParams)
        {
            TvReview.OnHead(id, hash, ending, bytes);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void VideoPartRpc(long id, long from, byte[] part, RpcParams rpcParams)
        {
            TvCame += part?.Length ?? 0;
            TvCopies.OnPart(id, from, part);
        }
    }
}
