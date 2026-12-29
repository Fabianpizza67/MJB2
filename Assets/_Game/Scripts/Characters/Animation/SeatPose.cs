using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// A seated pose made to measure for one body in one seat: how the bones turn and how much the body is squeezed. Made once when
    /// somebody sits down or changes their look, then only blended, so it costs nothing per frame.
    /// </summary>
    public sealed class SeatPose
    {
        /// <summary>From the elbow to the middle of the hand, at the reference size; the right arm (the left one is its mirror).</summary>
        private static readonly Vector3 Hand = new Vector3(0.008f, -0.325f, 0.02f);

        public readonly PoseBuffer pose = new PoseBuffer();

        /// <summary>What the model is scaled with on top of its own size (1 = not squeezed).</summary>
        public Vector3 squeeze = Vector3.one;

        /// <summary>Degrees the upper body leans back.</summary>
        public float recline;

        /// <summary>False when even the tightest pose has the head against the roof (the best one is still used).</summary>
        public bool fits;

        private readonly Vector3[] pivots = new Vector3[CharacterBones.Count];
        private readonly Vector3[] hands = new Vector3[2];
        private readonly Vector3[] elbows = new Vector3[2];
        private bool grips;

        /// <summary>Remembers where the hands are now (on a wheel, a handlebar, the lap): <see cref="Hold"/> keeps them there when the upper body turns.</summary>
        public void Grip(byte bodyType)
        {
            CharacterMeshBuilder.BonePivots(bodyType, pivots);
            for (int side = 0; side < 2; side++)
            {
                HandOf(pose, side, out _, out elbows[side], out hands[side]);
            }
            grips = true;
        }

        /// <summary>
        /// The standard way to sit, with the hands on a wheel. The places of the hands are measured from the feet, in metres and in the direction of the seat.
        /// Returns how far the hands stay away from there, for arms that are too short.
        /// </summary>
        public float AtWheel(byte bodyType, Vector3 size, Vector3 left, Vector3 right)
        {
            squeeze = Vector3.one;
            recline = 0f;
            fits = true;
            pose.Reset();
            CharacterAnimator.Bench(pose, size.y);
            pose.Set(Bone.Spine, 5f, 0f, 0f);
            Grip(bodyType);
            hands[0] = new Vector3(left.x / size.x, left.y / size.y, left.z / size.z);
            hands[1] = new Vector3(right.x / size.x, right.y / size.y, right.z / size.z);
            for (int side = 0; side < 2; side++)
            {
                // Elbows low and a little outwards.
                elbows[side] = new Vector3(side == 0 ? -0.42f : 0.42f, 0.55f, 0.1f);
            }
            Hold(pose, 1f, 1f);
            float miss = Mathf.Max(Slipped(pose, 0), Slipped(pose, 1));
            Grip(bodyType);
            return miss;
        }

        /// <summary>How far a hand of this pose is from where it was with <see cref="Grip"/>, in metres. For tests.</summary>
        public float Slipped(PoseBuffer now, int side)
        {
            HandOf(now, side, out _, out _, out Vector3 hand);
            return Vector3.Distance(hand, hands[side]);
        }

        /// <summary>The shoulder, elbow and hand of a pose, in the space of the model.</summary>
        private void HandOf(PoseBuffer of, int side, out Vector3 shoulder, out Vector3 elbow, out Vector3 hand)
        {
            int upper = (int)(side == 0 ? Bone.UpperArmLeft : Bone.UpperArmRight);
            int fore = (int)(side == 0 ? Bone.ForearmLeft : Bone.ForearmRight);
            Quaternion spine = Spine(of, out Vector3 at);
            shoulder = at + spine * (pivots[upper] - pivots[(int)Bone.Spine]);
            Quaternion turn = spine * of.rotations[upper];
            elbow = shoulder + turn * (pivots[fore] - pivots[upper]);
            hand = elbow + turn * of.rotations[fore] * Rest(side);
        }

        private Quaternion Spine(PoseBuffer of, out Vector3 at)
        {
            Quaternion hips = of.rotations[(int)Bone.Hips];
            at = pivots[(int)Bone.Hips] + of.hipsOffset + hips * (pivots[(int)Bone.Spine] - pivots[(int)Bone.Hips]);
            return hips * of.rotations[(int)Bone.Spine];
        }

        private static Vector3 Rest(int side)
        {
            return side == 0 ? new Vector3(-Hand.x, Hand.y, Hand.z) : Hand;
        }

        /// <summary>Puts the hands back where they hold on, after something turned the upper body. Weights: 0 leaves an arm alone.</summary>
        public void Hold(PoseBuffer into, float left, float right)
        {
            if (!grips)
            {
                return;
            }
            Quaternion spine = Spine(into, out Vector3 at);
            Quaternion back = Quaternion.Inverse(spine);
            for (int side = 0; side < 2; side++)
            {
                float weight = side == 0 ? left : right;
                if (weight <= 0f)
                {
                    continue;
                }
                Bone upper = side == 0 ? Bone.UpperArmLeft : Bone.UpperArmRight;
                Bone fore = side == 0 ? Bone.ForearmLeft : Bone.ForearmRight;
                Vector3 shoulder = at + spine * (pivots[(int)upper] - pivots[(int)Bone.Spine]);
                Vector3 restUpper = pivots[(int)fore] - pivots[(int)upper];
                Vector3 restFore = Rest(side);
                float a = restUpper.magnitude;
                float b = restFore.magnitude;
                Vector3 way = hands[side] - shoulder;
                float distance = Mathf.Clamp(way.magnitude, 0.12f, (a + b) * 0.995f);
                way.Normalize();
                float along = (a * a + distance * distance - b * b) / (2f * distance);
                float off = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                // The elbow stays on the side where it was.
                Vector3 pole = Vector3.ProjectOnPlane(elbows[side] - shoulder, way);
                pole = pole.sqrMagnitude > 1e-6f ? pole.normalized : Vector3.ProjectOnPlane(Vector3.down, way).normalized;
                Vector3 elbow = shoulder + way * along + pole * off;
                Quaternion upperTurn = Quaternion.FromToRotation(restUpper, elbow - shoulder);
                Quaternion foreTurn = Quaternion.FromToRotation(restFore, shoulder + way * distance - elbow);
                into.BlendBone(upper, back * upperTurn, weight);
                into.BlendBone(fore, Quaternion.Inverse(upperTurn) * foreTurn, weight);
            }
        }
    }
}
