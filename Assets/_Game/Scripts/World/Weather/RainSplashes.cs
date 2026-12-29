using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Drops that burst on the ground, on roofs and on cars near the player, on High and Ultra. A few looks straight down per frame find where the rain
    /// lands, so it stays dry under a roof. One particle system, no allocations per frame.
    /// </summary>
    public sealed class RainSplashes : MonoBehaviour, Core.IVisualOnly
    {
        private const int HighPerSecond = 70;
        private const int UltraPerSecond = 170;
        private const int MostPerFrame = 6;
        private const float Reach = 13f;
        private const float From = 9f;
        private const float Down = 16f;
        private const int Crown = 3;

        private ParticleSystem system;
        private float due;

        public static RainSplashes Create(Transform parent, Material material)
        {
            GameObject go = new GameObject("RainSplashes");
            go.transform.SetParent(parent, false);
            RainSplashes splashes = go.AddComponent<RainSplashes>();
            ParticleSystem s = go.AddComponent<ParticleSystem>();
            s.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = s.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 0.9f;
            main.maxParticles = 400;
            ParticleSystem.EmissionModule emission = s.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = s.shape;
            shape.enabled = false;
            ParticleSystemRenderer render = go.GetComponent<ParticleSystemRenderer>();
            render.renderMode = ParticleSystemRenderMode.Stretch;
            render.velocityScale = 0.012f;
            render.lengthScale = 1f;
            render.sharedMaterial = material;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;
            render.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            render.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            splashes.system = s;
            return splashes;
        }

        /// <summary>Every frame while it rains and <paramref name="eye"/> looks at the world.</summary>
        public void Fall(Transform eye, bool storm)
        {
            if (QualityTier.Current != GraphicsPreset.High)
            {
                return;
            }
            due = Mathf.Min(MostPerFrame, due + Time.deltaTime * (QualityTier.Ultra ? UltraPerSecond : HighPerSecond) * (storm ? 1.5f : 1f));
            Vector3 middle = eye.position + eye.forward * (Reach * 0.55f);
            while (due >= 1f)
            {
                due -= 1f;
                Vector2 beside = Random.insideUnitCircle * Reach;
                Vector3 from = new Vector3(middle.x + beside.x, eye.position.y + From, middle.z + beside.y);
                if (Physics.Raycast(from, Vector3.down, out RaycastHit hit, Down, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.5f && !RainRoofs.Covers(hit.point - Vector3.up * 0.05f))
                {
                    Burst(hit.point);
                }
            }
        }

        private void Burst(Vector3 at)
        {
            ParticleSystem.EmitParams drop = new ParticleSystem.EmitParams { position = at + Vector3.up * 0.01f };
            for (int i = 0; i < Crown; i++)
            {
                Vector2 way = Random.insideUnitCircle;
                drop.velocity = new Vector3(way.x * 0.7f, 0.7f + Random.value * 0.9f, way.y * 0.7f);
                drop.startLifetime = 0.12f + Random.value * 0.10f;
                drop.startSize = 0.010f + Random.value * 0.010f;
                system.Emit(drop, 1);
            }
        }
    }
}
