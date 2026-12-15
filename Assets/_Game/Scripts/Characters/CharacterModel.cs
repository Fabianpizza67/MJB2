using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Characters
{
    /// <summary>The drawn body of a character: one shared mesh per look, the shared material, and the card in the hand.</summary>
    public sealed class CharacterModel : MonoBehaviour
    {
        private static Mesh cardMesh;

        private MeshFilter filter;
        private MeshRenderer body;
        private MeshRenderer card;
        private bool hasMesh;
        private CharacterLooks shown;
        private bool studio;

        public static CharacterModel Create(Transform parent, int layer)
        {
            GameObject go = new GameObject("CharacterModel");
            go.layer = layer;
            go.transform.SetParent(parent, false);
            CharacterModel model = go.AddComponent<CharacterModel>();
            model.filter = go.AddComponent<MeshFilter>();
            model.body = go.AddComponent<MeshRenderer>();
            model.body.sharedMaterial = CharacterMeshCache.WorldMaterial;
            model.body.lightProbeUsage = LightProbeUsage.Off;
            model.body.reflectionProbeUsage = ReflectionProbeUsage.Off;
            model.body.enabled = false;

            GameObject held = new GameObject("HeldCard");
            held.layer = layer;
            held.transform.SetParent(go.transform, false);
            held.AddComponent<MeshFilter>().sharedMesh = CardMesh();
            model.card = held.AddComponent<MeshRenderer>();
            model.card.sharedMaterial = CharacterMeshCache.WorldMaterial;
            model.card.shadowCastingMode = ShadowCastingMode.Off;
            model.card.enabled = false;
            return model;
        }

        public Renderer BodyRenderer => body;

        public void Show(CharacterLooks looks, bool visible)
        {
            if (!hasMesh || CharacterMeshCache.Key(looks) != CharacterMeshCache.Key(shown))
            {
                Mesh mesh = CharacterMeshCache.Acquire(looks);
                Release();
                filter.sharedMesh = mesh;
                hasMesh = true;
            }
            shown = looks;
            transform.localScale = CharacterMeshBuilder.Scale(looks.height);
            body.enabled = visible;
            PlaceCard();
        }

        public void SetHolding(bool hold)
        {
            card.enabled = hold && body.enabled;
        }

        public void SetShadowsOnly(bool shadowsOnly)
        {
            body.shadowCastingMode = shadowsOnly ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        /// <summary>Studio models (creator, portraits) use the fixed studio light and cast no shadows.</summary>
        public void SetStudio(bool on)
        {
            studio = on;
            body.sharedMaterial = on ? CharacterMeshCache.StudioMaterial : CharacterMeshCache.WorldMaterial;
            card.sharedMaterial = body.sharedMaterial;
            body.shadowCastingMode = on ? ShadowCastingMode.Off : ShadowCastingMode.On;
            body.receiveShadows = !on;
        }

        public bool IsStudio => studio;

        public void Clear()
        {
            Release();
            filter.sharedMesh = null;
            body.enabled = false;
            card.enabled = false;
        }

        private void Release()
        {
            if (hasMesh)
            {
                CharacterMeshCache.Release(shown);
                hasMesh = false;
            }
        }

        private void OnDestroy()
        {
            Release();
        }

        /// <summary>The card sits in the right hand, held up a little in front of the body.</summary>
        private void PlaceCard()
        {
            card.transform.localPosition = new Vector3(0.2f, 1.08f, 0.24f);
            card.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
        }

        private static Mesh CardMesh()
        {
            if (cardMesh != null)
            {
                return cardMesh;
            }
            BodyMeshKit kit = new BodyMeshKit();
            kit.Box(Vector3.zero, new Vector3(0.086f, 0.054f, 0.004f), new Color32(232, 236, 240, 255));
            kit.Box(new Vector3(-0.024f, 0f, 0.0025f), new Vector3(0.026f, 0.034f, 0.001f), new Color32(150, 160, 175, 255));
            kit.Box(new Vector3(0f, 0.021f, 0.0025f), new Vector3(0.086f, 0.01f, 0.001f), new Color32(40, 70, 140, 255));
            cardMesh = kit.ToMesh("HeldIdCard");
            return cardMesh;
        }
    }
}
