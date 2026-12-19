using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// The bone transforms of one drawn character, built from the same pivots as the body mesh, so it fits every body type.
    /// Height needs nothing extra: the bones sit under the model, which is scaled for the height.
    /// </summary>
    public sealed class CharacterRig
    {
        private readonly Transform[] bones = new Transform[CharacterBones.Count];
        private readonly Vector3[] pivots = new Vector3[CharacterBones.Count];
        private readonly Vector3[] restLocal = new Vector3[CharacterBones.Count];
        private byte bodyType = 255;

        public CharacterRig(Transform model)
        {
            for (int i = 0; i < bones.Length; i++)
            {
                GameObject go = new GameObject(CharacterBones.Names[i]);
                go.layer = model.gameObject.layer;
                int parent = CharacterBones.Parents[i];
                go.transform.SetParent(parent < 0 ? model : bones[parent], false);
                bones[i] = go.transform;
            }
            Fit(0);
        }

        public Transform[] Bones => bones;

        public Transform Root => bones[(int)Bone.Hips];

        public Transform this[Bone bone] => bones[(int)bone];

        /// <summary>Puts the pivots where this body type has its joints. Cheap when nothing changed.</summary>
        public void Fit(byte type)
        {
            if (type == bodyType)
            {
                return;
            }
            bodyType = type;
            CharacterMeshBuilder.BonePivots(type, pivots);
            for (int i = 0; i < bones.Length; i++)
            {
                int parent = CharacterBones.Parents[i];
                restLocal[i] = parent < 0 ? pivots[i] : pivots[i] - pivots[parent];
                bones[i].SetLocalPositionAndRotation(restLocal[i], Quaternion.identity);
            }
        }

        /// <summary>Shows a pose. Each rotation is relative to the parent bone (all bones are upright at rest).</summary>
        public void Apply(PoseBuffer pose)
        {
            Quaternion[] r = pose.rotations;
            for (int i = 0; i < bones.Length; i++)
            {
                Vector3 position = i == (int)Bone.Hips ? restLocal[i] + pose.hipsOffset : restLocal[i];
                bones[i].SetLocalPositionAndRotation(position, r[i]);
            }
        }

        public void ScaleHead(Vector3 scale)
        {
            bones[(int)Bone.Head].localScale = scale;
        }

        public void ApplyRest()
        {
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i].SetLocalPositionAndRotation(restLocal[i], Quaternion.identity);
            }
        }
    }
}
