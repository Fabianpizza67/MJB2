using CityGame.Audio;
using CityGame.Core;
using CityGame.Settings;
using CityGame.Voice;
using UnityEngine;
using UnityEngine.Video;

namespace CityGame.Tv.Scene
{
    /// <summary>Plays a copy of a web video from the disk, in a picture of 16 to 9, with its sound out of the television.</summary>
    internal sealed class TvFilm
    {
        /// <summary>How far the picture may be away from where it should be before it jumps.</summary>
        private const double Apart = 2d;

        private readonly GameObject root;
        private readonly VideoPlayer player;
        private readonly AudioSource sound;
        private readonly AudioLowPassFilter muffled;
        private RenderTexture picture;
        private float nextCheck;
        private float nextLook;
        private bool behind;

        public bool Broken { get; private set; }

        /// <summary>How many of these may run at the same time.</summary>
        public static int MostOf(GraphicsPreset level)
        {
            return level == GraphicsPreset.Low || level == GraphicsPreset.Medium ? 1 : level == GraphicsPreset.High ? 2 : 3;
        }

        private static int Wide(GraphicsPreset level)
        {
            return level == GraphicsPreset.Low ? 480 : level == GraphicsPreset.Medium ? 640 : level == GraphicsPreset.High ? 960 : 1280;
        }

        /// <param name="near">The sound comes out of a place in the room. Without it: from everywhere, for an admin who looks at it.</param>
        public TvFilm(string file, bool near)
        {
            root = new GameObject("TelevisionVideo");
            Object.DontDestroyOnLoad(root);
            sound = root.AddComponent<AudioSource>();
            sound.playOnAwake = false;
            sound.spatialBlend = near ? 1f : 0f;
            sound.rolloffMode = AudioRolloffMode.Custom;
            sound.SetCustomCurve(AudioSourceCurveType.CustomRolloff, VoiceAcoustics.Rolloff());
            sound.maxDistance = TvVoices.Hear;
            sound.dopplerLevel = 0f;
            sound.volume = 0f;
            muffled = root.AddComponent<AudioLowPassFilter>();
            muffled.cutoffFrequency = 22000f;
            int wide = Wide(QualityTier.Exact);
            picture = new RenderTexture(wide, wide * 9 / 16, 0, RenderTextureFormat.ARGB32) { name = "Television video", hideFlags = HideFlags.DontSave };
            picture.Create();
            player = root.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.waitForFirstFrame = true;
            player.skipOnDrop = true;
            player.source = VideoSource.Url;
            player.url = file;
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = picture;
            player.aspectRatio = VideoAspectRatio.FitInside;
            player.audioOutputMode = VideoAudioOutputMode.AudioSource;
            player.controlledAudioTrackCount = 1;
            player.EnableAudioTrack(0, true);
            player.SetTargetAudioSource(0, sound);
            player.errorReceived += OnError;
            player.Prepare();
        }

        private void OnError(VideoPlayer from, string message)
        {
            Debug.LogWarning("A video on television cannot be played on this computer: " + message);
            Broken = true;
        }

        /// <summary>There is something to see.</summary>
        public Texture Picture => player != null && player.isPrepared && player.frame >= 0 ? picture : null;
        public double Time => player.isPrepared ? player.time : 0d;
        public double Length => player.isPrepared ? player.length : 0d;
        public bool Plays => player.isPlaying;

        /// <summary>At the television: at which second it has to be.</summary>
        public void Step(double second, Vector3 at, Vector3 ears)
        {
            if (!player.isPrepared || Broken)
            {
                return;
            }
            float now = UnityEngine.Time.unscaledTime;
            if (!player.isPlaying)
            {
                player.time = second;
                player.Play();
                nextCheck = now + 3f;
            }
            else if (now >= nextCheck)
            {
                nextCheck = now + 3f;
                if (System.Math.Abs(player.time - second) > Apart && player.canSetTime && second < player.length - 1d)
                {
                    player.time = second;
                }
            }
            if (now >= nextLook)
            {
                nextLook = now + 0.4f;
                behind = Physics.Linecast(ears, at, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && (hit.point - at).sqrMagnitude > 0.5f
                    && hit.collider.GetComponentInParent<Unity.Netcode.NetworkObject>() == null;
            }
            root.transform.position = at;
            VoiceAcoustics.Muffle(QualityTier.Current, false, behind, false, false, out float gain, out float cutoff, out bool blocked);
            sound.volume = Mathf.MoveTowards(sound.volume, blocked ? 0f : gain * GameAudio.Gain(SoundGroup.Effects), 2f * UnityEngine.Time.unscaledDeltaTime);
            muffled.cutoffFrequency = cutoff;
        }

        /// <summary>For an admin: on or off, at this loudness.</summary>
        public void Run(bool on, float loud)
        {
            sound.volume = loud;
            if (player.isPrepared && on != player.isPlaying)
            {
                if (on)
                {
                    player.Play();
                }
                else
                {
                    player.Pause();
                }
            }
        }

        public void Jump(double second)
        {
            if (player.isPrepared && player.canSetTime)
            {
                player.time = second;
            }
        }

        public void Rest()
        {
            if (player.isPlaying)
            {
                player.Pause();
            }
        }

        public void Free()
        {
            player.errorReceived -= OnError;
            player.Stop();
            Object.Destroy(root);
            picture.Release();
            Object.Destroy(picture);
        }
    }
}
