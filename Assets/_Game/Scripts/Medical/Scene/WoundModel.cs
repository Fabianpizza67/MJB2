using CityGame.Characters;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Medical.Scene
{
    /// <summary>
    /// What others see of injuries: a bruise, a dark red patch or a bandage on a part of the body. Two bits for every part come with LifeStatus. The shapes come
    /// from <see cref="WoundShapes"/>.
    /// </summary>
    public sealed class WoundModel
    {
        private readonly PlayerCharacter character;
        private readonly MeshRenderer[] shown = new MeshRenderer[BodyState.Parts];
        private readonly MeshFilter[] shapes = new MeshFilter[BodyState.Parts];
        private ushort wanted;
        private object rig;
        private ulong dressed;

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
            if (wanted != 0 && model != null && (!ReferenceEquals(rig, model.Rig) || dressed != CharacterMeshCache.Key(model.Looks)))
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
            dressed = CharacterMeshCache.Key(model.Looks);
            for (int part = 0; part < BodyState.Parts; part++)
            {
                int look = wanted >> part * 2 & 3;
                if (look != 0 && shown[part] == null)
                {
                    shown[part] = Make(model.Rig[WoundShapes.Bones[part]], out shapes[part]);
                }
                if (shown[part] != null)
                {
                    shown[part].enabled = look != 0;
                    if (look != 0)
                    {
                        shapes[part].sharedMesh = WoundShapes.Of(part, look, model.Looks);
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
                    Make(model.Rig[WoundShapes.Bones[part]], out MeshFilter filter);
                    filter.sharedMesh = WoundShapes.Of(part, look, model.Looks);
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
    }
}
