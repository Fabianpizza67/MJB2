namespace CityGame.Characters.Animation
{
    /// <summary>
    /// A pose added from outside the animator: driving a vehicle, a job's tool, a held object. Layers run after the
    /// built-in ones (movement, air, sitting, holding, emotes) and before the head looks around, in the order they were
    /// added. Write only the bones that matter into the given pose; it is blended in with <see cref="Weight"/>.
    /// </summary>
    public interface IPoseLayer
    {
        /// <summary>0 = no effect, 1 = this pose fully. Change it smoothly to avoid pops.</summary>
        float Weight { get; }

        /// <param name="pose">Starts as the pose so far; change the bones this layer controls.</param>
        /// <param name="time">Seconds since the animator started (for cycles).</param>
        void Write(PoseBuffer pose, in AnimInputs inputs, float time);
    }
}
