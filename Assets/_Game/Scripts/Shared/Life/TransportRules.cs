using System;

namespace CityGame.Life
{
    /// <summary>The police car and the ambulance of the town that drive somebody: the "transport" part of life.config.json. Every number is also in the F10 panel (tab Rules, "Police and ambulance rides").</summary>
    [Serializable]
    public sealed class TransportRules
    {
        [Rule(0, 1, "1: the police drive prisoners to their cell, 0: they are there at once")]
        public int drive_prisoners = 1;
        [Rule(0, 1, "1: the ambulance of the town drives people to the hospital, 0: they are there at once")]
        public int drive_patients = 1;
        [Rule(0, 1, "1: a badly hurt prisoner goes to the hospital first")]
        public int hospital_first = 1;
        [Rule(0, 1, "1: the police car drives with blue lights and does not wait for a red light, 0: like everybody")]
        public int blue_lights = 1;
        [Rule(5, 300, "seconds that a car may take to come. After that one stands in the nearest street")]
        public float car_wait_seconds = 40f;
        [Rule(3, 120, "seconds to walk to the car or to the door. After that they are there")]
        public float walk_seconds = 22f;
        [Rule(5, 300, "seconds without getting closer until the driver pushes through; twice this: with the siren, also past a red light")]
        public float stuck_seconds = 20f;
        [Rule(20, 1800, "seconds without getting closer until somebody is put at the end of the ride")]
        public float give_up_seconds = 90f;
        [Rule(1, 60, "minutes that a ride takes at most, whatever happens")]
        public float most_minutes = 8f;

        public void Limit()
        {
            RuleFields.Limit(this);
            give_up_seconds = Math.Max(give_up_seconds, stuck_seconds * 2f + 10f);
        }
    }
}
