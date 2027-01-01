using CityGame.Core;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Tv.Scene
{
    /// <summary>In the F10 window: an admin watches the copy that the server has of a web video, before anybody else can. It is gone from this computer when they stop looking.</summary>
    public sealed class TvReview : MonoBehaviour, IVisualOnly
    {
        private const float High = 230f;
        private static TvReview instance;
        private static long id;
        private static string hash = string.Empty;
        private static string ending = string.Empty;
        private static long bytes;
        private static bool answered;
        private TvFilm film;
        private bool plays = true;
        private float loud = 0.5f;
        private float drawn;

        public static void OnHead(long video, string newHash, string newEnding, long size)
        {
            if (video == id)
            {
                hash = newHash;
                ending = newEnding;
                bytes = size;
                answered = true;
            }
        }

        /// <summary>Draws it in the window, with its buttons. 0: nothing is chosen.</summary>
        public static void Draw(long video)
        {
            if (video <= 0)
            {
                GUILayout.Label("Select a video to watch the copy of the server here. Fetch it first.");
                return;
            }
            if (instance == null)
            {
                GameObject go = new GameObject("TelevisionReview");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<TvReview>();
            }
            instance.Show(video);
        }

        /// <summary>The list was asked again: a copy may have come.</summary>
        public static void Again()
        {
            if (id != 0 && bytes == 0)
            {
                answered = false;
                LifeNet.Instance?.AskVideo(id);
            }
        }

        private void Show(long video)
        {
            drawn = Time.unscaledTime;
            if (video != id && Event.current.type == EventType.Layout)
            {
                Stop();
                id = video;
                answered = false;
                LifeNet.Instance?.AskVideo(id);
            }
            TvCopy copy = bytes > 0 && video == id ? TvCopies.Get(id, hash, ending, bytes) : null;
            string text = !answered ? "One moment..." : bytes == 0 ? "The server has no copy of video " + video + ". Fetch it first." : copy == null || copy.failed ? "The copy did not come over well. Select it again."
                : !copy.ready ? "Getting the copy of the server: " + copy.Percent + "%" : film != null && film.Broken ? "This computer cannot play it. Players with a computer like this cannot either." : string.Empty;
            if (copy != null && copy.ready && film == null && Event.current.type == EventType.Layout)
            {
                film = new TvFilm(copy.file, false);
                plays = true;
            }
            Rect at = GUILayoutUtility.GetRect(High * 16f / 9f, High, GUILayout.ExpandWidth(true));
            GUI.Box(at, text);
            if (film != null && film.Picture != null && text.Length == 0)
            {
                GUI.DrawTexture(at, film.Picture, ScaleMode.ScaleToFit, false);
            }
            GUILayout.BeginHorizontal();
            GUI.enabled = film != null && !film.Broken;
            if (GUILayout.Button(plays ? "Pause" : "Play", GUILayout.Width(80f)))
            {
                plays = !plays;
            }
            double length = film?.Length ?? 0d;
            float second = (float)(film?.Time ?? 0d);
            float to = GUILayout.HorizontalSlider(second, 0f, Mathf.Max(1f, (float)length), GUILayout.ExpandWidth(true));
            if (Mathf.Abs(to - second) > 1f)
            {
                film?.Jump(to);
            }
            GUILayout.Label((int)second / 60 + ":" + ((int)second % 60).ToString("00") + " of " + (int)length / 60 + ":" + ((int)length % 60).ToString("00"), GUILayout.Width(110f));
            GUILayout.Label("Sound", GUILayout.Width(50f));
            loud = GUILayout.HorizontalSlider(loud, 0f, 1f, GUILayout.Width(110f));
            GUI.enabled = true;
            GUILayout.EndHorizontal();
        }

        private void Update()
        {
            TvCopies.Tick();
            film?.Run(plays, loud);
            if (id != 0 && Time.unscaledTime - drawn > 1f)
            {
                Stop();
            }
        }

        private void Stop()
        {
            film?.Free();
            film = null;
            if (id != 0 && !TvClient.Plays(id))
            {
                TvCopies.Erase(id);
            }
            id = 0;
            bytes = 0;
            hash = ending = string.Empty;
        }

        private void OnDestroy()
        {
            Stop();
            instance = null;
        }
    }
}
