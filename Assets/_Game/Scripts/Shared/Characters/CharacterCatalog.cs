using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>
    /// Every choice the character creator offers, in one place for the client (labels, colours) and the server
    /// (ranges). Everything is available for every body type and every gender, facial hair included.
    /// </summary>
    public static class CharacterCatalog
    {
        public static readonly string[] BodyTypes = { "Slim", "Average", "Broad" };

        public static readonly string[] SkinToneNames = { "Very light", "Light", "Light beige", "Beige", "Olive", "Tan", "Brown", "Deep brown" };

        public static readonly Color32[] SkinTones =
        {
            new Color32(246, 222, 206, 255), new Color32(236, 200, 176, 255), new Color32(224, 182, 150, 255), new Color32(208, 160, 124, 255),
            new Color32(186, 140, 100, 255), new Color32(160, 112, 78, 255), new Color32(118, 80, 56, 255), new Color32(80, 54, 40, 255)
        };

        /// <summary>A mannequin instead of a person: one pale colour, no hair. Nobody can choose this; it only stands in shops.</summary>
        public const byte Mannequin = 200;
        private static readonly Color32 MannequinColour = new Color32(226, 220, 208, 255);

        public static Color32 SkinOf(CharacterLooks looks)
        {
            return looks.skinTone == Mannequin ? MannequinColour : SkinTones[Mathf.Min(looks.skinTone, (byte)(SkinTones.Length - 1))];
        }

        public static Color32 HairOf(CharacterLooks looks)
        {
            return looks.skinTone == Mannequin ? MannequinColour : HairColors[Mathf.Min(looks.hairColor, (byte)(HairColors.Length - 1))];
        }

        public static Color32 EyesOf(CharacterLooks looks)
        {
            return looks.skinTone == Mannequin ? MannequinColour : EyeColors[Mathf.Min(looks.eyeColor, (byte)(EyeColors.Length - 1))];
        }

        public static readonly string[] FaceShapes = { "Round", "Oval", "Square", "Heart", "Long" };

        public static readonly string[] HairStyles = { "Bald", "Buzz cut", "Short", "Side part", "Quiff", "Bob", "Long", "Ponytail", "Bun", "Curls" };

        public static readonly string[] HairColorNames =
        {
            "Black", "Dark brown", "Brown", "Light brown", "Blond", "Ginger", "Grey", "White", "Blue", "Pink", "Green", "Purple"
        };

        public static readonly Color32[] HairColors =
        {
            new Color32(28, 24, 22, 255), new Color32(58, 40, 30, 255), new Color32(96, 64, 40, 255), new Color32(140, 102, 66, 255),
            new Color32(214, 182, 118, 255), new Color32(170, 82, 40, 255), new Color32(150, 150, 150, 255), new Color32(232, 230, 226, 255),
            new Color32(52, 104, 210, 255), new Color32(232, 112, 170, 255), new Color32(60, 170, 90, 255), new Color32(128, 70, 180, 255)
        };

        /// <summary>The first this many hair colours are natural; the rest are the fun colours.</summary>
        public const int NaturalHairColors = 8;

        public static readonly string[] EyeColorNames = { "Brown", "Dark brown", "Hazel", "Green", "Blue", "Grey" };

        public static readonly Color32[] EyeColors =
        {
            new Color32(110, 70, 40, 255), new Color32(60, 38, 24, 255), new Color32(140, 110, 60, 255), new Color32(70, 130, 80, 255),
            new Color32(70, 120, 190, 255), new Color32(120, 130, 140, 255)
        };

        public static readonly string[] FacialHairStyles = { "None", "Stubble", "Moustache", "Goatee", "Short beard", "Full beard" };

        /// <summary>Shown on the ID card as V (vrouw), M (man) or X, like a Dutch ID.</summary>
        public static readonly string[] Genders = { "Female", "Male", "X" };
        public static readonly string[] GenderLetters = { "V", "M", "X" };

        public const int HeightSteps = 21;
        public const byte DefaultHeight = 10;
        public const float ShortestMetres = 1.55f;
        public const float TallestMetres = 1.95f;

        /// <summary>The width slider. It scales the drawn body only: the collider stays the same for everybody, so wide people pass every door.</summary>
        public const byte NarrowestPercent = 80;
        public const byte WidestPercent = 125;
        public const byte DefaultWidth = 100;

        public static string WidthLabel(byte percent)
        {
            return percent.ToString(System.Globalization.CultureInfo.InvariantCulture) + " %";
        }

        /// <summary>The collider stays this height for everybody, so doors, cars and colliders work the same for every body.</summary>
        public const float ColliderMetres = 1.8f;

        /// <summary>Clothing, accessories and uniforms that exist today: only the basic outfit (0).</summary>
        /// <summary>What somebody can wear out of the closet at home, in the order of the colours in CharacterMeshBuilder.Town.</summary>
        public static readonly string[] TopNames =
        {
            "Blue-grey shirt", "Red shirt", "Cream shirt", "Dark green shirt", "Black shirt", "Yellow shirt", "Blue shirt", "Pink-grey shirt", "Olive shirt", "White shirt", "Purple shirt", "Orange shirt"
        };

        public static readonly string[] BottomNames = { "Dark blue trousers", "Black trousers", "Brown trousers", "Jeans", "Grey trousers", "Dark brown trousers" };

        public const int TopCount = 1;
        public const int BottomCount = 1;
        public const int ShoesCount = 1;
        public const int AccessoryCount = 1;
        public const int UniformCount = 6;

        public static float HeightMetres(byte step)
        {
            int clamped = Mathf.Clamp(step, 0, HeightSteps - 1);
            return ShortestMetres + (TallestMetres - ShortestMetres) * clamped / (HeightSteps - 1);
        }

        /// <summary>Height as people say it: "1.75 m".</summary>
        public static string HeightLabel(byte step)
        {
            return HeightMetres(step).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " m";
        }

        public static string Pick(string[] list, int index)
        {
            return index >= 0 && index < list.Length ? list[index] : "?";
        }
    }
}
