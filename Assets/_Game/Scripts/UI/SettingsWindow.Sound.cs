using CityGame.Audio;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.UI
{
    /// <summary>The Sound tab: one slider per kind of sound, heard at once and kept on this computer.</summary>
    public partial class SettingsWindow
    {
        private static void DrawSound()
        {
            for (int i = 0; i < GameAudio.Count; i++)
            {
                SoundGroup group = (SoundGroup)i;
                GameAudio.Set(group, VolumeSlider(GameAudio.Names[i], GameAudio.Get(group), GameAudio.Most(group)));
                if (group == SoundGroup.Voice)
                {
                    GUILayout.Label("100 % is how loud people really speak. Higher makes quiet voices louder without breaking up.");
                }
                if (group == SoundGroup.OtherEngines)
                {
                    GameAudio.DuckEngines = GUILayout.Toggle(GameAudio.DuckEngines, " Lower engine sounds while someone is talking");
                }
                if (group == SoundGroup.Effects)
                {
                    VehicleClientSettings.RoadSound = VolumeSlider("    of which tyres, road and wind", VehicleClientSettings.RoadSound, 1f);
                    VehicleClientSettings.OtherCarSound = VolumeSlider("    of which crashes, horns, doors and indicators", VehicleClientSettings.OtherCarSound, 1f);
                }
            }
        }

        /// <summary>A slider that rests on whole steps of 1 %, and snaps to 100 % when it is close.</summary>
        private static float VolumeSlider(string label, float value, float most)
        {
            GUILayout.Label(label + ": " + Mathf.RoundToInt(value * 100f) + " %");
            float moved = GUILayout.HorizontalSlider(value, 0f, most);
            return Mathf.Abs(moved - value) < 0.0001f ? value : Snap(moved, most);
        }

        /// <summary>Whole percents, and the normal 100 % is easy to hit on the long voice slider.</summary>
        public static float Snap(float place, float most)
        {
            float whole = Mathf.Round(place * 100f) / 100f;
            return most > 1f && Mathf.Abs(whole - 1f) < 0.06f ? 1f : whole;
        }
    }
}
