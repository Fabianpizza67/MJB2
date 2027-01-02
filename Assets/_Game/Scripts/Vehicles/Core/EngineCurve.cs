using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How an engine gives its strength over its speed.</summary>
    public enum TorqueKind : byte
    {
        Petrol = 0,
        /// <summary>Strong high up, weak at low revs.</summary>
        Sport = 1,
        /// <summary>Strong from low revs, out of breath early: vans, trucks and tractors.</summary>
        Diesel = 2,
        Electric = 3
    }

    /// <summary>
    /// The torque of an engine as a share of its best, for its speed as a share of the redline. A pure table: the same on the server and for the driver.
    /// Together with the gear this decides how hard a car pulls, so a high gear at low speed has nothing to give.
    /// </summary>
    public static class EngineCurve
    {
        private const int Steps = 20;

        // Every 5 % of the redline, from standing still to the redline itself.
        private static readonly float[] PetrolTorque =
            { 0f, 0.16f, 0.36f, 0.5f, 0.61f, 0.7f, 0.78f, 0.85f, 0.9f, 0.94f, 0.97f, 0.99f, 1f, 1f, 0.99f, 0.97f, 0.945f, 0.91f, 0.865f, 0.8f, 0.72f };

        private static readonly float[] SportTorque =
            { 0f, 0.14f, 0.3f, 0.41f, 0.5f, 0.58f, 0.65f, 0.72f, 0.78f, 0.84f, 0.89f, 0.93f, 0.96f, 0.985f, 1f, 1f, 0.99f, 0.97f, 0.945f, 0.9f, 0.84f };

        private static readonly float[] DieselTorque =
            { 0f, 0.08f, 0.22f, 0.4f, 0.58f, 0.74f, 0.86f, 0.94f, 0.98f, 1f, 1f, 1f, 0.99f, 0.98f, 0.96f, 0.935f, 0.9f, 0.86f, 0.81f, 0.75f, 0.66f };

        private static readonly float[][] Tables = { PetrolTorque, SportTorque, DieselTorque };
        private static readonly float[] BestPower = { Most(PetrolTorque), Most(SportTorque), Most(DieselTorque) };

        public static TorqueKind Parse(string text, TorqueKind otherwise)
        {
            switch ((text ?? string.Empty).ToLowerInvariant())
            {
                case "petrol": return TorqueKind.Petrol;
                case "sport": return TorqueKind.Sport;
                case "diesel": return TorqueKind.Diesel;
                default: return otherwise;
            }
        }

        /// <summary>0..1 of the best torque at this share of the redline. An electric motor is not asked: its pull follows from its power alone.</summary>
        public static float Torque(TorqueKind kind, float revs)
        {
            if (kind == TorqueKind.Electric)
            {
                return 1f;
            }
            float[] table = Tables[(int)kind];
            float at = Mathf.Clamp01(revs) * Steps;
            int low = Mathf.Min((int)at, Steps - 1);
            return Mathf.Lerp(table[low], table[low + 1], at - low);
        }

        /// <summary>The best torque in newton metre of an engine with this power (W) at its best and this redline.</summary>
        public static float Best(TorqueKind kind, float power, float redlineRpm)
        {
            return power / ((kind == TorqueKind.Electric ? 1f : BestPower[(int)kind]) * redlineRpm * (2f * Mathf.PI / 60f));
        }

        private static float Most(float[] table)
        {
            float most = 0f;
            for (int i = 0; i <= Steps; i++)
            {
                most = Mathf.Max(most, table[i] * i / Steps);
            }
            return most;
        }
    }
}
