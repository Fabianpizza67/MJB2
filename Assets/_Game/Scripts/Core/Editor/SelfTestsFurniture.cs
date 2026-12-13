using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>Checks the output of City/Build Furniture in the open scene.</summary>
    public static class SelfTestsFurniture
    {
        // Areas that must stay free for traffic: roads, bike lanes, crossing road and both bridge decks.
        private static readonly Bounds[] TrafficAreas =
        {
            Area(-80f, 80f, 8f, 18f),     // north bike lane + road + bike lane
            Area(-80f, 80f, -18f, -8f),   // south
            Area(-3.5f, 3.5f, -8f, 8f),   // crossing road and road bridge carriageway
            Area(38.2f, 41.8f, -5.6f, 5.6f) // bike bridge deck between the railings
        };

        public static void Run()
        {
            GameObject root = GameObject.Find("Furniture");
            SelfTests.Check(root != null, "Furniture root exists (run City/Build Furniture)");
            if (root == null)
            {
                return;
            }

            Transform t = root.transform;
            SelfTests.Check(t.Find("Streetlights").childCount == 14, "14 streetlights (every 25 m on both roads)");
            SelfTests.Check(t.Find("Trees").childCount == 20, "20 trees");
            SelfTests.Check(t.Find("Benches").childCount >= 10, "benches along the canal");
            SelfTests.Check(t.Find("BikeRacks").childCount >= 6, "bike racks");
            SelfTests.Check(t.Find("TrafficSigns").childCount >= 3, "a few traffic signs");
            SelfTests.Check(t.Find("Bollards").childCount >= 40, "bollards on the quay edges");
            SelfTests.Check(root.GetComponentsInChildren<Light>(true).Length == 0, "no realtime lights in furniture");

            MeshRenderer[] renderers = root.GetComponentsInChildren<MeshRenderer>(true);
            bool allInstanced = true;
            bool glowOffAtStart = true;
            for (int i = 0; i < renderers.Length; i++)
            {
                Material m = renderers[i].sharedMaterial;
                if (m != null && !m.enableInstancing && !m.shader.name.Contains("TextMeshPro"))
                {
                    allInstanced = false;
                }
                if (renderers[i].name == "Glow" && renderers[i].enabled)
                {
                    glowOffAtStart = false;
                }
            }
            SelfTests.Check(allInstanced, "all furniture materials have GPU instancing enabled");

            Material lampAsset = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/_Game/Materials/Lamp_Emissive.mat");
            SelfTests.Check(lampAsset != null && lampAsset.IsKeywordEnabled("_EMISSION"),
                "lamp material keeps the _EMISSION keyword (so builds include the emissive variant)");
            SelfTests.Check(glowOffAtStart, "lamp glow starts disabled (DayNightCycle turns it on)");

            Physics.SyncTransforms();
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                for (int a = 0; a < TrafficAreas.Length; a++)
                {
                    if (colliders[i].bounds.Intersects(TrafficAreas[a]))
                    {
                        SelfTests.Check(false, "collider " + Path(colliders[i].transform) + " blocks traffic area " + a);
                    }
                }
            }
            SelfTests.Check(true, "furniture collider scan done");
        }

        private static Bounds Area(float x0, float x1, float z0, float z1)
        {
            Bounds b = new Bounds();
            b.SetMinMax(new Vector3(x0, 0.2f, z0), new Vector3(x1, 2f, z1));
            return b;
        }

        private static string Path(Transform t)
        {
            return t.parent != null ? t.parent.name + "/" + t.name : t.name;
        }
    }
}
