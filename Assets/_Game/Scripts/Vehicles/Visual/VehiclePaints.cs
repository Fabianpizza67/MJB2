using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The paint colours a player can choose at pickup. Muted, realistic car colours; the police car always wears its livery. The number of a
    /// colour is stored with every car: new ones only go at the end.
    /// </summary>
    public static class VehiclePaints
    {
        public static readonly string[] Names =
        {
            "White", "Silver", "Graphite", "Black", "Dark blue", "Steel blue", "Red", "Dark green", "Sand", "Orange",
            "Pearl white", "Burgundy", "Yellow", "Teal", "Bronze", "Light blue"
        };

        private static readonly Color32[] Colors =
        {
            new Color32(232, 233, 230, 255), new Color32(178, 182, 186, 255), new Color32(84, 88, 93, 255), new Color32(26, 27, 30, 255),
            new Color32(28, 44, 82, 255), new Color32(76, 104, 132, 255), new Color32(150, 24, 28, 255), new Color32(34, 66, 46, 255),
            new Color32(196, 178, 140, 255), new Color32(214, 104, 34, 255),
            new Color32(240, 236, 222, 255), new Color32(88, 18, 32, 255), new Color32(222, 178, 26, 255), new Color32(20, 98, 104, 255),
            new Color32(122, 88, 58, 255), new Color32(128, 168, 200, 255)
        };

        public static int Count => Colors.Length;

        /// <summary>The colour a model has when nobody chose one.</summary>
        public static int Default(VehicleModelConfig model)
        {
            switch (model.id)
            {
                case "velcore_fulmine": return 6;
                case "zeppa_uno": return 15;
                case "orvik_e": return 10;
                case "lindro_familia": return 5;
                case "lindro_sedan": return 2;
                case "corvane_eq": return 4;
                case "astrel_terra": return 7;
                case "corvane_halden": return 14;
                default: return model.Tier == VehicleTier.Super ? 6 : 0;
            }
        }

        public static Color32 Color(int index)
        {
            return Colors[Mathf.Clamp(index, 0, Colors.Length - 1)];
        }

        public static string Name(int index)
        {
            return Names[Mathf.Clamp(index, 0, Names.Length - 1)];
        }
    }
}
