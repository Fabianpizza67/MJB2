using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>One part on its own, for lying on the road.</summary>
    public sealed class LoosePieceMesh
    {
        public Mesh mesh;
        /// <summary>The middle of the part on the car; the mesh is built around it.</summary>
        public Vector3 centre;
        public Vector3 size;
    }

    /// <summary>The parts of a car that can come off: which triangles belong to them, and a mesh of each part alone (made when first needed).</summary>
    public sealed partial class VehicleModelMeshes
    {
        private const float ThinnestPart = 0.06f;

        public byte[] bodyParts;
        public byte[] glassParts;
        private int[] bodyTriangles;
        private int[] glassTriangles;
        private readonly LoosePieceMesh[] loose = new LoosePieceMesh[VehicleLooseParts.Count];

        /// <summary>The body's triangles without the missing parts.</summary>
        public List<int> BodyWithout(ushort missing)
        {
            return Without(bodyTriangles, bodyParts, missing);
        }

        /// <summary>The windows without those in missing doors.</summary>
        public List<int> GlassWithout(ushort missing)
        {
            return Without(glassTriangles, glassParts, missing);
        }

        public bool HasPart(int part)
        {
            for (int i = 0; i < bodyParts.Length; i++)
            {
                if (bodyParts[i] == part + 1)
                {
                    return true;
                }
            }
            return false;
        }

        private static List<int> Without(int[] triangles, byte[] parts, ushort missing)
        {
            List<int> kept = new List<int>(triangles.Length);
            for (int i = 0; i < triangles.Length; i += 3)
            {
                int part = parts[triangles[i]] - 1;
                if (part < 0 || !VehicleLooseParts.Has(missing, part))
                {
                    kept.Add(triangles[i]);
                    kept.Add(triangles[i + 1]);
                    kept.Add(triangles[i + 2]);
                }
            }
            return kept;
        }

        /// <summary>The mesh of one part, seen from both sides, or null when this model has no such part.</summary>
        public LoosePieceMesh Loose(int part)
        {
            if (loose[part] != null || !HasPart(part))
            {
                return loose[part];
            }
            Vector3[] normals = body.normals;
            Color32[] colors = body.colors32;
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> outNormals = new List<Vector3>();
            List<Color32> outColors = new List<Color32>();
            List<int> triangles = new List<int>();
            Vector3 min = Vector3.one * float.MaxValue;
            Vector3 max = Vector3.one * float.MinValue;
            for (int i = 0; i < bodyTriangles.Length; i += 3)
            {
                if (bodyParts[bodyTriangles[i]] != part + 1)
                {
                    continue;
                }
                for (int k = 0; k < 6; k++)
                {
                    // The second three are the same triangle from behind.
                    int from = bodyTriangles[i + (k < 3 ? k : 5 - k)];
                    triangles.Add(vertices.Count);
                    vertices.Add(bodyVertices[from]);
                    outNormals.Add(k < 3 ? normals[from] : -normals[from]);
                    outColors.Add(colors[from]);
                    min = Vector3.Min(min, bodyVertices[from]);
                    max = Vector3.Max(max, bodyVertices[from]);
                }
            }
            Vector3 centre = (min + max) * 0.5f;
            for (int i = 0; i < vertices.Count; i++)
            {
                vertices[i] -= centre;
            }
            Mesh mesh = new Mesh { name = body.name + " " + VehicleLooseParts.Ids[part] };
            mesh.SetVertices(vertices);
            mesh.SetNormals(outNormals);
            mesh.SetColors(outColors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            loose[part] = new LoosePieceMesh { mesh = mesh, centre = centre, size = Vector3.Max(max - min, Vector3.one * ThinnestPart) };
            return loose[part];
        }
    }
}
