using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The lamps of a car: where each one lies on the nose and the tail. The dark lenses are part of the body, so a car with its lights off
    /// draws nothing extra; a lamp that is on is a small mesh just over its lens.
    /// </summary>
    public static class CarLampMeshes
    {
        private const float LensLift = 0.005f;
        private const float LitLift = 0.018f;
        /// <summary>The simple shapes have fewer points than the real surface, so what lies on them is lifted a little more.</summary>
        public const float CoarseLift = 0.009f;
        private static readonly Color32 White = new Color32(255, 255, 255, 255);
        private static readonly Color32 HeadLens = new Color32(186, 194, 202, 255);
        private static readonly Color32 HeadDark = new Color32(34, 36, 40, 255);
        private static readonly Color32 Projector = new Color32(205, 212, 220, 255);
        private static readonly Color32 TailLens = new Color32(118, 12, 14, 255);
        private static readonly Color32 BrakeLens = new Color32(92, 8, 10, 255);
        private static readonly Color32 AmberLens = new Color32(176, 92, 24, 255);
        private static readonly Color32 ReverseLens = new Color32(182, 184, 186, 255);

        private struct Area
        {
            public float f0;
            public float f1;
            public float v0;
            public float v1;

            public Area(float f0, float f1, float v0, float v1)
            {
                this.f0 = f0;
                this.f1 = f1;
                this.v0 = v0;
                this.v1 = v1;
            }
        }

        private const float FrontIndicator = 0.2f;

        private static Area Of(CarBodyShape c, LampGroup group)
        {
            if (group == LampGroup.Head)
            {
                return new Area(c.headX.x, Mathf.Lerp(c.headX.y, c.headX.x, FrontIndicator), c.headV.x, c.headV.y);
            }
            Vector2 x = c.tailX;
            Vector2 v = c.tailV;
            bool tall = (v.y - v.x) * 1.3f > x.y - x.x;
            if (tall)
            {
                // One above the other.
                switch (group)
                {
                    case LampGroup.Tail: return new Area(x.x, x.y, Mathf.Lerp(v.x, v.y, 0.66f), v.y);
                    case LampGroup.Brake: return new Area(x.x, x.y, Mathf.Lerp(v.x, v.y, 0.38f), Mathf.Lerp(v.x, v.y, 0.64f));
                    case LampGroup.Reverse: return new Area(x.x, Mathf.Lerp(x.x, x.y, 0.4f), v.x, Mathf.Lerp(v.x, v.y, 0.36f));
                    default: return new Area(Mathf.Lerp(x.x, x.y, 0.42f), x.y, v.x, Mathf.Lerp(v.x, v.y, 0.36f));
                }
            }
            // Next to each other.
            switch (group)
            {
                case LampGroup.Tail: return new Area(Mathf.Lerp(x.x, x.y, 0.24f), Mathf.Lerp(x.x, x.y, 0.76f), Mathf.Lerp(v.x, v.y, 0.48f), v.y);
                case LampGroup.Brake: return new Area(Mathf.Lerp(x.x, x.y, 0.24f), Mathf.Lerp(x.x, x.y, 0.76f), v.x, Mathf.Lerp(v.x, v.y, 0.46f));
                case LampGroup.Reverse: return new Area(x.x, Mathf.Lerp(x.x, x.y, 0.23f), v.x, v.y);
                default: return new Area(Mathf.Lerp(x.x, x.y, 0.77f), x.y, v.x, v.y);
            }
        }

        /// <summary>The lenses of the nose (1) or the tail (-1) as they look with the light off.</summary>
        public static void AddUnlit(CarMeshBuilder b, CarBodyShape c, CarDetail detail, int dir)
        {
            float lift = detail == CarDetail.High ? LensLift : LensLift + CoarseLift;
            if (dir > 0 && c.s.shape == VehicleShape.Trailer)
            {
                return;
            }
            for (int side = -1; side <= 1; side += 2)
            {
                if (dir > 0)
                {
                    Lens(b, c, LampGroup.Head, side, detail == CarDetail.High ? HeadDark : HeadLens, lift, detail);
                    Amber(b, c, side, 1, AmberLens, lift, detail);
                    if (detail == CarDetail.High)
                    {
                        Eyes(b, c, side);
                    }
                    continue;
                }
                Lens(b, c, LampGroup.Tail, side, TailLens, lift, detail);
                Lens(b, c, LampGroup.Brake, side, BrakeLens, lift, detail);
                Lens(b, c, LampGroup.Reverse, side, ReverseLens, lift, detail);
                Amber(b, c, side, -1, AmberLens, lift, detail);
            }
            if (dir < 0 && c.tailBar)
            {
                Bar(b, c, TailLens, lift, detail);
            }
        }

        /// <summary>The shining part of one group, in white: the material gives it its colour.</summary>
        public static void AddLit(CarMeshBuilder b, CarBodyShape c, LampGroup group)
        {
            VehicleStyle s = c.s;
            bool trailer = s.shape == VehicleShape.Trailer;
            if (trailer && group == LampGroup.Head)
            {
                return;
            }
            switch (group)
            {
                case LampGroup.Head:
                case LampGroup.Tail:
                case LampGroup.Brake:
                case LampGroup.Reverse:
                    Lens(b, c, group, -1, White, LitLift, CarDetail.Simple);
                    Lens(b, c, group, 1, White, LitLift, CarDetail.Simple);
                    if (group == LampGroup.Tail && c.tailBar)
                    {
                        Bar(b, c, White, LitLift, CarDetail.Simple);
                    }
                    if (group == LampGroup.Brake && !s.Open)
                    {
                        // The third brake light, high in the rear window.
                        float y = s.roofY - 0.065f;
                        float z = s.roofRearZ - (s.shape == VehicleShape.Sedan || s.shape == VehicleShape.Coupe ? 0.035f : 0.024f);
                        b.Face(new Vector3(-0.17f, y - 0.022f, z), new Vector3(-0.17f, y, z), new Vector3(0.17f, y, z), new Vector3(0.17f, y - 0.022f, z), Vector3.back, White);
                    }
                    break;
                case LampGroup.IndicatorLeft:
                case LampGroup.IndicatorRight:
                    {
                        int side = group == LampGroup.IndicatorLeft ? -1 : 1;
                        if (!trailer)
                        {
                            Amber(b, c, side, 1, White, LitLift, CarDetail.Simple);
                        }
                        Amber(b, c, side, -1, White, LitLift, CarDetail.Simple);
                        break;
                    }
                case LampGroup.BeaconLeft:
                case LampGroup.BeaconRight:
                    if (s.lightBar)
                    {
                        float x0 = group == LampGroup.BeaconLeft ? -0.546f : 0.094f;
                        b.Box(new Vector3(x0, s.roofY + 0.036f, s.roofFrontZ - 0.466f), new Vector3(x0 + 0.452f, s.roofY + 0.117f, s.roofFrontZ - 0.234f), White);
                    }
                    break;
            }
        }

        /// <summary>The middle of a group on one side, for the glow round it.</summary>
        public static Vector3 Centre(CarBodyShape c, LampGroup group, int side)
        {
            Area a = Of(c, group);
            int dir = group == LampGroup.Head ? 1 : -1;
            return c.End(dir, side * (a.f0 + a.f1) * 0.5f, (a.v0 + a.v1) * 0.5f);
        }

        private static void Lens(CarMeshBuilder b, CarBodyShape c, LampGroup group, int side, Color32 colour, float lift, CarDetail detail)
        {
            Area a = Of(c, group);
            bool head = group == LampGroup.Head;
            int along = detail == CarDetail.High ? 6 : detail == CarDetail.Simple ? 3 : 1;
            Patch(b, c, head ? 1 : -1, side * a.f0, side * a.f1, a.v0, a.v1, head ? c.headSlant : 0f, lift, along, 2, colour);
        }

        private static void Amber(CarMeshBuilder b, CarBodyShape c, int side, int dir, Color32 colour, float lift, CarDetail detail)
        {
            int along = detail == CarDetail.High ? 3 : 1;
            if (dir > 0)
            {
                // The outer end of the head lamp, with the same slope.
                float from = Mathf.Lerp(c.headX.y, c.headX.x, FrontIndicator) + 0.004f;
                Patch(b, c, 1, side * from, side * c.headX.y, c.headV.x, c.headV.y, 0f, lift, along, 1, colour);
                return;
            }
            Area a = Of(c, side < 0 ? LampGroup.IndicatorLeft : LampGroup.IndicatorRight);
            Patch(b, c, -1, side * a.f0, side * a.f1, a.v0, a.v1, 0f, lift, along, 1, colour);
        }

        private static void Bar(CarMeshBuilder b, CarBodyShape c, Color32 colour, float lift, CarDetail detail)
        {
            float v = Mathf.Lerp(c.tailV.x, c.tailV.y, 0.74f);
            float x = c.tailX.x;
            Patch(b, c, -1, -x, x, v - 0.018f, v + 0.018f, 0f, lift, detail == CarDetail.High ? 8 : 4, 1, colour);
        }

        /// <summary>Two bright projectors in the dark glass of a head lamp.</summary>
        private static void Eyes(CarMeshBuilder b, CarBodyShape c, int side)
        {
            Area a = Of(c, LampGroup.Head);
            for (int i = 0; i < 2; i++)
            {
                float f0 = Mathf.Lerp(a.f0, a.f1, 0.1f + i * 0.46f);
                float f1 = Mathf.Lerp(a.f0, a.f1, 0.44f + i * 0.46f);
                float low = c.headSlant * (1f - Mathf.InverseLerp(a.f0, a.f1, (f0 + f1) * 0.5f));
                Patch(b, c, 1, side * f0, side * f1, Mathf.Lerp(a.v0, a.v1, 0.22f) - low, Mathf.Lerp(a.v0, a.v1, 0.78f) - low, 0f, LensLift + 0.003f, 2, 1, Projector);
            }
        }

        /// <summary>
        /// A piece of the nose or the tail between two places across the car and two heights, lifted off the skin. With a slope the end nearest
        /// to the middle of the car lies that much lower.
        /// </summary>
        public static void Patch(CarMeshBuilder b, CarBodyShape c, int dir, float f0, float f1, float v0, float v1, float slope, float lift, int across, int up, Color32 colour)
        {
            for (int i = 0; i < across; i++)
            {
                for (int k = 0; k < up; k++)
                {
                    float a = i / (float)across;
                    float e = (i + 1) / (float)across;
                    float low = k / (float)up;
                    float high = (k + 1) / (float)up;
                    Vector3 p = On(c, dir, Mathf.Lerp(f0, f1, a), Mathf.Lerp(v0, v1, low) - slope * (1f - a), lift);
                    Vector3 q = On(c, dir, Mathf.Lerp(f0, f1, a), Mathf.Lerp(v0, v1, high) - slope * (1f - a), lift);
                    Vector3 r = On(c, dir, Mathf.Lerp(f0, f1, e), Mathf.Lerp(v0, v1, high) - slope * (1f - e), lift);
                    Vector3 t = On(c, dir, Mathf.Lerp(f0, f1, e), Mathf.Lerp(v0, v1, low) - slope * (1f - e), lift);
                    b.Face(p, q, r, t, new Vector3((f0 + f1) * 0.5f, 0f, dir), colour);
                }
            }
        }

        /// <summary>A point just off the skin, along the way the skin faces there.</summary>
        public static Vector3 On(CarBodyShape c, int dir, float f, float v, float lift)
        {
            const float step = 0.01f;
            v = Mathf.Clamp(v, step, 1f - step);
            Vector3 over = c.End(dir, Mathf.Min(1f, f + step), v) - c.End(dir, Mathf.Max(-1f, f - step), v);
            Vector3 up = c.End(dir, f, v + step) - c.End(dir, f, v - step);
            Vector3 normal = Vector3.Cross(over, up).normalized;
            if (normal.z * dir < 0f)
            {
                normal = -normal;
            }
            return c.End(dir, f, v) + normal * lift;
        }
    }
}
