using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using CityGame.World;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>
    /// Somebody of the computer on a seat in a vehicle: the same body, face, hair and clothes as the people in the street, made to measure for the seat like a
    /// player. Close by it is the real body, further away a simple shape in the same colours, and beyond that nothing. Belongs to one vehicle and is used again.
    /// </summary>
    public sealed class SeatedFigure : IAnimSource
    {
        /// <summary>Makes the pose for a body; false when the standard one of a bench is good enough.</summary>
        public delegate bool Fitter(byte bodyType, Vector3 size, SeatPose into);

        /// <summary>The body fades in: the simple shape stays that long.</summary>
        private const float FadeSeconds = 0.35f;
        private const float Margin = 1.5f;

        private static readonly Dictionary<ulong, Mesh> Shapes = new Dictionary<ulong, Mesh>();

        private readonly Transform holder;
        private readonly MeshFilter shape;
        private readonly MeshRenderer shapeRenderer;
        private readonly SeatPose fit = new SeatPose();
        private Fitter fitter;
        private bool fitted;
        private CharacterLooks looks;
        private bool sits;
        private bool dressed;
        private bool real;
        private float realSince;
        private Glance glance;

        /// <summary>Where they look most of the time, in degrees from straight ahead. The driver: at the road.</summary>
        public float HomeYaw { get; set; }
        public float HomePitch { get; set; }

        public Transform Anchor => holder;
        public bool IsLocal => false;
        public CharacterModel Model { get; private set; }

        /// <summary>The real body is there, not the simple shape. For tests and pictures.</summary>
        public bool IsReal => real;

        public SeatedFigure(Transform vehicle, string name)
        {
            holder = new GameObject(name).transform;
            holder.gameObject.layer = vehicle.gameObject.layer;
            holder.SetParent(vehicle, false);
            GameObject far = new GameObject("Far") { layer = CityLayers.Props };
            far.transform.SetParent(holder, false);
            shape = far.AddComponent<MeshFilter>();
            shapeRenderer = far.AddComponent<MeshRenderer>();
            shapeRenderer.sharedMaterial = IslandWorld.Material;
            shapeRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shapeRenderer.enabled = false;
        }

        /// <summary>Somebody takes the seat.</summary>
        /// <param name="feet">In the vehicle: the seat is 0.48 m above it, like every seat in the game.</param>
        public void Sit(CharacterLooks who, Vector3 feet, float yaw, Fitter pose)
        {
            Leave();
            looks = who;
            fitter = pose;
            sits = true;
            dressed = false;
            holder.localPosition = feet;
            holder.localRotation = Quaternion.Euler(0f, yaw, 0f);
            shape.sharedMesh = ShapeOf(who);
            glance.Begin(Time.time);
        }

        /// <summary>Nobody sits here any more (or the vehicle goes away).</summary>
        public void Leave()
        {
            sits = false;
            Hide();
            if (shapeRenderer != null)
            {
                shapeRenderer.enabled = false;
            }
        }

        private void Hide()
        {
            if (!real)
            {
                return;
            }
            real = false;
            CharacterAnimSystem.Unregister(this);
            if (Model != null)
            {
                Model.gameObject.SetActive(false);
            }
        }

        /// <summary>Every frame that the vehicle is shown.</summary>
        /// <param name="near">Closer than this: the real body.</param>
        /// <param name="far">Closer than this: the simple shape.</param>
        /// <param name="turns">-1 about to turn left, 1 right, 0 straight on.</param>
        public void Show(float distance, float near, float far, int turns)
        {
            if (!sits)
            {
                return;
            }
            if (distance < near + (real ? Margin : 0f))
            {
                if (!real && (dressed || TownScene.MayDress()))
                {
                    Dress();
                }
            }
            else
            {
                Hide();
            }
            bool simple = distance < far && (!real || Time.time - realSince < FadeSeconds);
            if (shapeRenderer.enabled != simple)
            {
                shapeRenderer.enabled = simple;
            }
            if (real)
            {
                glance.Step(Time.time, turns);
            }
        }

        private void Dress()
        {
            if (Model == null)
            {
                Model = CharacterModel.Create(holder, holder.gameObject.layer);
            }
            Model.gameObject.SetActive(true);
            if (!dressed)
            {
                dressed = true;
                Model.Show(looks, true);
                // Through glass, inside a body that has a shadow of its own.
                Model.SetShadows(false);
                fitted = fitter != null && fitter(Model.BodyType, Model.BaseScale, fit);
            }
            real = true;
            realSince = Time.time;
            CharacterAnimSystem.Register(this);
        }

        public void FillInputs(ref AnimInputs inputs)
        {
            float yaw = holder.eulerAngles.y;
            inputs.grounded = true;
            inputs.velocity = Vector2.zero;
            inputs.seated = true;
            inputs.seatPosition = holder.position;
            inputs.seatYaw = yaw;
            inputs.seatTurn = holder.rotation;
            inputs.fit = fitted ? fit : null;
            inputs.lookYaw = yaw + HomeYaw + glance.Yaw;
            inputs.lookPitch = HomePitch + glance.Pitch;
        }

        // ---------------------------------------------------------------- from further away

        /// <summary>A few boxes in the colours of this person, sitting with the hands forward. Shared by everybody with the same colours.</summary>
        public static Mesh ShapeOf(CharacterLooks looks)
        {
            CharacterMeshBuilder.Outfit outfit = CharacterMeshBuilder.OutfitOf(looks);
            Color32 coat = Plain(outfit.dressed && outfit.clothes.Kind(ClothesSlot.Jacket) != 0 ? outfit.overColour : outfit.shirt);
            Color32 skin = Plain(CharacterCatalog.SkinTones[Mathf.Min(looks.skinTone, (byte)(CharacterCatalog.SkinTones.Length - 1))]);
            Color32 hair = looks.hairStyle == 0 ? skin : Plain(CharacterCatalog.HairColors[Mathf.Min(looks.hairColor, (byte)(CharacterCatalog.HairColors.Length - 1))]);
            ulong key = Key(coat) << 42 | Key(skin) << 21 | Key(hair);
            if (Shapes.TryGetValue(key, out Mesh mesh) && mesh != null)
            {
                return mesh;
            }
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            m.Box(new Vector3(-0.21f, 0.46f, -0.14f), new Vector3(0.21f, 0.98f, 0.08f), coat);
            m.Box(new Vector3(-0.055f, 0.98f, -0.08f), new Vector3(0.055f, 1.05f, 0.03f), skin);
            m.Box(new Vector3(-0.08f, 1.03f, -0.09f), new Vector3(0.08f, 1.23f, 0.08f), skin);
            m.Box(new Vector3(-0.09f, 1.13f, -0.115f), new Vector3(0.09f, 1.27f, 0f), hair);
            m.Box(new Vector3(-0.09f, 1.21f, -0.11f), new Vector3(0.09f, 1.27f, 0.085f), hair);
            m.Box(new Vector3(-0.27f, 0.76f, -0.02f), new Vector3(-0.17f, 0.88f, 0.4f), coat);
            m.Box(new Vector3(0.17f, 0.76f, -0.02f), new Vector3(0.27f, 0.88f, 0.4f), coat);
            mesh = m.ToMesh("SeatedFar");
            Shapes[key] = mesh;
            return mesh;
        }

        private static Color32 Plain(Color32 c)
        {
            return new Color32(c.r, c.g, c.b, 0);
        }

        /// <summary>21 bits: nobody sees the last bit of a colour.</summary>
        private static ulong Key(Color32 c)
        {
            return (uint)((c.r >> 1) * 16384 + (c.g >> 1) * 128 + (c.b >> 1));
        }
    }
}
