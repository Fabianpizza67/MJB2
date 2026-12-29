using UnityEngine;

namespace CityGame.Vehicles
{
    public enum CarFace : byte
    {
        /// <summary>No opening, only a smooth panel (electric cars).</summary>
        Closed,
        /// <summary>One low slot.</summary>
        Slot,
        /// <summary>An upper opening with lying bars.</summary>
        Bars,
        /// <summary>A tall opening with a mesh.</summary>
        Tall,
        /// <summary>Two openings low in the nose.</summary>
        Split
    }

    public enum RimKind : byte
    {
        /// <summary>A plain steel look with many small holes.</summary>
        Cover,
        FiveSpoke,
        DoubleSpoke,
        /// <summary>Nearly closed, for little drag.</summary>
        Aero,
        TenSpoke
    }

    /// <summary>
    /// The outer surface of a car body as plain sums: where the skin is at any place on the side, the nose, the tail and the hood. The three
    /// levels of detail, the lamps, the trims and the tests all ask the same sums, so they always fit together. Lower body only; the cabin
    /// above the belt line follows the glass, which follows <see cref="VehicleStyle"/> like the interior does.
    /// </summary>
    public sealed class CarBodyShape
    {
        /// <summary>Air between the tyre and the arch when the car stands still.</summary>
        public const float ArchGap = 0.075f;
        /// <summary>How far a drawn wheel moves up into the arch, and down out of it.</summary>
        public const float Travel = 0.055f;
        /// <summary>Drawn front wheels turn this far at full lock; the physics angle is larger, the steering wheel and the driving follow that.</summary>
        public const float DrawnLock = 26f;
        /// <summary>A tyre stays at least this far inside the widest line of the body.</summary>
        public const float Inside = 0.02f;
        public const float TyreShoulder = 0.024f;
        /// <summary>The lower edge of the bumpers lies this much further back.</summary>
        private const float Tuck = 0.05f;

        public readonly VehicleStyle s;
        public readonly string brand;
        public readonly float archRadius;
        public readonly float noseTopZ;
        public readonly float tailTopZ;

        public float noseY;
        public float tailY;
        public float noseCorner = 0.2f;
        public float noseCornerTop = 0.2f;
        public float tailCorner = 0.16f;
        public float tailCornerTop = 0.12f;
        public float noseRake = 0.16f;
        public float tailRake = 0.1f;
        public float noseTaper = 0.07f;
        public float tailTaper = 0.05f;
        public float hoodPower = 1.7f;
        public float crown = 0.022f;
        /// <summary>Where the hood starts to rise towards the fenders, and where it is at their height (0 = middle, 1 = edge).</summary>
        public Vector2 fender = new Vector2(0.35f, 1f);
        public CarFace face = CarFace.Slot;
        public RimKind rim = RimKind.FiveSpoke;
        /// <summary>Dark plastic round the arches and along the sills.</summary>
        public bool cladding;
        public bool roofRails;
        public int exhausts = 1;
        /// <summary>Head lamps: from near the middle to the corner, and between these heights (0 = sill, 1 = hood).</summary>
        public Vector2 headX = new Vector2(0.6f, 0.93f);
        public Vector2 headV = new Vector2(0.68f, 0.9f);
        /// <summary>How much lower the inner end of the lamp is.</summary>
        public float headSlant = 0.06f;
        public Vector2 tailX = new Vector2(0.6f, 0.97f);
        public Vector2 tailV = new Vector2(0.64f, 0.9f);
        /// <summary>The tail lamps are joined by a thin line of light.</summary>
        public bool tailBar;

        public CarBodyShape(VehicleModelConfig model, VehicleStyle style)
        {
            s = style;
            brand = model.brand;
            archRadius = s.wheelRadius + ArchGap;
            noseY = s.beltY - 0.15f;
            tailY = s.beltY + 0.015f;
            bool box = s.shape != VehicleShape.Sedan && s.shape != VehicleShape.Coupe && !s.Work;
            if (box)
            {
                // The rear window goes down to the tail: its upper edge has to be straight.
                tailY = s.beltY;
                tailCornerTop = 0.012f;
                tailRake = s.rearGlassBottomZ + s.halfLength - 0.02f;
                tailTaper = 0.012f;
            }
            Character(model);
            // Short cars: the rounding of the nose and the tail may not run into the wheel arches.
            float nose = s.halfLength - s.frontAxleZ - archRadius;
            float rear = s.halfLength + s.rearAxleZ - archRadius;
            Fit(ref noseCornerTop, ref noseRake, nose - 0.06f);
            noseCorner = Mathf.Min(noseCorner, nose - Tuck - 0.02f);
            Fit(ref tailCornerTop, ref tailRake, rear - 0.04f);
            tailCorner = Mathf.Min(tailCorner, rear - Tuck - 0.02f);
            noseTopZ = s.halfLength - noseCornerTop - noseRake;
            tailTopZ = -s.halfLength + tailCornerTop + tailRake;
        }

