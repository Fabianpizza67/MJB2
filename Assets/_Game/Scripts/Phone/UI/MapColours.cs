using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The colours a drawn map is made of: the soft paper map of the phone, and the one the car screens have always had.</summary>
    public sealed class MapColours
    {
        public static readonly MapColours Classic = new MapColours
        {
            water = new Color32(70, 110, 135, 255), houses = new Color32(150, 105, 85, 255), paving = new Color32(150, 148, 140, 255), road = new Color32(72, 74, 78, 255),
            green = new Color32(92, 130, 80, 255), building = new Color32(190, 165, 110, 255), path = new Color32(168, 92, 78, 255), lot = new Color32(96, 100, 110, 255),
            sand = new Color32(226, 208, 160, 255), wheat = new Color32(196, 176, 100, 255), soil = new Color32(120, 96, 72, 255), greens = new Color32(76, 118, 66, 255)
        };

        public static readonly MapColours Warm = new MapColours
        {
            water = new Color32(158, 192, 196, 255), houses = new Color32(214, 178, 150, 255), paving = new Color32(236, 225, 204, 255), road = new Color32(255, 250, 240, 255),
            green = new Color32(186, 202, 158, 255), building = new Color32(201, 138, 104, 255), path = new Color32(226, 188, 160, 255), lot = new Color32(222, 211, 192, 255),
            sand = new Color32(243, 227, 188, 255), wheat = new Color32(230, 210, 150, 255), soil = new Color32(200, 174, 142, 255), greens = new Color32(166, 188, 138, 255)
        };

        public Color32 water;
        public Color32 houses;
        public Color32 paving;
        public Color32 road;
        public Color32 green;
        public Color32 building;
        public Color32 path;
        public Color32 lot;
        public Color32 sand;
        public Color32 wheat;
        public Color32 soil;
        public Color32 greens;
    }
}
