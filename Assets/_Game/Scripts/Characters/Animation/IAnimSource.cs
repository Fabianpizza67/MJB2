using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>Something that drives an animated character: fills its inputs and tells where it is.</summary>
    public interface IAnimSource
    {
        /// <summary>Where the character stands, for the distance levels.</summary>
        Transform Anchor { get; }

        /// <summary>The own player: always animated in full.</summary>
        bool IsLocal { get; }

        /// <summary>The body to animate, or null while there is none (not spawned, headless server).</summary>
        CharacterModel Model { get; }

        void FillInputs(ref AnimInputs inputs);
    }
}
