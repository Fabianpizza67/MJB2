using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Life
{
    /// <summary>
    /// The thing in somebody's hand: small shapes made once per kind of item, in the material of the people. Others see it in the right hand, the player
    /// at the bottom of the own view. Also the flash of a shot.
    /// </summary>
    public sealed partial class HeldModel
    {
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();

        private readonly PlayerLife owner;
        private readonly PlayerCharacter character;
        private MeshRenderer hand;
        private MeshFilter shape;
        private MeshRenderer load;
        private MeshFilter loadShape;
        private MeshRenderer dish;
        private MeshFilter dishShape;
        private MeshRenderer pallet;
        private float kick;
        private string item;
        private AudioSource sound;

        public HeldModel(PlayerLife owner, PlayerCharacter character)
        {
            this.owner = owner;
            this.character = character;
        }

        private bool Ready => character.Model != null && (character.Model.Rig != null);

        private static MeshRenderer Make(string name, Transform parent, out MeshFilter filter)
        {
            GameObject go = new GameObject(name);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            filter = go.AddComponent<MeshFilter>();
            MeshRenderer renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = CharacterMeshCache.WorldMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return renderer;
        }

        public void Show(LifeStatus status)
        {
            if (!Ready)
            {
                return;
            }
            ItemDef def = status.item == 0 ? null : Items.At(status.item - 1);
            ItemDef served = status.Has(LifeStatus.PlateFlag) ? def : null;
            // Others see the card that the character itself holds.
            def = served != null || def != null && def.id == Items.IdCard && !owner.IsOwner ? null : def;
            def = Items.IsCart(def) ? null : def;
            item = def != null ? def.id : null;
            if (hand == null && def != null)
            {
                Camera eye = owner.IsOwner ? owner.GetComponentInChildren<Camera>(true) : null;
                hand = Make("HeldItem", eye != null ? eye.transform : character.Model.Rig[Bone.ForearmRight], out shape);
                if (eye != null)
                {
                    hand.transform.localPosition = new Vector3(0.27f, -0.22f, 0.58f);
                    hand.transform.localRotation = Quaternion.Euler(0f, -4f, 0f);
                    hand.transform.localScale = Vector3.one * 0.85f;
                }
                else
                {
                    hand.transform.localPosition = new Vector3(0f, -0.34f, 0.03f);
                    hand.transform.localRotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
                }
            }
            if (hand != null)
            {
                hand.enabled = def != null;
                if (def != null)
                {
                    shape.sharedMesh = MeshOf(def);
                }
            }
            bool pushes = status.Marked(LifeStatus.PalletMark);
            ShowPallet(pushes);
            ShowCart(status);
            pushes |= status.Pushes;
            bool carries = status.Has(LifeStatus.CrateFlag) && !pushes || status.Has(LifeStatus.ParcelFlag) || served != null;
            if (carries && load == null)
            {
                Camera eye = owner.IsOwner ? owner.GetComponentInChildren<Camera>(true) : null;
                load = Make("Load", eye != null ? eye.transform : character.Model.transform, out loadShape);
            }
            if (load != null)
            {
                load.enabled = carries;
                loadShape.sharedMesh = served != null ? Plate() : Crate();
                bool parcel = served == null && status.Has(LifeStatus.ParcelFlag);
                load.transform.localScale = parcel ? new Vector3(0.62f, 0.55f, 0.62f) : Vector3.one;
                load.transform.localPosition = owner.IsOwner ? new Vector3(0f, served != null ? -0.3f : -0.46f, served != null ? 0.6f : 0.72f) : new Vector3(0f, served != null ? 1.12f : 1.05f, 0.44f);
            }
            ShowDish(served);
        }

        /// <summary>The own crate out of sight while build mode shows what is in it.</summary>
        public void HideLoad(bool hide)
        {
            if (load != null)
            {
                load.forceRenderingOff = hide;
            }
        }

        /// <summary>A pallet truck with a pallet on it, on the ground in front of whoever pushes it.</summary>
        private void ShowPallet(bool on)
        {
            if (on && pallet == null)
            {
                pallet = Make("PalletTruck", owner.transform, out MeshFilter filter);
                filter.sharedMesh = PalletTruck();
            }
            if (pallet != null)
            {
                pallet.enabled = on;
            }
        }

        internal static Mesh PalletTruck()
        {
            if (!Meshes.TryGetValue("pallet", out Mesh mesh) || mesh == null)
            {
                BodyMeshKit kit = new BodyMeshKit();
                Color32 wood = new Color32(176, 132, 82, 255);
                Color32 yellow = new Color32(212, 164, 40, 255);
                Color32 dark = new Color32(46, 48, 52, 255);
                Color32 carton = new Color32(188, 150, 104, 255);
                Color32 tape = new Color32(214, 198, 160, 255);
                for (int s = -1; s <= 1; s += 2)
                {
                    kit.Box(new Vector3(0.2f * s, 0.09f, 1.28f), new Vector3(0.16f, 0.06f, 1.15f), yellow);
                    kit.Box(new Vector3(0.44f * s, 0.12f, 1.35f), new Vector3(0.1f, 0.1f, 1.18f), wood);
                    kit.Box(new Vector3(0.12f * s, 0.09f, 0.6f), new Vector3(0.06f, 0.18f, 0.18f), dark);
                }
                kit.Box(new Vector3(0f, 0.19f, 1.35f), new Vector3(1f, 0.03f, 1.2f), wood);
                kit.Box(new Vector3(0f, 0.24f, 0.66f), new Vector3(0.5f, 0.22f, 0.12f), yellow);
                kit.Box(new Vector3(0f, 0.68f, 0.5f), new Vector3(0.05f, 0.85f, 0.05f), Quaternion.Euler(-22f, 0f, 0f), dark);
                kit.Box(new Vector3(0f, 1.08f, 0.34f), new Vector3(0.4f, 0.05f, 0.05f), dark);
                kit.Box(new Vector3(0f, 0.62f, 1.35f), new Vector3(0.94f, 0.82f, 1.14f), carton);
                kit.Box(new Vector3(0f, 0.62f, 1.35f), new Vector3(0.95f, 0.08f, 1.15f), tape);
                mesh = kit.ToMesh("PalletTruck");
                Meshes["pallet"] = mesh;
            }
            return mesh;
        }

        /// <summary>What lies on the plate, a part of it.</summary>
        private void ShowDish(ItemDef served)
        {
            if (served != null && dish == null)
            {
                dish = Make("Dish", load.transform, out dishShape);
            }
            if (dish == null)
            {
                return;
            }
            dish.enabled = served != null;
            if (served != null)
            {
                Mesh shape = MeshOf(served);
                dishShape.sharedMesh = shape;
                dish.transform.localPosition = new Vector3(0f, 0.012f - shape.bounds.min.y, 0f);
            }
        }

        /// <summary>A shot, a stroke or a bite.</summary>
        public void Act()
        {
            kick = 1f;
            if (!Ready)
            {
                return;
            }
            Sound(LifeSounds.For(item), 0.7f);
        }

        private void Sound(AudioClip clip, float volume)
        {
            if (sound == null)
            {
                sound = owner.gameObject.AddComponent<AudioSource>();
                sound.playOnAwake = false;
                sound.spatialBlend = owner.IsOwner ? 0f : 1f;
                sound.maxDistance = 90f;
                sound.minDistance = 3f;
                sound.rolloffMode = AudioRolloffMode.Linear;
            }
            sound.PlayOneShot(clip, volume);
        }

        private MeshRenderer redLight;

        /// <summary>A camera or microphone that is on air has its red light on, for everybody who sees it.</summary>
        private void TickRedLight()
        {
            bool on = hand != null && hand.enabled && (item == Tv.TvWorld.CameraItem || item == Tv.TvWorld.MicItem) && Tv.TvLights.Holds(owner.OwnerClientId);
            if (on && redLight == null)
            {
                redLight = Tv.Scene.TvRedLight.On(hand.transform);
            }
            if (redLight != null && redLight.enabled != on)
            {
                redLight.enabled = on;
                redLight.transform.localPosition = Tv.Scene.TvRedLight.PlaceOn(item);
            }
        }

        public void Tick()
        {
            TickRedLight();
            TickBlow();
            if (kick <= 0f || hand == null || !owner.IsOwner)
            {
                return;
            }
            kick = Mathf.Max(0f, kick - Time.deltaTime * 4f);
            ItemDef def = Items.Find(item);
            bool food = def != null && def.Eatable;
            Vector3 rest = new Vector3(0.27f, -0.22f, 0.58f);
            hand.transform.localPosition = rest + (food ? new Vector3(-0.2f, 0.1f, -0.12f) : new Vector3(0f, 0.03f, -0.09f)) * Mathf.Sin(kick * Mathf.PI);
        }

        private static Mesh Crate()
        {
            if (!Meshes.TryGetValue("crate", out Mesh mesh) || mesh == null)
            {
                BodyMeshKit kit = new BodyMeshKit();
                Color32 wood = new Color32(176, 132, 82, 255);
                Color32 dark = new Color32(132, 94, 56, 255);
                kit.Box(Vector3.zero, new Vector3(0.52f, 0.36f, 0.4f), wood);
                for (int s = -1; s <= 1; s += 2)
                {
                    kit.Box(new Vector3(0f, 0.15f * s, 0f), new Vector3(0.54f, 0.05f, 0.42f), dark);
                    kit.Box(new Vector3(0.24f * s, 0f, 0f), new Vector3(0.05f, 0.36f, 0.42f), dark);
                }
                mesh = kit.ToMesh("Crate");
                Meshes["crate"] = mesh;
            }
            return mesh;
        }

        private static Mesh Plate()
        {
            if (!Meshes.TryGetValue("plate", out Mesh mesh) || mesh == null)
            {
                BodyMeshKit kit = new BodyMeshKit();
                Color32 white = new Color32(240, 238, 232, 255);
                kit.Ball(Vector3.zero, new Vector3(0.13f, 0.012f, 0.13f), 18, 6, white);
                kit.Ball(new Vector3(0f, 0.002f, 0f), new Vector3(0.088f, 0.012f, 0.088f), 18, 6, new Color32(222, 220, 214, 255));
                mesh = kit.ToMesh("Plate");
                Meshes["plate"] = mesh;
            }
            return mesh;
        }

        /// <summary>The shape of an item, about its real size, the handle at zero and pointing along z.</summary>
        public static Mesh MeshOf(ItemDef def)
        {
            if (Meshes.TryGetValue(def.id, out Mesh made) && made != null)
            {
                return made;
            }
            ColorUtility.TryParseHtmlString(def.colour, out Color parsed);
            Color32 c = parsed;
            Color32 dark = Color.Lerp(parsed, Color.black, 0.45f);
            Color32 light = Color.Lerp(parsed, Color.white, 0.55f);
            BodyMeshKit kit = new BodyMeshKit();
            switch (def.icon)
            {
                case "bread":
                    kit.Ball(Vector3.zero, new Vector3(0.055f, 0.034f, 0.08f), 10, 6, c);
                    break;
                case "sandwich":
                    kit.Box(new Vector3(0f, 0.018f, 0f), new Vector3(0.11f, 0.016f, 0.11f), c);
                    kit.Box(Vector3.zero, new Vector3(0.115f, 0.01f, 0.115f), new Color32(110, 170, 80, 255));
                    kit.Box(new Vector3(0f, -0.012f, 0f), new Vector3(0.11f, 0.016f, 0.11f), c);
                    break;
                case "apple":
                    kit.Ball(Vector3.zero, Vector3.one * 0.042f, 10, 7, c);
                    kit.Box(new Vector3(0f, 0.05f, 0f), new Vector3(0.006f, 0.022f, 0.006f), dark);
                    break;
                case "bottle":
                case "can":
                    float tall = def.icon == "can" ? 0.06f : 0.09f;
                    kit.Tapered(new Vector3(0f, -tall, 0f), Vector2.one * 0.03f, new Vector3(0f, tall * 0.7f, 0f), Vector2.one * 0.03f, c);
                    kit.Tapered(new Vector3(0f, tall * 0.7f, 0f), Vector2.one * 0.03f, new Vector3(0f, tall, 0f), Vector2.one * 0.014f, light);
                    break;
                case "cup":
                    kit.Tapered(new Vector3(0f, -0.05f, 0f), Vector2.one * 0.026f, new Vector3(0f, 0.045f, 0f), Vector2.one * 0.036f, new Color32(238, 234, 226, 255));
                    kit.Tapered(new Vector3(0f, 0.045f, 0f), Vector2.one * 0.038f, new Vector3(0f, 0.055f, 0f), Vector2.one * 0.036f, c);
                    break;
                case "carton":
                    kit.Box(Vector3.zero, new Vector3(0.07f, 0.13f, 0.07f), c);
                    kit.Tapered(new Vector3(0f, 0.065f, 0f), Vector2.one * 0.035f, new Vector3(0f, 0.1f, 0f), new Vector2(0.035f, 0.004f), new Color32(90, 140, 200, 255));
                    break;
                case "taser":
                case "pistol":
                    kit.Box(new Vector3(0f, 0.04f, 0.05f), new Vector3(0.032f, 0.036f, 0.18f), c);
                    kit.Box(new Vector3(0f, -0.02f, -0.012f), new Vector3(0.03f, 0.1f, 0.045f), Quaternion.Euler(14f, 0f, 0f), dark);
                    kit.Box(new Vector3(0f, 0.012f, 0.045f), new Vector3(0.01f, 0.026f, 0.05f), dark);
                    break;
                case "baton":
                    kit.Box(new Vector3(0f, 0f, 0.2f), new Vector3(0.026f, 0.026f, 0.52f), c);
                    kit.Box(new Vector3(0f, 0f, -0.02f), new Vector3(0.036f, 0.036f, 0.14f), dark);
                    break;
                case "radar":
                    kit.Box(new Vector3(0f, 0.05f, 0.03f), new Vector3(0.08f, 0.08f, 0.16f), c);
                    kit.Box(new Vector3(0f, 0.05f, 0.115f), new Vector3(0.06f, 0.06f, 0.01f), dark);
                    kit.Box(new Vector3(0f, -0.03f, -0.01f), new Vector3(0.032f, 0.1f, 0.04f), dark);
                    break;
                case "card":
                    kit.Box(Vector3.zero, new Vector3(0.112f, 0.07f, 0.004f), Quaternion.Euler(-14f, 0f, 0f), new Color32(232, 236, 240, 255));
                    kit.Box(new Vector3(0f, 0.0245f, -0.009f), new Vector3(0.112f, 0.014f, 0.002f), Quaternion.Euler(-14f, 0f, 0f), c);
                    kit.Box(new Vector3(-0.031f, -0.0075f, -0.0005f), new Vector3(0.034f, 0.042f, 0.002f), Quaternion.Euler(-14f, 0f, 0f), new Color32(150, 160, 175, 255));
                    break;
                case "paper":
                    kit.Box(Vector3.zero, new Vector3(0.15f, 0.003f, 0.21f), c);
                    for (int i = 0; i < 6; i++)
                    {
                        kit.Box(new Vector3(i == 5 ? -0.02f : 0f, 0.0018f, 0.07f - i * 0.024f), new Vector3(i == 5 ? 0.07f : 0.11f, 0.001f, 0.004f), dark);
                    }
                    break;
                case "sack":
                    kit.Box(Vector3.zero, new Vector3(0.13f, 0.17f, 0.09f), c);
                    kit.Box(new Vector3(0f, 0.1f, 0f), new Vector3(0.06f, 0.05f, 0.05f), dark);
                    break;
                case "root":
                    kit.Box(new Vector3(0f, 0f, 0f), new Vector3(0.045f, 0.12f, 0.045f), c);
                    kit.Box(new Vector3(0f, 0.08f, 0f), new Vector3(0.03f, 0.05f, 0.03f), new Color32(86, 140, 62, 255));
                    break;
                case "egg":
                    kit.Box(Vector3.zero, new Vector3(0.045f, 0.06f, 0.045f), c);
                    break;
                case "pie":
                    kit.Tapered(new Vector3(0f, -0.018f, 0f), Vector2.one * 0.066f, new Vector3(0f, 0.012f, 0f), Vector2.one * 0.08f, dark);
                    kit.Tapered(new Vector3(0f, 0.012f, 0f), Vector2.one * 0.076f, new Vector3(0f, 0.024f, 0f), Vector2.one * 0.05f, c);
                    break;
                case "cheese":
                    kit.Box(Vector3.zero, new Vector3(0.09f, 0.055f, 0.12f), c);
                    kit.Box(new Vector3(0f, 0.029f, 0f), new Vector3(0.092f, 0.005f, 0.122f), light);
                    break;
                case "aidkit":
                    kit.Box(Vector3.zero, new Vector3(0.22f, 0.15f, 0.07f), c);
                    kit.Box(new Vector3(0f, 0.09f, 0f), new Vector3(0.08f, 0.03f, 0.02f), dark);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        kit.Box(new Vector3(0f, 0f, s * 0.036f), new Vector3(0.075f, 0.022f, 0.002f), new Color32(244, 244, 240, 255));
                        kit.Box(new Vector3(0f, 0f, s * 0.036f), new Vector3(0.022f, 0.075f, 0.003f), new Color32(244, 244, 240, 255));
                    }
                    break;
                case "bandage":
                    kit.Tapered(new Vector3(0f, -0.03f, 0f), Vector2.one * 0.036f, new Vector3(0f, 0.03f, 0f), Vector2.one * 0.036f, c);
                    kit.Tapered(new Vector3(0f, 0.03f, 0f), Vector2.one * 0.012f, new Vector3(0f, 0.032f, 0f), Vector2.one * 0.012f, dark);
                    kit.Box(new Vector3(0.036f, 0f, -0.03f), new Vector3(0.003f, 0.058f, 0.06f), light);
                    break;
                case "pills":
                    kit.Tapered(new Vector3(0f, -0.045f, 0f), Vector2.one * 0.024f, new Vector3(0f, 0.025f, 0f), Vector2.one * 0.024f, c);
                    kit.Tapered(new Vector3(0f, 0.025f, 0f), Vector2.one * 0.026f, new Vector3(0f, 0.045f, 0f), Vector2.one * 0.026f, new Color32(240, 240, 236, 255));
                    break;
                case "seeds":
                    kit.Box(Vector3.zero, new Vector3(0.075f, 0.1f, 0.008f), new Color32(206, 186, 150, 255));
                    kit.Box(new Vector3(0f, -0.005f, -0.005f), new Vector3(0.045f, 0.045f, 0.002f), c);
                    break;
                case "leaves":
                    for (int i = 0; i < 5; i++)
                    {
                        kit.Box(new Vector3(0f, 0.004f * i, 0.012f * (i % 2)), new Vector3(0.035f, 0.004f, 0.12f), Quaternion.Euler(0f, i * 36f, 0f), i % 2 == 0 ? c : dark);
                    }
                    break;
                case "drops":
                    // A small glass bottle with a stopper, filled with something of a colour that nothing real has.
                    kit.Tapered(new Vector3(0f, -0.04f, 0f), Vector2.one * 0.019f, new Vector3(0f, 0.018f, 0f), Vector2.one * 0.019f, c);
                    kit.Tapered(new Vector3(0f, 0.018f, 0f), Vector2.one * 0.019f, new Vector3(0f, 0.034f, 0f), Vector2.one * 0.008f, light);
                    kit.Box(new Vector3(0f, 0.042f, 0f), new Vector3(0.018f, 0.016f, 0.018f), dark);
                    break;
                case "knife":
                case "bat":
                case "crowbar":
                case "hammer":
                case "rope":
                case "gloves":
                case "drill":
                case "shotgun":
                case "rifle":
                case "carbine":
                case "shells":
                    WeaponShape(kit, def.icon, c, dark, light);
                    break;
                case "cuffs":
                    kit.Box(new Vector3(-0.045f, 0f, 0f), new Vector3(0.07f, 0.07f, 0.012f), c);
                    kit.Box(new Vector3(0.045f, 0f, 0f), new Vector3(0.07f, 0.07f, 0.012f), c);
                    kit.Box(Vector3.zero, new Vector3(0.03f, 0.012f, 0.014f), dark);
                    break;
                case "handtruck":
                case "palletcart":
                    CartShape(kit, def.icon == "palletcart", c);
                    break;
                case "videocamera":
                    // On the hand: the body, the lens with its hood, the handle on top and the small screen at the side.
                    kit.Box(new Vector3(0f, 0.06f, 0.02f), new Vector3(0.085f, 0.1f, 0.21f), c);
                    kit.Tapered(new Vector3(0f, 0.065f, 0.12f), Vector2.one * 0.034f, new Vector3(0f, 0.065f, 0.2f), Vector2.one * 0.042f, dark);
                    kit.Box(new Vector3(0f, 0.065f, 0.201f), new Vector3(0.05f, 0.05f, 0.004f), new Color32(70, 96, 140, 255));
                    kit.Box(new Vector3(0f, 0.15f, 0.02f), new Vector3(0.022f, 0.016f, 0.15f), dark);
                    kit.Box(new Vector3(0f, 0.13f, 0.085f), new Vector3(0.02f, 0.045f, 0.016f), dark);
                    kit.Box(new Vector3(0f, 0.13f, -0.045f), new Vector3(0.02f, 0.045f, 0.016f), dark);
                    kit.Box(new Vector3(-0.07f, 0.07f, -0.02f), new Vector3(0.006f, 0.06f, 0.09f), dark);
                    kit.Box(new Vector3(-0.066f, 0.07f, -0.02f), new Vector3(0.002f, 0.05f, 0.08f), new Color32(120, 160, 190, 255));
                    break;
                case "microphone":
                    kit.Tapered(new Vector3(0f, 0f, -0.07f), Vector2.one * 0.012f, new Vector3(0f, 0f, 0.1f), Vector2.one * 0.018f, c);
                    kit.Ball(new Vector3(0f, 0f, 0.125f), Vector3.one * 0.032f, 12, 8, light);
                    break;
                default:
                    kit.Box(Vector3.zero, new Vector3(0.13f, 0.07f, 0.1f), c);
                    kit.Box(new Vector3(0f, 0.037f, 0f), new Vector3(0.135f, 0.01f, 0.105f), light);
                    break;
            }
            made = kit.ToMesh("Held_" + def.id);
            Meshes[def.id] = made;
            return made;
        }
    }
}
