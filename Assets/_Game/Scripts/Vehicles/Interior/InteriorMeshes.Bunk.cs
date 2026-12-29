using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Behind the seats of a truck: a bed across the cab, a shelf above it, a curtain and a small lamp. Somebody can log out in it.</summary>
    public sealed partial class InteriorMeshes
    {
        private void Bunk(VehicleStyle s, float x, float floor)
        {
            float rear = s.rearGlassBottomZ + 0.05f;
            float front = Mathf.Min(cabin.seats.frontRowZ - 0.46f, rear + 0.82f);
            float middle = (rear + front) * 0.5f;
            float deep = front - rear;
            float wide = 2f * x - 0.04f;
            float bed = BedY(cabin.seats);
            int round = detail > 0 ? 2 : 1;
            InteriorPaint sheet = new InteriorPaint(InteriorSurface.Fabric, 208, 206, 198, 20);
            InteriorPaint blanket = new InteriorPaint(InteriorSurface.Fabric, 52, 74, 108, 10);
            // The box under it for bags, the mattress, a blanket and a pillow.
            b.RoundBox(V(0f, (floor + bed - 0.12f) * 0.5f, middle), V(wide, bed - 0.12f - floor, deep), 0.02f, Quaternion.identity, 1, m.dashLow);
            b.RoundBox(V(0f, bed - 0.06f, middle), V(wide, 0.13f, deep), 0.035f, Quaternion.identity, round, sheet);
            b.RoundBox(V(-0.2f, bed + 0.004f, middle), V(wide * 0.68f, 0.05f, deep - 0.02f), 0.02f, Quaternion.identity, round, blanket);
            b.RoundBox(V(x - 0.32f, bed + 0.04f, middle), V(0.36f, 0.1f, deep * 0.62f), 0.04f, Quaternion.identity, round, sheet.Shade(1.06f));
            // Cupboards under the roof.
            float shelf = cabin.roofY - 0.3f;
            b.RoundBox(V(0f, shelf + 0.12f, rear + 0.13f), V(wide - 0.2f, 0.25f, 0.27f), 0.02f, Quaternion.identity, 1, m.dashLow);
            if (detail == 0)
            {
                return;
            }
            for (int i = -1; i <= 1; i++)
            {
                b.RoundBox(V(i * 0.6f, shelf + 0.12f, rear + 0.27f), V(0.56f, 0.21f, 0.012f), 0.01f, Quaternion.identity, 1, m.lining.Shade(0.86f));
                b.RoundBox(V(i * 0.6f, shelf + 0.04f, rear + 0.282f), V(0.12f, 0.014f, 0.012f), 0.004f, Quaternion.identity, 1, m.metal);
            }
            // The curtain, open, in folds at both sides.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < 4; i++)
                {
                    b.RoundBox(V(side * (x - 0.07f - i * 0.035f), (bed + cabin.roofY) * 0.5f, front + 0.03f + (i & 1) * 0.02f), V(0.03f, cabin.roofY - bed - 0.08f, 0.045f), 0.012f, Quaternion.identity, 1, blanket.Shade(0.8f));
                }
            }
            b.Tube(new[] { V(-x + 0.04f, cabin.roofY - 0.04f, front + 0.035f), V(x - 0.04f, cabin.roofY - 0.04f, front + 0.035f) }, 0.007f, 5, false, m.metal);
            b.RoundBox(V(x - 0.1f, bed + 0.42f, rear + 0.03f), V(0.09f, 0.05f, 0.05f), 0.015f, Quaternion.identity, 1, new InteriorPaint(InteriorSurface.Glass, 235, 222, 180, 160));
        }

        /// <summary>Where somebody lies, in the truck's own space: the head at the right, on the pillow.</summary>
        public static Vector3 InBed(CabinLayout cabin)
        {
            float rear = cabin.style.rearGlassBottomZ + 0.05f;
            float front = Mathf.Min(cabin.seats.frontRowZ - 0.46f, rear + 0.82f);
            float y = BedY(cabin.seats);
            return new Vector3(cabin.HalfWidthAt(y) - 1.03f, y + 0.02f, (rear + front) * 0.5f);
        }

        /// <summary>The top of the mattress.</summary>
        public static float BedY(VehicleLayout seats)
        {
            return seats.floorY + 0.56f;
        }
    }
}
