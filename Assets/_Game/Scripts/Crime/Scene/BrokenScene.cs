using System.Collections.Generic;
using CityGame.Core;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Crime.Scene
{
    /// <summary>What a broken thing looks like: small shapes over what stands there, one mesh each, in the material of the town. A broken lamp gives no light.</summary>
    public static class BrokenScene
    {
        private static readonly Dictionary<long, GameObject> Shown = new Dictionary<long, GameObject>();
        private static readonly Dictionary<long, Vector3> Dark = new Dictionary<long, Vector3>();
        private static readonly Color32 Black = new Color32(14, 16, 18, 0);
        private static readonly Color32 Glass = new Color32(196, 214, 212, 0);
        private static readonly Color32 Splinter = new Color32(170, 130, 86, 0);
        private static readonly Color32 Metal = new Color32(84, 90, 94, 0);
        private static readonly Color32 Paper = new Color32(214, 208, 192, 0);

        public static int Count => Shown.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Shown.Clear();
            Dark.Clear();
        }

        public static void Set(long id, BreakSpot spot)
        {
            Remove(id);
            if (HeadlessMode.Active)
            {
                return;
            }
            CityMesh m = new CityMesh();
            m.Kind = SurfaceKind.Plain;
            System.Random random = new System.Random((int)(spot.place * 31 + spot.part));
            Draw(m, spot, random);
            Mesh mesh = m.ToMesh("Broken");
            GameObject go = IslandWorld.MeshObject(null, "Broken " + spot.kind, mesh, IslandWorld.Material, false);
            go.transform.SetPositionAndRotation(spot.at, Quaternion.Euler(0f, spot.yaw, 0f));
            MeshRenderer renderer = go.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            LODGroup far = go.AddComponent<LODGroup>();
            far.SetLODs(new[] { new LOD(0.012f, new Renderer[] { renderer }) });
            far.RecalculateBounds();
            go.AddComponent<OwnMesh>().mesh = mesh;
            Shown[id] = go;
            if (spot.kind == BreakKind.Lamp)
            {
                Vector3 light = StreetBuilder.LampLight(spot.at.x, spot.at.z, spot.yaw);
                Dark[id] = light;
                LampRegistry.SetBroken(light, true);
            }
        }

        public static void Remove(long id)
        {
            if (Dark.TryGetValue(id, out Vector3 light))
            {
                Dark.Remove(id);
                LampRegistry.SetBroken(light, false);
            }
            if (Shown.TryGetValue(id, out GameObject go))
            {
                Shown.Remove(id);
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
        }

        public static void Clear()
        {
            foreach (GameObject go in Shown.Values)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
            Shown.Clear();
            foreach (Vector3 light in Dark.Values)
            {
                LampRegistry.SetBroken(light, false);
            }
            Dark.Clear();
        }

        private static void Draw(CityMesh m, in BreakSpot s, System.Random random)
        {
            float w = s.width * 0.5f;
            switch (s.kind)
            {
                case BreakKind.Window:
                    // A dark hole with what is left of the glass at its edges, and pieces on the ground.
                    m.Face(new Vector3(-w, 0f, 0.03f), new Vector3(w, 0f, 0.03f), new Vector3(w, s.height, 0.03f), new Vector3(-w, s.height, 0.03f), Vector3.forward, Black);
                    for (int i = 0; i < 9; i++)
                    {
                        float x = Mathf.Lerp(-w, w, (i + 0.5f) / 9f);
                        float up = 0.08f + (float)random.NextDouble() * s.height * 0.28f;
                        m.Triangle(new Vector3(x - w / 9f, 0f, 0.04f), new Vector3(x + w / 9f, 0f, 0.04f), new Vector3(x + (float)random.NextDouble() * 0.06f, up, 0.04f), Vector3.forward, Glass);
                        m.Triangle(new Vector3(x - w / 9f, s.height, 0.04f), new Vector3(x + w / 9f, s.height, 0.04f), new Vector3(x, s.height - up * 0.7f, 0.04f), Vector3.forward, Glass);
                    }
                    if (s.at.y < 3f)
                    {
                        Litter(m, random, 12, w + 0.2f, -s.at.y + MapLayout.SidewalkTop, 0.2f, 1f, Glass);
                    }
                    break;
                case BreakKind.Door:
                    Litter(m, random, 14, w + 0.3f, 0.02f, -0.6f, 0.8f, Splinter);
                    m.Box(new Vector3(w - 0.05f, 0.75f, -0.04f), new Vector3(w + 0.03f, 1.35f, 0.06f), Splinter);
                    m.Box(new Vector3(w - 0.09f, 0.95f, -0.03f), new Vector3(w - 0.03f, 1.12f, 0.07f), Metal);
                    break;
                case BreakKind.Lamp:
                    Vector3 head = Quaternion.Inverse(Quaternion.Euler(0f, s.yaw, 0f)) * (StreetBuilder.LampLight(s.at.x, s.at.z, s.yaw) - s.at);
                    m.Box(head + new Vector3(-0.19f, -0.02f, -0.36f), head + new Vector3(0.19f, 0.2f, 0.36f), Black);
                    Litter(m, random, 12, 0.6f, 0.02f, head.z - 0.6f, head.z + 0.6f, Glass);
                    break;
                case BreakKind.Bin:
                    Litter(m, random, 22, 0.95f, 0.02f, -0.95f, 0.95f, Paper);
                    m.Box(new Vector3(0.3f, 0.01f, 0.25f), new Vector3(0.82f, 0.08f, 0.77f), Metal);
                    break;
                case BreakKind.Rack:
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -1.6f + i * 0.8f;
                        m.Box(new Vector3(x, 0.02f, 0.42f + i % 2 * 0.2f), new Vector3(x + 0.55f, 0.06f, 0.47f + i % 2 * 0.2f), Metal);
                    }
                    Litter(m, random, 8, 1.8f, 0.02f, 0.35f, 1f, Metal);
                    break;
                default:
                    Litter(m, random, 16, w + 0.2f, 0.02f, w * 0.5f, w * 0.5f + 0.7f, Splinter);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -w + (i + 0.5f) * s.width / 4f;
                        m.Box(new Vector3(x - 0.02f, s.height - 0.02f, -0.2f), new Vector3(x + 0.02f, s.height + 0.05f + 0.05f * i % 0.1f, 0.15f), Splinter);
                    }
                    break;
            }
        }

        private static void Litter(CityMesh m, System.Random random, int number, float half, float y, float near, float far, Color32 colour)
        {
            for (int i = 0; i < number; i++)
            {
                float x = Mathf.Lerp(-half, half, (float)random.NextDouble());
                float z = Mathf.Lerp(near, far, (float)random.NextDouble());
                float size = 0.03f + (float)random.NextDouble() * 0.07f;
                float turn = (float)random.NextDouble() * 6.28f;
                Vector3 a = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * size;
                Vector3 b = new Vector3(a.z, 0f, -a.x);
                Vector3 c = new Vector3(x, y + 0.012f, z);
                m.Triangle(c + a, c + b, c - a * 0.8f, Vector3.up, colour);
            }
        }

        /// <summary>The mesh goes away together with its object.</summary>
        private sealed class OwnMesh : MonoBehaviour
        {
            public Mesh mesh;

            private void OnDestroy()
            {
                Destroy(mesh);
            }
        }
    }
}
