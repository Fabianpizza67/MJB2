using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace CityGame.World.EditorTools
{
    /// <summary>
    /// City/Build Furniture: streetlights, benches, bike racks, trees, traffic signs and quay bollards.
    /// Uses the street layout of NeighbourhoodBuilder. Deletes and recreates the "Furniture" root.
    /// Streetlights have NO realtime light: an emissive lamp plus an additive glow sphere,
    /// both switched by DayNightCycle at night.
    /// </summary>
    public static class FurnitureBuilder
    {
        public const string RootName = "Furniture";
        public const string LampMaterialName = "Lamp_Emissive";
        public const string GlowMaterialName = "Lamp_Glow";

        private const float SidewalkTop = 0.15f;
        private const float HouseSidewalkLampZ = 18.35f;
        private const float QuayBenchZ = 6.25f;
        private const float QuayTreeZ = 7.45f;
        private const float BollardZ = 5.3f;

        private static readonly float[] BenchesNorth = { -66f, -47f, -32f, -17f, 17f, 32f, 56f, 68f };
        private static readonly float[] BenchesSouth = { -68f, -50f, -35f, -20f, 15f, 30f, 50f, 66f };
        private static readonly float[] TreesNorth = { -72f, -57f, -42f, -27f, -12f, 12f, 27f, 48f, 62f, 75f };
        private static readonly float[] TreesSouth = { -74f, -60f, -45f, -28f, -13f, 10f, 24f, 46f, 63f, 74f };

        private static Material metal;
        private static Material lamp;
        private static Material glow;
        private static Material wood;
        private static Material bark;
        private static Material leavesA;
        private static Material leavesB;
        private static Material rackMetal;
        private static Material signRed;
        private static Material signWhite;
        private static Material signYellow;
        private static Material bollard;
        private static Mesh sphereMesh;

        [MenuItem("City/Build Furniture", priority = 2)]
        public static void BuildFurniture()
        {
            Scene scene = SceneManager.GetActiveScene();
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i].name == RootName)
                {
                    Undo.DestroyObjectImmediate(roots[i]);
                }
            }
            LoadMaterials();

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Furniture");

            Transform lights = Group(root.transform, "Streetlights");
            for (int i = 0; i <= 6; i++)
            {
                float x = -75f + i * 25f;
                Streetlight(lights, "Streetlight_N_" + i, new Vector3(x, SidewalkTop, HouseSidewalkLampZ), -1f);
                Streetlight(lights, "Streetlight_S_" + i, new Vector3(x, SidewalkTop, -HouseSidewalkLampZ), 1f);
            }

            Transform benches = Group(root.transform, "Benches");
            for (int i = 0; i < BenchesNorth.Length; i++)
            {
                Bench(benches, new Vector3(BenchesNorth[i], SidewalkTop, QuayBenchZ), Vector3.back);
            }
            for (int i = 0; i < BenchesSouth.Length; i++)
            {
                Bench(benches, new Vector3(BenchesSouth[i], SidewalkTop, -QuayBenchZ), Vector3.forward);
            }

            Transform racks = Group(root.transform, "BikeRacks");
            for (int i = 0; i < 5; i++)
            {
                BikeHoop(racks, 7.4f + i * 0.8f);
                BikeHoop(racks, 17.4f + i * 0.8f);
            }

            Transform trees = Group(root.transform, "Trees");
            System.Random random = new System.Random(1234);
            for (int i = 0; i < TreesNorth.Length; i++)
            {
                Tree(trees, new Vector3(TreesNorth[i], SidewalkTop, QuayTreeZ), random);
            }
            for (int i = 0; i < TreesSouth.Length; i++)
            {
                Tree(trees, new Vector3(TreesSouth[i], SidewalkTop, -QuayTreeZ), random);
            }

            Transform signs = Group(root.transform, "TrafficSigns");
            SpeedSign(signs, new Vector3(-60f, SidewalkTop, 18.4f), Vector3.left);
            SpeedSign(signs, new Vector3(60f, SidewalkTop, -18.4f), Vector3.right);
            NoEntrySign(signs, new Vector3(42.6f, SidewalkTop, 6.4f), Vector3.forward);
            NoEntrySign(signs, new Vector3(37.4f, SidewalkTop, -6.4f), Vector3.back);
            PrioritySign(signs, new Vector3(-77f, SidewalkTop, 18.4f), Vector3.left);
            PrioritySign(signs, new Vector3(77f, SidewalkTop, -18.4f), Vector3.right);

            Transform bollards = Group(root.transform, "Bollards");
            for (float x = -78f; x <= 78f; x += 4f)
            {
                if (Mathf.Abs(x) < 5f || (x > 36.5f && x < 43.5f))
                {
                    continue; // keep both bridges clear
                }
                // Leave the tops of the quay steps (north X -62, south X 58) open.
                bool northSteps = x > -64f && x < -56f;
                bool southSteps = x > 56f && x < 64f;
                if (!northSteps)
                {
                    Bollard(bollards, new Vector3(x, SidewalkTop, BollardZ));
                }
                if (!southSteps)
                {
                    Bollard(bollards, new Vector3(x, SidewalkTop, -BollardZ));
                }
            }

            // Small props get the Props layer, whose cull distance follows the quality level (lights stay Default).
            PropKit.SetLayer(benches, CityLayers.Props);
            PropKit.SetLayer(racks, CityLayers.Props);
            PropKit.SetLayer(trees, CityLayers.Props);
            PropKit.SetLayer(signs, CityLayers.Props);
            PropKit.SetLayer(bollards, CityLayers.Props);

            CityMaterials.MarkStatic(root);
            EditorSceneManager.MarkSceneDirty(scene);
            Debug.Log("City furniture built.");
        }

        private static void LoadMaterials()
        {
            metal = CityMaterials.Get("Metal_Grey", new Color(0.25f, 0.26f, 0.27f), 0.45f);
            lamp = CityMaterials.GetEmissive(LampMaterialName, new Color(0.85f, 0.82f, 0.7f));
            glow = CityMaterials.GetAdditiveGlow(GlowMaterialName);
            wood = CityMaterials.Get("Wood_Bench", new Color(0.45f, 0.30f, 0.18f), 0.2f);
            bark = CityMaterials.Get("Tree_Bark", new Color(0.28f, 0.20f, 0.14f), 0.05f);
            leavesA = CityMaterials.Get("Tree_LeavesDark", new Color(0.20f, 0.33f, 0.15f), 0.05f);
            leavesB = CityMaterials.Get("Tree_LeavesLight", new Color(0.27f, 0.40f, 0.19f), 0.05f);
            rackMetal = CityMaterials.Get("Railing_Metal", new Color(0.12f, 0.15f, 0.13f), 0.4f);
            signRed = CityMaterials.Get("Sign_Red", new Color(0.70f, 0.08f, 0.08f), 0.3f);
            signWhite = CityMaterials.Get("Sign_White", new Color(0.92f, 0.92f, 0.90f), 0.3f);
            signYellow = CityMaterials.Get("Sign_Yellow", new Color(0.95f, 0.75f, 0.10f), 0.3f);
            bollard = CityMaterials.Get("Bollard_RedBrown", new Color(0.33f, 0.13f, 0.10f), 0.3f);
        }

        /// <summary>Pole on the house-side sidewalk with an arm reaching over the bike lane towards the road.</summary>
        private static void Streetlight(Transform parent, string name, Vector3 basePosition, float towardsRoad)
        {
            const float height = 6f;
            const float armLength = 1.6f;
            Transform light = Group(parent, name);
            light.localPosition = basePosition;

            BuildingKit.Column(light, "Pole", Vector3.zero, 0.08f, height, metal);
            BuildingKit.Box(light, "Arm", new Vector3(0f, height - 0.05f, towardsRoad * armLength * 0.5f),
                new Vector3(0.08f, 0.08f, armLength), metal, false);
            BuildingKit.Box(light, "Lamp", new Vector3(0f, height - 0.15f, towardsRoad * armLength),
                new Vector3(0.35f, 0.14f, 0.55f), lamp, false);

            GameObject glowSphere = Sphere(light, "Glow", new Vector3(0f, height - 0.3f, towardsRoad * armLength), 0.9f, glow);
            MeshRenderer glowRenderer = glowSphere.GetComponent<MeshRenderer>();
            glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            glowRenderer.receiveShadows = false;
            glowRenderer.enabled = false;
        }

        private static void Bench(Transform parent, Vector3 position, Vector3 facing)
        {
            Transform bench = Group(parent, "Bench");
            bench.SetLocalPositionAndRotation(position, Quaternion.LookRotation(facing));
            BuildingKit.Box(bench, "Seat", new Vector3(0f, 0.45f, 0f), new Vector3(1.6f, 0.06f, 0.45f), wood, true);
            BuildingKit.Box(bench, "Back", new Vector3(0f, 0.75f, -0.21f), new Vector3(1.6f, 0.4f, 0.05f), wood, true);
            BuildingKit.Box(bench, "LegLeft", new Vector3(-0.7f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.45f), metal, false);
            BuildingKit.Box(bench, "LegRight", new Vector3(0.7f, 0.22f, 0f), new Vector3(0.06f, 0.44f, 0.45f), metal, false);
        }

        /// <summary>Inverted-U hoop in front of the supermarket, running across the sidewalk.</summary>
        private static void BikeHoop(Transform parent, float x)
        {
            const float z0 = 18.5f;
            const float z1 = 19.3f;
            Transform hoop = Group(parent, "BikeHoop");
            hoop.localPosition = new Vector3(x, SidewalkTop, 0f);
            BuildingKit.Box(hoop, "Post", new Vector3(0f, 0.4f, z0), new Vector3(0.05f, 0.8f, 0.05f), rackMetal, true);
            BuildingKit.Box(hoop, "Post", new Vector3(0f, 0.4f, z1), new Vector3(0.05f, 0.8f, 0.05f), rackMetal, true);
            BuildingKit.Box(hoop, "Top", new Vector3(0f, 0.8f, (z0 + z1) * 0.5f), new Vector3(0.05f, 0.05f, z1 - z0 + 0.05f), rackMetal, false);
        }

        private static void Tree(Transform parent, Vector3 position, System.Random random)
        {
            Transform tree = Group(parent, "Tree");
            tree.localPosition = position;
            float trunkHeight = 3f + (float)random.NextDouble() * 0.8f;
            BuildingKit.Column(tree, "Trunk", Vector3.zero, 0.18f, trunkHeight, bark);

            int crowns = 2 + random.Next(2);
            for (int i = 0; i < crowns; i++)
            {
                float size = 2.6f + (float)random.NextDouble() * 1.2f;
                Vector3 offset = new Vector3((float)random.NextDouble() * 1.2f - 0.6f,
                    trunkHeight + 0.4f + i * 0.9f, (float)random.NextDouble() * 1.2f - 0.6f);
                Sphere(tree, "Crown", offset, size, i % 2 == 0 ? leavesA : leavesB);
            }
        }

        private static Transform SignPost(Transform parent, string name, Vector3 position, Vector3 facing)
        {
            Transform sign = Group(parent, name);
            sign.SetLocalPositionAndRotation(position, Quaternion.LookRotation(facing));
            BuildingKit.Column(sign, "Pole", Vector3.zero, 0.04f, 2.45f, metal);
            return sign;
        }

        private static void SpeedSign(Transform parent, Vector3 position, Vector3 facing)
        {
            Transform sign = SignPost(parent, "Sign_Speed30", position, facing);
            Disc(sign, new Vector3(0f, 2.2f, 0.05f), 0.6f, signRed);
            Disc(sign, new Vector3(0f, 2.2f, 0.065f), 0.46f, signWhite);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(sign, false);
            textObject.transform.SetLocalPositionAndRotation(new Vector3(0f, 2.2f, 0.08f), Quaternion.Euler(0f, 180f, 0f));
            TextMeshPro text = textObject.AddComponent<TextMeshPro>();
            text.text = "30";
            text.color = Color.black;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.enableAutoSizing = true;
            text.fontSizeMin = 0.5f;
            text.fontSizeMax = 4f;
            text.rectTransform.sizeDelta = new Vector2(0.36f, 0.26f);
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        private static void NoEntrySign(Transform parent, Vector3 position, Vector3 facing)
        {
            Transform sign = SignPost(parent, "Sign_NoEntry", position, facing);
            Disc(sign, new Vector3(0f, 2.2f, 0.05f), 0.6f, signRed);
            BuildingKit.Box(sign, "Bar", new Vector3(0f, 2.2f, 0.065f), new Vector3(0.42f, 0.1f, 0.02f), signWhite, false);
        }

        private static void PrioritySign(Transform parent, Vector3 position, Vector3 facing)
        {
            Transform sign = SignPost(parent, "Sign_PriorityRoad", position, facing);
            Quaternion diamond = Quaternion.Euler(0f, 0f, 45f);
            BuildingKit.Box(sign, "Border", new Vector3(0f, 2.15f, 0.05f), new Vector3(0.45f, 0.45f, 0.02f), diamond, signWhite, false);
            BuildingKit.Box(sign, "Centre", new Vector3(0f, 2.15f, 0.065f), new Vector3(0.3f, 0.3f, 0.02f), diamond, signYellow, false);
        }

        private static void Bollard(Transform parent, Vector3 position)
        {
            Transform post = Group(parent, "Bollard");
            post.localPosition = position;
            BuildingKit.Column(post, "Body", Vector3.zero, 0.09f, 0.85f, bollard);
            Sphere(post, "Cap", new Vector3(0f, 0.85f, 0f), 0.2f, bollard);
        }

        /// <summary>A flat disc facing local +Z, built from the shared cylinder mesh.</summary>
        private static void Disc(Transform parent, Vector3 center, float diameter, Material material)
        {
            GameObject go = new GameObject("Disc");
            go.transform.SetParent(parent, false);
            go.transform.SetLocalPositionAndRotation(center, Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = new Vector3(diameter, 0.01f, diameter);
            go.AddComponent<MeshFilter>().sharedMesh = BuildingKit.CylinderMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        /// <summary>A sphere without collider (crowns, glow, caps).</summary>
        private static GameObject Sphere(Transform parent, string name, Vector3 center, float diameter, Material material)
        {
            if (sphereMesh == null)
            {
                GameObject temp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphereMesh = temp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(temp);
            }
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = Vector3.one * diameter;
            go.AddComponent<MeshFilter>().sharedMesh = sphereMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static Transform Group(Transform parent, string name)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }
    }
}
