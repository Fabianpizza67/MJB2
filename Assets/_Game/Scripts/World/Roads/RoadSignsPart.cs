using System;
using System.Collections.Generic;
using CityGame.World.Expansion;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Roads
{
    [Serializable]
    public struct SignPole
    {
        public float x;
        public float z;
        public float y;
        public float facing;
        public string[] signs;
    }

    [Serializable]
    public struct ZebraCrossing
    {
        public float x;
        public float z;
        public float halfWidth;
    }

    /// <summary>Where the signs and the zebra crossings are: Resources/World/RoadSigns.json.</summary>
    [Serializable]
    public sealed class RoadSignPlan
    {
        public const string Resource = "World/RoadSigns";

        public SignPole[] poles = new SignPole[0];
        public ZebraCrossing[] zebras = new ZebraCrossing[0];

        public static RoadSignPlan Load()
        {
            return JsonUtility.FromJson<RoadSignPlan>(Resources.Load<TextAsset>(Resource).text);
        }
    }

    /// <summary>
    /// Puts up the road signs: a steel pole with a collider (everywhere, also on the server) and, where there is a screen, the faces. All
    /// faces of the city are one mesh with one picture sheet, so they cost one draw call.
    /// </summary>
    public static class RoadSignsPart
    {
        /// <summary>The lowest edge of the lowest sign above the ground: people walk under it.</summary>
        public const float Clearance = 2.2f;
        private const float PoleRadius = 0.04f;
        private const float Between = 0.06f;
        private const float StripeWidth = 0.5f;

        public static void Build(Transform root, CityPalette p)
        {
            Transform parent = PropKit.Group(root, "SignPoles");
            RoadSignPlan plan = RoadSignPlan.Load();
            Material metal = p.Get("Metal_Grey");
            for (int i = 0; i < plan.poles.Length; i++)
            {
                SignPole pole = plan.poles[i];
                Transform t = PropKit.Group(parent, "SignPole");
                t.localPosition = new Vector3(pole.x, pole.y, pole.z);
                t.localRotation = Quaternion.Euler(0f, pole.facing, 0f);
                BuildingKit.Column(t, "Post", Vector3.zero, PoleRadius, HeightOf(pole) + 0.05f, metal);
                PropKit.SetLayer(t, CityLayers.Props);
            }
            if (CityGame.Core.HeadlessMode.Active)
            {
                return;
            }
            Material paint = p.Get("Road_Paint");
            for (int i = 0; i < plan.zebras.Length; i++)
            {
                ZebraCrossing zebra = plan.zebras[i];
                int stripes = Mathf.FloorToInt(zebra.halfWidth * 2f / (2f * StripeWidth));
                for (int s = 0; s < stripes; s++)
                {
                    Vector3 at = new Vector3(zebra.x, MapLayout.RoadTop + 0.006f, zebra.z - zebra.halfWidth + (2f * s + 1f) * StripeWidth);
                    Details.DetailKit.Box(parent, "RoadPaint", at, new Vector3(3.2f, 0.01f, StripeWidth), paint, 0);
                }
            }
        }

        /// <summary>The top of the highest sign above the ground.</summary>
        public static float HeightOf(in SignPole pole)
        {
            float height = Clearance;
            for (int i = 0; i < pole.signs.Length; i++)
            {
                height += 2f * SignShapes.HalfSize(KindOf(pole.signs[i])) + (i > 0 ? Between : 0f);
            }
            return height;
        }

        public static SignKind KindOf(string name)
        {
            return (SignKind)Enum.Parse(typeof(SignKind), name);
        }

        /// <summary>The faces, made after the scenery was merged so their picture stays their own.</summary>
        public static GameObject BuildFaces(Transform root, CityPalette p)
        {
            RoadSignPlan plan = RoadSignPlan.Load();
            List<Vector3> vertices = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            List<int> triangles = new List<int>();
            for (int i = 0; i < plan.poles.Length; i++)
            {
                SignPole pole = plan.poles[i];
                Quaternion turn = Quaternion.Euler(0f, pole.facing, 0f);
                float top = HeightOf(pole);
                for (int s = 0; s < pole.signs.Length; s++)
                {
                    SignKind kind = KindOf(pole.signs[s]);
                    float half = SignShapes.HalfSize(kind);
                    Vector3 centre = new Vector3(pole.x, pole.y + top - half, pole.z) + turn * new Vector3(0f, 0f, PoleRadius + 0.02f);
                    Face(vertices, normals, uvs, triangles, kind, centre, turn, half);
                    top -= 2f * half + Between;
                }
            }
            Mesh mesh = new Mesh { name = "RoadSignFaces" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            GameObject go = new GameObject("RoadSignFaces");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            OwnedMesh.Attach(go, mesh);
            Material material = new Material(p.Get("Trim_White")) { name = "RoadSigns" };
            material.SetTexture("_BaseMap", SignArt.Make());
            material.SetColor("_BaseColor", Color.white);
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<RoadSignFaces>().Own(material);
            return go;
        }

        private static void Face(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs, List<int> triangles, SignKind kind, Vector3 centre, Quaternion turn, float half)
        {
            Vector2[] outline = SignShapes.Outline(kind);
            for (int back = 0; back < 2; back++)
            {
                int first = vertices.Count;
                for (int i = 0; i < outline.Length; i++)
                {
                    // Seen from the front, the right side of the picture is at the sign's own left.
                    vertices.Add(centre + turn * new Vector3(-outline[i].x * half, outline[i].y * half, back == 0 ? 0f : -0.012f));
                    normals.Add(turn * (back == 0 ? Vector3.forward : Vector3.back));
                    // The back is bare metal: the grey corner of the sheet.
                    uvs.Add(back == 0 ? SignArt.Uv(kind, outline[i]) : SignArt.BackUv);
                }
                for (int i = 1; i + 1 < outline.Length; i++)
                {
                    triangles.Add(first);
                    triangles.Add(first + (back == 0 ? i : i + 1));
                    triangles.Add(first + (back == 0 ? i + 1 : i));
                }
            }
        }
    }

    /// <summary>Frees the sign material and its picture with the city.</summary>
    public sealed class RoadSignFaces : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        private Material material;

        public void Own(Material owned)
        {
            material = owned;
        }

        private void OnDestroy()
        {
            if (material != null)
            {
                Destroy(material.GetTexture("_BaseMap"));
                Destroy(material);
            }
        }
    }
}
