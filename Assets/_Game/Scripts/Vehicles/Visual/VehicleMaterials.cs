using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The few shared materials every car uses (made by City/Vehicles/Build Vehicle Assets, kept in Resources so builds include the
    /// shaders). Paint is a vertex colour, so all cars share one body material and lamps only swap their material.
    /// </summary>
    [CreateAssetMenu(menuName = "City/Vehicle Materials")]
    public sealed class VehicleMaterials : ScriptableObject
    {
        public const string ResourcePath = "Vehicles/VehicleMaterials";

        public Material body;
        public Material interior;
        public Material glass;
        public Material glassBroken;
        public Material lampDead;
        public Material headOn;
        public Material tailOn;
        public Material brakeOn;
        public Material indicatorOn;
        public Material reverseOn;
        public Material beaconOn;
        public Material glow;
        public Material mirror;
        public Material smoke;
        public Material rain;

        /// <summary>Something dark that every build has, for the bar behind a tow truck.</summary>
        public static Material TowBar => Get().lampDead;

        private static VehicleMaterials loaded;

        /// <summary>Light, dark, and dark seen from the inside: whole and broken glass. Made once and shared by all cars.</summary>
        private static readonly Color[] Tints = { new Color(0.05f, 0.06f, 0.07f, 0.72f), new Color(0.012f, 0.013f, 0.015f, 0.965f), new Color(0.03f, 0.035f, 0.04f, 0.6f) };
        private readonly Material[] tinted = new Material[Tints.Length * 2];

        /// <summary>The glass of a car: tinted windows are dark from outside, and light enough to drive with from inside.</summary>
        public Material GlassOf(bool broken, byte windows, bool inside)
        {
            Material plain = broken ? glassBroken : glass;
            if (windows == 0 || plain == null || inside && windows == CarTuning.WindowsLight)
            {
                return plain;
            }
            int tint = windows == CarTuning.WindowsLight ? 0 : inside ? 2 : 1;
            int at = tint * 2 + (broken ? 1 : 0);
            if (tinted[at] == null)
            {
                tinted[at] = new Material(plain) { name = plain.name + " tint " + tint, hideFlags = HideFlags.DontSave };
                tinted[at].SetColor(TintId, Tints[tint]);
            }
            return tinted[at];
        }

        private static readonly int TintId = Shader.PropertyToID("_Tint");

        public static VehicleMaterials Get()
        {
            if (loaded == null)
            {
                loaded = Resources.Load<VehicleMaterials>(ResourcePath);
            }
            return loaded;
        }
    }
}
