using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How a car sounds. Every one is made up in code; none is a recording.</summary>
    public enum EngineKind
    {
        /// <summary>Cheap petrol car: three cylinders, rattly.</summary>
        SmallPetrol,
        /// <summary>Mid petrol car: four smooth cylinders.</summary>
        SmoothPetrol,
        /// <summary>Mid hybrid: a soft, droning four.</summary>
        MidHybrid,
        /// <summary>Big hybrid: six cylinders.</summary>
        BigHybrid,
        /// <summary>The estate: hardly there.</summary>
        QuietHybrid,
        /// <summary>The supercar: eight cylinders that bark and crackle.</summary>
        Super,
        /// <summary>Police: six cylinders with a turbo.</summary>
        Police,
        SmallElectric,
        BigElectric,
        Count
    }

    /// <summary>The numbers behind one kind of engine.</summary>
    public sealed class EngineVoice
    {
        /// <summary>0 = electric only.</summary>
        public int cylinders;
        /// <summary>How uneven the cylinders fire, 0..0.5: gives a V8 its burble.</summary>
        public float uneven;
        /// <summary>Difference in strength from cylinder to cylinder.</summary>
        public float rough;
        /// <summary>Hiss and rattle in every stroke.</summary>
        public float noise;
        /// <summary>How fast a stroke dies out: higher is sharper.</summary>
        public float sharp = 6f;
        /// <summary>Tones the exhaust rings at: x = Hz, y = ring, z = strength.</summary>
        public Vector3[] rings = new Vector3[0];
        /// <summary>Above this many Hz it gets softer (at full revs; lower at idle).</summary>
        public float bright = 3000f;
        /// <summary>Below this many Hz it gets softer: small engines sound thin, and small speakers cannot play it anyway.</summary>
        public float deep = 150f;
        public float drive = 1.5f;
        /// <summary>0..1 how loud outside.</summary>
        public float loud = 0.7f;
        /// <summary>0 none, 1 the small, 2 the big electric motor.</summary>
        public int motor;
        public float motorLoud = 0.5f;
        public bool turbo;
        public bool crackle;
        public bool bigStarter;
        public float idle = 800f;
        public float redline = 6500f;

        public bool HasEngine => cylinders > 0;
    }

    /// <summary>Which engine sound belongs to which car.</summary>
    public static class EngineVoices
    {
        private static readonly EngineVoice[] All =
        {
            new EngineVoice
            {
                cylinders = 3, uneven = 0.02f, rough = 0.16f, noise = 0.5f, sharp = 8f, bright = 4200f, deep = 260f, drive = 2f, loud = 0.62f,
                rings = new[] { new Vector3(118f, 3f, 1.1f), new Vector3(265f, 4f, 0.8f), new Vector3(720f, 5f, 0.5f) }
            },
            new EngineVoice
            {
                cylinders = 4, uneven = 0.01f, rough = 0.07f, noise = 0.26f, sharp = 7f, bright = 3600f, deep = 190f, drive = 1.5f, loud = 0.6f, turbo = true,
                rings = new[] { new Vector3(96f, 3f, 1.2f), new Vector3(210f, 3f, 0.8f), new Vector3(520f, 4f, 0.35f) }
            },
            new EngineVoice
            {
                cylinders = 4, uneven = 0.01f, rough = 0.06f, noise = 0.22f, sharp = 6f, bright = 2600f, deep = 170f, drive = 1.4f, loud = 0.52f, motor = 1, motorLoud = 0.32f,
                rings = new[] { new Vector3(88f, 4f, 1.4f), new Vector3(176f, 4f, 0.7f), new Vector3(420f, 3f, 0.3f) }
            },
            new EngineVoice
            {
                cylinders = 6, uneven = 0.03f, rough = 0.06f, noise = 0.2f, sharp = 6f, bright = 3400f, deep = 140f, drive = 1.6f, loud = 0.62f, motor = 2, motorLoud = 0.3f, bigStarter = true,
                rings = new[] { new Vector3(78f, 4f, 1.4f), new Vector3(190f, 4f, 0.9f), new Vector3(480f, 4f, 0.35f) }
            },
            new EngineVoice
            {
                cylinders = 4, uneven = 0f, rough = 0.03f, noise = 0.14f, sharp = 5f, bright = 1900f, deep = 150f, drive = 1.2f, loud = 0.4f, motor = 2, motorLoud = 0.3f,
                rings = new[] { new Vector3(74f, 4f, 1.3f), new Vector3(160f, 3f, 0.6f) }
            },
            new EngineVoice
            {
                cylinders = 8, uneven = 0.2f, rough = 0.2f, noise = 0.4f, sharp = 8f, bright = 6000f, deep = 110f, drive = 2.6f, loud = 1f, crackle = true, bigStarter = true, redline = 8500f,
                rings = new[] { new Vector3(68f, 4f, 1.6f), new Vector3(142f, 4f, 1.2f), new Vector3(330f, 4f, 0.7f), new Vector3(980f, 5f, 0.4f) }
            },
            new EngineVoice
            {
                cylinders = 6, uneven = 0.05f, rough = 0.1f, noise = 0.3f, sharp = 7f, bright = 4600f, deep = 140f, drive = 2f, loud = 0.78f, turbo = true, bigStarter = true,
                rings = new[] { new Vector3(84f, 4f, 1.4f), new Vector3(205f, 4f, 1f), new Vector3(610f, 5f, 0.4f) }
            },
            new EngineVoice { motor = 1, motorLoud = 0.5f, idle = 400f, redline = 12000f },
            new EngineVoice { motor = 2, motorLoud = 0.55f, idle = 400f, redline = 12000f }
        };

        public static EngineVoice Of(EngineKind kind)
        {
            return All[(int)kind];
        }

        /// <summary>The models of the game by name; anything new gets the sound of its class.</summary>
        public static EngineKind KindOf(VehicleModelConfig model)
        {
            switch (model.id)
            {
                case "zeppa_uno": return EngineKind.SmallPetrol;
                case "orvik_e": return EngineKind.SmallElectric;
                case "lindro_familia": return EngineKind.MidHybrid;
                case "lindro_sedan": return EngineKind.SmoothPetrol;
                case "corvane_eq": return EngineKind.BigElectric;
                case "astrel_terra": return EngineKind.BigHybrid;
                case "velcore_fulmine": return EngineKind.Super;
                case "politie": return EngineKind.Police;
                case "corvane_halden": return EngineKind.QuietHybrid;
            }
            bool cheap = model.Tier == VehicleTier.Cheap;
            switch (model.Energy)
            {
                case EnergyKind.Electric: return cheap ? EngineKind.SmallElectric : EngineKind.BigElectric;
                case EnergyKind.Hybrid: return model.Tier == VehicleTier.Top ? EngineKind.BigHybrid : EngineKind.MidHybrid;
                default:
                    return model.Tier == VehicleTier.Super ? EngineKind.Super : model.Tier == VehicleTier.Police ? EngineKind.Police
                        : cheap ? EngineKind.SmallPetrol : EngineKind.SmoothPetrol;
            }
        }
    }
}
