using System.Collections.Generic;
using CityGame.Core;
using CityGame.World;
using UnityEngine;
using UnityEngine.Rendering;
using L = CityGame.Vehicles.VehicleTestAreaLayout;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Street lamps for the car test area, built from code with the rest of the pad: tall lamps along the outside of the oval, masts
    /// around the car lot, lights under the pump canopy, at the charger, the garage and the car gate. Cheap on every preset: the poles
    /// are part of the pad's one mesh, all lamp heads are one emissive mesh, and the light on the ground is one mesh of soft additive
    /// pools (a fake glow, drawn only at night). No light is added: the heads are registered with <see cref="LampRegistry"/>, so the
    /// city's small pool of real lights (Low 4, Medium 8, High 16) moves here when the camera is on the pad, as it does in the streets.
    /// </summary>
    public static class VehicleTestAreaLamps
    {
        public const float TrackLampHeight = 8f;
        public const float MastHeight = 7f;
        public const float FloodHeight = 10f;
        public const float PoolHeight = 0.07f;
        public const float TrackPoolRadius = 18f;
        public const float StraightSpacing = 32f;
        public const float CurveStepDegrees = 22.5f;

        private static readonly Color32 Pole = new Color32(84, 88, 94, 120);
        private static readonly Color32 Head = new Color32(235, 228, 205, 40);

        public struct Lamp
        {
            /// <summary>Foot of the pole (local to the pad); NaN x means no pole (a light under a roof).</summary>
            public Vector3 pole;
            public Vector3 head;
            public Vector3 pool;
            public float poolRadius;
            public float height;
        }

        /// <summary>Every lamp of the pad, local to its centre. Public for the self-tests.</summary>
        public static List<Lamp> Layout()
        {
            List<Lamp> lamps = new List<Lamp>(48);
            float half = L.TrackWidth * 0.5f;
            float poleOut = L.TrackRadius + half + 2.5f;
            float headOut = L.TrackRadius + half - 0.5f;
            float poolOut = L.TrackRadius + half * 0.2f;
            // Along both straights (the ends are shared with the curves).
            for (float x = -L.TrackStraightHalf; x <= L.TrackStraightHalf + 0.1f; x += StraightSpacing)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    lamps.Add(Track(new Vector3(x, 0f, side * poleOut), new Vector3(x, 0f, side * headOut), new Vector3(x, 0f, side * poolOut)));
                }
            }
            // Around both curves, every 22.5 degrees between the straights.
            int steps = Mathf.RoundToInt(180f / CurveStepDegrees);
            for (int end = -1; end <= 1; end += 2)
            {
                Vector3 centre = new Vector3(end * L.TrackStraightHalf, 0f, 0f);
                for (int i = 1; i < steps; i++)
                {
                    float a = (-90f + i * CurveStepDegrees) * Mathf.Deg2Rad;
                    Vector3 dir = new Vector3(end * Mathf.Cos(a), 0f, Mathf.Sin(a));
                    lamps.Add(Track(centre + dir * poleOut, centre + dir * headOut, centre + dir * poolOut));
                }
            }
            // Floodlight masts on the edges of the car lot (out of the bays, the aisle and the way in from the gate), aimed inwards.
            float lx0 = L.LotMin.x + 1f;
            float lx1 = L.LotMax.x - 1f;
            float lz0 = L.LotMin.y + 1f;
            float lz1 = L.LotMax.y - 1f;
            Flood(lamps, new Vector3(lx0, 0f, -12f), new Vector3(-122f, 0f, -16f), 20f);
            Flood(lamps, new Vector3(lx0, 0f, 12f), new Vector3(-122f, 0f, 16f), 20f);
            Flood(lamps, new Vector3(-100f, 0f, lz0), new Vector3(-100f, 0f, -14f), 22f);
            Flood(lamps, new Vector3(-100f, 0f, lz1), new Vector3(-100f, 0f, 14f), 22f);
            Flood(lamps, new Vector3(lx1, 0f, lz0 + 10f), new Vector3(-78f, 0f, -14f), 20f);
            Flood(lamps, new Vector3(lx1, 0f, lz1 - 10f), new Vector3(-78f, 0f, 14f), 20f);
            // Under the pump canopy (no poles: the lights hang from the roof), the charger and the garage front.
            Roof(lamps, new Vector3(L.PumpALocal.x, 4.95f, L.PumpALocal.z), 9f);
            Roof(lamps, new Vector3(L.PumpBLocal.x, 4.95f, L.PumpBLocal.z), 9f);
            Mast(lamps, new Vector3(L.ChargerLocal.x + 4f, 0f, L.ChargerLocal.z + 4f), 9f);
            Flood(lamps, new Vector3(72f, 0f, -11f), new Vector3(78f, 0f, -8f), 12f);
            Flood(lamps, new Vector3(98f, 0f, -11f), new Vector3(92f, 0f, -8f), 12f);
            Roof(lamps, new Vector3(85f, 4.9f, -30f), 12f);
            return lamps;
        }

        private static Lamp Track(Vector3 pole, Vector3 head, Vector3 pool)
        {
            return new Lamp
            {
                pole = pole, head = head + Vector3.up * (TrackLampHeight - 0.2f), pool = pool, poolRadius = TrackPoolRadius, height = TrackLampHeight
            };
        }

        private static void Mast(List<Lamp> lamps, Vector3 foot, float radius)
        {
            lamps.Add(new Lamp { pole = foot, head = foot + Vector3.up * (MastHeight - 0.2f), pool = foot, poolRadius = radius, height = MastHeight });
        }

        /// <summary>A tall mast whose head leans a little towards the area it lights.</summary>
        private static void Flood(List<Lamp> lamps, Vector3 foot, Vector3 aim, float radius)
        {
            Vector3 lean = (aim - foot).normalized * 0.8f;
            lamps.Add(new Lamp { pole = foot, head = foot + lean + Vector3.up * (FloodHeight - 0.2f), pool = aim, poolRadius = radius, height = FloodHeight });
        }

        private static void Roof(List<Lamp> lamps, Vector3 head, float radius)
        {
            lamps.Add(new Lamp
            {
                pole = new Vector3(float.NaN, 0f, 0f), head = head, pool = new Vector3(head.x, 0f, head.z), poolRadius = radius, height = head.y
            });
        }

        /// <summary>
        /// Adds the poles to the pad's mesh and their colliders, and (except on a headless server) the head and glow meshes. Registers
        /// the heads so the street light pool can place its real lights here.
        /// </summary>
        public static void Build(Transform parent, CarMeshBuilder padMesh, Material baseHeadMaterial, Material basePoolMaterial)
        {
            List<Lamp> lamps = Layout();
            CarMeshBuilder heads = new CarMeshBuilder();
            for (int i = 0; i < lamps.Count; i++)
            {
                Lamp lamp = lamps[i];
                Vector3 h = lamp.head;
                if (!float.IsNaN(lamp.pole.x))
                {
                    Vector3 p = lamp.pole;
                    padMesh.Box(new Vector3(p.x - 0.12f, 0f, p.z - 0.12f), new Vector3(p.x + 0.12f, lamp.height, p.z + 0.12f), Pole);
                    Vector3 arm = new Vector3(h.x - p.x, 0f, h.z - p.z);
                    if (arm.sqrMagnitude > 0.25f)
                    {
                        // A thin arm from the top of the pole out to the head.
                        Vector3 min = Vector3.Min(p, new Vector3(h.x, 0f, h.z)) + new Vector3(-0.06f, lamp.height - 0.12f, -0.06f);
                        Vector3 max = Vector3.Max(p, new Vector3(h.x, 0f, h.z)) + new Vector3(0.06f, lamp.height, 0.06f);
                        padMesh.Box(min, max, Pole);
                    }
                    GameObject post = new GameObject("TestAreaLampPost");
                    post.transform.SetParent(parent, false);
                    post.transform.localPosition = new Vector3(p.x, lamp.height * 0.5f, p.z);
                    post.AddComponent<BoxCollider>().size = new Vector3(0.3f, lamp.height, 0.3f);
                }
                heads.Box(h + new Vector3(-0.35f, -0.1f, -0.35f), h + new Vector3(0.35f, 0.12f, 0.35f), Head);
                LampRegistry.Add(parent.TransformPoint(h) + Vector3.down * LampRegistry.LightOffset);
            }
            if (HeadlessMode.Active || baseHeadMaterial == null || basePoolMaterial == null)
            {
                return;
            }
            GameObject headObject = Visual(parent, "TestAreaLampHeads", heads.ToMesh("Test area lamp heads"), null);
            headObject.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            GameObject poolObject = Visual(parent, "TestAreaLightPools", PoolMesh(lamps), null);
            MeshRenderer pools = poolObject.GetComponent<MeshRenderer>();
            pools.shadowCastingMode = ShadowCastingMode.Off;
            pools.receiveShadows = false;
            VehicleTestAreaLights lights = parent.gameObject.AddComponent<VehicleTestAreaLights>();
            lights.Init(headObject.GetComponent<MeshRenderer>(), pools, baseHeadMaterial, basePoolMaterial);
        }

        /// <summary>One textured quad per lamp on the ground; the round falloff comes from the shared smoke puff texture.</summary>
        private static Mesh PoolMesh(List<Lamp> lamps)
        {
            int n = lamps.Count;
            Vector3[] vertices = new Vector3[n * 4];
            Vector2[] uvs = new Vector2[n * 4];
            Color32[] colors = new Color32[n * 4];
            int[] triangles = new int[n * 6];
            for (int i = 0; i < n; i++)
            {
                Vector3 c = lamps[i].pool;
                float r = lamps[i].poolRadius;
                int v = i * 4;
                vertices[v] = new Vector3(c.x - r, PoolHeight, c.z - r);
                vertices[v + 1] = new Vector3(c.x - r, PoolHeight, c.z + r);
                vertices[v + 2] = new Vector3(c.x + r, PoolHeight, c.z + r);
                vertices[v + 3] = new Vector3(c.x + r, PoolHeight, c.z - r);
                uvs[v] = new Vector2(0f, 0f);
                uvs[v + 1] = new Vector2(0f, 1f);
                uvs[v + 2] = new Vector2(1f, 1f);
                uvs[v + 3] = new Vector2(1f, 0f);
                for (int k = 0; k < 4; k++)
                {
                    colors[v + k] = new Color32(255, 255, 255, 255);
                }
                int t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }
            Mesh mesh = new Mesh { name = "Test area light pools" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.colors32 = colors;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        private static GameObject Visual(Transform parent, string name, Mesh mesh, Material material)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }

    /// <summary>
    /// Switches the pad's lamps with the city's streetlights: the heads glow and the ground pools show as the lamp factor of
    /// <see cref="DayNightCycle"/> rises (dusk, night and storms). Values are only pushed when they change; by day the pools are not drawn.
    /// </summary>
    public sealed class VehicleTestAreaLights : MonoBehaviour, IVisualOnly
    {
        public static readonly Color HeadEmission = new Color(2.6f, 2.1f, 1.4f);
        public static readonly Color PoolColor = new Color(1f, 0.78f, 0.5f) * 0.55f;

        private MeshRenderer pools;
        private Material headMaterial;
        private Material poolMaterial;
        private float applied = -1f;

        /// <summary>The lamp factor last applied (0 by day, 1 at night). Public for the self-tests.</summary>
        public float Applied => applied;

        public bool PoolsVisible => pools != null && pools.enabled;

        public void Init(MeshRenderer heads, MeshRenderer poolRenderer, Material baseHead, Material basePool)
        {
            pools = poolRenderer;
            headMaterial = new Material(baseHead) { name = "TestAreaLampHead (Runtime)" };
            headMaterial.SetColor("_Tint", Color.white);
            heads.sharedMaterial = headMaterial;
            poolMaterial = new Material(basePool) { name = "TestAreaLightPool (Runtime)" };
            // The smoke material is alpha blended; the pools add light instead (the texture's alpha gives the round falloff).
            poolMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            poolMaterial.SetFloat("_DstBlend", (float)BlendMode.One);
            poolMaterial.SetFloat("_Blend", 2f);
            poolMaterial.renderQueue = (int)RenderQueue.Transparent;
            pools.sharedMaterial = poolMaterial;
            Apply(0f);
        }

        private void Update()
        {
            DayNightCycle cycle = DayNightCycle.Instance;
            Apply(cycle != null ? cycle.LampFactor : 0f);
        }

        /// <summary>Sets the lamps for a lamp factor (0 day, 1 night). Public so tests can drive it.</summary>
        public void Apply(float factor)
        {
            if (Mathf.Abs(factor - applied) < 0.005f || headMaterial == null)
            {
                return;
            }
            applied = factor;
            headMaterial.SetColor("_Emission", HeadEmission * factor);
            poolMaterial.SetColor("_BaseColor", new Color(PoolColor.r * factor, PoolColor.g * factor, PoolColor.b * factor, 1f));
            bool visible = factor > 0.01f;
            if (pools.enabled != visible)
            {
                pools.enabled = visible;
            }
        }

        private void OnDestroy()
        {
            if (headMaterial != null)
            {
                Destroy(headMaterial);
            }
            if (poolMaterial != null)
            {
                Destroy(poolMaterial);
            }
        }
    }
}
