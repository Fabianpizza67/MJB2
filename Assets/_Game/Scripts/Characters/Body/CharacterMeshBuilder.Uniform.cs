using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>Work clothes, drawn over the basic outfit: 1 police, 2 port, 3 cafe, 4 supermarket, 5 post, 6 bus, 7 ambulance, 8 doctor, 9 soldier. From 32 on: ordinary clothes of the people of the town.</summary>
    public static partial class CharacterMeshBuilder
    {
        public const byte Police = 1;
        public const byte Port = 2;
        public const byte Cafe = 3;
        public const byte Market = 4;
        public const byte Post = 5;
        public const byte Bus = 6;
        public const byte Medic = 7;
        public const byte Doctor = 8;
        public const byte Soldier = 9;

        public static readonly Color32 Navy = new Color32(30, 38, 62, 255);
        public static readonly Color32 Lime = new Color32(214, 226, 64, 255);
        public static readonly Color32 Orange = new Color32(236, 118, 36, 255);
        public static readonly Color32 Silver = new Color32(206, 212, 216, 255);
        public static readonly Color32 Green = new Color32(58, 104, 76, 255);
        private static readonly Color32 Blue = new Color32(54, 104, 168, 255);
        public static readonly Color32 Red = new Color32(196, 66, 48, 255);
        public static readonly Color32 White = new Color32(232, 230, 224, 255);

        public static readonly Color32 Teal = new Color32(28, 122, 128, 255);

        public static readonly Color32 Olive = new Color32(74, 82, 54, 255);

        private static void Dress(byte uniform)
        {
            if (uniform >= TownClothes)
            {
                Shirt = Shirts[(uniform - TownClothes) % Shirts.Length];
                Trousers = Bottoms[(uniform - TownClothes) / Shirts.Length % Bottoms.Length];
                return;
            }
            if (uniform == Medic)
            {
                Shirt = Yellow;
                Trousers = new Color32(28, 52, 92, 255);
                return;
            }
            if (uniform == Soldier)
            {
                Shirt = Olive;
                Trousers = new Color32(66, 72, 50, 255);
                return;
            }
            if (uniform == Doctor)
            {
                Shirt = new Color32(96, 156, 176, 255);
                Trousers = new Color32(78, 134, 154, 255);
                return;
            }
            Shirt = uniform == Police ? Navy : uniform == Port ? new Color32(70, 82, 98, 255) : uniform == Cafe ? White : uniform == Market ? Blue : uniform == Post ? Red : uniform == Bus ? Teal : OwnShirt;
            Trousers = uniform == Police ? new Color32(24, 28, 42, 255) : uniform == Port ? new Color32(56, 64, 80, 255) : uniform == Bus ? Navy : OwnTrousers;
        }

        private static void WorkClothes(byte uniform, Build b)
        {
            if (uniform == 0)
            {
                return;
            }
            Kit.SetBone((int)Bone.Spine);
            if (uniform >= TownClothes)
            {
                OverClothes(uniform - TownClothes, b);
                return;
            }
            switch (uniform)
            {
                case Medic:
                    Band(b, 1.27f, 0.05f, Silver);
                    Band(b, 1.14f, 0.04f, Silver);
                    Kit.Box(new Vector3(0.09f, 1.37f, b.depth * 1.05f), new Vector3(0.05f, 0.016f, 0.012f), Green);
                    Kit.Box(new Vector3(0.09f, 1.37f, b.depth * 1.05f), new Vector3(0.016f, 0.05f, 0.013f), Green);
                    break;
                case Doctor:
                    Band(b, 1.2f, 0.34f, White, 0.006f);
                    Kit.Box(new Vector3(0f, 1.24f, b.depth * 1.02f + 0.012f), new Vector3(0.09f, 0.28f, 0.012f), Shirt);
                    Kit.Box(new Vector3(0.09f, 1.32f, b.depth * 1.05f + 0.01f), new Vector3(0.05f, 0.03f, 0.012f), Green);
                    Kit.SetBone((int)Bone.Hips);
                    Kit.Tapered(new Vector3(0f, 0.8f, 0f), new Vector2(b.waist + 0.04f, b.depth + 0.035f), new Vector3(0f, 1.05f, 0f), new Vector2(b.waist + 0.016f, b.depth + 0.012f), White);
                    break;
                case Police:
                    Band(b, 1.27f, 0.06f, Lime);
                    Kit.Box(new Vector3(-0.09f, 1.36f, b.depth * 1.05f), new Vector3(0.05f, 0.04f, 0.012f), Silver);
                    Kit.Box(new Vector3(0.09f, 1.36f, b.depth * 1.05f), new Vector3(0.09f, 0.022f, 0.012f), White);
                    Kit.SetBone((int)Bone.Hips);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Kit.Box(new Vector3(s * (b.waist + 0.02f), 0.95f, 0.02f), new Vector3(0.045f, 0.12f, 0.08f), Belt);
                    }
                    Cap(Navy, new Color32(16, 18, 28, 255));
                    break;
                case Soldier:
                    Band(b, 1.24f, 0.3f, new Color32(58, 62, 42, 255));
                    Kit.SetBone((int)Bone.Head);
                    Kit.Tapered(new Vector3(0f, 1.67f, -0.005f), new Vector2(0.12f, 0.135f), new Vector3(0f, 1.8f, -0.005f), new Vector2(0.075f, 0.085f), new Color32(62, 68, 46, 255));
                    break;
                case Port:
                    Band(b, 1.24f, 0.3f, Orange);
                    Band(b, 1.2f, 0.035f, Silver, 0.008f);
                    Band(b, 1.31f, 0.035f, Silver, 0.008f);
                    Kit.SetBone((int)Bone.Head);
                    Kit.Tapered(new Vector3(0f, 1.69f, -0.005f), new Vector2(0.115f, 0.13f), new Vector3(0f, 1.79f, -0.005f), new Vector2(0.07f, 0.08f), Lime);
                    Kit.Box(new Vector3(0f, 1.695f, 0.03f), new Vector3(0.23f, 0.014f, 0.3f), Lime);
                    break;
                case Cafe:
                    Apron(b, Green);
                    break;
                case Market:
                    Apron(b, new Color32(238, 190, 62, 255));
                    break;
                case Post:
                    Band(b, 1.27f, 0.05f, Silver);
                    Cap(Red, new Color32(120, 34, 26, 255));
                    break;
                case Bus:
                    Kit.Box(new Vector3(0f, 1.3f, b.depth * 1.05f), new Vector3(0.05f, 0.2f, 0.012f), Navy);
                    Kit.Box(new Vector3(0.09f, 1.36f, b.depth * 1.05f), new Vector3(0.08f, 0.022f, 0.012f), White);
                    Cap(Navy, Teal);
                    break;
            }
        }

        /// <summary>A strip all around the chest.</summary>
        private static void Band(Build b, float y, float tall, Color32 color, float extra = 0f)
        {
            float low = (y - tall * 0.5f - 1.02f) / 0.37f;
            float high = (y + tall * 0.5f - 1.02f) / 0.37f;
            Vector2 bottom = new Vector2(b.waist, b.depth * 0.95f);
            Vector2 top = new Vector2(b.shoulder, b.depth * 1.05f);
            Vector2 grow = Vector2.one * (0.008f + extra);
            Kit.Tapered(new Vector3(0f, y - tall * 0.5f, 0f), Vector2.Lerp(bottom, top, low) + grow, new Vector3(0f, y + tall * 0.5f, 0f), Vector2.Lerp(bottom, top, high) + grow, color);
        }

        private static void Apron(Build b, Color32 color)
        {
            Kit.Box(new Vector3(0f, 1.2f, b.depth * 1.02f + 0.004f), new Vector3(b.waist * 1.3f, 0.3f, 0.012f), color);
            Kit.SetBone((int)Bone.Hips);
            Kit.Box(new Vector3(0f, 0.88f, b.depth + 0.012f), new Vector3(b.waist * 2f + 0.02f, 0.36f, 0.014f), color);
            Kit.Box(new Vector3(0f, 1.03f, 0f), new Vector3(b.waist * 2f + 0.03f, 0.03f, b.depth * 2f + 0.03f), color);
        }

        private static void Cap(Color32 color, Color32 brim)
        {
            Kit.SetBone((int)Bone.Head);
            Kit.Tapered(new Vector3(0f, 1.69f, -0.005f), new Vector2(0.105f, 0.12f), new Vector3(0f, 1.765f, -0.005f), new Vector2(0.112f, 0.125f), color);
            Kit.Box(new Vector3(0f, 1.695f, 0.14f), new Vector3(0.17f, 0.012f, 0.09f), brim);
        }
    }
}
