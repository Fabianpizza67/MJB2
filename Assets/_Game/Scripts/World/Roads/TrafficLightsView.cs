using System.Collections.Generic;
using CityGame.Core;
using CityGame.Settings;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Roads
{
    /// <summary>
    /// Shows which bulbs burn. Per junction there is one small mesh for every colour of every direction; ten times a second it switches
    /// the right ones on from the shared server time. All bulbs use the same five glowing materials. At night Medium and High add a few
    /// real lights near the camera; on Low only the material glows.
    /// </summary>
    public sealed class TrafficLightsView : MonoBehaviour, IVisualOnly
    {
        private const float CheckSeconds = 0.1f;
        private const float BlinkSeconds = 0.5f;
        private static readonly float[] ShowDistance = { 110f, 160f, 230f };
        private static readonly int[] RealLights = { 0, 2, 4 };
        private const int MostLights = 4;

        // Per junction: cars along x (3), cars along z (3), walkers over the x street (2), walkers over the z street (2).
        private const int PerJunction = 10;

        private MeshRenderer[] bulbs;
        private Material[] materials;
        private readonly Light[] lights = new Light[MostLights];
        private float nextCheck;

        public static TrafficLightsView Instance { get; private set; }

        /// <summary>The time every computer shares, or this computer's own clock in the menu.</summary>
        public static double SharedTime
        {
            get
            {
                NetworkManager manager = NetworkManager.Singleton;
                return manager != null && manager.IsListening ? manager.ServerTime.Time : Time.timeAsDouble;
            }
        }

        public static TrafficLightsView Build(Transform root, CityPalette palette)
        {
            GameObject go = new GameObject("TrafficLightBulbs");
            go.transform.SetParent(root, false);
            TrafficLightsView view = go.AddComponent<TrafficLightsView>();
            view.Make(palette.Get("Lamp_Emissive"));
            Instance = view;
            return view;
        }

        private void OnDestroy()
        {
            if (materials != null)
            {
                for (int i = 0; i < materials.Length; i++)
                {
                    Destroy(materials[i]);
                }
            }
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Make(Material like)
        {
            materials = new[]
            {
                Glow(like, "TrafficRed", new Color(1f, 0.06f, 0.04f)), Glow(like, "TrafficOrange", new Color(1f, 0.5f, 0.03f)), Glow(like, "TrafficGreen", new Color(0.02f, 0.8f, 0.1f))
            };
            bulbs = new MeshRenderer[TrafficLights.Junctions.Length * PerJunction];
            LightArm[] arms = TrafficLights.Arms;
            for (int j = 0; j < TrafficLights.Junctions.Length; j++)
            {
                for (int kind = 0; kind < PerJunction; kind++)
                {
                    bool walkers = kind >= 6;
                    bool alongZ = walkers ? kind >= 8 : kind >= 3;
                    int colour = walkers ? (kind - 6) % 2 * 2 : kind % 3;
                    MeshParts parts = new MeshParts();
                    for (int a = j * 4; a < j * 4 + 4; a++)
                    {
                        if (arms[a].alongZ != alongZ || !arms[a].open)
                        {
                            continue;
                        }
                        if (walkers)
                        {
                            Walkers(parts, arms[a], colour == 2);
                        }
                        else
                        {
                            Cars(parts, arms[a], colour);
                        }
                    }
                    bulbs[j * PerJunction + kind] = parts.Make(transform, "Bulbs_" + j + "_" + kind, materials[colour]);
                }
            }
            for (int i = 0; i < MostLights; i++)
            {
                GameObject go = new GameObject("TrafficGlow_" + i);
                go.transform.SetParent(transform, false);
                Light light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 5f;
                light.shadows = LightShadows.None;
                light.enabled = false;
                lights[i] = light;
            }
        }

        private static Material Glow(Material like, string name, Color colour)
        {
            Material material = new Material(like) { name = name };
            material.SetColor("_BaseColor", colour * 0.5f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", colour * 1.9f);
            return material;
        }

        private static void Cars(MeshParts parts, in LightArm arm, int colour)
        {
            TrafficLightsPart.CarHeads(arm, out Vector3 near, out Vector3 far, out Vector3 facing);
            // Green at the bottom, orange, red at the top.
            Vector3 up = Vector3.up * (TrafficLightsPart.HeadBottom + 0.19f + (2 - colour) * TrafficLightsPart.BulbSpacing) + facing * 0.108f;
            parts.Disc(near + up, facing, TrafficLightsPart.BulbRadius);
            parts.Disc(far + up, facing, TrafficLightsPart.BulbRadius);
        }

        /// <summary>A small standing (red) or walking (green) figure, at both ends of the crossing.</summary>
        private static void Walkers(MeshParts parts, in LightArm arm, bool green)
        {
            for (int side = 1; side >= -1; side -= 2)
            {
                Vector3 facing = new Vector3(-arm.Right.x, 0f, -arm.Right.y) * side;
                Vector3 right = Vector3.Cross(Vector3.up, facing);
                Vector3 at = TrafficLightsPart.Pole(arm, side) + facing * 0.305f
                    + Vector3.up * (TrafficLightsPart.WalkBottom + (green ? 0.13f : 0.41f));
                parts.Disc(at + Vector3.up * 0.085f, facing, 0.025f);
                parts.Bar(at + Vector3.up * 0.052f, at + Vector3.down * 0.02f, facing, 0.045f);
                float stride = green ? 0.04f : 0.012f;
                parts.Bar(at + Vector3.down * 0.015f, at + Vector3.down * 0.1f + right * stride, facing, 0.02f);
                parts.Bar(at + Vector3.down * 0.015f, at + Vector3.down * 0.1f - right * stride, facing, 0.02f);
            }
        }

        private void Update()
        {
            if (Time.unscaledTime < nextCheck || bulbs == null)
            {
                return;
            }
            nextCheck = Time.unscaledTime + CheckSeconds;
            Camera camera = Camera.main;
            Vector3 eye = camera != null ? camera.transform.position : Vector3.zero;
            Show(SharedTime, new Vector2(eye.x, eye.z), ShowDistance[(int)QualityTier.Current]);
            ShowLights(SharedTime, new Vector2(eye.x, eye.z));
        }

        public void Show(double time, Vector2 eye, float distance)
        {
            bool blink = time % BlinkSeconds < BlinkSeconds * 0.5d;
            for (int j = 0; j < TrafficLights.Junctions.Length; j++)
            {
                bool close = (TrafficLights.Junctions[j] - eye).sqrMagnitude < distance * distance;
                int x = (int)TrafficLights.Cars(j, false, time);
                int z = (int)TrafficLights.Cars(j, true, time);
                int first = j * PerJunction;
                for (int c = 0; c < 3; c++)
                {
                    Set(first + c, close && c == x);
                    Set(first + 3 + c, close && c == z);
                }
                Walk(first + 6, close, TrafficLights.Walkers(j, false, time), blink);
                Walk(first + 8, close, TrafficLights.Walkers(j, true, time), blink);
            }
        }

        private void Walk(int first, bool close, WalkSign sign, bool blink)
        {
            Set(first, close && sign == WalkSign.Red);
            Set(first + 1, close && (sign == WalkSign.Green || sign == WalkSign.Ending && blink));
        }

        private void Set(int bulb, bool on)
        {
            if (bulbs[bulb].enabled != on)
            {
                bulbs[bulb].enabled = on;
            }
        }

        /// <summary>The colour that burns for cars along x or z at a junction, read from the bulbs (for tests), or -1.</summary>
        public int Shown(int junction, bool alongZ)
        {
            for (int c = 0; c < 3; c++)
            {
                if (bulbs[junction * PerJunction + (alongZ ? 3 : 0) + c].enabled)
                {
                    return c;
                }
            }
            return -1;
        }

        public int LightsOn
        {
            get
            {
                int on = 0;
                for (int i = 0; i < MostLights; i++)
                {
                    on += lights[i].enabled ? 1 : 0;
                }
                return on;
            }
        }

        /// <summary>At night the nearest junction gets up to four real lights, one at each of its poles.</summary>
        private void ShowLights(double time, Vector2 eye)
        {
            DayNightCycle day = DayNightCycle.Instance;
            int wanted = day != null && day.LampFactor > 0.05f ? RealLights[(int)QualityTier.Current] : 0;
            int nearest = 0;
            for (int j = 1; j < TrafficLights.Junctions.Length; j++)
            {
                if ((TrafficLights.Junctions[j] - eye).sqrMagnitude < (TrafficLights.Junctions[nearest] - eye).sqrMagnitude)
                {
                    nearest = j;
                }
            }
            if ((TrafficLights.Junctions[nearest] - eye).sqrMagnitude > 45f * 45f)
            {
                wanted = 0;
            }
            LightArm[] arms = TrafficLights.Arms;
            for (int i = 0; i < MostLights; i++)
            {
                bool on = i < wanted && arms[nearest * 4 + i].open;
                if (on)
                {
                    LightArm arm = arms[nearest * 4 + i];
                    int colour = (int)TrafficLights.Cars(arm, time);
                    TrafficLightsPart.CarHeads(arm, out Vector3 near, out _, out Vector3 facing);
                    lights[i].transform.position = near + facing * 0.5f + Vector3.up * (TrafficLightsPart.HeadBottom + 0.19f + (2 - colour) * TrafficLightsPart.BulbSpacing);
                    lights[i].color = colour == 0 ? new Color(1f, 0.15f, 0.1f) : colour == 1 ? new Color(1f, 0.6f, 0.15f) : new Color(0.2f, 1f, 0.5f);
                    // A shine on the pole and the pavement, not a floodlight on the shop behind it.
                    lights[i].intensity = 0.7f * day.LampFactor;
                }
                if (lights[i].enabled != on)
                {
                    lights[i].enabled = on;
                }
            }
        }

        /// <summary>Collects flat shapes for one mesh.</summary>
        private sealed class MeshParts
        {
            private const int Sides = 12;
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public void Disc(Vector3 centre, Vector3 facing, float radius)
            {
                Vector3 right = Vector3.Cross(Vector3.up, facing);
                int first = vertices.Count;
                for (int i = 0; i < Sides; i++)
                {
                    float angle = i * 2f * Mathf.PI / Sides;
                    vertices.Add(centre + (right * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * radius);
                    normals.Add(facing);
                }
                for (int i = 1; i + 1 < Sides; i++)
                {
                    Triangle(first, first + i, first + i + 1, facing);
                }
            }

            public void Bar(Vector3 a, Vector3 b, Vector3 facing, float width)
            {
                Vector3 side = Vector3.Cross(facing, (b - a).normalized) * (width * 0.5f);
                int first = vertices.Count;
                vertices.Add(a - side);
                vertices.Add(a + side);
                vertices.Add(b + side);
                vertices.Add(b - side);
                for (int i = 0; i < 4; i++)
                {
                    normals.Add(facing);
                }
                Triangle(first, first + 1, first + 2, facing);
                Triangle(first, first + 2, first + 3, facing);
            }

            private void Triangle(int a, int b, int c, Vector3 facing)
            {
                bool right = Vector3.Dot(Vector3.Cross(vertices[b] - vertices[a], vertices[c] - vertices[a]), facing) > 0f;
                triangles.Add(a);
                triangles.Add(right ? b : c);
                triangles.Add(right ? c : b);
            }

            public MeshRenderer Make(Transform parent, string name, Material material)
            {
                Mesh mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                GameObject go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                OwnedMesh.Attach(go, mesh);
                MeshRenderer renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderer.enabled = false;
                return renderer;
            }
        }
    }
}
