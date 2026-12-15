namespace CityGame.Characters.Animation
{
    /// <summary>
    /// The bones of every character. Each bone is a pivot in the body (hips, spine, neck, shoulders, elbows, hips, knees);
    /// every vertex of the body mesh follows exactly one bone. Left and right are the character's own sides (+X is right).
    /// Rotations are relative to the parent bone, with every bone upright at rest: a negative X angle swings a leg or arm
    /// forward, a positive X angle bends a knee or tilts the head down.
    /// </summary>
    public enum Bone
    {
        Hips = 0,
        Spine = 1,
        Head = 2,
        UpperArmLeft = 3,
        ForearmLeft = 4,
        UpperArmRight = 5,
        ForearmRight = 6,
        ThighLeft = 7,
        ShinLeft = 8,
        ThighRight = 9,
        ShinRight = 10
    }

    public static class CharacterBones
    {
        public const int Count = 11;

        /// <summary>Parent of each bone; -1 is the model itself.</summary>
        public static readonly int[] Parents = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 0, 9 };

        public static readonly string[] Names =
        {
            "Hips", "Spine", "Head", "UpperArm.L", "Forearm.L", "UpperArm.R", "Forearm.R", "Thigh.L", "Shin.L", "Thigh.R", "Shin.R"
        };

        /// <summary>Height of the hip joint above the soles at the reference height, used to scale strides.</summary>
        public const float LegLength = 0.9f;
    }
}
