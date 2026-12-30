using UnityEngine;

namespace CityGame.Characters.Animation
{
    public enum Stance : byte
    {
        None = 0,
        HandsUp = 1,
        Cuffed = 2,

        /// <summary>Lying on the ground: hit by a taser or a baton.</summary>
        Down = 3,

        /// <summary>A crate or parcel in both arms.</summary>
        Carry = 4,

        /// <summary>Pointing something forward.</summary>
        Aim = 5,

        /// <summary>In deep water. Follows from the height, it is never sent.</summary>
        Swim = 6,

        /// <summary>Bent under a low roof. Follows from the place, it is never sent.</summary>
        Stoop = 7,

        /// <summary>Sitting with a steering wheel in the hands. Follows from the seat, it is never sent.</summary>
        Helm = 8,

        /// <summary>Sitting with an oar in each hand. Follows from the seat, it is never sent.</summary>
        Row = 9,

        /// <summary>Straight on the back: in a hospital bed, on a stretcher or in somebody's arms.</summary>
        Bed = 10,

        /// <summary>Both arms in front of the face.</summary>
        Block = 11,

        /// <summary>Up a wall, a ladder or a drainpipe. Follows from the movement, it is never sent.</summary>
        Climb = 12,

        /// <summary>A gun for two hands.</summary>
        LongGun = 13
    }

    /// <summary>Hands up, handcuffs, lying down, carrying and aiming.</summary>
    public sealed partial class CharacterAnimator
    {
        private Stance shownStance;
        private float stanceWeight;

        /// <summary>A hurt leg: stiff, and the body leans over the good one while the hurt one carries.</summary>
        private void Limp()
        {
            float carries = Mathf.Max(0f, Mathf.Sin((phase + (Inputs.limp < 0 ? 0f : 0.5f)) * 2f * Mathf.PI));
            float side = Inputs.limp < 0 ? 1f : -1f;
            pose.Add(Inputs.limp < 0 ? Bone.ShinLeft : Bone.ShinRight, 10f, 0f, 0f);
            pose.Add(Bone.Spine, 5f + carries * 5f, 0f, side * -carries * 9f);
            pose.Add(Bone.Head, 0f, 0f, side * carries * 6f);
            pose.hipsOffset += new Vector3(0f, -0.045f * carries, 0f);
        }

        private byte shownBlow;
        private bool knowsBlow;
        private Crime.BlowKind blowNow;
        private float blowPart = 1f;
        private bool blowLeft;

        /// <summary>One punch, stroke, throw or reload: a quick movement of an arm over everything else.</summary>
        private void Blows(float dt)
        {
            if (Inputs.blow != shownBlow || !knowsBlow)
            {
                blowPart = knowsBlow ? 0f : 1f;
                blowNow = Inputs.blowKind;
                blowLeft = !blowLeft || Inputs.holding;
                knowsBlow = true;
                shownBlow = Inputs.blow;
            }
            if (blowPart >= 1f)
            {
                return;
            }
            blowPart = Mathf.Min(1f, blowPart + dt / (blowNow == Crime.BlowKind.Reload ? 1.4f : 0.38f));
            float hit = Mathf.Sin(blowPart * Mathf.PI);
            layer.CopyFrom(pose);
            switch (blowNow)
            {
                case Crime.BlowKind.Punch:
                    layer.Set(blowLeft ? Bone.UpperArmLeft : Bone.UpperArmRight, -88f, 0f, blowLeft ? 14f : -14f);
                    layer.Set(blowLeft ? Bone.ForearmLeft : Bone.ForearmRight, -4f, 0f, 0f);
                    layer.Add(Bone.Spine, 8f, blowLeft ? 18f : -18f, 0f);
                    break;
                case Crime.BlowKind.Reload:
                    layer.Set(Bone.UpperArmLeft, -46f, 0f, 30f);
                    layer.Set(Bone.ForearmLeft, -72f + Mathf.Sin(blowPart * 18f) * 14f, 0f, 20f);
                    layer.Add(Bone.Head, 16f, 0f, 0f);
                    break;
                case Crime.BlowKind.Stab:
                    layer.Set(Bone.UpperArmRight, -70f, 0f, -8f);
                    layer.Set(Bone.ForearmRight, -10f, 0f, 0f);
                    layer.Add(Bone.Spine, 12f, -12f, 0f);
                    break;
                default:
                    // Up over the shoulder first, and then down.
                    layer.Set(Bone.UpperArmRight, Mathf.Lerp(-165f, -45f, Smooth(blowPart)), 0f, 6f);
                    layer.Set(Bone.ForearmRight, Mathf.Lerp(-70f, -6f, Smooth(blowPart)), 0f, 0f);
                    layer.Add(Bone.Spine, Mathf.Lerp(-10f, 16f, blowPart), -10f, 0f);
                    break;
            }
            pose.BlendTowards(layer, Mathf.Clamp01(hit * 1.4f));
        }

