using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>The state an animator is in, mostly for tests and debugging: poses are always blended, never switched.</summary>
    public enum AnimState
    {
        Idle,
        Walk,
        Sprint,
        JumpStart,
        InAir,
        Fall,
        Land,
        Turn,
        Sit
    }

    /// <summary>
    /// Procedural animation of one character: turns <see cref="AnimInputs"/> into a <see cref="PoseBuffer"/>. All states and
    /// parameters live here; layers are blended with smoothed weights so nothing pops. No allocations after construction.
    /// This file: state, weights and the order of the layers. Locomotion and the other poses are in the partial files.
    /// </summary>
    public sealed partial class CharacterAnimator
    {
        // Thresholds and timings (seconds, metres per second, degrees).
        public const float MovingSpeed = 0.3f;
        public const float SprintSpeed = 5.2f;
        public const float AirborneAfter = 0.12f;
        public const float JumpStartSeconds = 0.18f;
        public const float LandAfterAir = 0.3f;
        public const float LandSeconds = 0.26f;
        private const float VelocitySmoothing = 0.08f;
        private const float BodyFollowSeconds = 0.12f;
        private const float TurnSpeed = 260f;
        private const float TurnDoneAngle = 4f;
        private const float LookSmoothing = 0.06f;
        /// <summary>In a vehicle the look of others comes a few times per second: a little softer.</summary>
        private const float SeatLookSmoothing = 0.11f;
        private const float MaxLookSpeed = 720f;

        private readonly PoseBuffer pose = new PoseBuffer();
        private readonly PoseBuffer layer = new PoseBuffer();
        private readonly List<IPoseLayer> extraLayers = new List<IPoseLayer>(2);

        private Vector2 velocity;
        private float speed;
        private float phase;
        private float time;
        private float airTime;
        private float groundTime;
        private bool jumped;
        private float landTimer;
        private float landStrength;
        private float airWeight;
        private float fallWeight;
        private float sitWeight;
        private float holdWeight;
        private float turnWeight;
        private float turnPhase;
        private bool turning;
        private bool hasYaw;
        private byte playingEmote;
        private byte seenSerial;
        private float emoteTime;
        private float emoteWeight;
        private byte queuedEmote;
        private float lookYaw;
        private float lookPitch;
        private float walkWeight;
        private float sprintWeight;
        private float hipsYaw;
        private bool wasCarried;
        private float lastCarry;
        private bool wasSeated;
        private float lastSeatYaw;

        public CharacterAnimator(float heightScale)
        {
            HeightScale = heightScale;
        }

        /// <summary>The model's height factor (1 = 1.75 m). Taller people take longer, slower steps.</summary>
        public float HeightScale { get; set; }

        public AnimInputs Inputs;

        public PoseBuffer Pose => pose;

        public AnimState State { get; private set; }

        /// <summary>World yaw the body faces. Lags behind the look when standing still, so the head turns first.</summary>
        public float BodyYaw { get; private set; }

        /// <summary>0 standing, 1 seated: how far the body has moved onto the seat.</summary>
        public float SitWeight => sitWeight;

        public float Speed => speed;

        public float GaitPhase => phase;

        public byte PlayingEmote => emoteWeight > 0.001f ? playingEmote : Emotes.None;

        public void AddLayer(IPoseLayer extra)
        {
            if (!extraLayers.Contains(extra))
            {
                extraLayers.Add(extra);
            }
        }

        public void RemoveLayer(IPoseLayer extra)
        {
            extraLayers.Remove(extra);
        }

        /// <summary>Starts from the current inputs without blending (a character that just appeared).</summary>
        public void Snap()
        {
            BodyYaw = Inputs.seated ? Inputs.seatYaw : Inputs.lookYaw;
            lookYaw = Inputs.lookYaw;
            lookPitch = Inputs.lookPitch;
            hasYaw = true;
            wasSeated = Inputs.seated;
            lastSeatYaw = Inputs.seatYaw;
            velocity = Inputs.velocity;
            speed = velocity.magnitude;
            sitWeight = Inputs.seated ? 1f : 0f;
            holdWeight = Inputs.holding ? 1f : 0f;
            airWeight = 0f;
            // An emote that is still playing starts from the beginning (the server ends it on time anyway).
            seenSerial = Inputs.emoteSerial;
            playingEmote = Inputs.emote;
            queuedEmote = Emotes.None;
            emoteTime = 0f;
            emoteWeight = 0f;
            float localSpeed = speed / Mathf.Max(0.5f, HeightScale);
            walkWeight = Smooth(localSpeed / 1.2f);
            sprintWeight = Smooth((localSpeed - 4.2f) / 1.8f);
            hipsYaw = 0f;
            turning = false;
        }

        /// <summary>Advances by <paramref name="deltaTime"/> and writes the pose. Simplified skips the small details (far away).</summary>
        public void Update(float deltaTime, bool simplified)
        {
            float dt = Mathf.Clamp(deltaTime, 0f, 0.25f);
            time += dt;
            if (!hasYaw)
            {
                Snap();
            }
            if (Inputs.carried && wasCarried)
            {
                float carried = Mathf.DeltaAngle(lastCarry, Inputs.carryYaw);
                BodyYaw += carried;
                lookYaw += carried;
            }
            if (Inputs.seated && wasSeated)
            {
                // The seat turns with its vehicle: the head comes along at once, instead of staying behind in every bend.
                float turned = Mathf.DeltaAngle(lastSeatYaw, Inputs.seatYaw);
                BodyYaw += turned;
                lookYaw += turned;
            }
            wasSeated = Inputs.seated;
            lastSeatYaw = Inputs.seatYaw;
            wasCarried = Inputs.carried;
            lastCarry = Inputs.carryYaw;
            float follow = 1f - Mathf.Exp(-dt / VelocitySmoothing);
            velocity = Vector2.Lerp(velocity, Inputs.velocity, follow);
            speed = velocity.magnitude;
            // The look is smoothed a little: a flick of the mouse turns the head fast, but never in a single frame.
            float lookFollow = 1f - Mathf.Exp(-dt / (Inputs.seated ? SeatLookSmoothing : LookSmoothing));
            float yawStep = Mathf.DeltaAngle(lookYaw, Inputs.lookYaw) * lookFollow;
            lookYaw += Mathf.Clamp(yawStep, -MaxLookSpeed * dt, MaxLookSpeed * dt);
            float pitchStep = (Inputs.lookPitch - lookPitch) * lookFollow;
            lookPitch += Mathf.Clamp(pitchStep, -MaxLookSpeed * dt, MaxLookSpeed * dt);
            TrackGround(dt);
            UpdateBodyYaw(dt);
            UpdateWeights(dt);
            State = ChooseState();

            pose.Reset();
            Locomotion(dt, simplified);
            Air();
            Landing();
            Sitting();
            Holding();
            Emote(dt);
            Stances(dt);
            Blows(dt);
            for (int i = 0; i < extraLayers.Count; i++)
            {
                IPoseLayer extra = extraLayers[i];
                float weight = Mathf.Clamp01(extra.Weight);
                if (weight > 0f)
                {
                    layer.CopyFrom(pose);
                    extra.Write(layer, Inputs, time);
                    pose.BlendTowards(layer, weight);
                }
            }
            LookAround(simplified);
            HoldOn(simplified);
        }

        private void TrackGround(float dt)
        {
            if (Inputs.grounded)
            {
                if (airTime >= LandAfterAir)
                {
                    landTimer = LandSeconds;
                    landStrength = Mathf.Clamp01(0.35f + airTime * 0.6f);
                }
                airTime = 0f;
                jumped = false;
                groundTime += dt;
            }
            else
            {
                if (airTime == 0f && Inputs.verticalVelocity > AnimPack.RisingSpeed)
                {
                    jumped = true;
                }
                airTime += dt;
                groundTime = 0f;
            }
            landTimer = Mathf.Max(0f, landTimer - dt);
        }

        /// <summary>Off the ground for real: jumping, or longer than a step down a kerb.</summary>
        private bool Airborne => !Inputs.grounded && (jumped || airTime >= AirborneAfter);

        private void UpdateBodyYaw(float dt)
        {
            if (Inputs.seated)
            {
                BodyYaw = Mathf.MoveTowardsAngle(BodyYaw, Inputs.seatYaw, 720f * dt);
                turning = false;
                return;
            }
            float delta = Mathf.DeltaAngle(BodyYaw, lookYaw);
            if (speed > MovingSpeed || Airborne)
            {
                // Moving: the body faces the look; the hips turn towards the walking direction instead (Locomotion).
                BodyYaw += delta * (1f - Mathf.Exp(-dt / BodyFollowSeconds));
                turning = false;
                return;
            }
            if (Mathf.Abs(delta) > Look.TurnBodyAt)
            {
                turning = true;
            }
            if (turning)
            {
                BodyYaw = Mathf.MoveTowardsAngle(BodyYaw, lookYaw, TurnSpeed * dt);
                turning = Mathf.Abs(Mathf.DeltaAngle(BodyYaw, lookYaw)) > TurnDoneAngle;
            }
        }

        private void UpdateWeights(float dt)
        {
            airWeight = Mathf.MoveTowards(airWeight, Airborne && !Inputs.seated ? 1f : 0f, dt * (Airborne ? 9f : 7f));
            fallWeight = Mathf.MoveTowards(fallWeight, Inputs.verticalVelocity < AnimPack.FallingSpeed ? 1f : 0f, dt * 3f);
            sitWeight = Mathf.MoveTowards(sitWeight, Inputs.seated ? 1f : 0f, dt / 0.35f);
            holdWeight = Mathf.MoveTowards(holdWeight, Inputs.holding ? 1f : 0f, dt / 0.25f);
            turnWeight = Mathf.MoveTowards(turnWeight, turning ? 1f : 0f, dt / 0.15f);
            // Gait weights change at a limited rate, so starting, stopping and sprinting never snap the limbs.
            float localSpeed = speed / Mathf.Max(0.5f, HeightScale);
            walkWeight = Mathf.MoveTowards(walkWeight, Smooth(localSpeed / 1.2f), dt * 5f);
            sprintWeight = Mathf.MoveTowards(sprintWeight, Smooth((localSpeed - 4.2f) / 1.8f), dt * 3f);
        }

        private AnimState ChooseState()
        {
            if (Inputs.seated)
            {
                return AnimState.Sit;
            }
            if (Airborne)
            {
                if (jumped && airTime < JumpStartSeconds)
                {
                    return AnimState.JumpStart;
                }
                return Inputs.verticalVelocity < AnimPack.FallingSpeed ? AnimState.Fall : AnimState.InAir;
            }
            if (landTimer > 0f)
            {
                return AnimState.Land;
            }
            if (speed > MovingSpeed)
            {
                return speed > SprintSpeed || (Inputs.sprint && speed > 3.5f) ? AnimState.Sprint : AnimState.Walk;
            }
            return turning ? AnimState.Turn : AnimState.Idle;
        }

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }
}
