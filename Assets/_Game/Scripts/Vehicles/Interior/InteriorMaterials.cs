using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The colours and materials of one interior, from the car's level and its stored choices.</summary>
    public sealed class InteriorMaterials
    {
        private static readonly int[] Colours = { 0x1E1F21, 0x43464A, 0x85878A, 0xB9AB90, 0x8F623B, 0x4B3122, 0x651A1D, 0x232F4E };
        private static readonly Color[] Ambients =
        {
            new Color(1f, 0.95f, 0.88f), new Color(1f, 0.55f, 0.12f), new Color(1f, 0.1f, 0.08f), new Color(1f, 0.25f, 0.6f), new Color(0.55f, 0.2f, 1f),
            new Color(0.12f, 0.35f, 1f), new Color(0.08f, 0.85f, 0.95f), new Color(0.15f, 1f, 0.35f)
        };

        public readonly InteriorPaint seat;
        public readonly InteriorPaint seatSide;
        public readonly InteriorPaint stitch;
        public readonly InteriorPaint dashTop;
        public readonly InteriorPaint dashLow;
        public readonly InteriorPaint trim;
        public readonly InteriorPaint metal = new InteriorPaint(InteriorSurface.Metal, 165, 168, 172, 190);
        public readonly InteriorPaint plastic = new InteriorPaint(InteriorSurface.Plastic, 34, 35, 37, 40);
        public readonly InteriorPaint dark = new InteriorPaint(InteriorSurface.Plastic, 12, 12, 13, 20);
        public readonly InteriorPaint glass = new InteriorPaint(InteriorSurface.Glass, 5, 6, 8, 230);
        public readonly InteriorPaint carpet;
        public readonly InteriorPaint lining;
        public readonly InteriorPaint symbol = new InteriorPaint(InteriorSurface.Plastic, 225, 228, 232, 10, 0.75f);
        public readonly InteriorPaint red = new InteriorPaint(InteriorSurface.Plastic, 205, 34, 26, 60, 0.6f);

        public InteriorMaterials(CabinLevel level, in CarInterior interior)
        {
            Color32 chosen = Colour(interior.seatColour);
            InteriorSurface surface = interior.seat == CarInterior.Leather ? InteriorSurface.Leather : interior.seat == CarInterior.Vinyl ? InteriorSurface.Vinyl
                : interior.seat == CarInterior.Suede ? InteriorSurface.Suede : InteriorSurface.Fabric;
            int gloss = surface == InteriorSurface.Leather ? 80 : surface == InteriorSurface.Vinyl ? 110 : 0;
            seat = new InteriorPaint(surface, chosen.r, chosen.g, chosen.b, gloss);
            // The sides of a seat are a shade darker, in cheap cars plain dark fabric.
            seatSide = level == CabinLevel.Cheap ? new InteriorPaint(InteriorSurface.Fabric, 36, 37, 39, 0) : seat.Shade(0.72f);
            float light = (chosen.r + chosen.g + chosen.b) / 765f;
            stitch = light > 0.4f ? new InteriorPaint(InteriorSurface.Fabric, 60, 50, 42, 0) : new InteriorPaint(InteriorSurface.Fabric, 205, 196, 180, 0);

            Color32 dash = Colour(interior.dashColour);
            InteriorSurface soft = level == CabinLevel.Top ? InteriorSurface.Leather : InteriorSurface.Plastic;
            dashTop = new InteriorPaint(soft, dash.r, dash.g, dash.b, level == CabinLevel.Top ? 45 : level == CabinLevel.Mid ? 30 : 55).Shade(0.85f);
            dashLow = dashTop.Shade(level == CabinLevel.Cheap ? 0.92f : 0.62f);
            switch (interior.trim)
            {
                case CarInterior.Wood: trim = new InteriorPaint(InteriorSurface.Wood, 128, 78, 42, 150); break;
                case CarInterior.Metal: trim = new InteriorPaint(InteriorSurface.Metal, 132, 135, 140, 160); break;
                default: trim = new InteriorPaint(InteriorSurface.Plastic, 52, 54, 57, 90); break;
            }
            carpet = new InteriorPaint(InteriorSurface.Carpet, level == CabinLevel.Top ? 40 : 46, level == CabinLevel.Top ? 39 : 47, level == CabinLevel.Top ? 40 : 49, 0);
            lining = level == CabinLevel.Top && interior.dashColour == 0 ? new InteriorPaint(InteriorSurface.Lining, 58, 57, 56, 0) : new InteriorPaint(InteriorSurface.Lining, 138, 135, 128, 0);
        }

        public static Color32 Colour(int index)
        {
            int rgb = Colours[Mathf.Clamp(index, 0, Colours.Length - 1)];
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        /// <summary>The light of the strips (black when off).</summary>
        public static Color Ambient(CabinLevel level, in CarInterior interior)
        {
            if (level == CabinLevel.Cheap || interior.ambientOn == 0)
            {
                return Color.black;
            }
            return Ambients[Mathf.Clamp(interior.ambientColour, 0, Ambients.Length - 1)] * (interior.ambientBrightness / (float)CarInteriorRules.MaxBrightness);
        }
    }
}
