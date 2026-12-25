using System.Collections.Generic;
using CityGame.Core;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.World.Coast
{
    /// <summary>What moves through the water.</summary>
    public enum WaterThing : byte
    {
        Person = 0,
        Car = 1,
        Boat = 2,

        /// <summary>The water behind a propeller: a narrow track without drops.</summary>
        Propeller = 3
    }

    /// <summary>
    /// On a computer with a screen: the wakes behind boats, cars and swimmers, the splashes they make, spray from the tops of storm waves and the
    /// lights of the street lamps in the water at night. Everything that moves says every frame where it is with <see cref="Touch"/>. All wakes are one
    /// mesh, all lights another, all drops one particle system. No allocations per frame.
    /// </summary>
    [DefaultExecutionOrder(910)]
    public sealed class WaterEffects : MonoBehaviour
    {
        private const int Points = 28;
        private const float Reach = 140f;
        private const float LampReach = 85f;
        private static readonly int[] MostTracks = { 4, 8, 14 };
        private static readonly int[] MostDrops = { 60, 220, 420 };
        private static readonly int[] MostLights = { 0, 14, 32 };

        private sealed class Track
        {
            public int id;
            public WaterThing thing;
            public Vector3 at;
            public Vector3 way;
            public float speed;
            public float width;
            public float touched;
            public float owed;
            public int first;
            public int count;
            public readonly Vector3[] places = new Vector3[Points];
            public readonly Vector3[] sides = new Vector3[Points];
            public readonly float[] born = new float[Points];
            public readonly float[] strength = new float[Points];
        }

        private static WaterEffects instance;
        private readonly List<Track> tracks = new List<Track>();
        private readonly Stack<Track> spare = new Stack<Track>();
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<Color32> colours = new List<Color32>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<Vector3> lamps = new List<Vector3>();
        private int lampsRead = -1;
        private Mesh wakes;
        private Mesh lights;
        private Material foam;
        private Material glow;
        private Material drops;
        private ParticleSystem particles;
        private float spray;

        /// <summary>For tests: what is drawn now.</summary>
        public static string Report => instance == null ? "no water effects" : instance.tracks.Count + " wakes, " + instance.particles.particleCount + " drops, " + instance.lamps.Count
            + " lamps near water, " + instance.lights.vertexCount / 4 + " streaks";

        public static void Create(Transform root)
        {
            if (!HeadlessMode.Active)
            {
                instance = new GameObject("WaterEffects").AddComponent<WaterEffects>();
                instance.transform.SetParent(root, false);
            }
        }

        private void Awake()
        {
            Material source = Resources.Load<Material>("World/WaterFoam");
            foam = Make(source, 0f, 3010);
            glow = Make(source, 2f, 3011);
            drops = Make(source, 1f, 3012);
            wakes = NewMesh("Wakes");
            lights = NewMesh("Lights in the water");
            particles = Drops();
        }

        private static Material Make(Material source, float mode, int queue)
        {
            Material m = new Material(source) { hideFlags = HideFlags.DontSave, renderQueue = queue };
            m.SetFloat("_Mode", mode);
            return m;
        }

        private static Mesh NewMesh(string name)
        {
            Mesh m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
            m.MarkDynamic();
            return m;
        }

        private ParticleSystem Drops()
        {
            GameObject go = new GameObject("Drops");
            go.transform.SetParent(transform, false);
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.8f;
            main.maxParticles = MostDrops[(int)QualityTier.Current];
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 1.7f));
            ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
            colour.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
            colour.color = fade;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = drops;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        private void OnDestroy()
        {
            if (instance == this)
            {
                instance = null;
            }
            Destroy(wakes);
            Destroy(lights);
            Destroy(foam);
            Destroy(glow);
            Destroy(drops);
        }

        /// <summary>
        /// Something is in the water at this moment. <paramref name="at"/> is where it cuts through the water, <paramref name="way"/> how it moves,
        /// in metres per second. The first call makes a splash as big as <paramref name="fall"/>, the speed downwards.
        /// </summary>
        public static void Touch(int id, WaterThing thing, Vector3 at, Vector3 way, float width, float fall)
        {
            if (instance != null)
            {
                instance.Touched(id, thing, at, way, width, fall);
            }
        }

        /// <summary>One splash: an oar, a bow that comes down, an anchor. Half as many drops on Low.</summary>
        public static void Splash(Vector3 at, int count, float round, float up, float size)
        {
            Camera eye = instance != null ? Camera.main : null;
            if (eye != null && (eye.transform.position - at).sqrMagnitude < Reach * Reach * 0.25f)
            {
                at.y = Surface(at);
                instance.Burst(at, QualityTier.Current == GraphicsPreset.Low ? (count + 1) / 2 : count, round, up, size);
            }
        }

        private void Touched(int id, WaterThing thing, Vector3 at, Vector3 way, float width, float fall)
        {
            Camera eye = Camera.main;
            if (eye == null || (eye.transform.position - at).sqrMagnitude > Reach * Reach)
            {
                return;
            }
            Track t = null;
            for (int i = 0; i < tracks.Count; i++)
            {
                if (tracks[i].id == id)
                {
                    t = tracks[i];
                    break;
                }
            }
            at.y = Surface(at);
            if (t == null)
            {
                if (tracks.Count >= MostTracks[(int)QualityTier.Current])
                {
                    return;
                }
                t = spare.Count > 0 ? spare.Pop() : new Track();
                t.id = id;
                t.count = 0;
                t.first = 0;
                t.owed = 0f;
                tracks.Add(t);
                if (thing != WaterThing.Boat && thing != WaterThing.Propeller && fall > 0.8f)
                {
                    Burst(at, Mathf.RoundToInt((thing == WaterThing.Car ? 26f : 9f) * Mathf.Clamp(fall * 0.35f, 0.6f, 2.2f)), width * 0.5f, Mathf.Clamp(fall * 0.6f, 1.6f, 5f), thing == WaterThing.Car ? 0.34f : 0.16f);
                }
            }
            t.thing = thing;
            t.at = at;
            t.width = width;
            way.y = 0f;
            t.speed = way.magnitude;
            t.way = t.speed > 0.05f ? way / t.speed : t.way;
            t.touched = Time.time;
        }

        private static float Surface(Vector3 p)
        {
            return MapLayout.WaterLevel + SeaWaves.At(p.x, p.z, SeaWaves.Clock);
        }

        private void Burst(Vector3 at, int count, float round, float up, float size)
        {
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                Vector2 way = Random.insideUnitCircle;
                e.position = at + new Vector3(way.x * round, 0.02f, way.y * round);
                e.velocity = new Vector3(way.x * up * 0.6f, up * Random.Range(0.5f, 1f), way.y * up * 0.6f);
                e.startLifetime = Random.Range(0.5f, 1.05f);
                e.startSize = size * Random.Range(0.6f, 1.5f);
                particles.Emit(e, 1);
            }
        }

        private static float Life(WaterThing thing)
        {
            return thing == WaterThing.Boat ? 7f : thing == WaterThing.Propeller ? 4f : thing == WaterThing.Car ? 3.5f : 2.2f;
        }

        private void LateUpdate()
        {
            Camera eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            float dt = Time.deltaTime;
            for (int i = tracks.Count - 1; i >= 0; i--)
            {
                Track t = tracks[i];
                if (Time.time - t.touched < 0.25f)
                {
                    Follow(t, dt);
                }
                while (t.count > 0 && Time.time - t.born[t.first] > Life(t.thing))
                {
                    t.first = (t.first + 1) % Points;
                    t.count--;
                }
                if (t.count == 0 && Time.time - t.touched > 1f)
                {
                    tracks.RemoveAt(i);
                    spare.Push(t);
                }
            }
            int limit = MostDrops[(int)QualityTier.Current];
            ParticleSystem.MainModule main = particles.main;
            if (main.maxParticles != limit)
            {
                main.maxParticles = limit;
            }
            Spray(eye.transform.position, dt);
            DrawWakes(eye);
            DrawLights(eye);
        }

        /// <summary>Leaves a point of the wake behind every so many metres, and throws up drops at the bow or the arms.</summary>
        private void Follow(Track t, float dt)
        {
            float need = t.thing == WaterThing.Boat ? 0.5f : 0.25f;
            if (t.speed < need)
            {
                return;
            }
            int last = (t.first + t.count - 1) % Points;
            float step = Mathf.Max(t.speed * Life(t.thing) / (Points - 3), 0.3f);
            if (t.count == 0 || (t.places[last] - t.at).sqrMagnitude > step * step)
            {
                if (t.count == Points)
                {
                    t.first = (t.first + 1) % Points;
                    t.count--;
                }
                int next = (t.first + t.count) % Points;
                t.places[next] = t.at;
                t.sides[next] = new Vector3(t.way.z, 0f, -t.way.x);
                t.born[next] = Time.time;
                t.strength[next] = Mathf.Clamp01(t.speed / (t.thing == WaterThing.Boat ? 5f : t.thing == WaterThing.Propeller ? 4f : 2f));
                t.count++;
            }
            float rate = t.thing == WaterThing.Propeller ? 0f : t.thing == WaterThing.Boat ? Mathf.Max(0f, t.speed - 3f) * 7f : t.thing == WaterThing.Car ? t.speed * 8f : t.speed * 3.5f;
            t.owed += rate * dt;
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            while (t.owed >= 1f)
            {
                t.owed -= 1f;
                float s = Random.value < 0.5f ? -1f : 1f;
                Vector3 side = new Vector3(t.way.z, 0f, -t.way.x) * s;
                e.position = t.at + side * (t.width * 0.45f) + t.way * Random.Range(-0.2f, 0.3f) + Vector3.up * 0.04f;
                float push = Mathf.Min(t.speed, 9f);
                e.velocity = side * (0.4f + push * 0.22f) + t.way * (push * 0.35f) + Vector3.up * Random.Range(0.5f, 0.9f + push * 0.22f);
                e.startLifetime = Random.Range(0.4f, 0.8f);
                e.startSize = (t.thing == WaterThing.Person ? 0.10f : 0.2f) * Random.Range(0.6f, 1.6f);
                particles.Emit(e, 1);
            }
        }

        /// <summary>In high waves the wind blows drops off their tops.</summary>
        private void Spray(Vector3 eye, float dt)
        {
            if (SeaWaves.Height < 0.4f || QualityTier.Current == GraphicsPreset.Low || eye.y > 30f)
            {
                return;
            }
            spray += dt * 60f * Mathf.InverseLerp(0.4f, SeaWaves.Storm, SeaWaves.Height);
            ParticleSystem.EmitParams e = new ParticleSystem.EmitParams();
            for (; spray >= 1f; spray -= 1f)
            {
                Vector2 off = Random.insideUnitCircle * 45f;
                float x = eye.x + off.x;
                float z = eye.z + off.y;
                float high = SeaWaves.At(x, z, SeaWaves.Clock);
                if (high < SeaWaves.Height * 0.55f)
                {
                    continue;
                }
                e.position = new Vector3(x, MapLayout.WaterLevel + high, z);
                e.velocity = new Vector3(Random.Range(2.5f, 5f), Random.Range(0.8f, 2.2f), Random.Range(0.4f, 1.8f));
                e.startLifetime = Random.Range(0.6f, 1.1f);
                e.startSize = Random.Range(0.2f, 0.55f);
                particles.Emit(e, 1);
            }
        }

        private void Clear()
        {
            vertices.Clear();
            uvs.Clear();
            colours.Clear();
            triangles.Clear();
        }

        private void Fill(Mesh m)
        {
            m.Clear();
            m.SetVertices(vertices);
            m.SetUVs(0, uvs);
            m.SetColors(colours);
            m.SetTriangles(triangles, 0, false);
        }

        private void Corner(Vector3 at, float u, float v, Color32 c)
        {
            vertices.Add(at);
            uvs.Add(new Vector2(u, v));
            colours.Add(c);
        }

        private void DrawWakes(Camera eye)
        {
            Clear();
            for (int i = 0; i < tracks.Count; i++)
            {
                Track t = tracks[i];
                if (t.count == 0)
                {
                    continue;
                }
                float life = Life(t.thing);
                float spread = t.thing == WaterThing.Boat ? 0.75f : t.thing == WaterThing.Propeller ? 0.2f : 0.4f;
                bool moving = Time.time - t.touched < 0.25f;
                int rows = t.count + (moving ? 1 : 0);
                float along = 0f;
                Vector3 before = t.places[t.first];
                for (int p = 0; p < rows; p++)
                {
                    bool front = p == t.count;
                    int k = (t.first + p) % Points;
                    Vector3 at = front ? t.at : t.places[k];
                    Vector3 side = front ? new Vector3(t.way.z, 0f, -t.way.x) : t.sides[k];
                    float age = front ? 0f : (Time.time - t.born[k]) / life;
                    float half = t.width * 0.5f + age * life * spread * 0.5f;
                    along += (at - before).magnitude;
                    before = at;
                    at.y = Surface(at) + 0.03f;
                    byte strong = (byte)(Mathf.Clamp01(1f - age) * (front ? Mathf.Clamp01(t.speed / 3f) : t.strength[k]) * 255f);
                    Color32 c = new Color32(255, 255, 255, strong);
                    Corner(at - side * half, 0f, along, c);
                    Corner(at + side * half, 1f, along, c);
                    if (p > 0)
                    {
                        int a = vertices.Count - 4;
                        triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 3);
                        triangles.Add(a); triangles.Add(a + 3); triangles.Add(a + 2);
                    }
                }
            }
            if (triangles.Count > 0)
            {
                Fill(wakes);
                Draw(wakes, foam, eye);
            }
        }

        /// <summary>A long streak of light on the water under every lamp near it, exactly where a mirror would show the lamp.</summary>
        private void DrawLights(Camera eye)
        {
            int most = MostLights[(int)QualityTier.Current];
            DayNightCycle day = DayNightCycle.Instance;
            float night = day != null ? Mathf.InverseLerp(4f, -4f, day.SunElevation) : 0f;
            Vector3 from = eye.transform.position;
            if (most == 0 || night <= 0f || from.y < MapLayout.WaterLevel + 0.1f)
            {
                return;
            }
            if (lampsRead != LampRegistry.Positions.Count)
            {
                FindLamps();
            }
            Clear();
            byte bright = (byte)(night * 200f);
            for (int i = 0; i < lamps.Count && most > 0; i++)
            {
                Vector3 lamp = lamps[i];
                float dx = lamp.x - from.x;
                float dz = lamp.z - from.z;
                float far = dx * dx + dz * dz;
                if (far > LampReach * LampReach || far < 1f)
                {
                    continue;
                }
                float eyeHigh = from.y - MapLayout.WaterLevel;
                float lampHigh = lamp.y - MapLayout.WaterLevel;
                float part = eyeHigh / (eyeHigh + lampHigh);
                Vector3 at = new Vector3(from.x + dx * part, MapLayout.WaterLevel + 0.02f, from.z + dz * part);
                if (!OnWater(at.x, at.z))
                {
                    continue;
                }
                most--;
                float distance = Mathf.Sqrt(far);
                Vector3 way = new Vector3(dx / distance, 0f, dz / distance);
                Vector3 side = new Vector3(way.z, 0f, -way.x) * (0.22f + distance * part * 0.018f);
                Vector3 length = way * Mathf.Min(distance * 0.22f, 7f) * Mathf.Clamp01(0.35f + part);
                Color32 c = new Color32(255, 214, 150, (byte)(bright * Mathf.Clamp01(1.4f - distance / LampReach)));
                int a = vertices.Count;
                Corner(at - side - length, 0f, 0f, c);
                Corner(at + side - length, 1f, 0f, c);
                Corner(at - side * 1.4f + length, 0f, 1f, c);
                Corner(at + side * 1.4f + length, 1f, 1f, c);
                triangles.Add(a); triangles.Add(a + 1); triangles.Add(a + 3);
                triangles.Add(a); triangles.Add(a + 3); triangles.Add(a + 2);
            }
            if (triangles.Count > 0)
            {
                Fill(lights);
                Draw(lights, glow, eye);
            }
        }

        private static bool OnWater(float x, float z)
        {
            return MapLayout.OverCanal(x, z) || !CoastData.IsOld(x, z) && CoastData.Current.HeightAt(x, z) < MapLayout.WaterLevel - 0.05f;
        }

        private void FindLamps()
        {
            lampsRead = LampRegistry.Positions.Count;
            lamps.Clear();
            for (int i = 0; i < lampsRead; i++)
            {
                Vector3 p = LampRegistry.Positions[i];
                bool near = false;
                for (int a = 0; a < 24 && !near; a++)
                {
                    float r = 5f + a / 8 * 6f;
                    float turn = a * Mathf.PI * 0.25f;
                    near = OnWater(p.x + Mathf.Cos(turn) * r, p.z + Mathf.Sin(turn) * r);
                }
                if (near)
                {
                    lamps.Add(p);
                }
            }
        }

        private static void Draw(Mesh mesh, Material material, Camera eye)
        {
            RenderParams p = new RenderParams(material)
            {
                camera = eye, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false, worldBounds = new Bounds(eye.transform.position, new Vector3(Reach * 2f, 60f, Reach * 2f))
            };
            Graphics.RenderMesh(p, mesh, 0, Matrix4x4.identity);
        }
    }
}