        /// <summary>What makes each model look like itself; every design is invented. A model that is not known here gets the looks of its class.</summary>
        private void Character(VehicleModelConfig model)
        {
            switch (model.id)
            {
                case "zeppa_uno":
                    Nose(0.73f, 0.2f, 0.22f, 0.13f, 1.5f);
                    face = CarFace.Slot; rim = RimKind.Cover;
                    Heads(0.66f, 0.95f, 0.66f, 0.92f, -0.03f);
                    Tails(0.76f, 0.985f, 0.56f, 0.95f, false);
                    break;
                case "orvik_e":
                    Nose(0.79f, 0.24f, 0.27f, 0.12f, 1.35f);
                    face = CarFace.Closed; rim = RimKind.Aero; exhausts = 0;
                    Heads(0.7f, 0.94f, 0.7f, 0.9f, 0f);
                    Tails(0.7f, 0.97f, 0.74f, 0.93f, false);
                    break;
                case "lindro_familia":
                    Nose(0.71f, 0.2f, 0.2f, 0.17f, 1.8f);
                    face = CarFace.Bars; rim = RimKind.TenSpoke; roofRails = true;
                    Heads(0.56f, 0.95f, 0.7f, 0.9f, 0.04f);
                    Tails(0.72f, 0.985f, 0.6f, 0.95f, false);
                    break;
                case "lindro_sedan":
                    Nose(0.69f, 0.21f, 0.2f, 0.18f, 1.8f);
                    face = CarFace.Bars; rim = RimKind.DoubleSpoke; exhausts = 2;
                    Heads(0.55f, 0.95f, 0.7f, 0.89f, 0.05f);
                    Tails(0.5f, 0.96f, 0.68f, 0.9f, false);
                    break;
                case "corvane_eq":
                    Nose(0.66f, 0.26f, 0.3f, 0.2f, 1.6f);
                    face = CarFace.Closed; rim = RimKind.Aero; exhausts = 0;
                    Heads(0.5f, 0.95f, 0.8f, 0.92f, 0.05f);
                    Tails(0.55f, 0.97f, 0.76f, 0.88f, true);
                    tailY = s.beltY + 0.035f;
                    break;
                case "astrel_terra":
                    Nose(0.87f, 0.17f, 0.15f, 0.1f, 2.2f);
                    face = CarFace.Tall; rim = RimKind.FiveSpoke; cladding = true; roofRails = true; exhausts = 2;
                    Heads(0.6f, 0.95f, 0.76f, 0.91f, 0.03f);
                    Tails(0.68f, 0.985f, 0.66f, 0.9f, false);
                    break;
                case "velcore_fulmine":
                    Nose(0.5f, 0.3f, 0.34f, 0.3f, 1.15f);
                    face = CarFace.Split; rim = RimKind.DoubleSpoke; exhausts = 4;
                    Heads(0.62f, 0.94f, 0.72f, 0.94f, 0.1f);
                    Tails(0.5f, 0.95f, 0.72f, 0.86f, false);
                    tailY = 0.77f; tailCorner = 0.2f; tailCornerTop = 0.14f; tailRake = 0.06f; crown = 0.01f; noseTaper = 0.1f;
                    fender = new Vector2(0.3f, 0.66f);
                    break;
                case "corvane_halden":
                    Nose(0.75f, 0.2f, 0.22f, 0.16f, 1.9f);
                    face = CarFace.Tall; rim = RimKind.TenSpoke; roofRails = true; exhausts = 2;
                    Heads(0.52f, 0.95f, 0.79f, 0.92f, 0.02f);
                    Tails(0.66f, 0.985f, 0.72f, 0.93f, true);
                    break;
                case "politie":
                    Nose(0.7f, 0.2f, 0.2f, 0.17f, 1.8f);
                    face = CarFace.Bars; rim = RimKind.FiveSpoke; exhausts = 2;
                    Heads(0.55f, 0.95f, 0.7f, 0.89f, 0.05f);
                    Tails(0.5f, 0.96f, 0.68f, 0.9f, false);
                    break;
                default:
                    if (s.Work)
                    {
                        Working();
                        break;
                    }
                    if (s.shape == VehicleShape.Coupe)
                    {
                        goto case "velcore_fulmine";
                    }
                    if (s.electric)
                    {
                        face = CarFace.Closed;
                        rim = RimKind.Aero;
                        exhausts = 0;
                    }
                    cladding = s.shape == VehicleShape.Suv;
                    break;
            }
        }

