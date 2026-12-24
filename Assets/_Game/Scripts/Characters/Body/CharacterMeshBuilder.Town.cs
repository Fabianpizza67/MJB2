using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>Clothes of the people of the town: one number is a shirt, trousers and something over it.</summary>
    public static partial class CharacterMeshBuilder
    {
        public const byte TownClothes = 32;

        private static readonly Color32 Yellow = new Color32(238, 200, 58, 255);

        private static readonly Color32[] Shirts =
        {
            new Color32(92, 116, 134, 255), new Color32(148, 62, 58, 255), new Color32(214, 208, 194, 255), new Color32(58, 74, 62, 255), new Color32(40, 42, 48, 255), new Color32(198, 156, 74, 255),
            new Color32(76, 108, 156, 255), new Color32(156, 118, 134, 255), new Color32(118, 126, 98, 255), new Color32(226, 226, 222, 255), new Color32(92, 70, 98, 255), new Color32(178, 104, 66, 255)
        };

        private static readonly Color32[] Bottoms =
        {
            new Color32(50, 58, 78, 255), new Color32(34, 36, 42, 255), new Color32(94, 84, 70, 255), new Color32(72, 92, 122, 255), new Color32(112, 112, 112, 255), new Color32(66, 50, 44, 255)
        };

        /// <summary>Nothing, an open coat down to the thighs, or a thick scarf with a bag on one shoulder.</summary>
        private static void OverClothes(int number, Build b)
        {
            int over = number / (Shirts.Length * Bottoms.Length) % 3;
            Color32 color = Bottoms[(number * 5 + 1) % Bottoms.Length];
            if (over == 1)
            {
                Band(b, 1.2f, 0.34f, color, 0.006f);
                Kit.Box(new Vector3(0f, 1.2f, b.depth * 1.02f + 0.012f), new Vector3(0.05f, 0.34f, 0.012f), Shirt);
                Kit.SetBone((int)Bone.Hips);
                Kit.Tapered(new Vector3(0f, 0.8f, 0f), new Vector2(b.waist + 0.04f, b.depth + 0.035f), new Vector3(0f, 1.05f, 0f), new Vector2(b.waist + 0.016f, b.depth + 0.012f), color);
            }
            else if (over == 2)
            {
                Color32 wool = Shirts[(number * 7 + 3) % Shirts.Length];
                Kit.Tapered(new Vector3(0f, 1.4f, 0.005f), new Vector2(0.1f, 0.095f), new Vector3(0f, 1.475f, 0.005f), new Vector2(0.078f, 0.08f), wool);
                Kit.Box(new Vector3(0.055f, 1.29f, b.depth * 1.05f + 0.008f), new Vector3(0.06f, 0.24f, 0.02f), wool);
                Kit.SetBone((int)Bone.Hips);
                Kit.Box(new Vector3(-b.waist - 0.06f, 0.96f, 0f), new Vector3(0.08f, 0.24f, 0.26f), color);
            }
        }
    }
}
