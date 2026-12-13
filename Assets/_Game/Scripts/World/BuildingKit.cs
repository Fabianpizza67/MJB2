using System.Collections.Generic;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>A rectangular hole in a wall, in wall coordinates (u = local X, v = local Y).</summary>
    public struct WallOpening
    {
        public float uMin;
        public float uMax;
        public float vMin;
        public float vMax;

        public WallOpening(float uMin, float uMax, float vMin, float vMax)
        {
            this.uMin = uMin;
            this.uMax = uMax;
            this.vMin = vMin;
            this.vMax = vMax;
        }

        public float Width => uMax - uMin;
        public float Height => vMax - vMin;
        public float CenterU => (uMin + uMax) * 0.5f;
        public float CenterV => (vMin + vMax) * 0.5f;
    }

    /// <summary>
    /// Primitive building blocks shared by all procedural buildings and the street builder.
    /// Everything is made from the built-in cube and cylinder meshes so it batches and instances well.
    /// </summary>
    public static class BuildingKit
    {
        private const float MinSegment = 0.01f;
        private const float FrameSize = 0.08f;
        private const float FrameDepth = 0.1f;

        private static Mesh cubeMesh;
        private static Mesh cylinderMesh;

        public static Mesh CubeMesh
        {
            get
            {
                if (cubeMesh == null)
                {
                    cubeMesh = GetPrimitiveMesh(PrimitiveType.Cube);
                }
                return cubeMesh;
            }
        }

        public static Mesh CylinderMesh
        {
            get
            {
                if (cylinderMesh == null)
                {
                    cylinderMesh = GetPrimitiveMesh(PrimitiveType.Cylinder);
                }
                return cylinderMesh;
            }
        }

        /// <summary>Creates a box. <paramref name="center"/> and <paramref name="size"/> are in the parent's space.</summary>
        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material, bool collider)
        {
            return Box(parent, name, center, size, Quaternion.identity, material, collider);
        }

        public static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation, Material material, bool collider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = CubeMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider)
            {
                go.AddComponent<BoxCollider>();
            }
            return go;
        }

        /// <summary>Creates an invisible box collider (used to close gaps between railing posts).</summary>
        public static GameObject Blocker(Transform parent, string name, Vector3 center, Vector3 size, Quaternion rotation)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = rotation;
            go.transform.localScale = size;
            go.AddComponent<BoxCollider>();
            return go;
        }

        /// <summary>Creates a vertical cylinder standing on <paramref name="bottom"/>.</summary>
        public static GameObject Column(Transform parent, string name, Vector3 bottom, float radius, float height, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = bottom + new Vector3(0f, height * 0.5f, 0f);
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = CylinderMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            go.AddComponent<CapsuleCollider>();
            return go;
        }

        /// <summary>
        /// Builds a wall in the parent's XY plane from <paramref name="zFront"/> to zFront + thickness,
        /// leaving the given openings free. The wall is split into horizontal bands at every opening edge;
        /// bands with the same gaps are merged so the wall uses as few cubes as possible.
        /// </summary>
        public static void Wall(Transform parent, string name, float uMin, float uMax, float vMin, float vMax,
            float zFront, float thickness, List<WallOpening> openings, Material material)
        {
            List<float> cuts = new List<float> { vMin, vMax };
            for (int i = 0; i < openings.Count; i++)
            {
                AddCut(cuts, Mathf.Clamp(openings[i].vMin, vMin, vMax));
                AddCut(cuts, Mathf.Clamp(openings[i].vMax, vMin, vMax));
            }
            cuts.Sort();

            List<Vector2> pending = new List<Vector2>();
            List<Vector2> current = new List<Vector2>();
            float pendingStart = vMin;
            float pendingEnd = vMin;
            int piece = 0;

            for (int band = 0; band < cuts.Count - 1; band++)
            {
                float b0 = cuts[band];
                float b1 = cuts[band + 1];
                if (b1 - b0 < MinSegment)
                {
                    continue;
                }

                current.Clear();
                float cursor = uMin;
                for (int i = 0; i < openings.Count; i++)
                {
                    WallOpening o = FindNextOpening(openings, cursor, b0, b1);
                    if (o.Width <= 0f)
                    {
                        break;
                    }
                    if (o.uMin - cursor > MinSegment)
                    {
                        current.Add(new Vector2(cursor, o.uMin));
                    }
                    cursor = o.uMax;
                }
                if (uMax - cursor > MinSegment)
                {
                    current.Add(new Vector2(cursor, uMax));
                }

                if (SameSegments(pending, current) && Mathf.Abs(pendingEnd - b0) < MinSegment)
                {
                    pendingEnd = b1;
                    continue;
                }

                piece = FlushSegments(parent, name, pending, pendingStart, pendingEnd, zFront, thickness, material, piece);
                pending.Clear();
                pending.AddRange(current);
                pendingStart = b0;
                pendingEnd = b1;
            }
            FlushSegments(parent, name, pending, pendingStart, pendingEnd, zFront, thickness, material, piece);
        }

        /// <summary>
        /// Dark glass inset in an opening plus a thin frame.
        /// <paramref name="outerZ"/> is the outside face of the wall; <paramref name="inward"/> is +1 or -1.
        /// </summary>
        public static void Window(Transform parent, WallOpening o, float outerZ, float inward, BuildingMaterialSet materials, bool detailed)
        {
            float frameZ = outerZ + inward * 0.1f;
            Box(parent, "Glass", new Vector3(o.CenterU, o.CenterV, outerZ + inward * 0.17f),
                new Vector3(o.Width, o.Height, 0.04f), materials.glass, true);
            Frame(parent, o, frameZ, materials.trim, true);

            if (detailed)
            {
                Box(parent, "Mullion", new Vector3(o.CenterU, o.CenterV, frameZ),
                    new Vector3(FrameSize * 0.7f, o.Height, FrameDepth * 0.8f), materials.trim, false);
                Box(parent, "Transom", new Vector3(o.CenterU, o.vMin + o.Height * 0.62f, frameZ),
                    new Vector3(o.Width, FrameSize * 0.7f, FrameDepth * 0.8f), materials.trim, false);
            }
        }

        /// <summary>A solid door filling the opening, with a frame on the sides and top.</summary>
        public static void Door(Transform parent, WallOpening o, float outerZ, float inward, BuildingMaterialSet materials)
        {
            Box(parent, "Door", new Vector3(o.CenterU, o.CenterV, outerZ + inward * 0.15f),
                new Vector3(o.Width, o.Height, 0.08f), materials.door, true);
            Frame(parent, o, outerZ + inward * 0.1f, materials.trim, false);
        }

        /// <summary>Thin frame around an opening. The bottom piece is skipped for doors.</summary>
        public static void Frame(Transform parent, WallOpening o, float z, Material material, bool withBottom)
        {
            Box(parent, "FrameTop", new Vector3(o.CenterU, o.vMax - FrameSize * 0.5f, z),
                new Vector3(o.Width, FrameSize, FrameDepth), material, false);
            Box(parent, "FrameLeft", new Vector3(o.uMin + FrameSize * 0.5f, o.CenterV, z),
                new Vector3(FrameSize, o.Height, FrameDepth), material, false);
            Box(parent, "FrameRight", new Vector3(o.uMax - FrameSize * 0.5f, o.CenterV, z),
                new Vector3(FrameSize, o.Height, FrameDepth), material, false);
            if (withBottom)
            {
                Box(parent, "FrameBottom", new Vector3(o.CenterU, o.vMin + FrameSize * 0.5f, z),
                    new Vector3(o.Width, FrameSize, FrameDepth), material, false);
            }
        }

        /// <summary>Removes a direct child by name (if any) and returns a fresh empty child with that name.</summary>
        public static Transform ResetChild(Transform parent, string name)
        {
            RemoveChild(parent, name);
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        public static void RemoveChild(Transform parent, string name)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name)
                {
                    DestroyObject(child.gameObject);
                }
            }
        }

        public static void DestroyObject(Object target)
        {
            if (Application.isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                Object.DestroyImmediate(target);
            }
        }

        private static Mesh GetPrimitiveMesh(PrimitiveType type)
        {
            GameObject temp = GameObject.CreatePrimitive(type);
            Mesh mesh = temp.GetComponent<MeshFilter>().sharedMesh;
            DestroyObject(temp);
            return mesh;
        }

        private static void AddCut(List<float> cuts, float value)
        {
            for (int i = 0; i < cuts.Count; i++)
            {
                if (Mathf.Abs(cuts[i] - value) < MinSegment)
                {
                    return;
                }
            }
            cuts.Add(value);
        }

        /// <summary>The left-most opening that starts at or after <paramref name="cursor"/> and fully covers the band.</summary>
        private static WallOpening FindNextOpening(List<WallOpening> openings, float cursor, float b0, float b1)
        {
            WallOpening best = default;
            float bestU = float.MaxValue;
            for (int i = 0; i < openings.Count; i++)
            {
                WallOpening o = openings[i];
                bool coversBand = o.vMin <= b0 + MinSegment && o.vMax >= b1 - MinSegment;
                if (coversBand && o.uMin >= cursor - MinSegment && o.uMin < bestU)
                {
                    best = o;
                    bestU = o.uMin;
                }
            }
            return best;
        }

        private static bool SameSegments(List<Vector2> a, List<Vector2> b)
        {
            if (a.Count != b.Count)
            {
                return false;
            }
            for (int i = 0; i < a.Count; i++)
            {
                if ((a[i] - b[i]).sqrMagnitude > MinSegment * MinSegment)
                {
                    return false;
                }
            }
            return true;
        }

        private static int FlushSegments(Transform parent, string name, List<Vector2> segments, float v0, float v1,
            float zFront, float thickness, Material material, int piece)
        {
            if (v1 - v0 < MinSegment)
            {
                return piece;
            }
            for (int i = 0; i < segments.Count; i++)
            {
                Vector2 s = segments[i];
                Box(parent, name + "_" + piece,
                    new Vector3((s.x + s.y) * 0.5f, (v0 + v1) * 0.5f, zFront + thickness * 0.5f),
                    new Vector3(s.y - s.x, v1 - v0, thickness), material, true);
                piece++;
            }
            return piece;
        }
    }
}