        private void Working()
        {
            Nose(s.beltY - 0.12f, 0.16f, 0.16f, 0.12f, 2.2f);
            face = s.shape == VehicleShape.Truck || s.shape == VehicleShape.Semi ? CarFace.Tall : CarFace.Bars;
            rim = RimKind.Cover;
            exhausts = s.Open ? 0 : 1;
            tailY = s.shape == VehicleShape.Semi ? VehicleStyle.DeckY : s.shape == VehicleShape.Truck ? VehicleStyle.TruckFloorY - 0.08f : s.beltY;
            tailCorner = 0.05f;
            tailCornerTop = 0.04f;
            tailRake = 0.02f;
            tailTaper = 0.01f;
            if (s.shape == VehicleShape.Trailer)
            {
                Tails(0.6f, 0.95f, 0.45f, 0.8f, false);
                return;
            }
            if (s.Open)
            {
                Heads(0.12f, 0.32f, 0.7f, 0.86f, 0f);
                Tails(0.62f, 0.9f, 0.6f, 0.74f, false);
                return;
            }
            Heads(0.66f, 0.95f, 0.62f, 0.86f, 0f);
            Tails(0.86f, 0.985f, 0.3f, 0.8f, false);
        }

        private static void Fit(ref float corner, ref float rake, float room)
        {
            float wanted = corner + rake;
            if (wanted > room)
            {
                corner *= room / wanted;
                rake *= room / wanted;
            }
        }

        private void Nose(float y, float corner, float cornerTop, float rake, float power)
        {
            noseY = y;
            noseCorner = corner;
            noseCornerTop = cornerTop;
            noseRake = rake;
            hoodPower = power;
        }

        private void Heads(float x0, float x1, float v0, float v1, float slant)
        {
            headX = new Vector2(x0, x1);
            headV = new Vector2(v0, v1);
            headSlant = slant;
        }

        private void Tails(float x0, float x1, float v0, float v1, bool bar)
        {
            tailX = new Vector2(x0, x1);
            tailV = new Vector2(v0, v1);
            tailBar = bar;
        }

