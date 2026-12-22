using System;
using System.Threading.Tasks;
using UnityEngine;

namespace CityGame.Ambience
{
    /// <summary>One made sound: worked out on another thread the first time it is wanted, so the game never waits for it. Null until it is ready.</summary>
    public sealed class MadeClip
    {
        private readonly string name;
        private readonly Func<float[]> make;
        private Task<float[]> work;
        private AudioClip clip;

        public MadeClip(string name, Func<float[]> make)
        {
            this.name = name;
            this.make = make;
        }

        public AudioClip Get()
        {
            if (clip != null)
            {
                return clip;
            }
            if (work == null)
            {
                work = Task.Run(make);
                return null;
            }
            if (!work.IsCompleted)
            {
                return null;
            }
            float[] data = work.Result;
            work = null;
            clip = AudioClip.Create(name, data.Length, 1, AmbienceSynth.Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontSave;
            return clip;
        }
    }

    /// <summary>All sounds of the city, each made once.</summary>
    public static class AmbienceClips
    {
        public static readonly MadeClip DoorBell = new MadeClip("DoorBell", AmbienceSynth.DoorBell);
        public static readonly MadeClip Knock = new MadeClip("Knock", AmbienceSynth.Knock);
        public static readonly MadeClip Church = new MadeClip("ChurchBell", AmbienceSynth.ChurchBell);
        public static readonly MadeClip Water = new MadeClip("CanalWater", AmbienceSynth.Water);
        public static readonly MadeClip Rattle = new MadeClip("WindowRattle", AmbienceSynth.Rattle);
        public static readonly MadeClip Traffic = new MadeClip("FarTraffic", AmbienceSynth.Traffic);
        public static readonly MadeClip CafeMusic = new MadeClip("CafeMusic", MusicSynth.Cafe);
        public static readonly MadeClip ShopMusic = new MadeClip("ShopMusic", MusicSynth.Shop);

        public static readonly MadeClip[] Gulls =
        {
            new MadeClip("Gull1", () => AmbienceSynth.Gull(0)), new MadeClip("Gull2", () => AmbienceSynth.Gull(1)),
            new MadeClip("Gull3", () => AmbienceSynth.Gull(2)), new MadeClip("Gull4", () => AmbienceSynth.Gull(3))
        };
    }
}
