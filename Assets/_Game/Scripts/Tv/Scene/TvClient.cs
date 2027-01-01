using System.Collections.Generic;
using CityGame.Core;
using CityGame.Furniture;
using CityGame.Housing;
using CityGame.Housing.Scene;
using CityGame.Life;
using CityGame.Pictures.Scene;
using CityGame.Player;
using CityGame.Settings;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>
    /// Television of players on this computer. It tells the server which televisions are near and which are in view, and gives what comes back to the screens. Without a
    /// television near, nothing is asked, sent or drawn.
    /// </summary>
    public static class TvClient
    {
        private const float LookEvery = 0.25f;
        private const float TellEvery = 5f;
        private const float KeepSeconds = 5f;

        /// <summary>A screen that was in view a moment ago still counts: looking away for a second does not begin it again.</summary>
        private const float SeenSeconds = 3f;

        private static readonly Dictionary<long, TvScreen> Screens = new Dictionary<long, TvScreen>();
        private static readonly Dictionary<long, float> SeenAt = new Dictionary<long, float>();
        private static readonly Dictionary<long, Vector3> Places = new Dictionary<long, Vector3>();
        private static readonly List<HomePiece> Around = new List<HomePiece>();
        private static readonly List<long> Old = new List<long>();

        /// <summary>The channels with a web video that may run now: the nearest ones.</summary>
        private static readonly List<long> Films = new List<long>();
        private static long[] told = new long[0];
        private static bool[] toldSees = new bool[0];
        private static float nextLook;
        private static float nextTell;

        /// <summary>What a camera or microphone near this player does now.</summary>
        public static TvSign Sign { get; private set; }

        /// <summary>The channel of that camera.</summary>
        public static string SignChannel { get; private set; } = string.Empty;

        /// <summary>Since when, for a short flash when it begins.</summary>
        public static float SignSince { get; private set; }

        public static int ScreenCount => Screens.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Forget()
        {
            Screens.Clear();
            SeenAt.Clear();
            Places.Clear();
            Films.Clear();
            told = new long[0];
            toldSees = new bool[0];
            Sign = default;
            SignChannel = string.Empty;
            nextLook = nextTell = 0f;
        }

        public static void Clear()
        {
            foreach (TvScreen s in Screens.Values)
            {
                s.Free();
            }
            Forget();
            TvCopies.Clear();
            TvLights.Clear();
        }

        internal static TvScreen Of(long channel)
        {
            return Screens.TryGetValue(channel, out TvScreen s) ? s : null;
        }

        /// <summary>A television near here plays this web video.</summary>
        internal static bool Plays(long video)
        {
            foreach (TvScreen s in Screens.Values)
            {
                if (s.Head.kind == TvKind.Video && s.Head.video == video)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>For tests: parts with movements that came for a channel.</summary>
        public static int StepsOf(long channel)
        {
            return Of(channel)?.Steps ?? 0;
        }

        internal static void OnPart(long channel, TvPart part, byte[] data)
        {
            if (data != null)
            {
                Of(channel)?.Part(part, data);
            }
        }

        internal static void OnSign(TvSign sign, string channel)
        {
            if (sign != 0 && Sign == 0)
            {
                SignSince = Time.unscaledTime;
            }
            Sign = sign;
            SignChannel = channel ?? string.Empty;
        }

        private static bool Ears(out Vector3 at)
        {
            Camera view = HeadlessMode.Active ? null : Camera.main;
            NetworkObject self = view == null && NetworkManager.Singleton != null ? PlayerRegistry.Get(NetworkManager.Singleton.LocalClientId) : null;
            at = view != null ? view.transform.position : self != null ? self.transform.position + Vector3.up * 1.6f : Vector3.zero;
            return view != null || self != null;
        }

        /// <summary>Client, every frame.</summary>
        public static void Tick()
        {
            if (NetworkManager.Singleton == null || !NetworkManager.Singleton.IsClient || !Ears(out Vector3 ears))
            {
                return;
            }
            if (Time.unscaledTime >= nextLook)
            {
                nextLook = Time.unscaledTime + LookEvery;
                Look(ears);
            }
            foreach (KeyValuePair<long, TvScreen> pair in Screens)
            {
                Vector3? at = Places.TryGetValue(pair.Key, out Vector3 place) ? place : (Vector3?)null;
                pair.Value.voices.Step(at, ears);
                pair.Value.Film(at, ears, Films.Contains(pair.Key));
            }
            TvCopies.Tick();
        }

        private static void Look(Vector3 ears)
        {
            float now = Time.unscaledTime;
            HomeScene.Screens(ears, TvVoices.Hear, TvWorld.MostScreens, Around);
            Places.Clear();
            Films.Clear();
            int most = TvFilm.MostOf(QualityTier.Exact);
            bool differs = Around.Count != told.Length;
            for (int i = 0; i < Around.Count; i++)
            {
                HomePiece p = Around[i];
                if (HeadlessMode.Active || CameraFeeds.Sees(p.channel))
                {
                    SeenAt[p.channel] = now;
                }
                bool sees = SeenAt.TryGetValue(p.channel, out float seen) && now - seen < SeenSeconds;
                if (!Screens.TryGetValue(p.channel, out TvScreen s))
                {
                    Screens.Add(p.channel, s = new TvScreen(p.channel));
                    differs = true;
                }
                s.needed = now;
                if (s.Head.kind == TvKind.Video && Films.Count < most && !Films.Contains(p.channel))
                {
                    Films.Add(p.channel);
                }
                if (!Places.ContainsKey(p.channel))
                {
                    // The list begins with the nearest.
                    Places.Add(p.channel, HousingWorld.PlaceOf(p) + Vector3.up * FurnitureBook.Of(p.item).height * 0.5f);
                }
                differs = differs || told[i] != p.id || toldSees[i] != sees;
            }
            if (differs || Around.Count > 0 && now >= nextTell)
            {
                nextTell = now + TellEvery;
                Tell(now);
            }
            Old.Clear();
            foreach (KeyValuePair<long, TvScreen> pair in Screens)
            {
                if (now - pair.Value.needed > KeepSeconds)
                {
                    Old.Add(pair.Key);
                }
            }
            for (int i = 0; i < Old.Count; i++)
            {
                Screens[Old[i]].Free();
                Screens.Remove(Old[i]);
                SeenAt.Remove(Old[i]);
            }
        }

        private static void Tell(float now)
        {
            if (told.Length != Around.Count)
            {
                told = new long[Around.Count];
                toldSees = new bool[Around.Count];
            }
            for (int i = 0; i < told.Length; i++)
            {
                told[i] = Around[i].id;
                toldSees[i] = SeenAt.TryGetValue(Around[i].channel, out float seen) && now - seen < SeenSeconds;
            }
            LifeNet.Instance?.WatchTv(told, toldSees);
        }
    }
}
