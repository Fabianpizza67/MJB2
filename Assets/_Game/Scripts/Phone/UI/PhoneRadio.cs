using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace CityGame.Phones.UI
{
    public enum RadioState : byte
    {
        Off = 0,
        Loading = 1,
        Playing = 2,
        Failed = 3
    }

    /// <summary>
    /// Plays an mp3 or ogg link the player typed in. The station list is the player's own and stays on this computer. Only http(s) links
    /// are opened. A live stream never ends and is kept in memory by Unity, so it stops by itself at <see cref="MaxBytes"/>.
    /// The object only exists while something is loading or playing; music goes on when the phone is put away.
    /// </summary>
    public sealed class PhoneRadio : MonoBehaviour
    {
        public const int MaxStations = 20;
        public const int MaxLink = 400;
        public const ulong MaxBytes = 150UL * 1024UL * 1024UL;
        private const ulong StartBytes = 192UL * 1024UL;
        private const int ConnectSeconds = 15;
        private const string KeyStations = "phone.radio.stations";
        private const string KeyVolume = "phone.radio.volume";

        [Serializable]
        public sealed class Station
        {
            public string name;
            public string link;
        }

        [Serializable]
        private sealed class StationList
        {
            public List<Station> items = new List<Station>();
        }

        private static PhoneRadio instance;
        private static StationList stations;
        private static float volume = -1f;

        private AudioSource source;
        private UnityWebRequest request;

        public static RadioState State { get; private set; }

        public static string Error { get; private set; }

        public static string Link { get; private set; }

        public static List<Station> Stations
        {
            get
            {
                if (stations == null)
                {
                    try
                    {
                        stations = JsonUtility.FromJson<StationList>(PlayerPrefs.GetString(KeyStations, "{}"));
                    }
                    catch (ArgumentException)
                    {
                        stations = null;
                    }
                    stations = stations ?? new StationList();
                    stations.items = stations.items ?? new List<Station>();
                }
                return stations.items;
            }
        }

        public static float Volume
        {
            get
            {
                if (volume < 0f)
                {
                    volume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyVolume, 0.5f));
                }
                return volume;
            }
            set
            {
                volume = Mathf.Clamp01(value);
                PlayerPrefs.SetFloat(KeyVolume, volume);
                if (instance != null)
                {
                    instance.source.volume = volume;
                }
            }
        }

        public static void SaveStations()
        {
            PlayerPrefs.SetString(KeyStations, JsonUtility.ToJson(stations));
            PlayerPrefs.Save();
        }

        /// <summary>A usable link, or null with the reason.</summary>
        public static Uri Check(string link, out string problem)
        {
            problem = null;
            string text = (link ?? string.Empty).Trim();
            if (text.Length == 0)
            {
                problem = "Paste a link first.";
                return null;
            }
            if (text.Length > MaxLink || !Uri.TryCreate(text, UriKind.Absolute, out Uri uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                problem = "That is not a web link (https://...).";
                return null;
            }
            return uri;
        }

        public static AudioType TypeOf(Uri uri)
        {
            return uri.AbsolutePath.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase) || uri.AbsolutePath.EndsWith(".oga", StringComparison.OrdinalIgnoreCase)
                ? AudioType.OGGVORBIS : AudioType.MPEG;
        }

        public static void Play(string link)
        {
            Stop();
            Uri uri = Check(link, out string problem);
            if (uri == null)
            {
                Fail(problem);
                return;
            }
            Link = link.Trim();
            State = RadioState.Loading;
            GameObject go = new GameObject("PhoneRadio") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PhoneRadio>();
            instance.source = go.AddComponent<AudioSource>();
            instance.source.spatialBlend = 0f;
            instance.source.bypassListenerEffects = true;
            instance.source.playOnAwake = false;
            instance.source.volume = Volume;
            instance.StartCoroutine(instance.Run(uri));
        }

        public static void Stop()
        {
            if (instance != null)
            {
                Destroy(instance.gameObject);
                instance = null;
            }
            State = RadioState.Off;
            Error = null;
        }

        private static void Fail(string problem)
        {
            Stop();
            State = RadioState.Failed;
            Error = problem;
        }

        private IEnumerator Run(Uri uri)
        {
            request = UnityWebRequestMultimedia.GetAudioClip(uri, TypeOf(uri));
            DownloadHandlerAudioClip download = (DownloadHandlerAudioClip)request.downloadHandler;
            download.streamAudio = true;
            UnityWebRequestAsyncOperation work;
            try
            {
                work = request.SendWebRequest();
            }
            catch (InvalidOperationException)
            {
                // Unity refuses plain http in release builds.
                Fail("This link is not safe (http). Use an https link.");
                yield break;
            }
            float startedAt = Time.unscaledTime;
            while (!work.isDone && request.downloadedBytes < StartBytes)
            {
                if (request.downloadedBytes == 0 && Time.unscaledTime - startedAt > ConnectSeconds)
                {
                    Fail("No answer from that link.");
                    yield break;
                }
                yield return null;
            }
            if (request.result != UnityWebRequest.Result.InProgress && request.result != UnityWebRequest.Result.Success)
            {
                Fail(request.responseCode >= 400 ? "The link does not work (error " + request.responseCode + ")." : "The link could not be opened.");
                yield break;
            }
            AudioClip clip = null;
            try
            {
                clip = download.audioClip;
            }
            catch (InvalidOperationException)
            {
                clip = null;
            }
            float waitUntil = Time.unscaledTime + ConnectSeconds;
            while (clip != null && clip.loadState == AudioDataLoadState.Loading && Time.unscaledTime < waitUntil)
            {
                yield return null;
            }
            if (clip == null || clip.loadState == AudioDataLoadState.Failed || clip.channels == 0)
            {
                Fail("This link is not an mp3 or ogg sound.");
                yield break;
            }
            source.clip = clip;
            source.Play();
            State = RadioState.Playing;
            float quietSince = Time.unscaledTime;
            while (true)
            {
                if (source.isPlaying)
                {
                    quietSince = Time.unscaledTime;
                }
                else if (work.isDone || Time.unscaledTime - quietSince > ConnectSeconds)
                {
                    break;
                }
                else
                {
                    // The stream was slower than the music: go on when there is more.
                    source.UnPause();
                }
                if (request.downloadedBytes > MaxBytes)
                {
                    Fail("Stopped after a long time to save memory. Press play to go on.");
                    yield break;
                }
                yield return null;
            }
            Stop();
        }

        private void OnDestroy()
        {
            AudioClip clip = source != null ? source.clip : null;
            if (request != null)
            {
                request.Abort();
                request.Dispose();
                request = null;
            }
            if (clip != null)
            {
                Destroy(clip);
            }
        }
    }
}
