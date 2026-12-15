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
            float walk = Smooth(localSpeed / 1.2f);
            float sprint = Smooth((localSpeed - 4.2f) / 1.8f);
            float leg = CharacterBones.LegLength;
            float stride = leg * Mathf.Lerp(0.5f, 1.05f, Mathf.Clamp01(localSpeed / 4f)) + leg * 0.45f * sprint;

            // Which way the feet go, relative to where the body faces.
            float direction = speed > 0.05f ? Mathf.Atan2(velocity.x, velocity.y) * Mathf.Rad2Deg : 0f;
            bool backwards = Mathf.Abs(direction) > 100f;
            float hipsYaw = backwards ? Mathf.DeltaAngle(180f, direction) : direction;
            hipsYaw = Mathf.Clamp(hipsYaw, -55f, 55f) * walk;
            if (simplified)
            {
                hipsYaw = 0f;
            }

            phase += dt * localSpeed / (2f * stride) * (backwards ? -1f : 1f);
            phase -= Mathf.Floor(phase);

            float swing = Mathf.Min(MaxThighSwing, Mathf.Asin(Mathf.Clamp01(stride / (2f * leg))) * Mathf.Rad2Deg) * walk;
            float kneeMax = Mathf.Lerp(38f, 100f, sprint) * walk;
            float theta = phase * TwoPi;

            LegCycle(Bone.ThighLeft, Bone.ShinLeft, theta, swing, kneeMax);
            LegCycle(Bone.ThighRight, Bone.ShinRight, theta + Mathf.PI, swing, kneeMax);

            // Arms swing against the legs on the same side; elbows bend more when sprinting.
            float armSwing = swing * Mathf.Lerp(0.6f, 1.1f, sprint);
            float elbow = Mathf.Lerp(10f, 85f, sprint) * walk + 8f * (1f - walk);
            float sinL = Mathf.Sin(theta);
            ArmPose(Bone.UpperArmLeft, Bone.ForearmLeft, -1f, armSwing * sinL, elbow + 10f * walk * Mathf.Max(0f, -sinL));
            ArmPose(Bone.UpperArmRight, Bone.ForearmRight, 1f, -armSwing * sinL, elbow + 10f * walk * Mathf.Max(0f, sinL));

            // The body drops a little while both feet are on the ground and leans into a sprint.
            float drop = (1f - Mathf.Cos(swing * Mathf.Deg2Rad * sinL)) * leg * 0.45f + Mathf.Abs(Mathf.Cos(theta)) * 0.012f * walk;
            pose.hipsOffset = new Vector3(0f, -drop - 0.03f * sprint, 0f);
            float lean = Mathf.Lerp(2f, 13f, sprint) * walk * (backwards ? -0.5f : 1f);
            float twist = simplified ? 0f : swing * 0.3f * sinL;
            pose.Set(Bone.Hips, 0f, hipsYaw + twist * 0.5f, 0f);
            pose.Set(Bone.Spine, lean, -hipsYaw - twist, 0f);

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

        private void LegCycle(Bone thigh, Bone shin, float theta, float swing, float kneeMax)
        {
            float s = Mathf.Sin(theta);
            float c = Mathf.Cos(theta);
            // Forward swing while cos > 0 (the foot is in the air): the knee bends most halfway.
            float knee = kneeMax * Mathf.Pow(Mathf.Max(0f, c), 1.5f) + 4f;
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
