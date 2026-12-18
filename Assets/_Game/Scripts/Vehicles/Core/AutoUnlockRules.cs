namespace CityGame.Vehicles
{
    public enum AutoUnlockAction : byte
    {
        None = 0,
        Unlock = 1,
        Lock = 2
    }

    /// <summary>
    /// When the brand app opens and closes a car by itself. It acts only when its owner arrives or leaves, so a car that the owner locks
    /// by hand while standing next to it stays locked. Between the two distances nothing changes, so it never flickers.
    /// </summary>
    public static class AutoUnlockRules
    {
        public const float UnlockMetres = 3f;
        public const float LockMetres = 5f;

        /// <param name="wasNear">What <paramref name="near"/> was the last time (kept per car by the server).</param>
        /// <param name="distance">From the owner to the side of the car; infinity when the owner is not in the game.</param>
        public static AutoUnlockAction Decide(bool locked, bool occupied, float distance, bool wasNear, out bool near)
        {
            near = wasNear;
            if (distance <= UnlockMetres)
            {
                near = true;
                return !wasNear && locked ? AutoUnlockAction.Unlock : AutoUnlockAction.None;
            }
            // Somebody is still inside: wait with leaving, so the car locks once it is empty.
            if (distance > LockMetres && wasNear && !occupied)
            {
                near = false;
                return locked ? AutoUnlockAction.None : AutoUnlockAction.Lock;
            }
            return AutoUnlockAction.None;
        }
    }
}
