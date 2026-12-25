using System;
using CityGame.Audio;
using CityGame.Phones.UI;
using CityGame.Radio;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>
    /// The music on a yacht: every computer near it plays the station that was chosen on board. The own radio of a player goes first: while that plays
    /// this one is quiet.
    /// </summary>
    public sealed class BoatMusic : MonoBehaviour
    {
        private const float Reach = 38f;
        private const float RetrySeconds = 20f;

        private BoatNet boat;
        private GameObject player;
        private AudioSource source;
        private RadioSpeaker speaker;
        private RadioStream stream;
        private int playing;
        private float waitUntil;

        public void Set(BoatNet owner)
        {
            boat = owner;
        }

        /// <summary>The name of a station, null for silence.</summary>
        public static string NameOf(int station)
        {
            return station > 0 && station <= RadioStations.All.Count ? RadioStations.All[station - 1].name : null;
        }

        private void Update()
        {
            Camera eye = Camera.main;
            float far = eye != null ? Vector3.Distance(eye.transform.position, transform.position) : Reach;
            bool on = boat != null && boat.IsSpawned && far < Reach && NameOf(boat.Music) != null && PhoneRadio.State == RadioState.Off;
            int wanted = on ? boat.Music : 0;
            if (wanted != playing)
            {
                Close();
                playing = wanted;
                waitUntil = 0f;
            }
            if (playing == 0)
            {
                return;
            }
            if (stream == null)
            {
                if (Time.unscaledTime >= waitUntil)
                {
                    Open(RadioStations.All[playing - 1].link);
                }
                return;
            }
            stream.Tick();
            if (stream.Error != null || stream.Ended || stream.Ogg != null)
            {
                Close();
                waitUntil = Time.unscaledTime + RetrySeconds;
                return;
            }
            bool aboard = BoatNet.Local == boat;
            float near = aboard ? 1f : Mathf.Clamp01(1f - far / Reach);
            speaker.SetVolume(near * near * 0.7f * GameAudio.Gain(SoundGroup.CarMusic));
            Vector3 side = eye.transform.InverseTransformPoint(transform.position);
            speaker.SetSide(aboard ? 0f : Mathf.Clamp(side.x / Mathf.Max(side.magnitude, 1f), -1f, 1f) * 0.7f);
        }

        private void Open(string link)
        {
            player = new GameObject("BoatMusic");
            player.transform.SetParent(transform, false);
            source = player.AddComponent<AudioSource>();
            source.spatialBlend = 0f;
            source.bypassListenerEffects = true;
            source.playOnAwake = false;
            speaker = player.AddComponent<RadioSpeaker>();
            stream = new RadioStream(new Uri(link), AudioSettings.outputSampleRate);
            stream.Start();
            speaker.Use(stream);
            source.Play();
        }

        private void Close()
        {
            if (stream != null)
            {
                speaker.Use(null);
                stream.Stop();
                stream = null;
            }
            if (player != null)
            {
                Destroy(player);
                player = null;
            }
        }

        private void OnDisable()
        {
            Close();
            playing = 0;
        }
    }
}
