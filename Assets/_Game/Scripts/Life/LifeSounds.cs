using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Short sounds made in code: a bite, a sip, a shot, a taser, a stroke, a phone-like ping.</summary>
    public static class LifeSounds
    {
        private const int Rate = 22050;

        private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();

        public static AudioClip For(string item)
        {
            ItemDef def = Items.Find(item);
            string kind = def == null ? "pop" : def.use == "eat" ? "bite" : def.use == "drink" ? "sip" : CityGame.Crime.Weapons.IsGun(def.id) ? def.id == Items.Pistol || def.id == Items.DockPistol ? "shot" : "bigshot" : def.id == Items.Taser ? "taser"
                : def.id == Items.Baton ? "stroke" : "pop";
            return Get(kind);
        }

        public static AudioClip Get(string kind)
        {
            if (Clips.TryGetValue(kind, out AudioClip clip) && clip != null)
            {
                return clip;
            }
            float seconds = kind == "sip" ? 0.7f : kind == "taser" ? 0.6f : kind == "shot" ? 0.5f : kind == "bigshot" ? 0.8f : kind == "glass" ? 0.6f : kind == "reload" ? 0.9f : kind == "horn" ? 2.4f : 0.3f;
            float[] data = new float[(int)(Rate * seconds)];
            System.Random random = new System.Random(7);
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float noise = (float)random.NextDouble() * 2f - 1f;
                switch (kind)
                {
                    case "bite":
                        low += (noise - low) * 0.35f;
                        data[i] = low * 0.7f * (Mathf.Exp(-t * 26f) + 0.7f * Mathf.Exp(-Mathf.Abs(t - 0.14f) * 40f));
                        break;
                    case "sip":
                        float gulp = Mathf.Repeat(t, 0.24f);
                        data[i] = 0.4f * Mathf.Sin(6.283f * (180f + 420f * gulp) * gulp) * Mathf.Exp(-gulp * 22f);
                        break;
                    case "shot":
                        low += (noise - low) * 0.5f;
                        data[i] = Mathf.Clamp(low * 2.2f * Mathf.Exp(-t * 16f), -1f, 1f);
                        break;
                    case "bigshot":
                        low += (noise - low) * 0.3f;
                        data[i] = Mathf.Clamp(low * 3.4f * Mathf.Exp(-t * 9f), -1f, 1f);
                        break;
                    case "thud":
                        low += (noise - low) * 0.2f;
                        data[i] = (0.7f * Mathf.Sin(6.283f * (95f - 160f * t) * t) + low * 0.8f) * Mathf.Exp(-t * 24f);
                        break;
                    case "knock":
                        low += (noise - low) * 0.6f;
                        data[i] = low * Mathf.Exp(-t * 38f);
                        break;
                    case "glass":
                        data[i] = 0.35f * noise * Mathf.Exp(-t * 9f) * (0.4f + 0.6f * Mathf.Abs(Mathf.Sin(t * 71f) * Mathf.Sin(t * 127f)));
                        break;
                    case "reload":
                        data[i] = noise * 0.6f * (Mathf.Exp(-Mathf.Abs(t - 0.08f) * 120f) + Mathf.Exp(-Mathf.Abs(t - 0.5f) * 110f) + 0.8f * Mathf.Exp(-Mathf.Abs(t - 0.72f) * 140f));
                        break;
                    case "taser":
                        data[i] = 0.35f * noise * (Mathf.Repeat(t * 46f, 1f) < 0.35f ? 1f : 0.1f) * (1f - t / seconds);
                        break;
                    case "stroke":
                        low += (noise - low) * 0.12f;
                        data[i] = low * 2f * Mathf.Sin(Mathf.PI * t / seconds);
                        break;
                    case "horn":
                        data[i] = 0.3f * (Mathf.Sin(6.283f * 82f * t) + 0.6f * Mathf.Sin(6.283f * 123.5f * t) + 0.3f * Mathf.Sin(6.283f * 165f * t)) * Mathf.Clamp01(t * 8f)
                            * Mathf.Clamp01((seconds - t) * 3f);
                        break;
                    case "beep":
                        data[i] = 0.35f * Mathf.Sin(6.283f * 880f * t) * Mathf.Clamp01(t * 400f) * Mathf.Clamp01((0.09f - t) * 200f);
                        break;
                    default:
                        data[i] = 0.3f * Mathf.Sin(6.283f * 660f * t) * Mathf.Exp(-t * 14f);
                        break;
                }
            }
            clip = AudioClip.Create("Life_" + kind, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            Clips[kind] = clip;
            return clip;
        }

        /// <summary>A sound for the own player only.</summary>
        public static void Play(string kind, float volume)
        {
            Camera eye = Camera.main;
            if (eye != null)
            {
                AudioSource.PlayClipAtPoint(Get(kind), eye.transform.position, volume);
            }
        }
    }
}
