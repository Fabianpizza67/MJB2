using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Characters
{
    /// <summary>
    /// The drawn body of a character: one shared skinned mesh per look, the shared material, the bones (<see cref="Rig"/>)
    /// and the card in the right hand. Still one draw call per person.
    /// </summary>
    public sealed class CharacterModel : MonoBehaviour
    {
        private static Mesh cardMesh;

        private SkinnedMeshRenderer body;
        private CharacterRig rig;
        private MeshRenderer card;
        private bool hasMesh;
        private CharacterLooks shown;
        private bool studio;
        private bool made;

        public static CharacterModel Create(Transform parent, int layer)
        {
            GameObject go = new GameObject("CharacterModel");
            go.layer = layer;
            go.transform.SetParent(parent, false);
            CharacterModel model = go.AddComponent<CharacterModel>();
            model.rig = new CharacterRig(go.transform);
            model.body = go.AddComponent<SkinnedMeshRenderer>();
            model.body.sharedMaterial = CharacterMeshCache.WorldMaterial;
            model.body.lightProbeUsage = LightProbeUsage.Off;
            model.body.reflectionProbeUsage = ReflectionProbeUsage.Off;
            model.body.bones = model.rig.Bones;
            model.body.rootBone = model.rig.Root;
            model.body.quality = SkinQuality.Bone1;
            model.body.updateWhenOffscreen = false;
            // Room for raised arms, sitting and jumping, around the hips.
            model.body.localBounds = new Bounds(new Vector3(0f, -0.05f, 0.1f), new Vector3(1.9f, 2.4f, 1.9f));
            model.body.enabled = false;

            GameObject held = new GameObject("HeldCard");
            held.layer = layer;
            held.transform.SetParent(model.rig[Bone.ForearmRight], false);
            held.AddComponent<MeshFilter>().sharedMesh = CardMesh();
            model.card = held.AddComponent<MeshRenderer>();
            model.card.sharedMaterial = CharacterMeshCache.WorldMaterial;
            model.card.shadowCastingMode = ShadowCastingMode.Off;
            model.card.enabled = false;
            return model;
        }

        public Renderer BodyRenderer => body;

        public CharacterRig Rig => rig;

        /// <summary>The height factor of the shown look (1 = 1.75 m).</summary>
        public float HeightScale => BaseScale.y;

        /// <summary>The size of the shown look, before a tight car seat squeezes it.</summary>
        public Vector3 BaseScale { get; private set; } = Vector3.one;

        public byte BodyType => shown.bodyType;
        public CharacterLooks Looks => shown;

        public bool Visible => body.enabled;

        public void Show(CharacterLooks looks, bool visible)
        {
            int wanted = studio ? CharacterMeshCache.Finest : Mathf.Min(step, CharacterMeshCache.Finest);
            if (!hasMesh || wanted != step || CharacterMeshCache.Key(looks) != CharacterMeshCache.Key(shown))
            {
                Wear(looks, wanted);
            }
            shown = looks;
            made = visible;
            BaseScale = CharacterMeshBuilder.Scale(looks);
            transform.localScale = BaseScale;
            rig.ScaleHead(CharacterMeshBuilder.HeadScale(looks));
            body.enabled = visible && !hidden;
            card.enabled = holding && body.enabled;
            PlaceCard();
        }

        private void Wear(CharacterLooks looks, int wanted)
        {
            Mesh mesh = CharacterMeshCache.Acquire(looks, wanted);
            Release();
            step = wanted;
            rig.Fit(looks.bodyType);
            body.sharedMesh = mesh;
            body.quality = wanted > 0 ? SkinQuality.Bone2 : SkinQuality.Bone1;
            hasMesh = true;
        }

        /// <summary>
        /// Close by a finer body, further away a simpler one, and on Low always the simple one. At most one new body is made per frame; others wait
        /// for their turn and keep what they have.
        /// </summary>
        public void Refine(bool near)
        {
            int finest = CharacterMeshCache.Finest;
            int wanted = near ? finest : Mathf.Min(1, finest);
            if (!hasMesh || wanted == step)
            {
                return;
            }
            if (!CharacterMeshCache.Has(shown, wanted))
            {
                if (madeIn == Time.frameCount)
                {
                    return;
                }
                madeIn = Time.frameCount;
            }
            Wear(shown, wanted);
        }

        private static int madeIn;
        private int step = 1;
        private bool holding;
        private bool hidden;

        public void SetHolding(bool hold)
        {
            holding = hold;
            card.enabled = hold && body.enabled;
        }

        /// <summary>
        /// Far away: not drawn at all (the networked state stays). Cheap to switch both ways; the mesh is kept.
        /// </summary>
        public void SetHidden(bool hide)
        {
            if (hidden == hide)
            {
                return;
            }
            hidden = hide;
            body.enabled = hasMesh && !hide && made;
            card.enabled = holding && body.enabled;
        }

        public bool Hidden => hidden;

        /// <summary>On the picture of the last frame, or its shadow is.</summary>
        public bool Seen => body.isVisible;

        public void SetShadows(bool on)
        {
            body.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        }

        /// <summary>
        /// Fading in or out (0 = gone, 1 = fully there) with a dithered material, so people do not pop in at the edge of
        /// the view distance. Shared materials per step keep the SRP batcher working.
        /// </summary>
        public void SetFade(float amount)
        {
            if (studio)
            {
                return;
            }
            int step = Mathf.Clamp(Mathf.RoundToInt(amount * CharacterMeshCache.FadeSteps), 0, CharacterMeshCache.FadeSteps);
            Material material = step >= CharacterMeshCache.FadeSteps ? CharacterMeshCache.WorldMaterial : CharacterMeshCache.FadeMaterial(step);
            if (body.sharedMaterial != material)
            {
                body.sharedMaterial = material;
                card.sharedMaterial = material;
            }
        }

        public bool IsShadowsOnly => body.shadowCastingMode == ShadowCastingMode.ShadowsOnly;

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
            body.sharedMesh = null;
            body.enabled = false;
            card.enabled = false;
        }

        private void Release()
        {
            if (hasMesh)
            {
                CharacterMeshCache.Release(shown, step);
                hasMesh = false;
            }
        }

        private void OnDestroy()
        {
            Release();
        }

        /// <summary>The card sits in the right hand (it follows the forearm), its face to the front when the arm is raised.</summary>
        private void PlaceCard()
        {
            card.transform.localPosition = new Vector3(0.012f, -0.355f, 0.035f);
            card.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward) * Quaternion.Euler(-15f, 0f, 90f);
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
