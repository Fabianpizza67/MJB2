using System;
using CityGame.Core.EditorTools;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Ambience.EditorTools
{
    /// <summary>The city's sounds: the made waves, when the clock rings, where water is heard, far traffic and music through doors.</summary>
    public static class SelfTestsAmbience
    {
        public static void Run()
        {
            Waves();
            Clock();
            Places();
            Cars();
            Doors();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "ambience: " + what);
        }

        private static void Waves()
        {
            Wave("door bell", AmbienceSynth.DoorBell(), false);
            Wave("knock", AmbienceSynth.Knock(), false);
            Wave("church bell", AmbienceSynth.ChurchBell(), false);
            Wave("water", AmbienceSynth.Water(), true);
            Wave("rattle", AmbienceSynth.Rattle(), false);
            Wave("traffic", AmbienceSynth.Traffic(), true);
            for (int i = 0; i < 4; i++)
            {
                Wave("gull " + i, AmbienceSynth.Gull(i), false);
            }
            float[] cafe = MusicSynth.Cafe();
            Wave("cafe music", cafe, true);
            Wave("shop music", MusicSynth.Shop(), true);
            Check(cafe.Length > 40 * AmbienceSynth.Rate, "the cafe music is longer than 40 seconds");
        }

        private static void Wave(string name, float[] data, bool loop)
        {
            float most = 0f;
            double energy = 0d;
            bool numbers = true;
            for (int i = 0; i < data.Length; i++)
            {
                numbers &= !float.IsNaN(data[i]) && !float.IsInfinity(data[i]);
                most = Mathf.Max(most, Mathf.Abs(data[i]));
                energy += data[i] * data[i];
            }
            double loud = Math.Sqrt(energy / data.Length);
            Check(numbers && most > 0.02f && most <= 1.2f && loud > 0.003d, name + " can be heard and does not clip (top " + most.ToString("0.00") + ", loudness " + loud.ToString("0.000") + ")");
            if (loop)
            {
                float inside = 0f;
                for (int i = 1; i < data.Length; i++)
                {
                    inside = Mathf.Max(inside, Mathf.Abs(data[i] - data[i - 1]));
                }
                Check(Mathf.Abs(data[0] - data[data.Length - 1]) <= inside * 1.05f, name + " repeats without a click");
            }
        }

        private static void Clock()
        {
            Check(AmbienceRules.Strokes(0) == 12 && AmbienceRules.Strokes(12) == 12 && AmbienceRules.Strokes(1) == 1 && AmbienceRules.Strokes(15) == 3 && AmbienceRules.Strokes(23) == 11, "the clock strikes 1 to 12");
            Check(AmbienceRules.HourStarted(8.99f, 9.01f) == 9 && AmbienceRules.HourStarted(23.99f, 0.01f) == 0, "it rings when an hour begins, also at midnight");
            Check(AmbienceRules.HourStarted(9.01f, 9.2f) == -1 && AmbienceRules.HourStarted(9f, 9f) == -1 && AmbienceRules.HourStarted(8.5f, 20f) == -1 && AmbienceRules.HourStarted(9.01f, 8.99f) == -1, "not in between, not when frozen, and not when the time is set by hand");
        }

        private static void Places()
        {
            Check(AmbienceRules.NearestWater(new Vector3(0f, 0f, 8f), 26f, out Vector3 at) && Mathf.Abs(at.z) < MapLayout.CanalHalf, "water is found next to the main canal");
            Check(AmbienceRules.NearestWater(new Vector3(MapLayout.IslandEastX - 5f, 0f, 60f), 26f, out _), "and at the edge of the island");
            Check(!AmbienceRules.NearestWater(new Vector3(260f, 0f, 45f), 20f, out _), "but not in the middle of the houses");
            Check(AmbienceRules.Water(0f) > 0.3f && AmbienceRules.Water(20f) < 0.05f && AmbienceRules.Water(40f) == 0f, "water is a sound for close by");
        }

        private static void Cars()
        {
            Check(AmbienceRules.TrafficVolume(0f) == 0f, "no driving cars, no traffic sound");
            Check(AmbienceRules.Traffic(150f, 0f) == 0f && AmbienceRules.Traffic(150f, 1f) == 0f, "parked cars make no traffic sound");
            Check(AmbienceRules.Traffic(20f, 14f) == 0f && AmbienceRules.Traffic(500f, 14f) == 0f, "near cars have their own sound and very far ones are not heard");
            float one = AmbienceRules.TrafficVolume(AmbienceRules.Traffic(150f, 14f));
            float five = AmbienceRules.TrafficVolume(5f * AmbienceRules.Traffic(150f, 14f));
            Check(one > 0.02f && five > one * 2f && AmbienceRules.TrafficVolume(1000f) <= 0.35f, "more driving cars are louder, up to a limit");
            Check(AmbienceRules.Traffic(300f, 14f) < AmbienceRules.Traffic(100f, 14f), "further away is softer");
        }

        private static void Doors()
        {
            float inside = AmbienceRules.Music(true, false, 5f, out float clear);
            float open = AmbienceRules.Music(false, true, 3f, out float openCut);
            float farther = AmbienceRules.Music(false, true, 20f, out _);
            float closed = AmbienceRules.Music(false, false, 3f, out float closedCut);
            Check(inside > open && open > farther && farther > closed * 0.5f && closed < open * 0.2f, "music: loud inside, softer outside an open door, softer with distance");
            Check(clear > openCut && openCut > closedCut && closedCut < 400f, "music: a closed door leaves only the dull part");
            Check(AmbienceRules.Music(false, false, 8f, out _) == 0f && AmbienceRules.Music(false, true, 40f, out _) == 0f, "music: silent down the street");
            Check(AmbienceRules.Walls(false, true) == 1f && AmbienceRules.Walls(true, true) > AmbienceRules.Walls(true, false), "walls make the street softer, an open door less so");
            Check(AmbienceRules.AtDoor(true, false, true) > AmbienceRules.AtDoor(true, false, false) && AmbienceRules.AtDoor(false, true, true) < 0.3f, "a knock is louder than the bell, and the neighbours hear little");
            IslandBuilding cafe = IslandData.Current.Find("cafe");
            Check(AmbienceRules.Inside(cafe, cafe.World(new Vector3(0f, 1.6f, -3f))) && !AmbienceRules.Inside(cafe, cafe.World(new Vector3(0f, 1.6f, 1f))), "inside and outside the cafe");
        }
    }
}
