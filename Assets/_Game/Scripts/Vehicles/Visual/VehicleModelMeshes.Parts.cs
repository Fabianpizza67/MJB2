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

        public byte[] glassParts;
        public Vector3[] glassVertices;
        private readonly Mesh[] doorGlass = new Mesh[VehicleLooseParts.Count];
        private Mesh wiper;
        private int[] glassTriangles;
        private readonly LoosePieceMesh[] loose = new LoosePieceMesh[VehicleLooseParts.Count * Details];

        /// <summary>The body's triangles without the missing parts.</summary>
        public List<int> BodyWithout(ushort missing, CarDetail detail = CarDetail.Simple)
        {
            CarBodyMesh body = Body(detail);
            return Without(body.indices, body.parts, missing);
        }

        /// <summary>The windows without those in missing doors.</summary>
        public List<int> GlassWithout(ushort missing)
        {
            return Without(glassTriangles, glassParts, missing);
        }

        /// <summary>Where the four corners of a side window start in the glass (0 front left, 1 front right, 2 rear left, 3 rear right).</summary>
        public static int FirstVertexOfWindow(int window)
        {
            return window == 0 ? 8 : window == 1 ? 16 : window == 2 ? 12 : 20;
        }

        private readonly Mesh[] backDoors = new Mesh[2 * Details];

        /// <summary>One of the two back doors of a van (0 left, 1 right), seen from both sides, with its hinge at the origin.</summary>
        public Mesh BackDoor(int leaf, CarDetail detail)
        {
            int at = (int)detail * 2 + leaf;
            if (backDoors[at] == null)
            {
                LoosePieceMesh both = Loose(VehicleLooseParts.Boot, detail);
                Vector3[] corners = both.mesh.vertices;
                int[] all = both.mesh.triangles;
                List<int> own = new List<int>(all.Length / 2);
                for (int i = 0; i < all.Length; i += 3)
                {
                    if (corners[all[i]].x + corners[all[i + 1]].x + corners[all[i + 2]].x + both.centre.x * 3f < 0f == (leaf == 0))
                    {
                        own.Add(all[i]);
                        own.Add(all[i + 1]);
                        own.Add(all[i + 2]);
                    }
                }
                Vector3 hinge = new Vector3(leaf == 0 ? -VanCargo.DoorHalf : VanCargo.DoorHalf, 0f, -style.halfLength + 0.03f);
                for (int i = 0; i < corners.Length; i++)
                {
                    corners[i] += both.centre - hinge;
                }
                Mesh mesh = Object.Instantiate(both.mesh);
                mesh.name = both.mesh.name + " " + leaf;
                mesh.SetVertices(corners);
                mesh.SetTriangles(own, 0, true);
                backDoors[at] = mesh;
            }
            return backDoors[at];
        }

        /// <summary>Only the window of one door, for while it swings open.</summary>
        public Mesh DoorGlass(int part)
        {
            if (doorGlass[part] == null)
            {
                List<int> own = new List<int>(6);
                for (int i = 0; i < glassTriangles.Length; i++)
                {
                    if (glassParts[glassTriangles[i]] == part + 1)
                    {
                        own.Add(glassTriangles[i]);
                    }
                }
                Mesh mesh = Object.Instantiate(glass);
                mesh.name = glass.name + " " + VehicleLooseParts.Ids[part];
                mesh.SetTriangles(own, 0, true);
                doorGlass[part] = mesh;
            }
            return doorGlass[part];
        }

        /// <summary>One wiper, its pivot at the origin and the blade up along Y; Z points away from the glass.</summary>
        public Mesh Wiper(float length)
        {
            if (wiper == null)
            {
                CarMeshBuilder b = new CarMeshBuilder();
                Color32 black = new Color32(16, 16, 18, 60);
                b.Box(new Vector3(-0.011f, -0.012f, -0.004f), new Vector3(0.011f, length * 0.62f, 0.008f), black);
                b.Box(new Vector3(-0.006f, length * 0.14f, -0.014f), new Vector3(0.006f, length, -0.004f), black);
                wiper = b.ToMesh("Wiper");
            }
            return wiper;
        }

        /// <summary>The windscreen just inside the glass, with the place on it in metres as texture coordinates (x from the middle, y from below).</summary>
        public Mesh RainGlass()
        {
            Vector3[] corners = { glassVertices[0], glassVertices[1], glassVertices[2], glassVertices[3] };
            Vector3 bottom = (corners[0] + corners[3]) * 0.5f;
            Vector3 up = ((corners[1] + corners[2]) * 0.5f - bottom).normalized;
            Vector3 inward = Vector3.Cross(Vector3.right, up).normalized;
            inward *= inward.z > 0f ? -0.006f : 0.006f;
            Vector2[] at = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                at[i] = new Vector2(corners[i].x, Vector3.Dot(corners[i] - bottom, up));
                corners[i] += inward;
            }
            Mesh mesh = new Mesh { name = "RainGlass", vertices = corners, uv = at, triangles = new[] { 0, 1, 2, 0, 2, 3 } };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public bool HasPart(int part, CarDetail detail = CarDetail.Simple)
        {
            byte[] bodyParts = Body(detail).parts;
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
        public LoosePieceMesh Loose(int part, CarDetail detail = CarDetail.Simple)
        {
            int at = (int)detail * VehicleLooseParts.Count + part;
            if (loose[at] != null || !HasPart(part, detail))
            {
                return loose[at];
            }
            CarBodyMesh body = Body(detail);
            Vector3[] bodyVertices = body.vertices;
            int[] bodyTriangles = body.indices;
            byte[] bodyParts = body.parts;
            Vector3[] normals = body.mesh.normals;
            Color32[] colors = body.mesh.colors32;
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
            Mesh mesh = new Mesh { name = body.mesh.name + " " + VehicleLooseParts.Ids[part] };
            mesh.SetVertices(vertices);
            mesh.SetNormals(outNormals);
            mesh.SetColors(outColors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            loose[at] = new LoosePieceMesh { mesh = mesh, centre = centre, size = Vector3.Max(max - min, Vector3.one * ThinnestPart) };
            return loose[at];
        }
    }
}
