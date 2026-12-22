using System;
using System.Collections;
using System.Collections.Generic;
using CityGame.Audio;
using CityGame.Radio;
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
    /// The player's radio, the same one on the phone and in the car: live mp3 stations, mp3 files and playlists through <see cref="RadioStream"/>,
    /// ogg files through Unity. The saved list is the player's own and stays on this computer; the built-in stations are in
    /// <see cref="RadioStations"/>. Only http(s) links are opened. The object only exists while something is loading or playing; music goes
    /// on when the phone is put away.
    /// </summary>
    public sealed class PhoneRadio : MonoBehaviour
    {
        public const int MaxStations = 20;
        public const int MaxLink = 400;
        private const ulong MaxBytes = 150UL * 1024UL * 1024UL;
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
        private RadioSpeaker speaker;
        private RadioStream stream;
        private UnityWebRequest request;
        private AudioLowPassFilter muffle;
        private float placeGain = 1f;
        private float usedGain = -1f;

        /// <summary>The car the sound comes from when the player got out of it, else null (the radio is around the player).</summary>
        public static Transform Outside { get; private set; }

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
                    instance.UseVolume();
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
            instance.speaker = go.AddComponent<RadioSpeaker>();
            instance.UseVolume();
            instance.stream = new RadioStream(uri, AudioSettings.outputSampleRate);
            instance.stream.Start();
            instance.speaker.Use(instance.stream);
            instance.source.Play();
        }

        private void UseVolume()
        {
            // The sound of a stream gets its volume in the speaker, an ogg clip in the source.
            float loud = Volume * GameAudio.Gain(SoundGroup.CarMusic) * placeGain;
            usedGain = placeGain;
            speaker.SetVolume(loud);
            source.volume = stream != null || source.clip == null ? 1f : loud;
        }

        /// <summary>The player got out: from now on the sound comes from this car (see <see cref="PlaceSound"/>).</summary>
        public static void PlaceOutside(Transform car)
        {
            Outside = instance != null ? car : null;
        }

        /// <summary>Back in the car: all around the player again.</summary>
        public static void PlaceInside()
        {
            Outside = null;
            PlaceSound(1f, 22000f, 0f);
        }

        /// <summary>How loud, how dull and from which side the sound is at the place of the player.</summary>
        public static void PlaceSound(float gain, float cutoff, float side)
        {
            if (instance == null)
            {
                return;
            }
            instance.placeGain = gain;
            if (Mathf.Abs(gain - instance.usedGain) > 0.002f || gain == 0f && instance.usedGain != 0f)
            {
                instance.UseVolume();
            }
            instance.speaker.SetSide(side);
            bool dull = cutoff < 20000f;
            if (instance.muffle == null)
            {
                if (!dull)
                {
                    return;
                }
                instance.muffle = instance.gameObject.AddComponent<AudioLowPassFilter>();
            }
            instance.muffle.enabled = dull;
            instance.muffle.cutoffFrequency = cutoff;
        }

        private void OnEnable()
        {
            GameAudio.Changed += UseVolume;
        }

        private void OnDisable()
        {
            GameAudio.Changed -= UseVolume;
        }

        private void Update()
        {
            if (stream == null)
            {
                return;
            }
            stream.Tick();
            if (stream.Ogg != null)
            {
                Uri file = stream.Ogg;
                CloseStream();
                StartCoroutine(RunOgg(file));
            }
            else if (stream.Error != null)
            {
                Fail(stream.Error);
            }
            else if (stream.Ended)
            {
                Stop();
            }
            else
            {
                State = stream.Flowing ? RadioState.Playing : RadioState.Loading;
            }
        }

        private void CloseStream()
        {
            speaker.Use(null);
            stream.Stop();
            stream = null;
        }

        public static void Stop()
        {
            if (instance != null)
            {
                if (instance.stream != null)
                {
                    // At once, not at the end of the frame when the object goes.
                    instance.CloseStream();
                }
                Destroy(instance.gameObject);
                instance = null;
            }
            State = RadioState.Off;
            Error = null;
            Outside = null;
        }

        private static void Fail(string problem)
        {
            Stop();
            State = RadioState.Failed;
            Error = problem;
        }

        /// <summary>An ogg file, with Unity's own player.</summary>
        private IEnumerator RunOgg(Uri uri)
        {
            request = UnityWebRequestMultimedia.GetAudioClip(uri, AudioType.OGGVORBIS);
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
                Fail(RadioTexts.NotSafe);
                yield break;
            }
            float startedAt = Time.unscaledTime;
            while (!work.isDone && request.downloadedBytes < StartBytes)
            {
                if (request.downloadedBytes == 0 && Time.unscaledTime - startedAt > ConnectSeconds)
                {
                    Fail(RadioTexts.NotReachable);
                    yield break;
                }
                yield return null;
            }
            if (request.result != UnityWebRequest.Result.InProgress && request.result != UnityWebRequest.Result.Success)
            {
                Fail(RadioTexts.NotReachable);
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
                Fail(RadioTexts.NotSupported);
                yield break;
            }
            source.clip = clip;
            UseVolume();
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
            if (stream != null)
            {
                CloseStream();
            }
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
