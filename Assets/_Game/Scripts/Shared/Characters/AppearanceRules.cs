namespace CityGame.Characters
{
    /// <summary>The server's check of a character's looks. Anything outside the catalog is refused, never repaired.</summary>
    public static class AppearanceRules
    {
        /// <summary>Null when the looks are allowed, otherwise the reason.</summary>
        public static string Check(CharacterLooks looks)
        {
            if (looks.bodyType >= CharacterCatalog.BodyTypes.Length)
            {
                return "Unknown body type.";
            }
            if (looks.skinTone >= CharacterCatalog.SkinTones.Length)
            {
                return "Unknown skin tone.";
            }
            if (looks.faceShape >= CharacterCatalog.FaceShapes.Length)
            {
                return "Unknown face shape.";
            }
            if (looks.hairStyle >= CharacterCatalog.HairStyles.Length)
            {
                return "Unknown hairstyle.";
            }
            if (looks.hairColor >= CharacterCatalog.HairColors.Length)
            {
                return "Unknown hair colour.";
            }
            if (looks.eyeColor >= CharacterCatalog.EyeColors.Length)
            {
                return "Unknown eye colour.";
            }
            if (looks.facialHair >= CharacterCatalog.FacialHairStyles.Length)
            {
                return "Unknown facial hair.";
            }
            if (looks.height >= CharacterCatalog.HeightSteps)
            {
                return "Height out of range.";
            }
            if (looks.width < CharacterCatalog.NarrowestPercent || looks.width > CharacterCatalog.WidestPercent)
            {
                return "Body width out of range.";
            }
            if (looks.gender >= CharacterCatalog.Genders.Length)
            {
                return "Unknown gender.";
            }
            if (looks.top >= CharacterCatalog.TopCount || looks.bottom >= CharacterCatalog.BottomCount || looks.shoes >= CharacterCatalog.ShoesCount)
            {
                return "Clothes are bought in shops, not chosen here.";
            }
            if (looks.ears >= CharacterCatalog.AccessoryCount || looks.neck >= CharacterCatalog.AccessoryCount
                || looks.wrist >= CharacterCatalog.AccessoryCount || looks.face >= CharacterCatalog.AccessoryCount)
            {
                return "Accessories are not available yet.";
            }
            if (looks.uniform >= CharacterCatalog.UniformCount)
            {
                return "Uniforms come with a job.";
            }
            return null;
        }

        /// <summary>
        /// Copies what the player may choose from <paramref name="chosen"/> and keeps the slots that only the server
        /// hands out (clothing, accessories, uniform) from <paramref name="current"/>.
        /// </summary>
        public static CharacterLooks TakeChoices(CharacterLooks current, CharacterLooks chosen)
        {
            CharacterLooks result = current;
            result.bodyType = chosen.bodyType;
            result.skinTone = chosen.skinTone;
            result.faceShape = chosen.faceShape;
            result.hairStyle = chosen.hairStyle;
            result.hairColor = chosen.hairColor;
            result.eyeColor = chosen.eyeColor;
            result.facialHair = chosen.facialHair;
            result.height = chosen.height;
            result.width = chosen.width;
            result.gender = chosen.gender;
            return result;
        }
    }
}