        private static float S(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        // ---------------------------------------------------------------- wheels

        /// <summary>How far a front wheel has to slide inwards when it turns, so the tyre stays inside the body.</summary>
        public static float SlideIn(VehicleStyle s, float degrees)
        {
            float a = Mathf.Abs(degrees) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(a);
            float cos = Mathf.Cos(a);
            float half = s.wheelWidth * 0.5f;
            float out1 = (s.wheelRadius - TyreShoulder) * sin + half * cos;
            float out2 = s.wheelRadius * sin + (half - TyreShoulder) * cos;
            return Mathf.Max(0f, s.wheelX + Mathf.Max(out1, out2) - (s.halfWidth - Inside));
        }

        public bool InArch(float z)
        {
            return Mathf.Min(Mathf.Abs(z - s.frontAxleZ), Mathf.Abs(z - s.rearAxleZ)) < archRadius;
        }

        /// <summary>The edge of the arch over the nearest wheel; level with the axle at its ends.</summary>
        public float ArchY(float z)
        {
            float dz = Mathf.Min(Mathf.Abs(z - s.frontAxleZ), Mathf.Abs(z - s.rearAxleZ));
            return s.wheelRadius + Mathf.Sqrt(Mathf.Max(0f, archRadius * archRadius - dz * dz));
        }

        /// <summary>The lower edge of the side: the sill, or the arch over a wheel.</summary>
        public float Lower(float z)
        {
            return InArch(z) ? ArchY(z) : s.bottomY;
        }

        // ---------------------------------------------------------------- heights

        /// <summary>The line of the hood, the belt and the boot without the swelling over the wheels.</summary>
        public float Base(float z)
        {
            if (z > s.windshieldBottomZ)
            {
                return Mathf.Lerp(s.beltY, noseY, Mathf.Pow(Mathf.InverseLerp(s.windshieldBottomZ, noseTopZ, z), hoodPower));
            }
            if (z < s.rearGlassBottomZ)
            {
                return Mathf.Lerp(s.beltY, tailY, S(Mathf.InverseLerp(s.rearGlassBottomZ, tailTopZ, z) * (s.shape == VehicleShape.Semi || s.shape == VehicleShape.Truck ? 9f : 1.4f)));
            }
            return s.beltY;
        }

        /// <summary>The upper edge of the side: always over the wheel arches.</summary>
        public float Top(float z)
        {
            float y = Base(z);
            return Mathf.Max(Over(y, z - s.frontAxleZ), Over(y, z - s.rearAxleZ));
        }

        private float Over(float y, float dz)
        {
            const float metal = 0.05f;
            const float soft = 0.035f;
            float r = archRadius + metal;
            // A little wider than the arch, so the swelling runs out gently.
            float reach = r * 1.35f;
            if (Mathf.Abs(dz) >= reach)
            {
                return y;
            }
            float bump = s.wheelRadius + r * Mathf.Cos(dz / reach * Mathf.PI * 0.5f);
            float h = Mathf.Max(soft - Mathf.Abs(y - bump), 0f) / soft;
            return Mathf.Max(y, bump) + h * h * soft * 0.25f;
        }

        /// <summary>The hood and the boot across the car; f is 0 in the middle and 1 at the edge.</summary>
        public float HoodY(float f, float z)
        {
            float from = z > 0f ? Mathf.InverseLerp(s.windshieldBottomZ, s.windshieldBottomZ + 0.25f, z) : Mathf.InverseLerp(s.rearGlassBottomZ, s.rearGlassBottomZ - 0.2f, z);
            float middle = Base(z) + crown * from;
            return Mathf.Lerp(middle, Top(z), S((Mathf.Abs(f) - fender.x) / (fender.y - fender.x)));
        }

        // ---------------------------------------------------------------- side

        /// <summary>Half the width of the body at a height between the sill (0) and the upper edge (1).</summary>
        public float HalfWidth(float v, float z)
        {
            float inset = 0.05f * (1f - S(v / 0.24f)) + 0.035f * S((v - 0.74f) / 0.26f);
            float front = s.frontAxleZ + archRadius * 0.95f;
            float rear = s.rearAxleZ - archRadius * 0.95f;
            float taper = 0f;
            if (z > front)
            {
                float u = (z - front) / Mathf.Max(0.05f, s.halfLength - front);
                taper = noseTaper * u * u;
            }
            else if (z < rear)
            {
                float u = (rear - z) / Mathf.Max(0.05f, s.halfLength + rear);
                taper = tailTaper * u * u;
            }
            return (s.halfWidth - inset) * (1f - taper);
        }

        /// <summary>The part between sill and edge at a height.</summary>
        public float V(float y, float z)
        {
            return Mathf.Clamp01((y - s.bottomY) / (Top(z) - s.bottomY));
        }

        public Vector3 Side(int side, float z, float y)
        {
            return new Vector3(side * HalfWidth(V(y, z), z), y, z);
        }

        // ---------------------------------------------------------------- nose and tail

        private float EndCorner(int dir, float v)
        {
            return dir > 0 ? Mathf.Lerp(noseCorner, noseCornerTop, S((v - 0.5f) * 2f)) : Mathf.Lerp(tailCorner, tailCornerTop, S((v - 0.5f) * 2f));
        }

        private float EndRake(int dir, float v)
        {
            float tuck = Tuck * (1f - S(v / 0.16f));
            float up = v <= 0.5f ? 0f : Mathf.Pow((v - 0.5f) * 2f, 1.3f);
            return tuck + up * (dir > 0 ? noseRake : tailRake);
        }

        /// <summary>Where the side meets the nose or the tail, at a height.</summary>
        public float CornerZ(int dir, float v)
        {
            return dir * (s.halfLength - EndCorner(dir, v) - EndRake(dir, v));
        }

        /// <summary>How far the hood or the boot reaches past its corners, in the middle of the car.</summary>
        public float Bow(int dir, float f)
        {
            return dir * EndCorner(dir, 1f) * (1f - Mathf.Pow(Mathf.Abs(f), 2.4f));
        }

        /// <summary>The height of the nose or the tail at the hood's edge.</summary>
        public float EndTop(int dir)
        {
            return Top(dir > 0 ? noseTopZ : tailTopZ);
        }

        /// <summary>A point on the nose (dir 1) or the tail (dir -1): f from -1 to 1 across the car, v from the sill to the hood.</summary>
        public Vector3 End(int dir, float f, float v)
        {
            float depth = EndCorner(dir, v) * Mathf.Pow(Mathf.Abs(f), 2.4f) + EndRake(dir, v);
            float cornerZ = CornerZ(dir, v);
            float middle = HoodY(f, dir > 0 ? noseTopZ : tailTopZ);
            float y = Mathf.Lerp(s.bottomY, Mathf.Lerp(EndTop(dir), middle, S((v - 0.6f) / 0.4f)), v);
            return new Vector3(f * HalfWidth(v, cornerZ), y, dir * (s.halfLength - depth));
        }
    }
}
