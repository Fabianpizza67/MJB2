using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// One pose: a rotation per bone, relative to its parent bone (see <see cref="Bone"/>), and how far the hips are moved away from
    /// their rest place. Layers write into it and are blended with weights. Allocated once per character.
    /// </summary>
    public sealed class PoseBuffer
    {
        public readonly Quaternion[] rotations = new Quaternion[CharacterBones.Count];
        public Vector3 hipsOffset;

        public PoseBuffer()
        {
            Reset();
        }

        public void Reset()
        {
            for (int i = 0; i < rotations.Length; i++)
            {
                rotations[i] = Quaternion.identity;
            }
            hipsOffset = Vector3.zero;
        }

        public void CopyFrom(PoseBuffer other)
        {
            System.Array.Copy(other.rotations, rotations, rotations.Length);
            hipsOffset = other.hipsOffset;
        }

        /// <summary>Moves this pose towards <paramref name="other"/> by weight (0 = unchanged, 1 = the other pose).</summary>
        public void BlendTowards(PoseBuffer other, float weight)
        {
            if (weight <= 0f)
            {
                return;
            }
            if (weight >= 1f)
            {
                CopyFrom(other);
                return;
            }
            for (int i = 0; i < rotations.Length; i++)
            {
                rotations[i] = Quaternion.Slerp(rotations[i], other.rotations[i], weight);
            }
            hipsOffset = Vector3.LerpUnclamped(hipsOffset, other.hipsOffset, weight);
        }

        /// <summary>Sets a bone from angles in degrees (pitch about X, yaw about Y, roll about Z).</summary>
        public void Set(Bone bone, float pitch, float yaw, float roll)
        {
            rotations[(int)bone] = Quaternion.Euler(pitch, yaw, roll);
        }

        /// <summary>Adds a turn on top of what a bone already has (applied after it, in the parent's frame).</summary>
        public void Add(Bone bone, float pitch, float yaw, float roll)
        {
            rotations[(int)bone] = Quaternion.Euler(pitch, yaw, roll) * rotations[(int)bone];
        }

        /// <summary>Moves one bone towards a rotation by weight (for layers that only touch some bones).</summary>
        public void BlendBone(Bone bone, Quaternion rotation, float weight)
        {
            int i = (int)bone;
            rotations[i] = Quaternion.Slerp(rotations[i], rotation, weight);
        }

        /// <summary>Largest angle in degrees between the same bone of two poses (used by the tests for pops).</summary>
        public float LargestDifference(PoseBuffer other)
        {
            float largest = 0f;
            for (int i = 0; i < rotations.Length; i++)
            {
                largest = Mathf.Max(largest, Quaternion.Angle(rotations[i], other.rotations[i]));
            }
            return largest;
        }
    }
}
