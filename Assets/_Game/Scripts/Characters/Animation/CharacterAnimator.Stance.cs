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
        Bed = 10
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
                case Stance.Aim:
                    layer.Set(Bone.UpperArmRight, -82f + Mathf.Clamp(lookPitch, -40f, 40f), 0f, -6f);
                    layer.Set(Bone.ForearmRight, -6f, 0f, 0f);
                    break;
            }
            pose.BlendTowards(layer, Smooth(stanceWeight));
        }
    }
}
