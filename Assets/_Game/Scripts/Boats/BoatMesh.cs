using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Boats made from code, like the ferry. One mesh for every kind and colour, shared by all boats like that.</summary>
    public static class BoatMesh
    {
        private static readonly Mesh[] Made = new Mesh[BoatSpec.All.Length * 8];

        public static void Show(Transform root, BoatSpec spec, int paint)
        {
            int key = BoatSpec.IndexOf(spec.id) * 8 + Mathf.Clamp(paint, 0, BoatPaints.Colours.Length - 1);
            if (Made[key] == null)
            {
                Made[key] = Build(spec, BoatPaints.Colours[key % 8]).ToMesh("Boat_" + spec.id);
            }
            IslandWorld.MeshObject(root, "Hull", Made[key], IslandWorld.Material, true);
            if (spec.walkers > 0)
            {
                BoatLid.Make(root, "Lid", z => YachtPlan.HalfAt(z) * 0.93f - 0.02f, YachtPlan.Stern + 0.02f, 5.4f, 0.4f);
            }
            else
            {
                SmallBoatMesh.Lid(root, spec);
            }
        }

        public static CityMesh Build(BoatSpec spec, Color32 paint)
        {
            // A white rowing boat is one of plain wood.
            return spec.walkers > 0 ? YachtMesh.Outside(paint) : spec.UsesFuel ? SmallBoatMesh.Motor(spec, paint) : SmallBoatMesh.Row(paint, Same(paint, 0));
        }

        private static bool Same(Color32 a, int paint)
        {
            Color32 b = BoatPaints.Colours[paint];
            return a.r == b.r && a.g == b.g && a.b == b.b;
        }

        public static void Beam(CityMesh m, Vector3 a, Vector3 b, float half, Color32 colour)
        {
            Vector3 along = (b - a).normalized;
            Vector3 side = Vector3.Cross(along, Mathf.Abs(along.y) > 0.98f ? Vector3.forward : Vector3.up).normalized * half;
            Vector3 up = Vector3.Cross(side, along).normalized * half;
            m.Face(a + up - side, b + up - side, b + up + side, a + up + side, up, colour);
            m.Face(a - up - side, b - up - side, b - up + side, a - up + side, -up, colour);
            m.Face(a - up + side, b - up + side, b + up + side, a + up + side, side, colour);
            m.Face(a - up - side, b - up - side, b + up - side, a + up - side, -side, colour);
        }
    }
}
