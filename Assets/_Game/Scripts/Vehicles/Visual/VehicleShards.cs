using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>The pieces of a window that breaks: they fall out of the frame and lie on the road for a few seconds.</summary>
    public static class VehicleShards
    {
        private static Mesh piece;

        /// <summary>One window of this car breaks now; the corners are places in the car.</summary>
        public static void Burst(Transform car, Vector3[] corners, int first, Vector3 velocity, Material material)
        {
            Vector3 centre = (corners[first] + corners[first + 1] + corners[first + 2] + corners[first + 3]) * 0.25f;
            Vector3 across = (corners[first + 3] + corners[first + 2] - corners[first] - corners[first + 1]) * 0.5f;
            Vector3 up = (corners[first + 1] + corners[first + 2] - corners[first] - corners[first + 3]) * 0.5f;
            if (material == null || across.sqrMagnitude < 0.01f)
            {
                return;
            }
            GameObject go = new GameObject("Shards");
            go.transform.SetPositionAndRotation(car.TransformPoint(centre), car.rotation * Quaternion.LookRotation(Vector3.Cross(up, across), up));
            ParticleSystem ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            int number = QualityTier.Current == GraphicsPreset.Low ? 24 : 70;
            ParticleSystem.MainModule main = ps.main;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.9f);
            main.startSize3D = false;
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.042f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = number;
            main.gravityModifier = 1f;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ParticleSystem.EmissionModule emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)number) });
            ParticleSystem.ShapeModule shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(across.magnitude, up.magnitude, 0.02f);
            ParticleSystem.VelocityOverLifetimeModule along = ps.velocityOverLifetime;
            along.enabled = velocity.sqrMagnitude > 1f;
            along.space = ParticleSystemSimulationSpace.World;
            // They keep the speed of the car for a moment only.
            along.x = new ParticleSystem.MinMaxCurve(velocity.x * 0.6f, AnimationCurve.EaseInOut(0f, 1f, 0.15f, 0f));
            along.y = new ParticleSystem.MinMaxCurve(0f, AnimationCurve.Constant(0f, 1f, 0f));
            along.z = new ParticleSystem.MinMaxCurve(velocity.z * 0.6f, AnimationCurve.EaseInOut(0f, 1f, 0.15f, 0f));
            GameObject road = new GameObject("Road");
            road.transform.SetParent(go.transform, false);
            road.transform.SetPositionAndRotation(car.position + Vector3.up * 0.012f, Quaternion.identity);
            ParticleSystem.CollisionModule falls = ps.collision;
            falls.enabled = true;
            falls.type = ParticleSystemCollisionType.Planes;
            falls.AddPlane(road.transform);
            falls.bounce = 0.18f;
            falls.dampen = 0.55f;
            falls.radiusScale = 0.2f;
            ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Piece;
            r.enableGPUInstancing = false;
            r.sharedMaterial = material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        private static Mesh Piece
        {
            get
            {
                if (piece == null)
                {
                    CarMeshBuilder b = new CarMeshBuilder();
                    Color32 glass = new Color32(196, 214, 212, 235);
                    b.Triangle(new Vector3(-0.5f, -0.4f, 0f), new Vector3(0.1f, 0.6f, 0f), new Vector3(0.5f, -0.2f, 0f), glass);
                    b.Triangle(new Vector3(0.5f, -0.2f, 0f), new Vector3(0.1f, 0.6f, 0f), new Vector3(-0.5f, -0.4f, 0f), glass);
                    piece = b.ToMesh("Shard");
                }
                return piece;
            }
        }
    }
}
