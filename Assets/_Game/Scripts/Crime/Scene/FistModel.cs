using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Crime.Scene
{
    /// <summary>The own fists, at the bottom of the own view while punching or blocking.</summary>
    public sealed class FistModel
    {
        private static Mesh shape;
        private readonly Transform[] hands = new Transform[2];
        private bool left;
        private float part = 1f;
        private float raised;

        public FistModel(Transform eye)
        {
            for (int i = 0; i < 2; i++)
            {
                GameObject go = new GameObject(i == 0 ? "LeftFist" : "RightFist");
                go.layer = eye.gameObject.layer;
                go.transform.SetParent(eye, false);
                go.AddComponent<MeshFilter>().sharedMesh = Shape;
                MeshRenderer r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = CharacterMeshCache.WorldMaterial;
                r.shadowCastingMode = ShadowCastingMode.Off;
                hands[i] = go.transform;
                go.SetActive(false);
            }
        }

        private static Mesh Shape
        {
            get
            {
                if (shape == null)
                {
                    BodyMeshKit kit = new BodyMeshKit();
                    Color32 skin = new Color32(206, 160, 128, 255);
                    kit.Box(Vector3.zero, new Vector3(0.085f, 0.075f, 0.09f), skin);
                    kit.Box(new Vector3(0f, 0.005f, 0.05f), new Vector3(0.082f, 0.05f, 0.02f), skin);
                    kit.Box(new Vector3(0f, -0.01f, -0.18f), new Vector3(0.085f, 0.085f, 0.28f), new Color32(58, 66, 78, 255));
                    shape = kit.ToMesh("Fist");
                }
                return shape;
            }
        }

        /// <summary>One punch: left and right take turns; with something in the right hand always the left.</summary>
        public void Punch(bool holding)
        {
            left = holding || !left;
            part = 0f;
        }

        public void Tick(float dt, bool blocks)
        {
            if (part >= 1f && !blocks && raised <= 0f)
            {
                return;
            }
            part = Mathf.Min(1f, part + dt / 0.34f);
            raised = Mathf.MoveTowards(raised, blocks ? 1f : 0f, dt * 7f);
            for (int i = 0; i < 2; i++)
            {
                bool hits = part < 1f && left == (i == 0);
                float side = i == 0 ? -1f : 1f;
                bool on = hits || raised > 0f;
                if (hands[i].gameObject.activeSelf != on)
                {
                    hands[i].gameObject.SetActive(on);
                }
                if (!on)
                {
                    continue;
                }
                Vector3 up = Vector3.Lerp(new Vector3(side * 0.3f, -0.5f, 0.3f), new Vector3(side * 0.13f, -0.09f, 0.36f), raised);
                float reach = hits ? Mathf.Sin(part * Mathf.PI) : 0f;
                hands[i].localPosition = Vector3.Lerp(up, new Vector3(side * 0.06f, -0.08f, 0.72f), reach);
                hands[i].localRotation = Quaternion.Euler(-30f * raised * (1f - reach), -side * 14f, 0f);
            }
        }
    }
}
