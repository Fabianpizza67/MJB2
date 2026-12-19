using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The few shared materials every car uses (made by City/Vehicles/Build Vehicle Assets, kept in Resources so builds include the
    /// shaders). Paint is a vertex colour, so all cars share one body material and lamps only swap between an off and an on material.
    /// </summary>
    [CreateAssetMenu(menuName = "City/Vehicle Materials")]
    public sealed class VehicleMaterials : ScriptableObject
    {
        public const string ResourcePath = "Vehicles/VehicleMaterials";

        public Material body;
        public Material interior;
        public Material glass;
        public Material glassBroken;
        public Material lampOff;
        public Material lampDead;
        public Material headOn;
        public Material tailOn;
        public Material brakeOn;
        public Material indicatorOn;
        public Material reverseOn;
        public Material beaconOn;
        public Material mirror;
        public Material smoke;
        public Material rain;

        private static VehicleMaterials loaded;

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