        private void Stances(float dt)
        {
            if (Inputs.limp != 0 && !Inputs.seated && speed > 0.3f)
            {
                Limp();
            }
            bool same = Inputs.stance == shownStance;
            stanceWeight = Mathf.MoveTowards(stanceWeight, same && shownStance != Stance.None ? 1f : 0f, dt / 0.25f);
            if (!same && stanceWeight <= 0f)
            {
                shownStance = Inputs.stance;
            }
            if (stanceWeight <= 0f)
            {
                return;
            }
            layer.CopyFrom(pose);
            switch (shownStance)
            {
                case Stance.HandsUp:
                    layer.Set(Bone.UpperArmLeft, -10f, 0f, -150f);
                    layer.Set(Bone.UpperArmRight, -10f, 0f, 150f);
                    layer.Set(Bone.ForearmLeft, 0f, 0f, 20f);
                    layer.Set(Bone.ForearmRight, 0f, 0f, -20f);
                    break;
                case Stance.Cuffed:
                    layer.Set(Bone.UpperArmLeft, 32f, 0f, 8f);
                    layer.Set(Bone.UpperArmRight, 32f, 0f, -8f);
                    layer.Set(Bone.ForearmLeft, -18f, 0f, 38f);
                    layer.Set(Bone.ForearmRight, -18f, 0f, -38f);
                    layer.Add(Bone.Head, 10f, 0f, 0f);
                    break;
                case Stance.Down:
                    layer.Set(Bone.Hips, -88f, 0f, 0f);
                    layer.Set(Bone.Spine, 4f, 0f, 0f);
                    layer.Set(Bone.UpperArmLeft, 0f, 0f, -48f);
                    layer.Set(Bone.UpperArmRight, 0f, 0f, 62f);
                    layer.Set(Bone.ForearmLeft, -20f, 0f, 0f);
                    layer.Set(Bone.ForearmRight, -40f, 0f, 0f);
                    layer.Set(Bone.ThighLeft, 0f, 0f, -8f);
                    layer.Set(Bone.ThighRight, -22f, 0f, 10f);
                    layer.Set(Bone.ShinLeft, 0f, 0f, 0f);
                    layer.Set(Bone.ShinRight, 40f, 0f, 0f);
                    layer.hipsOffset = new Vector3(0f, -0.82f, 0f);
                    break;
                case Stance.Bed:
                    layer.Set(Bone.Hips, -90f, 0f, 0f);
                    layer.Set(Bone.Spine, 0f, 0f, 0f);
                    layer.Set(Bone.Head, 12f, 0f, 0f);
                    layer.Set(Bone.UpperArmLeft, 0f, 0f, -11f);
                    layer.Set(Bone.UpperArmRight, 0f, 0f, 11f);
                    layer.Set(Bone.ForearmLeft, -14f, 0f, 0f);
                    layer.Set(Bone.ForearmRight, -14f, 0f, 0f);
                    layer.Set(Bone.ThighLeft, 0f, 0f, -4f);
                    layer.Set(Bone.ThighRight, 0f, 0f, 4f);
                    layer.Set(Bone.ShinLeft, 0f, 0f, 0f);
                    layer.Set(Bone.ShinRight, 0f, 0f, 0f);
                    layer.hipsOffset = new Vector3(0f, -0.83f, 0f);
                    break;
                case Stance.Carry:
                    layer.Set(Bone.UpperArmLeft, -42f, 0f, 4f);
                    layer.Set(Bone.UpperArmRight, -42f, 0f, -4f);
                    layer.Set(Bone.ForearmLeft, -52f, 0f, 0f);
                    layer.Set(Bone.ForearmRight, -52f, 0f, 0f);
                    layer.Add(Bone.Spine, -4f, 0f, 0f);
                    break;
                case Stance.Swim:
                    // Upright while treading water, flat on the water while going somewhere.
                    float flat = Smooth(speed / 1.5f);
                    float stroke = Mathf.Sin(time * 3.4f);
                    float kick = Mathf.Sin(time * 7.5f) * Mathf.Lerp(16f, 12f, flat);
                    layer.Set(Bone.Hips, Mathf.Lerp(8f, 68f, flat), 0f, 0f);
                    layer.Set(Bone.UpperArmLeft, Mathf.Lerp(-25f, -105f, flat) + stroke * 30f, 0f, -28f - stroke * 26f);
                    layer.Set(Bone.UpperArmRight, Mathf.Lerp(-25f, -105f, flat) + stroke * 30f, 0f, 28f + stroke * 26f);
                    layer.Set(Bone.ForearmLeft, -28f, 0f, 0f);
                    layer.Set(Bone.ForearmRight, -28f, 0f, 0f);
                    layer.Set(Bone.ThighLeft, kick, 0f, -5f);
                    layer.Set(Bone.ThighRight, -kick, 0f, 5f);
                    layer.Set(Bone.ShinLeft, 18f, 0f, 0f);
                    layer.Set(Bone.ShinRight, 18f, 0f, 0f);
                    layer.Add(Bone.Head, -40f * flat, 0f, 0f);
                    layer.hipsOffset = new Vector3(0f, 0.3f * flat, 0f);
                    break;
                case Stance.Stoop:
                    // The legs keep walking; the knees stay bent and a hand holds the wall.
                    layer.Add(Bone.Spine, 34f, 0f, 0f);
                    layer.Add(Bone.Head, -26f, 0f, 0f);
                    layer.Add(Bone.ThighLeft, -30f, 0f, -4f);
                    layer.Add(Bone.ThighRight, -30f, 0f, 4f);
                    layer.Add(Bone.ShinLeft, 48f, 0f, 0f);
                    layer.Add(Bone.ShinRight, 48f, 0f, 0f);
                    layer.Set(Bone.UpperArmRight, -70f, 0f, 38f);
                    layer.hipsOffset += new Vector3(0f, -0.13f, 0f);
                    break;
                case Stance.Helm:
                    layer.Set(Bone.UpperArmLeft, -48f + Inputs.arms * 9f, 0f, 4f);
                    layer.Set(Bone.UpperArmRight, -48f - Inputs.arms * 9f, 0f, -4f);
                    layer.Set(Bone.ForearmLeft, -36f, 0f, 8f);
                    layer.Set(Bone.ForearmRight, -36f, 0f, -8f);
                    break;
                case Stance.Row:
                    // The hands go against the blades: in front of the chest while these are behind.
                    float reach = -Mathf.Cos(Inputs.arms * 2f * Mathf.PI);
                    float lift = Mathf.Sin(Inputs.arms * 2f * Mathf.PI) * 7f;
                    layer.Set(Bone.UpperArmLeft, -34f - reach * 22f - lift, 0f, -8f);
                    layer.Set(Bone.UpperArmRight, -34f - reach * 22f - lift, 0f, 8f);
                    layer.Set(Bone.ForearmLeft, -58f + reach * 26f, 0f, 0f);
                    layer.Set(Bone.ForearmRight, -58f + reach * 26f, 0f, 0f);
                    layer.Add(Bone.Spine, 6f + reach * 11f, 0f, 0f);
                    layer.Add(Bone.Head, -reach * 8f, 0f, 0f);
                    break;
                case Stance.Block:
                    layer.Set(Bone.UpperArmLeft, -72f, 0f, 14f);
                    layer.Set(Bone.UpperArmRight, -72f, 0f, -14f);
                    layer.Set(Bone.ForearmLeft, -92f, 0f, 16f);
                    layer.Set(Bone.ForearmRight, -92f, 0f, -16f);
                    layer.Add(Bone.Spine, 9f, 0f, 0f);
                    layer.Add(Bone.Head, 8f, 0f, 0f);
                    break;
                case Stance.Climb:
                    float pull = Mathf.Sin(time * 6f);
                    layer.Set(Bone.UpperArmLeft, -148f + pull * 22f, 0f, -8f);
                    layer.Set(Bone.UpperArmRight, -148f - pull * 22f, 0f, 8f);
                    layer.Set(Bone.ForearmLeft, -28f - pull * 18f, 0f, 0f);
                    layer.Set(Bone.ForearmRight, -28f + pull * 18f, 0f, 0f);
                    layer.Set(Bone.ThighLeft, -46f - pull * 28f, 0f, -8f);
                    layer.Set(Bone.ThighRight, -46f + pull * 28f, 0f, 8f);
                    layer.Set(Bone.ShinLeft, 74f + pull * 22f, 0f, 0f);
                    layer.Set(Bone.ShinRight, 74f - pull * 22f, 0f, 0f);
                    layer.Add(Bone.Head, -18f, 0f, 0f);
                    break;
                case Stance.LongGun:
                    float up = Mathf.Clamp(lookPitch, -40f, 40f);
                    layer.Set(Bone.UpperArmRight, -52f + up, 0f, -14f);
                    layer.Set(Bone.ForearmRight, -44f, 0f, -10f);
                    layer.Set(Bone.UpperArmLeft, -74f + up, 0f, 26f);
                    layer.Set(Bone.ForearmLeft, -22f, 0f, 24f);
                    break;
                case Stance.Aim:
                    layer.Set(Bone.UpperArmRight, -82f + Mathf.Clamp(lookPitch, -40f, 40f), 0f, -6f);
                    layer.Set(Bone.ForearmRight, -6f, 0f, 0f);
                    break;
            }
            pose.BlendTowards(layer, Smooth(stanceWeight));
        }
    }
}
