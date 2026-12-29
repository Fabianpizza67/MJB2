using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>Jumping and falling, landing, sitting, holding an item, emotes and looking around.</summary>
    public sealed partial class CharacterAnimator
    {
        /// <summary>Height of a seat's top above the floor in the world (every bench has the same).</summary>
        public const float SeatHeight = 0.48f;

        private static readonly Quaternion HoldUpper = Quaternion.Euler(-18f, 0f, 6f);
        private static readonly Quaternion HoldFore = Quaternion.Euler(-72f, 0f, 0f);

        private void Air()
        {
            if (airWeight <= 0f)
            {
                return;
            }
            layer.CopyFrom(pose);
            float start = jumped ? 1f - Smooth(airTime / JumpStartSeconds) : 0f;
            // In the air: one leg a little forward, knees bent, arms slightly out. Falling: arms up and out, legs loose.
            float tuck = Mathf.Lerp(1f, 0.4f, fallWeight);
            layer.Set(Bone.ThighLeft, Mathf.Lerp(-30f, -12f, fallWeight) - 10f * start, 0f, -3f);
            layer.Set(Bone.ShinLeft, Mathf.Lerp(50f, 20f, fallWeight) * tuck + 10f * start, 0f, 0f);
            layer.Set(Bone.ThighRight, Mathf.Lerp(-8f, 6f, fallWeight), 0f, 3f + 4f * fallWeight);
            layer.Set(Bone.ShinRight, Mathf.Lerp(30f, 14f, fallWeight), 0f, 0f);
            float armOut = Mathf.Lerp(22f, 65f, fallWeight);
            layer.Set(Bone.UpperArmLeft, Mathf.Lerp(-25f, -10f, fallWeight) - 25f * start, 0f, -armOut);
            layer.Set(Bone.UpperArmRight, Mathf.Lerp(-25f, -10f, fallWeight) - 25f * start, 0f, armOut);
            layer.Set(Bone.ForearmLeft, -25f, 0f, 0f);
            layer.Set(Bone.ForearmRight, -25f, 0f, 0f);
            layer.Set(Bone.Spine, Mathf.Lerp(4f, -6f, fallWeight), 0f, 0f);
            layer.Set(Bone.Hips, 0f, 0f, 0f);
            layer.hipsOffset = new Vector3(0f, -0.02f, 0f);
            pose.BlendTowards(layer, airWeight);
        }

        /// <summary>A short squash after a jump or fall: knees and back bend, then straighten.</summary>
        private void Landing()
        {
            if (landTimer <= 0f)
            {
                return;
            }
            float t = 1f - landTimer / LandSeconds;
            float curve = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t)) * landStrength;
            pose.Add(Bone.ThighLeft, -38f * curve, 0f, 0f);
            pose.Add(Bone.ThighRight, -38f * curve, 0f, 0f);
            pose.Add(Bone.ShinLeft, 62f * curve, 0f, 0f);
            pose.Add(Bone.ShinRight, 62f * curve, 0f, 0f);
            pose.Add(Bone.Spine, 12f * curve, 0f, 0f);
            pose.Add(Bone.UpperArmLeft, -15f * curve, 0f, 0f);
            pose.Add(Bone.UpperArmRight, -15f * curve, 0f, 0f);
            pose.hipsOffset.y -= 0.13f * curve;
        }

        private void Sitting()
        {
            if (sitWeight <= 0f)
            {
                return;
            }
            if (Inputs.fit != null)
            {
                pose.BlendTowards(Inputs.fit.pose, Smooth(sitWeight));
                return;
            }
            layer.CopyFrom(pose);
            Bench(layer, HeightScale);
            pose.BlendTowards(layer, Smooth(sitWeight));
        }

        /// <summary>Sitting on something of <see cref="SeatHeight"/> with the hands on the lap.</summary>
        public static void Bench(PoseBuffer layer, float heightScale)
        {
            float seatLocal = SeatHeight / Mathf.Max(0.5f, heightScale);
            layer.hipsOffset = new Vector3(0f, seatLocal + 0.085f - 0.95f, -0.02f);
            layer.Set(Bone.Hips, 0f, 0f, 0f);
            layer.Set(Bone.Spine, -5f, 0f, 0f);
            layer.Set(Bone.ThighLeft, -84f, 0f, -4f);
            layer.Set(Bone.ThighRight, -84f, 0f, 4f);
            layer.Set(Bone.ShinLeft, 80f, 0f, 0f);
            layer.Set(Bone.ShinRight, 80f, 0f, 0f);
            layer.Set(Bone.UpperArmLeft, -22f, 0f, -6f);
            layer.Set(Bone.UpperArmRight, -22f, 0f, 6f);
            layer.Set(Bone.ForearmLeft, -52f, 0f, 0f);
            layer.Set(Bone.ForearmRight, -52f, 0f, 0f);
        }

        /// <summary>Something in the right hand: the arm comes up a little, so the item is in front of the body.</summary>
        private void Holding()
        {
            if (holdWeight <= 0f)
            {
                return;
            }
            float w = Smooth(holdWeight);
            pose.BlendBone(Bone.UpperArmRight, HoldUpper, w);
            pose.BlendBone(Bone.ForearmRight, HoldFore, w);
        }

        private void Emote(float dt)
        {
            if (Emotes.IsValid(Inputs.emote) && Inputs.emoteSerial != seenSerial)
            {
                // A new emote. If another one still shows, it first fades out (no jump from one pose to the other).
                seenSerial = Inputs.emoteSerial;
                queuedEmote = Inputs.emote;
            }
            if (queuedEmote != Emotes.None && emoteWeight <= 0f)
            {
                playingEmote = queuedEmote;
                queuedEmote = Emotes.None;
                emoteTime = 0f;
            }
            emoteTime += dt;
            bool active = queuedEmote == Emotes.None && Emotes.IsValid(playingEmote) && Inputs.emote != Emotes.None
                && emoteTime < Emotes.Duration(playingEmote);
            emoteWeight = Mathf.MoveTowards(emoteWeight, active ? 1f : 0f, dt / (active ? 0.18f : 0.25f));
            if (emoteWeight <= 0f)
            {
                return;
            }
            layer.CopyFrom(pose);
            float t = emoteTime;
            switch (playingEmote)
            {
                case Emotes.Wave:
                    layer.Set(Bone.UpperArmRight, -15f, 0f, 145f);
                    layer.Set(Bone.ForearmRight, 0f, 0f, 22f * Mathf.Sin(t * TwoPi * 2.2f) + 15f);
                    break;
                case Emotes.Nod:
                    layer.Add(Bone.Head, 16f * Mathf.Max(0f, Mathf.Sin(t * TwoPi * 1.6f)), 0f, 0f);
                    break;
                case Emotes.ShakeHead:
                    layer.Add(Bone.Head, 0f, 28f * Mathf.Sin(t * TwoPi * 2f), 0f);
                    break;
                case Emotes.Shrug:
                    layer.Set(Bone.UpperArmLeft, -12f, 0f, -24f);
                    layer.Set(Bone.UpperArmRight, -12f, 0f, 24f);
                    layer.Set(Bone.ForearmLeft, -78f, -25f, 0f);
                    layer.Set(Bone.ForearmRight, -78f, 25f, 0f);
                    layer.Add(Bone.Head, 0f, 0f, 9f);
                    layer.hipsOffset.y += 0.015f;
                    break;
                case Emotes.Point:
                    layer.Set(Bone.UpperArmRight, -86f + Mathf.Clamp(lookPitch, -40f, 40f), -8f, 4f);
                    layer.Set(Bone.ForearmRight, -4f, 0f, 0f);
                    break;
                case Emotes.ThumbsUp:
                    layer.Set(Bone.UpperArmRight, -38f, 0f, 10f);
                    layer.Set(Bone.ForearmRight, -88f, 0f, 0f);
                    layer.Add(Bone.Head, 6f * Mathf.Sin(t * TwoPi * 1.2f), 0f, 0f);
                    break;
            }
            pose.BlendTowards(layer, Smooth(emoteWeight));
        }

        /// <summary>Head and upper body turn towards where the player looks, within natural limits (also when seated).</summary>
        private void LookAround(bool simplified)
        {
            float yaw = Mathf.DeltaAngle(BodyYaw, lookYaw);
            bool steers = Inputs.stance == Stance.Helm || Inputs.stance == Stance.Row;
            float spineLimit = !Inputs.seated ? Look.SpineYawLimit : Inputs.fit != null ? Look.SeatSpineYaw : steers ? Look.BoatSpineYaw : Look.SpineYawLimit;
            float limit = spineLimit + Look.HeadYawLimit;
            yaw = Mathf.Clamp(yaw, -limit, limit);
            float spineYaw = simplified ? 0f : Mathf.Clamp(yaw * 0.35f, -spineLimit, spineLimit);
            float headYaw = Mathf.Clamp(yaw - spineYaw, -Look.HeadYawLimit, Look.HeadYawLimit);
            float pitch = Mathf.Clamp(lookPitch, -Look.MaxPitch, Look.MaxPitch);
            float spinePitch = simplified ? 0f : Mathf.Clamp(pitch * 0.2f, -8f, 12f);
            float headPitch = Mathf.Clamp(pitch - spinePitch, Look.HeadPitchUp, Look.HeadPitchDown);
            pose.Add(Bone.Spine, spinePitch, spineYaw, 0f);
            pose.rotations[(int)Bone.Head] = pose.rotations[(int)Bone.Head] * Quaternion.Euler(headPitch, headYaw, 0f);
            HeadYaw = spineYaw + headYaw;
            HeadPitch = spinePitch + headPitch;
        }

        /// <summary>The upper body turned a little with the head: the hands stay on the wheel, the handlebar or the lap.</summary>
        private void HoldOn(bool simplified)
        {
            if (simplified || Inputs.fit == null || sitWeight <= 0f)
            {
                return;
            }
            float free = Smooth(sitWeight) * (1f - Smooth(emoteWeight)) * (1f - stanceWeight);
            Inputs.fit.Hold(pose, free, free * (1f - Smooth(holdWeight)));
        }

        /// <summary>How far the head is turned from the body (degrees), after the limits. For tests.</summary>
        public float HeadYaw { get; private set; }

        public float HeadPitch { get; private set; }
    }
}
