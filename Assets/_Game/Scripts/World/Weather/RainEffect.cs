using CityGame.Settings;
using UnityEngine;

namespace CityGame.World
{
    /// <summary>
    /// Cheap visual rain: one particle system of stretched streaks in a box that follows the camera, one draw
    /// call, no lights, shadows or collisions. From Medium on, more drops on every level; Low shows none.
    /// A storm brings more drops, blown sideways.
    /// No sound: the project has no audio yet; hook a rain loop to <see cref="Emitting"/> when it does.
    /// </summary>
    public class RainEffect : MonoBehaviour, CityGame.Core.IVisualOnly
    {
        /// <summary>Particles alive at once per level (Low, Medium, High, Ultra).</summary>
        public static readonly int[] MaxDrops = { 0, 350, 900, 2200 };

        /// <summary>Particles alive at once during a storm (heavier rain, blown sideways by the wind).</summary>
        public static readonly int[] StormDrops = { 0, 550, 1400, 3400 };
        public const float StormWind = 4.5f;
        public const float BoxSize = 30f;
        public const float FallHeight = 14f;
        public const float FallSpeed = 16f;

        [SerializeField] private Material dropMaterial;

        private ParticleSystem system;
        private ParticleSystem.Particle[] drops;
        private RainSplashes splashes;

        /// <summary>A dry room (the car the local player sits in) and its size around <see cref="DryCentre"/>; null outside.</summary>
        public static Transform DryRoom { get; set; }
        public static Vector3 DryCentre { get; set; }
        public static Vector3 DryHalf { get; set; }
        private int currentMax = -1;
        private bool currentStorm;

        /// <summary>True while drops are being emitted.</summary>
        public bool Emitting { get; private set; }

        public ParticleSystem System => system;

        private void Start()
        {
            if (dropMaterial == null)
            {
                return;
            }
            GameObject go = new GameObject("Rain");
            go.transform.SetParent(transform, false);
            system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            float lifetime = FallHeight / FallSpeed;
            ParticleSystem.MainModule main = system.main;
            main.playOnAwake = false;
            main.loop = true;
            main.startLifetime = lifetime;
            main.startSpeed = 0f;
            main.startSize = 0.018f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = StormDrops[StormDrops.Length - 1];

            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(BoxSize, 0.1f, BoxSize);

            ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.6f);
            velocity.y = new ParticleSystem.MinMaxCurve(-FallSpeed);
            velocity.z = new ParticleSystem.MinMaxCurve(0.3f);

            ParticleSystemRenderer render = go.GetComponent<ParticleSystemRenderer>();
            render.renderMode = ParticleSystemRenderMode.Stretch;
            render.velocityScale = 0.035f;
            render.lengthScale = 1f;
            render.sharedMaterial = dropMaterial;
            render.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            render.receiveShadows = false;
            render.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            render.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            render.sortMode = ParticleSystemSortMode.None;
            splashes = RainSplashes.Create(transform, dropMaterial);
        }

        private void LateUpdate()
        {
            if (system == null)
            {
                return;
            }
            bool storm = WeatherService.IsStorm;
            int level = Mathf.Clamp((int)QualityTier.Exact, 0, MaxDrops.Length - 1);
            int max = storm ? StormDrops[level] : MaxDrops[level];
            Camera camera = Camera.main;
            bool want = WeatherService.IsRaining && max > 0 && camera != null;
            if (!want)
            {
                if (Emitting || system.particleCount > 0)
                {
                    // On Low the drops vanish at once; otherwise the last ones finish falling.
                    system.Stop(true, max == 0 ? ParticleSystemStopBehavior.StopEmittingAndClear : ParticleSystemStopBehavior.StopEmitting);
                }
                Emitting = false;
                return;
            }

            if (max != currentMax || storm != currentStorm)
            {
                currentMax = max;
                currentStorm = storm;
                ParticleSystem.MainModule main = system.main;
                main.maxParticles = max;
                ParticleSystem.EmissionModule emission = system.emission;
                emission.rateOverTime = max / (FallHeight / FallSpeed);
                ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
                velocity.x = new ParticleSystem.MinMaxCurve(storm ? -StormWind : -0.6f);
                velocity.z = new ParticleSystem.MinMaxCurve(storm ? StormWind * 0.4f : 0.3f);
            }
            Vector3 eye = camera.transform.position;
            system.transform.position = new Vector3(eye.x, eye.y + FallHeight * 0.6f, eye.z);
            if (!Emitting)
            {
                system.Play(true);
                Emitting = true;
            }
            splashes.Fall(camera.transform, storm);
            KeepDry();
        }

        /// <summary>
        /// Takes away the drops that fell through a roof: of a building, or of the car or bus the player is in. One array that is kept, at most as many
        /// as in a storm on Ultra.
        /// </summary>
        private void KeepDry()
        {
            if (drops == null)
            {
                drops = new ParticleSystem.Particle[StormDrops[StormDrops.Length - 1]];
            }
            int count = system.GetParticles(drops);
            bool changed = false;
            bool riding = DryRoom != null;
            Vector3 room = riding ? DryRoom.TransformPoint(DryCentre) : Vector3.zero;
            float far = DryHalf.sqrMagnitude;
            for (int i = 0; i < count; i++)
            {
                Vector3 at = drops[i].position;
                bool dry = false;
                if (riding && (at - room).sqrMagnitude <= far)
                {
                    Vector3 local = DryRoom.InverseTransformPoint(at) - DryCentre;
                    dry = Mathf.Abs(local.x) < DryHalf.x && Mathf.Abs(local.y) < DryHalf.y && Mathf.Abs(local.z) < DryHalf.z;
                }
                if (dry || RainRoofs.Covers(at))
                {
                    // Without a size it is not seen in this frame either.
                    drops[i].startSize = 0f;
                    drops[i].remainingLifetime = 0f;
                    changed = true;
                }
            }
            if (changed)
            {
                system.SetParticles(drops, count);
            }
        }
    }
}
