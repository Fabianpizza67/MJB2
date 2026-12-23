using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>The sounds of the bus, made from numbers: an electric motor, doors, the chime of an announcement, the beep of a card and the horn.</summary>
    public static class BusSounds
    {
        private static AudioClip motor;
        private static AudioClip doors;
        private static AudioClip chime;
        private static AudioClip beep;
        private static AudioClip horn;

        public static AudioClip Motor => motor != null ? motor : motor = Clip("BusMotor", MotorSamples());
        public static AudioClip Doors => doors != null ? doors : doors = Clip("BusDoors", DoorSamples());
        public static AudioClip Chime => chime != null ? chime : chime = Clip("BusChime", ChimeSamples());
        public static AudioClip Beep => beep != null ? beep : beep = Clip("BusBeep", BeepSamples());
        public static AudioClip Horn => horn != null ? horn : horn = Clip("BusHorn", HornSamples());

        private static AudioClip Clip(string name, float[] data)
        {
            AudioClip clip = AudioClip.Create(name, data.Length, 1, SoundMath.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>One second that repeats without a seam: whole numbers of waves.</summary>
        public static float[] MotorSamples()
        {
            float[] data = SoundMath.Noise(SoundMath.Rate, 71);
            SoundMath.LowPass(data, 260f, true);
            SoundMath.Level(data, 0.1f);
            float[] tones = { 96f, 192f, 288f, 610f, 1220f };
            float[] gains = { 0.12f, 0.09f, 0.05f, 0.05f, 0.02f };
            for (int i = 0; i < tones.Length; i++)
            {
                SoundMath.AddTone(data, tones[i], gains[i], i);
            }
            return SoundMath.Level(data, 0.16f);
        }

        /// <summary>Air, and a soft knock at the end.</summary>
        public static float[] DoorSamples()
        {
            int n = (int)(SoundMath.Rate * 1.1f);
            float[] data = SoundMath.Noise(n, 72);
            SoundMath.HighPass(data, 900f, false);
            SoundMath.LowPass(data, 5200f, false);
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SoundMath.Rate;
                float knock = t > 0.85f ? Mathf.Sin(6.2832f * 95f * t) * Mathf.Exp(-(t - 0.85f) * 26f) * 1.6f : 0f;
                data[i] = data[i] * Mathf.Exp(-t * 3.2f) * 0.8f + knock;
            }
            return SoundMath.Edges(SoundMath.Level(data, 0.12f), 0.01f, 0.05f);
        }

        /// <summary>Three soft notes going up.</summary>
        public static float[] ChimeSamples()
        {
            float[] data = new float[(int)(SoundMath.Rate * 1.5f)];
            float[] notes = { 523.25f, 659.25f, 783.99f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SoundMath.Rate;
                for (int k = 0; k < notes.Length; k++)
                {
                    float since = t - k * 0.22f;
                    if (since > 0f)
                    {
                        data[i] += (Mathf.Sin(6.2832f * notes[k] * since) + 0.3f * Mathf.Sin(6.2832f * 2f * notes[k] * since)) * Mathf.Exp(-since * 3.4f) * Mathf.Clamp01(since * 90f);
                    }
                }
            }
            return SoundMath.Edges(SoundMath.Level(data, 0.13f), 0.002f, 0.1f);
        }

        public static float[] BeepSamples()
        {
            float[] data = new float[(int)(SoundMath.Rate * 0.16f)];
            SoundMath.AddTone(data, 1760f, 0.5f);
            return SoundMath.Edges(SoundMath.Level(data, 0.12f), 0.005f, 0.03f);
        }

        public static float[] HornSamples()
        {
            return SoundMath.Edges(EffectSynth.Horn(new[] { 311f, 392f }, 2600f), 0.02f, 0.08f);
        }
    }
}
