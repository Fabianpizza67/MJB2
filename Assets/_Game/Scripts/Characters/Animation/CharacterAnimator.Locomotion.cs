using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// Standing, walking, sprinting and turning on the spot. One gait cycle drives both legs; its speed follows the walking
    /// speed and the stride length, so a planted foot moves back about as fast as the body moves forward (little sliding).
    /// Walking sideways turns the hips towards the walking direction, walking backwards runs the cycle backwards.
    /// </summary>
    public sealed partial class CharacterAnimator
    {
        private const float TwoPi = Mathf.PI * 2f;
        private const float MaxThighSwing = 50f;

        private void Locomotion(float dt, bool simplified)
        {
            // Everything in the model's own size: a tall model is scaled up, so its strides are longer in the world.
            float localSpeed = speed / Mathf.Max(0.5f, HeightScale);
            float walk = walkWeight;
            float sprint = sprintWeight;
            float leg = CharacterBones.LegLength;
            float stride = leg * Mathf.Lerp(0.5f, 1.05f, Mathf.Clamp01(localSpeed / 4f)) + leg * 0.45f * sprint;

            // Which way the feet go, relative to where the body faces.
            float direction = speed > 0.05f ? Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg : 0f;
            bool backwards = Mathf.Abs(direction) > 100f;
            float hipsTarget = backwards ? Mathf.DeltaAngle(180f, direction) : direction;
            hipsTarget = simplified ? 0f : Mathf.Clamp(hipsTarget, -55f, 55f) * walk;
            hipsYaw = Mathf.MoveTowards(hipsYaw, hipsTarget, 300f * dt);

            phase += dt * localSpeed / (2f * stride) * (backwards ? -1f : 1f);
            phase -= Mathf.Floor(phase);

            float swing = Mathf.Min(MaxThighSwing, Mathf.Asin(Mathf.Clamp01(stride / (2f * leg))) * Mathf.Rad2Deg) * walk;
            float kneeMax = Mathf.Lerp(38f, 100f, sprint) * walk;
            float theta = phase * TwoPi;

            LegCycle(Bone.ThighLeft, Bone.ShinLeft, theta, swing, kneeMax);
            LegCycle(Bone.ThighRight, Bone.ShinRight, theta + Mathf.PI, swing, kneeMax);

            // Arms swing against the legs on the same side; elbows bend more when sprinting.
            float armSwing = swing * Mathf.Lerp(0.6f, 1.1f, sprint) * Mathf.Lerp(Manner(0), 1f, sprint);
            float elbow = Mathf.Lerp(10f, 85f, sprint) * walk + 8f * (1f - walk);
            float sinL = Mathf.Sin(theta);
            // The arms come a moment after the legs, and the forearms after the arms, as they do when they hang loose.
            float armL = Mathf.Sin(theta - 0.22f);
            float foreL = Mathf.Sin(theta - 0.75f);
            ArmPose(Bone.UpperArmLeft, Bone.ForearmLeft, -1f, armSwing * armL, elbow + 16f * walk * (0.5f - 0.5f * foreL));
            ArmPose(Bone.UpperArmRight, Bone.ForearmRight, 1f, -armSwing * armL, elbow + 16f * walk * (0.5f + 0.5f * foreL));

            // The body drops a little while both feet are on the ground and leans into a sprint.
            float drop = (1f - Mathf.Cos(swing * Mathf.Deg2Rad * sinL)) * leg * 0.45f + Mathf.Abs(Mathf.Cos(theta)) * 0.012f * walk;
            pose.hipsOffset = new Vector3(0f, -drop - 0.03f * sprint, 0f);
            float lean = Mathf.Lerp(2f, 13f, sprint) * walk * (backwards ? -0.5f : 1f);
            float twist = simplified ? 0f : swing * 0.3f * sinL;
            // The hip above the foot in the air sinks a little, the weight goes over the other one, and the shoulders and the head stay level.
            float weightOn = simplified ? 0f : Mathf.Cos(theta) * walk * (1f - 0.6f * sprint) * Manner(1);
            float roll = weightOn * 2.6f;
            pose.hipsOffset.x += weightOn * 0.013f;
            pose.Set(Bone.Hips, 0f, hipsYaw + twist * 0.5f, roll);
            pose.Set(Bone.Spine, lean, -hipsYaw - twist, -roll * 1.35f);
            pose.Add(Bone.ThighLeft, 0f, 0f, -roll * 0.9f);
            pose.Add(Bone.ThighRight, 0f, 0f, -roll * 0.9f);

            if (!simplified)
            {
                // Breathing and a slow sway while standing.
                float still = 1f - walk;
                pose.Add(Bone.Spine, Mathf.Sin(time * TwoPi * 0.22f) * 1.3f * still, 0f, 0f);
                pose.hipsOffset.x += Mathf.Sin(time * TwoPi * 0.13f) * 0.006f * still;
                pose.Add(Bone.Hips, 0f, 0f, Mathf.Sin(time * TwoPi * 0.13f) * 0.8f * still);
            }
            TurnOnTheSpot(dt);
        }

        /// <summary>Everybody walks a little differently, always in the same way: 0.75 to 1.25.</summary>
        private float Manner(int what)
        {
            float own = HeightScale * (37.7f + what * 17.3f);
            return 0.75f + 0.5f * (own - Mathf.Floor(own));
        }

        private void LegCycle(Bone thigh, Bone shin, float theta, float swing, float kneeMax)
        {
            float s = Mathf.Sin(theta);
            float c = Mathf.Cos(theta);
            // Forward swing while cos > 0 (the foot is in the air): the knee bends most halfway.
            float lift = Mathf.Max(0f, c);
            // A straight leg reaches forward, gives a little when the weight comes on it, and stretches again.
            float give = Mathf.Max(0f, s) * Mathf.Max(0f, -c);
            float knee = kneeMax * lift * Mathf.Sqrt(lift) + kneeMax * 0.42f * give + 3f;
            pose.Set(thigh, -swing * s - knee * 0.25f, 0f, 0f);
            pose.Set(shin, knee, 0f, 0f);
        }

        /// <summary>Pitch: negative = forward. Side: -1 left, +1 right; arms hang slightly away from the body.</summary>
        private void ArmPose(Bone upper, Bone fore, float side, float pitch, float elbow)
        {
            pose.Set(upper, pitch, 0f, side * 4f);
            pose.Set(fore, -elbow, 0f, 0f);
        }

        /// <summary>Small steps while the body catches up with the head.</summary>
        private void TurnOnTheSpot(float dt)
        {
            if (turnWeight <= 0f)
            {
                return;
            }
            turnPhase += dt * 2.4f;
            turnPhase -= Mathf.Floor(turnPhase);
            float theta = turnPhase * TwoPi;
            float left = Mathf.Max(0f, Mathf.Sin(theta)) * turnWeight;
            float right = Mathf.Max(0f, -Mathf.Sin(theta)) * turnWeight;
            pose.Add(Bone.ThighLeft, -16f * left, 0f, 0f);
            pose.Add(Bone.ShinLeft, 30f * left, 0f, 0f);
            pose.Add(Bone.ThighRight, -16f * right, 0f, 0f);
            pose.Add(Bone.ShinRight, 30f * right, 0f, 0f);
            pose.hipsOffset.y -= 0.01f * (left + right);
        }
    }
}
