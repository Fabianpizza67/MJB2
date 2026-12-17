using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The numbers the simulation runs on, worked out once from a model and a handling level (vehicles.config.json). The car's
    /// origin is on the ground, halfway between the axles; +Z is the nose.
    /// </summary>
    public sealed class VehicleTuning
    {
        public const float Gravity = 9.81f;
        public const float ReverseTopSpeed = 30f / 3.6f;
        public const float Clearance = 0.2f;

        public int modelIndex;
        public int level;
        public float mass;
        public float inertia;
        /// <summary>Centre of mass to front axle and to rear axle, metres.</summary>
        public float a;
        public float b;
        public float wheelbase;
        public float halfTrack;
        public float cgHeight;
        public float wheelRadius;
        public float length;
        public float width;
        public float height;
        public float power;
        public float topSpeed;
        public float brakeForce;
        public float grip;
        public float cornering;
        public float weightTransfer;
        public float assist;
        public float wetSensitivity;
        public bool abs;
        public bool tractionControl;
        public float handbrakeGrip;
        public float steerAt100;
        public float steerRate;
        public float maxSteer;
        public float dragK;
        public float rolling;
        /// <summary>Share of the driving force on the front axle.</summary>
        public float frontDrive;
        public int gears;
        public bool electric;
        public float idleRpm;
        public float redlineRpm;
        /// <summary>Overall ratio (gearbox times final drive) per forward gear, index 1..gears.</summary>
        public float[] ratios;
        public float reverseRatio;
        public float shiftTime;
        public float[] surfaceDry;
        public float[] surfaceWet;

        /// <summary>Half sizes and centre height of the collision box.</summary>
        public Vector3 BoxHalf => new Vector3(width * 0.5f - 0.02f, (height - Clearance) * 0.5f, length * 0.5f - 0.02f);
        public float BoxCentreY => Clearance + (height - Clearance) * 0.5f;

        public static VehicleTuning From(VehicleConfig config, int modelIndex, int level)
        {
            VehicleModelConfig m = config.Model(modelIndex);
            HandlingLevelConfig h = config.Level(level);
            VehicleTuning t = new VehicleTuning();
            t.modelIndex = Mathf.Clamp(modelIndex, 0, config.models.Length - 1);
            t.level = Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            t.mass = m.mass_kg;
            t.wheelbase = m.wheelbase;
            // A little more weight on the front, like most cars.
            t.a = m.wheelbase * 0.47f;
            t.b = m.wheelbase - t.a;
            t.halfTrack = m.track * 0.5f;
            t.cgHeight = m.cg_height;
            t.wheelRadius = m.wheel_radius;
            t.length = m.length;
            t.width = m.width;
            t.height = m.height;
            t.inertia = m.mass_kg * (m.length * m.length + m.width * m.width) / 12f * 1.1f * h.inertia;
            t.power = m.power_kw * 1000f;
            t.topSpeed = m.top_speed_kmh / 3.6f;
            t.brakeForce = m.brake_g * h.brake * m.mass_kg * Gravity;
            t.grip = m.grip * h.grip;
            t.cornering = h.cornering;
            t.weightTransfer = h.weight_transfer;
            t.assist = h.stability_assist;
            t.wetSensitivity = h.wet_sensitivity;
            t.abs = h.abs;
            t.tractionControl = h.traction_control;
            t.handbrakeGrip = h.handbrake_rear_grip;
            t.steerAt100 = h.steer_at_100;
            t.steerRate = 1f / h.steer_time;
            t.maxSteer = m.max_steer_deg * Mathf.Deg2Rad;
            t.dragK = 0.5f * 1.2f * m.drag_area;
            t.rolling = 0.012f * m.mass_kg * Gravity;
            t.frontDrive = m.Drive == DriveKind.Front ? 1f : m.Drive == DriveKind.Rear ? 0f : 0.45f;
            t.electric = m.Energy == EnergyKind.Electric;
            t.gears = t.electric ? 1 : Mathf.Max(1, m.gears);
            t.idleRpm = t.electric ? 0f : 800f;
            t.redlineRpm = t.electric ? 12000f : m.Tier == VehicleTier.Super ? 8500f : 6500f;
            t.shiftTime = Mathf.Lerp(0.12f, 0.3f, (t.level - 1) / 4f);
            t.ratios = new float[t.gears + 1];
            // The top gear reaches the redline just above the top speed; lower gears follow a geometric spread.
            float top = t.redlineRpm * (2f * Mathf.PI / 60f) * t.wheelRadius / (t.topSpeed * 1.05f);
            float spread = t.gears == 1 ? 1f : Mathf.Lerp(2.6f, 4.2f, (t.gears - 2) / 7f);
            for (int g = 1; g <= t.gears; g++)
            {
                float f = t.gears == 1 ? 0f : (t.gears - g) / (float)(t.gears - 1);
                t.ratios[g] = top * Mathf.Pow(spread, f);
            }
            t.reverseRatio = t.ratios[1];
            t.surfaceDry = new float[config.surfaces.Length];
            t.surfaceWet = new float[config.surfaces.Length];
            for (int i = 0; i < config.surfaces.Length; i++)
            {
                t.surfaceDry[i] = config.surfaces[i].dry;
                t.surfaceWet[i] = config.surfaces[i].wet;
            }
            return t;
        }

        /// <summary>Grip factor of a surface at a wetness, as this handling level feels it.</summary>
        public float SurfaceGrip(int surface, float wetness)
        {
            surface = Mathf.Clamp(surface, 0, surfaceDry.Length - 1);
            float dry = surfaceDry[surface];
            float wetLoss = (dry - surfaceWet[surface]) * Mathf.Clamp01(wetness) * wetSensitivity;
            return Mathf.Max(0.05f, dry - wetLoss);
        }

        /// <summary>Engine speed for a road speed in a gear.</summary>
        public float Rpm(float forwardSpeed, int gear)
        {
            float ratio = gear < 0 ? reverseRatio : ratios[Mathf.Clamp(gear, 1, gears)];
            return Mathf.Abs(forwardSpeed) / wheelRadius * ratio * (60f / (2f * Mathf.PI));
        }
    }
}
