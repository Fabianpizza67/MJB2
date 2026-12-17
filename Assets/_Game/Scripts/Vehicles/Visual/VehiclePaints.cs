using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The paint colours a player can choose at pickup. Muted, realistic car colours; the police car always wears its livery.</summary>
    public static class VehiclePaints
    {
        public static readonly string[] Names =
        {
            "White", "Silver", "Graphite", "Black", "Dark blue", "Steel blue", "Red", "Dark green", "Sand", "Orange"
        };

        private static readonly Color32[] Colors =
        {
            new Color32(232, 233, 230, 255), new Color32(178, 182, 186, 255), new Color32(84, 88, 93, 255), new Color32(26, 27, 30, 255),
            new Color32(28, 44, 82, 255), new Color32(76, 104, 132, 255), new Color32(150, 24, 28, 255), new Color32(34, 66, 46, 255),
            new Color32(196, 178, 140, 255), new Color32(214, 104, 34, 255)
        };

        public static int Count => Colors.Length;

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
