using CityGame.Core;
using CityGame.Life;
using CityGame.Settings;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Crime.Scene
{
    /// <summary>
    /// What is seen where something was hit: a few drops, chips or splinters, and a small dark stain on the ground that fades. One particle system and one
    /// fixed set of stains for everything, no lights and no shadows.
    /// </summary>
    public sealed class HitScene : MonoBehaviour
    {
        private const int MostStains = 24;
        private static readonly int[] Pieces = { 5, 10, 16 };
        private static HitScene instance;

        private readonly Transform[] stains = new Transform[MostStains];
        private readonly float[] until = new float[MostStains];
        private readonly float[] lasts = new float[MostStains];
        private readonly float[] sizes = new float[MostStains];
        private ParticleSystem particles;
        private int next;
        private static Material stainMaterial;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            instance = null;
        }

        public static void Show(HitKind kind, Vector3 at, Vector3 way, float seconds)
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            if (instance == null)
            {
                instance = new GameObject("Hits").AddComponent<HitScene>();
                instance.Make();
            }
            instance.Burst(kind, at, way);
            string sound = kind == HitKind.Shot ? "shot" : kind == HitKind.Thud || kind == HitKind.Blood ? "thud" : kind == HitKind.Glass ? "glass" : "knock";
            AudioSource.PlayClipAtPoint(LifeSounds.Get(sound), at, kind == HitKind.Dust ? 0.35f : 0.8f);
            if (kind == HitKind.Blood && seconds > 0f)
            {
                instance.Stain(at, seconds);
            }
        }

        private void Make()
        {
            particles = gameObject.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 120;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;
            ParticleSystemRenderer r = GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = StainMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            particles.Play();
            Mesh flat = Splash();
            for (int i = 0; i < MostStains; i++)
            {
                GameObject go = new GameObject("Stain");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = flat;
                MeshRenderer m = go.AddComponent<MeshRenderer>();
                m.sharedMaterial = StainMaterial;
                m.shadowCastingMode = ShadowCastingMode.Off;
                stains[i] = go.transform;
                go.SetActive(false);
            }
        }

        /// <summary>The material of the drops in the rain: see-through, coloured by the corner points, no light.</summary>
        internal static Material StainMaterial
        {
            get
            {
                if (stainMaterial == null)
                {
                    stainMaterial = new Material(Shader.Find("Sprites/Default")) { name = "Hits", hideFlags = HideFlags.DontSave };
                }
                return stainMaterial;
            }
        }

        private static Mesh Splash()
        {
            const int Around = 18;
            System.Random random = new System.Random(5);
            Vector3[] points = new Vector3[Around + 1];
            Color32[] colours = new Color32[Around + 1];
            int[] triangles = new int[Around * 3];
            colours[0] = new Color32(92, 10, 10, 190);
            for (int i = 0; i < Around; i++)
            {
                float far = 0.09f + (float)random.NextDouble() * 0.13f;
                float turn = i * 2f * Mathf.PI / Around;
                points[i + 1] = new Vector3(Mathf.Sin(turn) * far, 0f, Mathf.Cos(turn) * far);
                colours[i + 1] = new Color32(84, 8, 8, 120);
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % Around + 1;
            }
            Mesh mesh = new Mesh { name = "Stain", vertices = points, colors32 = colours, triangles = triangles, uv = new Vector2[Around + 1] };
            mesh.RecalculateBounds();
            return mesh;
        }

        private void Burst(HitKind kind, Vector3 at, Vector3 way)
        {
            if (kind == HitKind.Thud)
            {
                return;
            }
            if (kind == HitKind.Shot)
            {
                // The flash: a few bright bits that are gone at once.
                for (int i = 0; i < 5; i++)
                {
                    ParticleSystem.EmitParams f = default;
                    f.position = at + way * (0.04f * i);
                    f.velocity = way * Random.Range(1f, 4f);
                    f.startColor = new Color32(255, 214, 130, 255);
                    f.startSize = Random.Range(0.04f, 0.11f);
                    f.startLifetime = 0.05f;
                    particles.Emit(f, 1);
                }
                return;
            }
            Color32 colour = kind == HitKind.Blood ? new Color32(110, 14, 14, 220) : kind == HitKind.Glass ? new Color32(206, 224, 224, 220) : kind == HitKind.Wood ? new Color32(150, 112, 72, 255)
                : kind == HitKind.Metal ? new Color32(90, 96, 100, 255) : new Color32(170, 162, 150, 200);
            int number = Pieces[Mathf.Clamp((int)QualityTier.Current, 0, 2)] * (kind == HitKind.Blood ? 1 : kind == HitKind.Glass ? 2 : 1);
            for (int i = 0; i < number; i++)
            {
                ParticleSystem.EmitParams p = default;
                p.position = at + Random.insideUnitSphere * (kind == HitKind.Glass ? 0.4f : 0.06f);
                p.velocity = way * Random.Range(0.4f, 2.2f) + Random.insideUnitSphere * 1.3f;
                p.startColor = colour;
                p.startSize = Random.Range(0.012f, kind == HitKind.Blood ? 0.03f : 0.05f);
                p.startLifetime = Random.Range(0.4f, 0.9f);
                particles.Emit(p, 1);
            }
        }

        private void Stain(Vector3 at, float seconds)
        {
            if (!Physics.Raycast(at, Vector3.down, out RaycastHit hit, 3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.6f)
            {
                return;
            }
            Transform s = stains[next];
            s.SetPositionAndRotation(hit.point + Vector3.up * 0.012f, Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0f, Random.value * 360f, 0f));
            sizes[next] = Random.Range(0.6f, 1.25f);
            s.localScale = Vector3.one * sizes[next];
            until[next] = Time.time + seconds;
            lasts[next] = seconds;
            s.gameObject.SetActive(true);
            next = (next + 1) % MostStains;
        }

        private void Update()
        {
            for (int i = 0; i < MostStains; i++)
            {
                if (until[i] <= 0f)
                {
                    continue;
                }
                float left = until[i] - Time.time;
                if (left <= 0f)
                {
                    until[i] = 0f;
                    stains[i].gameObject.SetActive(false);
                }
                else if (left < lasts[i] * 0.4f)
                {
                    // It dries up from the edge, so all stains can share one material.
                    stains[i].localScale = Vector3.one * (sizes[i] * left / (lasts[i] * 0.4f));
                }
            }
        }
    }
}
