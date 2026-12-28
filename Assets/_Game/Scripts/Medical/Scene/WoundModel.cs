using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Medical.Scene
{
    /// <summary>
    /// What others see of injuries: a bruise, a dark red patch or a bandage on a part of the body. Two bits for every part come with LifeStatus. The shapes are
    /// made once and shared by everybody.
    /// </summary>
    public sealed class WoundModel
    {
        private static readonly Dictionary<int, Mesh> Meshes = new Dictionary<int, Mesh>();
        private static readonly Bone[] Bones = { Bone.Head, Bone.Spine, Bone.ForearmLeft, Bone.ForearmRight, Bone.ShinLeft, Bone.ShinRight };
        private static readonly Color32 Blood = new Color32(118, 18, 20, 255);
        private static readonly Color32 DarkBlood = new Color32(84, 12, 16, 255);
        private static readonly Color32 Bruise = new Color32(98, 62, 104, 255);
        private static readonly Color32 Gauze = new Color32(236, 232, 220, 255);
        private static readonly Color32 Fold = new Color32(206, 200, 186, 255);

        private readonly PlayerCharacter character;
        private readonly MeshRenderer[] shown = new MeshRenderer[BodyState.Parts];
        private readonly MeshFilter[] shapes = new MeshFilter[BodyState.Parts];
        private ushort wanted;
        private object rig;

        public WoundModel(PlayerCharacter character)
        {
            this.character = character;
        }

        public void Show(ushort wounds)
        {
            wanted = wounds;
            Put();
        }

        /// <summary>The body can be made again (other clothes, another distance): then the patches have to come back.</summary>
        public void Tick()
        {
            CharacterModel model = character.Model;
            if (wanted != 0 && model != null && !ReferenceEquals(rig, model.Rig))
            {
                Put();
            }
        }

        private void Put()
        {
            CharacterModel model = character.Model;
            if (model == null || model.Rig == null)
            {
                return;
            }
            rig = model.Rig;
            for (int part = 0; part < BodyState.Parts; part++)
            {
                int look = wanted >> part * 2 & 3;
                if (look != 0 && shown[part] == null)
                {
                    shown[part] = Make(model.Rig[Bones[part]], out shapes[part]);
                }
                if (shown[part] != null)
                {
                    shown[part].enabled = look != 0;
                    if (look != 0)
                    {
                        shapes[part].sharedMesh = Shape(part, look);
                    }
                }
            }
        }

        /// <summary>For the pictures: the same patches on any model.</summary>
        public static void Dress(CharacterModel model, ushort wounds)
        {
            for (int part = 0; part < BodyState.Parts; part++)
            {
                int look = wounds >> part * 2 & 3;
                if (look != 0)
                {
                    Make(model.Rig[Bones[part]], out MeshFilter filter);
                    filter.sharedMesh = Shape(part, look);
                }
            }
        }

        private static MeshRenderer Make(Transform bone, out MeshFilter filter)
        {
            GameObject go = new GameObject("Wound");
            go.layer = bone.gameObject.layer;
            go.transform.SetParent(bone, false);
            filter = go.AddComponent<MeshFilter>();
            MeshRenderer look = go.AddComponent<MeshRenderer>();
            look.sharedMaterial = CharacterMeshCache.WorldMaterial;
            look.shadowCastingMode = ShadowCastingMode.Off;
            return look;
        }

        /// <summary>In the space of the bone: the head from the neck up, arms and legs from the joint down.</summary>
        private static Mesh Shape(int part, int look)
        {
            int key = part * 4 + look;
            if (Meshes.TryGetValue(key, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }
            BodyMeshKit kit = new BodyMeshKit();
            bool arm = part == 2 || part == 3;
            if (part == 0)
            {
                Head(kit, look);
            }
            else if (part == 1)
            {
                Chest(kit, look);
            }
            else
            {
                float wide = arm ? 0.043f : 0.06f;
                float down = arm ? -0.13f : -0.17f;
                Limb(kit, look, wide, down);
            }
            mesh = kit.ToMesh("Wound_" + key);
            mesh.hideFlags = HideFlags.HideAndDontSave;
            Meshes[key] = mesh;
            return mesh;
        }

        private static void Head(BodyMeshKit kit, int look)
        {
            if (look == 3)
            {
                kit.Tapered(new Vector3(0f, 0.155f, 0f), new Vector2(0.094f, 0.112f), new Vector3(0f, 0.2f, 0f), new Vector2(0.095f, 0.113f), Gauze);
                kit.Tapered(new Vector3(0f, 0.172f, 0f), new Vector2(0.0955f, 0.1135f), new Vector3(0f, 0.178f, 0f), new Vector2(0.0955f, 0.1135f), Fold);
                kit.Box(new Vector3(0.05f, 0.178f, 0.098f), new Vector3(0.03f, 0.018f, 0.004f), Blood);
                return;
            }
            Color32 c = look == 2 ? Blood : Bruise;
            kit.Ball(new Vector3(0.045f, 0.155f, 0.082f), new Vector3(0.022f, 0.017f, 0.01f), 9, 5, c);
            if (look == 2)
            {
                kit.Box(new Vector3(0.055f, 0.112f, 0.081f), new Vector3(0.007f, 0.07f, 0.005f), DarkBlood);
            }
        }

        private static void Chest(BodyMeshKit kit, int look)
        {
            Color32 c = look == 2 ? Blood : look == 3 ? Gauze : Bruise;
            Vector3 at = new Vector3(-0.07f, 0.2f, 0.128f);
            if (look == 3)
            {
                kit.Box(at, new Vector3(0.1f, 0.1f, 0.012f), c);
                kit.Box(at + new Vector3(0f, 0f, 0.0065f), new Vector3(0.03f, 0.03f, 0.002f), Blood);
                return;
            }
            kit.Ball(at, new Vector3(0.05f, 0.06f, 0.014f), 11, 6, c);
            if (look == 2)
            {
                kit.Ball(at + new Vector3(0.012f, -0.075f, -0.001f), new Vector3(0.026f, 0.05f, 0.011f), 9, 5, DarkBlood);
            }
        }

        private static void Limb(BodyMeshKit kit, int look, float wide, float down)
        {
            if (look == 3)
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = down - 0.045f + i * 0.03f;
                    kit.Tapered(new Vector3(0f, y, 0f), Vector2.one * wide * 1.06f, new Vector3(0f, y + 0.029f, 0f), Vector2.one * wide * 1.1f, i % 2 == 0 ? Gauze : Fold);
                }
                return;
            }
            Color32 c = look == 2 ? Blood : Bruise;
            kit.Ball(new Vector3(0f, down, wide * 0.72f), new Vector3(wide * 0.62f, wide * 1.1f, wide * 0.42f), 9, 5, c);
            if (look == 2)
            {
                kit.Ball(new Vector3(wide * 0.2f, down - wide * 1.4f, wide * 0.72f), new Vector3(wide * 0.3f, wide * 0.9f, wide * 0.32f), 8, 5, DarkBlood);
            }
        }
    }
}
