using CityGame.Core.EditorTools;
using CityGame.Settings;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>The light dial, automatic lights, the siren keys, what the server allows, and who gets a real light.</summary>
    public static class SelfTestsCarLights
    {
        public static void Run()
        {
            Dial();
            Siren();
            Caps();
            Meshes();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, what);
        }

        private static void Dial()
        {
            const ushort other = VehicleLamps.Hazards | VehicleLamps.IndicatorLeft;
            ushort lamps = other;
            string way = string.Empty;
            for (int i = 0; i < 5; i++)
            {
                way += VehicleLamps.LightsOf(lamps);
                Check((lamps & other) == other, "light dial: step " + i + " leaves the other lamps alone");
                lamps = VehicleLamps.NextLights(lamps);
            }
            Check(way == "01230", "light dial: off, dipped, high beam, automatic, off (" + way + ")");
            Check(VehicleLamps.Effective(VehicleLamps.Auto, 1f, true) == (VehicleLamps.Auto | VehicleLamps.Headlights), "automatic lights: on in the dark");
            Check(VehicleLamps.Effective(VehicleLamps.Auto, 0f, true) == VehicleLamps.Auto && VehicleLamps.Effective(VehicleLamps.Auto, 1f, false) == VehicleLamps.Auto,
                "automatic lights: off by day and without the engine");
            Check(VehicleLamps.Effective(VehicleLamps.Auto, CityGame.World.DayNightCycle.StormLampFactor, true) != VehicleLamps.Auto, "automatic lights: on in a storm");
            Check(VehicleLamps.Effective(VehicleLamps.Headlights, 0f, false) == VehicleLamps.Headlights, "light dial: dipped lights by hand work at any time");
        }

        private static void Siren()
        {
            ushort on = VehicleLamps.NextSiren(0, false);
            Check(on == VehicleLamps.Siren && VehicleLamps.NextSiren(on, false) == 0, "siren: the same key switches it on and off");
            Check(VehicleLamps.NextSiren(on, true) == VehicleLamps.SirenWail && VehicleLamps.NextSiren(VehicleLamps.SirenWail, false) == VehicleLamps.Siren, "siren: the other key changes the sound, never both");
            Check(VehicleLamps.Allowed(VehicleLamps.All, false, true) == (VehicleLamps.All & ~VehicleLamps.AnySiren), "siren: the server gives it to police cars only");
            Check(VehicleLamps.Allowed(VehicleLamps.All, true, false) == (VehicleLamps.All & ~(VehicleLamps.Headlights | VehicleLamps.HighBeam | VehicleLamps.Auto)), "lights: broken electrics leave the simple lamps");
            Check(VehicleLamps.BeaconLeft(0.1d) && !VehicleLamps.BeaconLeft(0.3d), "light bar: left and right in turn");
        }

        private static void Caps()
        {
            Check(CarBeams.Most(GraphicsPreset.High, true) == 4 && CarBeams.Most(GraphicsPreset.Medium, true) == 1 && CarBeams.Most(GraphicsPreset.Low, true) == 0, "real lights: at most 4 on High, 1 on Medium, none on Low");
            Check(CarBeams.Most(GraphicsPreset.High, false) == 3 && CarBeams.Most(GraphicsPreset.Medium, false) == 0, "real lights: the place of the own car stays free for it");
            float[] distances = { 50f, float.PositiveInfinity, 4f, -1f, 900f, 3f, 20f, 4f };
            int[] picked = new int[4];
            int found = NearestPick.Pick(distances, distances.Length, 100f, 4, picked);
            Check(found == 4 && picked[0] == 3 && picked[1] == 5 && picked[2] == 2 && picked[3] == 7, "nearest: the own car first, then by distance");
            Check(NearestPick.Pick(distances, distances.Length, 100f, 0, picked) == 0 && NearestPick.Pick(distances, distances.Length, 100f, 99, new int[8]) == 6 && NearestPick.Pick(distances, 0, 100f, 4, picked) == 0,
                "nearest: none, all in reach, and an empty list");
        }

        private static void Meshes()
        {
            bool whole = true;
            VehicleConfig config = VehicleConfigStore.Current;
            for (int i = 0; i < config.models.Length; i++)
            {
                VehicleModelMeshes meshes = VehicleModelMeshes.Get(i, 1);
                for (int g = 0; g < VehicleModelMeshes.LampGroups; g++)
                {
                    whole &= (meshes.lamps[g] != null) == (meshes.glows[g] != null);
                }
            }
            Check(whole, "lamps: every lamp that a model has also has its glow");
            VehicleMaterials materials = VehicleMaterials.Get();
            Check(materials.glow != null && materials.glow.shader.name == "CityGame/VehicleGlow" && materials.glow.enableInstancing, "lamps: the glow material is in the game");
        }
    }
}
