using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// A seated pose made to measure for one body in one seat: how the bones turn and how much the body is squeezed. Made once when
    /// somebody sits down or changes their look, then only blended, so it costs nothing per frame.
    /// </summary>
    public sealed class SeatPose
    {
        public readonly PoseBuffer pose = new PoseBuffer();

        /// <summary>What the model is scaled with on top of its own size (1 = not squeezed).</summary>
        public Vector3 squeeze = Vector3.one;

        /// <summary>Degrees the upper body leans back.</summary>
        public float recline;

        /// <summary>False when even the tightest pose has the head against the roof (the best one is still used).</summary>
        public bool fits;
    }
}
