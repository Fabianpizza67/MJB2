namespace CityGame.Vehicles
{
    /// <summary>
    /// Whether the screens and the radio of one car have power. They do while the engine runs or accessory mode is on, and for a grace time
    /// after that, so a stalled engine that is started again soon never interrupts the radio. Only the server decides with it. No objects,
    /// so the tests can check every case.
    /// </summary>
    public struct CarPower
    {
        private float left;

        /// <summary>Seconds the screens still stay on without the engine.</summary>
        public float Left => left;

        /// <summary>One step. True = the screens and the radio have power.</summary>
        public bool Step(bool engineOn, bool accessory, float dt, float graceSeconds)
        {
            if (engineOn || accessory)
            {
                left = graceSeconds;
                return true;
            }
            if (left > graceSeconds)
            {
                left = graceSeconds;
            }
            left = left > dt ? left - dt : 0f;
            return left > 0f;
        }

        /// <summary>Somebody sat down in front or touched the dark screen: it comes on for the grace time.</summary>
        public void Wake(float graceSeconds)
        {
            left = graceSeconds;
        }
    }
}
