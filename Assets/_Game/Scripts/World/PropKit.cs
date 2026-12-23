using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World
{
    /// <summary>
    /// Runtime versions of the street furniture pieces (trees, lamps, benches, bollards, spheres, discs) so
    /// generated districts can build them in play mode and in builds. Same shapes as City/Build Furniture.
    /// </summary>
    public static class PropKit
    {
        private static Mesh sphereMesh;

        public static Mesh SphereMesh
        {
            get
            {
                if (sphereMesh == null)
                {
                    GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    sphereMesh = temp.GetComponent<MeshFilter>().sharedMesh;
                    BuildingKit.DestroyObject(temp);
                }
                return sphereMesh;
            }
        }

        private static Mesh octagonMesh;

        /// <summary>
        /// Octagonal prism, apothem 0.5 (flat faces at +-0.5 on X and Z), from y -0.5 to 0.5, flat-shaded with
        /// UVs. Built once in code and shared.
        /// </summary>
        public static Mesh OctagonMesh
        {
            get
            {
                if (octagonMesh == null)
                {
                    octagonMesh = BuildOctagon();
                }
                return octagonMesh;
            }
        }

        private static Mesh BuildOctagon()
        {
            const int sides = 8;
            float radius = 0.5f / Mathf.Cos(Mathf.PI / sides);
            Vector3[] ring = new Vector3[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = (i + 0.5f) * 2f * Mathf.PI / sides;
                ring[i] = new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);
            }
            System.Collections.Generic.List<Vector3> v = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<Vector3> n = new System.Collections.Generic.List<Vector3>();
            System.Collections.Generic.List<Vector2> uv = new System.Collections.Generic.List<Vector2>();
            System.Collections.Generic.List<int> t = new System.Collections.Generic.List<int>();
            Vector3 up = Vector3.up * 0.5f;
            for (int cap = 0; cap < 2; cap++)
            {
                Vector3 normal = cap == 0 ? Vector3.up : Vector3.down;
                int start = v.Count;
                v.Add(cap == 0 ? up : -up);
                n.Add(normal);
                uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < sides; i++)
                {
                    v.Add(ring[i] + (cap == 0 ? up : -up));
                    n.Add(normal);
                    uv.Add(new Vector2(ring[i].x + 0.5f, ring[i].z + 0.5f));
                }
                for (int i = 0; i < sides; i++)
                {
                    int a = start + 1 + i;
                    int b = start + 1 + (i + 1) % sides;
                    if (cap == 0)
                    {
                        t.Add(start); t.Add(a); t.Add(b);
                    }
                    else
                    {
                        t.Add(start); t.Add(b); t.Add(a);
                    }
                }
            }
            for (int i = 0; i < sides; i++)
            {
                Vector3 a = ring[i];
                Vector3 b = ring[(i + 1) % sides];
                Vector3 normal = ((a + b) * 0.5f).normalized;
                int start = v.Count;
                v.Add(a + up); v.Add(b + up); v.Add(b - up); v.Add(a - up);
                for (int k = 0; k < 4; k++)
                {
                    n.Add(normal);
                }
                uv.Add(new Vector2(0f, 1f)); uv.Add(new Vector2(1f, 1f)); uv.Add(new Vector2(1f, 0f)); uv.Add(new Vector2(0f, 0f));
                t.Add(start); t.Add(start + 2); t.Add(start + 1);
                t.Add(start); t.Add(start + 3); t.Add(start + 2);
            }
            Mesh mesh = new Mesh { name = "Octagon" };
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Octagonal prism sized by its apothem (centre to flat face); optional convex mesh collider.</summary>
        public static GameObject Octagon(Transform parent, string name, Vector3 center, float apothem, float height, Material material, bool collider)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = new Vector3(apothem * 2f, height, apothem * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = OctagonMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider)
            {
                MeshCollider mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = OctagonMesh;
                mc.convex = true;
            }
            return go;
        }

        public static Transform Group(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>Axis-aligned block from min to max corner (parent space).</summary>
        public static GameObject Block(Transform parent, string name, float x0, float x1, float y0, float y1, float z0, float z1,
            Material material, bool collider = true)
        {
            return BuildingKit.Box(parent, name, new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                new Vector3(x1 - x0, y1 - y0, z1 - z0), material, collider);
        }

        public static GameObject Sphere(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.AddComponent<MeshFilter>().sharedMesh = SphereMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>A flat disc (cylinder) with its face pointing along the given local rotation's up axis.</summary>
        public static GameObject Disc(Transform parent, string name, Vector3 center, Quaternion rotation, float diameter, float thickness, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(center, rotation);
            go.transform.localScale = new Vector3(diameter, thickness * 0.5f, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = BuildingKit.CylinderMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        public static void SetLayer(Transform root, int layer)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                all[i].gameObject.layer = layer;
            }
        }

        public static void NoShadows(Transform root)
        {
            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>A tree with a trunk you can bump into; scale 1 is the size of the quay trees. Without a kind it is one that fits the street.</summary>
        public static Transform Tree(Transform parent, Vector3 position, System.Random random, float scale, CityPalette palette, Nature.TreeKind? kind = null)
        {
            Transform tree = Group(parent, "Tree");
            tree.localPosition = position;
            float trunkHeight = (3f + (float)random.NextDouble() * 0.8f) * scale;
            GameObject trunk = BuildingKit.Column(tree, "Trunk", Vector3.zero, 0.18f * Mathf.Sqrt(scale), trunkHeight, palette.Get("Tree_Bark"));
            // Off first: in play mode the parts only go at the end of the frame, after the city is merged.
            trunk.GetComponent<MeshRenderer>().enabled = false;
            BuildingKit.DestroyObject(trunk.GetComponent<MeshRenderer>());
            BuildingKit.DestroyObject(trunk.GetComponent<MeshFilter>());

            // As many numbers as a tree always took, so that every other tree of the row or the park stays where it was.
            int skip = (2 + random.Next(2)) * 3;
            for (int i = 0; i < skip; i++)
            {
                random.NextDouble();
            }
            int seed = Nature.Greenery.SeedOf(position);
            Nature.Greenery.Tree(tree, kind ?? Nature.TreeShape.StreetKind(position.x, position.z, seed), seed, scale, palette);
            SetLayer(tree, CityLayers.Props);
            return tree;
        }

        /// <summary>
        /// Street light like City/Build Furniture: pole, arm towards local +Z * towardsRoad, lamp and glow.
        /// Lights stay on the Default layer (no short cull distance: a 6 m pole popping in would show).
        /// </summary>
        public static Transform Streetlight(Transform parent, Vector3 position, float towardsRoad, CityPalette palette)
        {
            const float height = 6f;
            const float armLength = 1.6f;
            Transform light = Group(parent, "Streetlight");
            light.localPosition = position;
            Material metal = palette.Get("Metal_Grey");
            BuildingKit.Column(light, "Pole", Vector3.zero, 0.08f, height, metal);
            BuildingKit.Box(light, "Arm", new Vector3(0f, height - 0.05f, towardsRoad * armLength * 0.5f),
                new Vector3(0.08f, 0.08f, armLength), metal, false);
            BuildingKit.Box(light, "Lamp", new Vector3(0f, height - 0.15f, towardsRoad * armLength),
                new Vector3(0.35f, 0.14f, 0.55f), palette.Get("Lamp_Emissive"), false);
            Glow(light, new Vector3(0f, height - 0.3f, towardsRoad * armLength), palette);
            return light;
        }

        /// <summary>Park lamp: a 4 m post with a lantern on top.</summary>
        public static Transform ParkLamp(Transform parent, Vector3 position, CityPalette palette)
        {
            Transform lamp = Group(parent, "ParkLamp");
            lamp.localPosition = position;
            Material metal = palette.Get("Railing_Metal");
            BuildingKit.Column(lamp, "Post", Vector3.zero, 0.06f, 3.6f, metal);
            BuildingKit.Box(lamp, "Lantern", new Vector3(0f, 3.8f, 0f), new Vector3(0.32f, 0.4f, 0.32f), palette.Get("Lamp_Emissive"), false);
            BuildingKit.Box(lamp, "Cap", new Vector3(0f, 4.05f, 0f), new Vector3(0.42f, 0.08f, 0.42f), metal, false);
            Glow(lamp, new Vector3(0f, 3.8f, 0f), palette);
            return lamp;
        }

        private static void Glow(Transform parent, Vector3 center, CityPalette palette)
        {
            GameObject glow = Sphere(parent, "Glow", center, Vector3.one * 0.9f, palette.Get("Lamp_Glow"));
            MeshRenderer renderer = glow.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.enabled = false;
        }

        public static Transform Bench(Transform parent, Vector3 position, Vector3 facing, CityPalette palette)
        {
            Transform bench = Group(parent, "Bench");
            bench.SetLocalPositionAndRotation(position, Quaternion.LookRotation(facing));
            Material wood = palette.Get("Wood_Bench");
            Material metal = palette.Get("Metal_Grey");
            BuildingKit.Box(bench, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.06f, 0.45f), wood, true);
            BuildingKit.Box(bench, "Back", new Vector3(0f, 0.75f, -0.21f), new Vector3(1.6f, 0.4f, 0.05f), wood, true);
            BuildingKit.Box(bench, "LegLeft", new Vector3(-0.7f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.45f), metal, false);
            BuildingKit.Box(bench, "LegRight", new Vector3(0.7f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.45f), metal, false);
            SetLayer(bench, CityLayers.Props);
            return bench;
        }
    }
}
