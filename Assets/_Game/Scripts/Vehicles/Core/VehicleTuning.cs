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
        private const float WheelShare = 0.02f;
        private const float LoadLoss = 0.1f;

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
        /// <summary>The best torque of the engine, newton metre, how it gives it, and how heavy it is to spin up (kg m²).</summary>
        public float torque;
        public TorqueKind engine;
        public float engineInertia;
        /// <summary>The wheels of one axle, as a weight at the tread (kg).</summary>
        public float wheelMass;
        /// <summary>The most any engine pulls at this level, as a share of the weight on the wheels.</summary>
        public float mostPull;
        public float topSpeed;
        /// <summary>Full braking on a dry road, m/s², and that as a share of what the tyres give sideways.</summary>
        public float brakeDecel;
        public float brakeGrip;
        public float lockSeconds;
        public float lockGrip;
        /// <summary>How far past the tyres' best side force the body may swing before the car tips over.</summary>
        public float tipMargin;
        /// <summary>A hit that moves the car sideways this fast (m/s) turns it over.</summary>
        public float flipSide;
        /// <summary>Resistance against rolling over, per kilogram (m²).</summary>
        public float rollInertia;
        public float grip;
        /// <summary>Slip angles of the best grip, radians.</summary>
        public float peakFront;
        public float peakRear;
        /// <summary>Slip along the wheel of the best grip, as a share of the speed.</summary>
        public float peakLong;
        /// <summary>Side grip that is always left while the wheels spin or lock, as a share.</summary>
        public float leastSide;
        public float slideGrip;
        /// <summary>Grip of each axle compared with the car's own; together they are 1.</summary>
        public float frontBalance;
        public float rearBalance;
        /// <summary>Steering angle the tyres add at the limit, when the front is at its best and the rear still has some left, radians.</summary>
        public float limitSlip;
        /// <summary>Understeer per m/s² of side acceleration on a road with grip 1, radians.</summary>
        public float understeer;
        /// <summary>Downforce per (m/s)², newton.</summary>
        public float downforceK;
        public float weightTransfer;
        public float assist;
        public float wetSensitivity;
        public bool abs;
        public bool tractionControl;
        /// <summary>The driver may switch the two off.</summary>
        public bool aidsSwitch;
        /// <summary>Grip of worn out tyres on a dry and on a wet road.</summary>
        public float wornDry;
        public float wornWet;
        public float handbrakeGrip;
        public float steerMargin;
        public float steerRate;
        public float steerAssist;
        public float maxSteer;
        public float dragK;
        /// <summary>How much more fuel or energy a tuned engine uses, 1 for none.</summary>
        public float thirst = 1f;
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

        public static VehicleTuning From(VehicleConfig config, int modelIndex, int level, CarTuning tuned = default)
        {
            VehicleModelConfig m = config.Model(modelIndex);
            TuningConfig extra = config.tuning;
            tuned = CarTuningRules.Clean(m, tuned);
            float mass = m.mass_kg * (tuned[TuningPart.Interior] == CarTuning.InteriorRace ? 1f - extra.race_interior_weight_percent / 100f : 1f);
            float drag = m.drag_area + CarTuningRules.SpoilerArea(m, extra.spoiler_drag, tuned[TuningPart.Spoiler]) + tuned[TuningPart.Splitter] * extra.splitter_drag
                + tuned[TuningPart.Skirts] * extra.skirts_drag;
            float down = m.downforce_area + CarTuningRules.SpoilerArea(m, extra.spoiler_downforce, tuned[TuningPart.Spoiler]) + tuned[TuningPart.Splitter] * extra.splitter_downforce
                + tuned[TuningPart.Skirts] * extra.skirts_downforce;
            HandlingLevelConfig h = config.Level(level);
            VehicleTuning t = new VehicleTuning();
            t.modelIndex = Mathf.Clamp(modelIndex, 0, config.models.Length - 1);
            t.level = Mathf.Clamp(level, VehicleConfig.MinLevel, VehicleConfig.MaxLevel);
            t.mass = mass;
            t.wheelbase = m.wheelbase;
            t.a = m.wheelbase * (1f - m.FrontWeight);
            t.b = m.wheelbase - t.a;
            if (m.IsTrailer)
            {
                // It stands on its legs and its axles, which are not before and behind the middle alike.
                t.a = TrailerShape.Legs(m.length);
                t.b = -TrailerShape.Axle(m.length);
                t.wheelbase = t.a + t.b;
            }
            t.halfTrack = m.track * 0.5f;
            t.cgHeight = m.cg_height;
            t.wheelRadius = m.wheel_radius;
            t.length = m.length;
            t.width = m.width;
            t.height = m.height;
            // Real cars turn about as if their mass sat at the axles; a solid box would be a quarter lazier and swing on after a turn.
            t.inertia = mass * t.a * t.b * h.inertia;
            t.power = m.power_kw * 1000f * (1f + TuningConfig.Step(extra.engine_power_percent, tuned[TuningPart.Engine]) / 100f);
            t.thirst = 1f + TuningConfig.Step(extra.engine_use_percent, tuned[TuningPart.Engine]) / 100f;
            t.topSpeed = m.top_speed_kmh / 3.6f * (1f + TuningConfig.Step(extra.engine_top_speed_percent, tuned[TuningPart.Engine]) / 100f);
            t.grip = m.grip * h.grip;
            const float from100 = 100f / 3.6f;
            t.brakeDecel = from100 * from100 / (2f * m.stop_from_100_m * h.stop_factor);
            t.brakeGrip = t.brakeDecel / (t.grip * Gravity);
            t.lockSeconds = h.lock_seconds;
            t.lockGrip = h.lock_grip;
            // Low and wide cars tip later, tall ones sooner; 1.44 is an ordinary sedan.
            float shape = Mathf.Clamp(m.track * 0.5f / m.cg_height / 1.44f, 0.95f, 1.16f);
            t.tipMargin = h.tip_margin * shape;
            t.flipSide = h.flip_side_kmh / 3.6f * shape;
            if (m.IsTrailer)
            {
                // Nobody could put it back on its wheels: a trailer always stays on them.
                t.tipMargin = 100f;
                t.flipSide = 1000f;
            }
            t.rollInertia = (m.width * m.width + m.height * m.height) / 12f * 1.2f;
            t.peakFront = h.front_slip * Mathf.Deg2Rad;
            t.peakRear = h.rear_slip * Mathf.Deg2Rad;
            t.slideGrip = h.slide_grip;
            // The axle that carries more gets a little less grip for every kilogram: a heavy nose runs wide, a heavy tail steps out.
            float heavy = Mathf.Pow(m.FrontWeight / (1f - m.FrontWeight), LoadLoss * 0.5f);
            float between = Mathf.Max(1f, h.rear_grip * heavy * heavy);
            t.frontBalance = 1f / Mathf.Sqrt(between);
            t.rearBalance = Mathf.Sqrt(between);
            // Near its top the grip curve is 1 - 1.5 (1 - slip)²: that gives the rear's slip while the front is at the top.
            t.limitSlip = t.peakFront - t.peakRear * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - 1f / between) / 1.5f));
            t.understeer = (t.peakFront / t.frontBalance - t.peakRear / t.rearBalance) / (VehicleSimulator.CurveStart * Gravity);
            t.downforceK = 0.5f * 1.2f * down;
            t.weightTransfer = h.weight_transfer;
            t.assist = h.stability_assist;
            t.wetSensitivity = h.wet_sensitivity;
            // An easy level gives every car the aids; from level 4 a car has what it came with.
            t.abs = h.abs || m.abs;
            t.tractionControl = h.traction_control || m.traction_control;
            t.aidsSwitch = m.aids_switch;
            t.peakLong = h.long_slip;
            t.leastSide = h.side_left;
            t.mostPull = h.most_pull;
            t.wornDry = config.tyres.worn_grip_dry;
            t.wornWet = config.tyres.worn_grip_wet;
            t.handbrakeGrip = h.handbrake_rear_grip;
            t.steerMargin = h.steer_margin * t.peakFront;
            t.steerAssist = h.steer_assist;
            t.steerRate = 1f / h.steer_time;
            t.maxSteer = m.max_steer_deg * Mathf.Deg2Rad;
            t.dragK = 0.5f * 1.2f * Mathf.Max(0.2f, drag);
            t.rolling = 0.012f * mass * Gravity;
            t.frontDrive = m.Drive == DriveKind.Front ? 1f : m.Drive == DriveKind.Rear ? 0f : 0.45f;
            t.electric = m.Energy == EnergyKind.Electric;
            t.gears = m.gears;
            t.idleRpm = t.electric ? 0f : m.idle_rpm;
            t.redlineRpm = m.redline_rpm;
            t.engine = m.Engine;
            t.torque = EngineCurve.Best(t.engine, t.power, t.redlineRpm);
            t.engineInertia = t.torque / (VehicleSimulator.RevUp * t.redlineRpm * (2f * Mathf.PI / 60f));
            t.wheelMass = mass * WheelShare;
            t.shiftTime = Mathf.Lerp(0.12f, 0.3f, (t.level - 1) / 4f);
            t.ratios = new float[t.gears + 1];
            for (int g = 1; g <= t.gears; g++)
            {
                t.ratios[g] = m.gear_ratios[g - 1] * m.final_drive;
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

        /// <summary>
        /// A model without usable ratios gets them from its top speed: the top gear reaches the redline just above it, and the lower gears
        /// follow in even steps.
        /// </summary>
        public static void CheckRatios(VehicleModelConfig m)
        {
            float[] given = m.gear_ratios;
            bool usable = given != null && given.Length == m.gears;
            for (int i = 0; usable && i < given.Length; i++)
            {
                usable = given[i] > 0.1f && given[i] < 30f && (i == 0 || given[i] < given[i - 1]);
            }
            if (usable)
            {
                return;
            }
            float top = m.redline_rpm * (2f * Mathf.PI / 60f) * m.wheel_radius / (m.top_speed_kmh / 3.6f * 1.05f) / m.final_drive;
            float spread = m.gears == 1 ? 1f : Mathf.Lerp(2.6f, 4.2f, (m.gears - 2) / 7f);
            m.gear_ratios = new float[m.gears];
            for (int i = 0; i < m.gears; i++)
            {
                m.gear_ratios[i] = top * Mathf.Pow(spread, m.gears == 1 ? 0f : (m.gears - 1 - i) / (float)(m.gears - 1));
            }
        }

        /// <summary>Grip factor of a surface at a wetness, as this handling level feels it.</summary>
        public float SurfaceGrip(int surface, float wetness)
        {
            surface = Mathf.Clamp(surface, 0, surfaceDry.Length - 1);
            float dry = surfaceDry[surface];
            float wetLoss = (dry - surfaceWet[surface]) * Mathf.Clamp01(wetness) * wetSensitivity;
            return Mathf.Max(0.05f, dry - wetLoss);
        }

        /// <summary>What worn tyres keep of their grip: hardly less until they are half gone, then quickly worse, above all on a wet road.</summary>
        public float TyreGrip(float worn, float wetness)
        {
            float gone = Mathf.Clamp01(worn);
            return 1f - (1f - Mathf.Lerp(wornDry, wornWet, wetness)) * gone * gone;
        }

        /// <summary>Engine speed for a road speed in a gear.</summary>
        public float Rpm(float forwardSpeed, int gear)
        {
            float ratio = gear < 0 ? reverseRatio : ratios[Mathf.Clamp(gear, 1, gears)];
            return Mathf.Abs(forwardSpeed) / wheelRadius * ratio * (60f / (2f * Mathf.PI));
        }
    }
}
