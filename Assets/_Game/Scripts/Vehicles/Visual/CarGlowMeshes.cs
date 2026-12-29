using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The soft light round lamps that are on, and the patch of light on the road in front of a car without a real beam. Both are drawn by
    /// CityGame/VehicleGlow: the first texture coordinates hold the place in the glow (x, y), its radius (z; 0 = flat on the road) and how far
    /// it is pulled towards the viewer (w), so it is not cut off by the lamp or a bump in the road.
    /// </summary>
    public sealed class CarGlowMeshes
    {
        private const float RoadLength = 15f;
        private const float RoadHeight = 0.05f;
        private const float RoadPull = 0.5f;
        private const float LampPull = 0.16f;
        private const int Across = 6;
        private const int Along = 5;
        private static readonly Color32 Warm = new Color32(255, 242, 214, 255);
        private static readonly Color32 Red = new Color32(255, 26, 16, 255);
        private static readonly Color32 Amber = new Color32(255, 132, 20, 255);
        private static readonly Color32 Blue = new Color32(40, 90, 255, 255);

        private static Mesh road;

        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector4> places = new List<Vector4>();
        private readonly List<Color32> colours = new List<Color32>();
        private readonly List<int> triangles = new List<int>();

        /// <summary>The glow of one lamp group, or null when the group has none.</summary>
        public static Mesh Lamp(CarBodyShape c, LampGroup group)
        {
            CarGlowMeshes m = new CarGlowMeshes();
            VehicleStyle s = c.s;
            bool trailer = s.shape == VehicleShape.Trailer;
            if (trailer && group == LampGroup.Head)
            {
                return null;
            }
            switch (group)
            {
                case LampGroup.Head: m.Both(c, group, 0.42f, Warm); break;
                case LampGroup.Tail: m.Both(c, group, 0.26f, Red); break;
                case LampGroup.Brake: m.Both(c, group, 0.44f, Red); break;
                case LampGroup.Reverse: m.Both(c, group, 0.26f, Warm); break;
                case LampGroup.IndicatorLeft:
                case LampGroup.IndicatorRight:
                    {
                        int side = group == LampGroup.IndicatorLeft ? -1 : 1;
                        Vector3 front = CarLampMeshes.Centre(c, LampGroup.Head, side);
                        front.x = side * Mathf.Lerp(Mathf.Abs(front.x), s.halfWidth, 0.6f);
                        if (!trailer)
                        {
                            m.Halo(front, new Vector3(side * 0.5f, 0f, 0.86f), 0.3f, Amber);
                        }
                        m.Halo(CarLampMeshes.Centre(c, group, side), new Vector3(side * 0.5f, 0f, -0.86f), 0.3f, Amber);
                        break;
                    }
                default:
                    if (!s.lightBar)
                    {
                        return null;
                    }
                    m.Halo(new Vector3(group == LampGroup.BeaconLeft ? -0.32f : 0.32f, s.roofY + 0.1f, s.roofFrontZ - 0.35f), Vector3.up, 0.95f, Blue);
                    break;
            }
            return m.ToMesh(s.shape + " glow " + group);
        }

        /// <summary>The light on the road, starting at the origin and going along Z. One mesh for all cars.</summary>
        public static Mesh Road()
        {
            if (road != null)
            {
                return road;
            }
            CarGlowMeshes m = new CarGlowMeshes();
            for (int k = 0; k <= Along; k++)
            {
                float v = k / (float)Along;
                float half = Mathf.Lerp(0.95f, 3.4f, v);
                for (int i = 0; i <= Across; i++)
                {
                    float u = i * 2f / Across - 1f;
                    m.Add(new Vector3(u * half, RoadHeight, 0.3f + v * RoadLength), Vector3.up, new Vector4(u, v, 0f, RoadPull), Warm);
                }
            }
            for (int k = 0; k < Along; k++)
            {
                for (int i = 0; i < Across; i++)
                {
                    int a = k * (Across + 1) + i;
                    m.Quad(a, a + Across + 1, a + Across + 2, a + 1);
                }
            }
            road = m.ToMesh("Car light on the road");
            road.hideFlags = HideFlags.HideAndDontSave;
            return road;
        }

        private void Both(CarBodyShape c, LampGroup group, float radius, Color32 colour)
        {
            Vector3 way = group == LampGroup.Head ? Vector3.forward : Vector3.back;
            Halo(CarLampMeshes.Centre(c, group, -1), way, radius, colour);
            Halo(CarLampMeshes.Centre(c, group, 1), way, radius, colour);
        }

        /// <summary>Four corners in one point: the shader spreads them out towards the viewer.</summary>
        private void Halo(Vector3 at, Vector3 way, float radius, Color32 colour)
        {
            int first = vertices.Count;
            Add(at, way, new Vector4(-1f, -1f, radius, LampPull), colour);
            Add(at, way, new Vector4(-1f, 1f, radius, LampPull), colour);
            Add(at, way, new Vector4(1f, 1f, radius, LampPull), colour);
            Add(at, way, new Vector4(1f, -1f, radius, LampPull), colour);
            Quad(first, first + 1, first + 2, first + 3);
        }

        private void Add(Vector3 at, Vector3 normal, Vector4 place, Color32 colour)
        {
            vertices.Add(at);
            normals.Add(normal);
            places.Add(place);
            colours.Add(colour);
        }

        private void Quad(int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }

        private Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, places);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(2f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
