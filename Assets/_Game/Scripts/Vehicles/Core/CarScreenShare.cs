using System;
using Unity.Collections;
using Unity.Netcode;

namespace CityGame.Vehicles
{
    /// <summary>
    /// What the centre screen of one car shows, the same for everybody inside: the app that is open, the built-in radio station, the volume
    /// and the navigation goal. One small network variable, so people who sit down later get it too. Personal things (links the player typed
    /// in, brightness, the order of the tiles) are never in it, and neither is anything of a phone: that stays with the driver.
    /// Numbers are stored plus one so that "all zero" is the starting state: home screen, no radio, no goal.
    /// </summary>
    public struct CarScreenShare : INetworkSerializable, IEquatable<CarScreenShare>
    {
        public const int Apps = 6;
        public const float MaxCoordinate = 20000f;
        public const int MaxNameLength = 40;

        /// <summary>0 is the home screen, then the apps in the order of <c>CarTile</c>.</summary>
        public byte pagePlusOne;
        /// <summary>0 is no radio, then the built-in stations in the order of the list.</summary>
        public short stationPlusOne;
        /// <summary>How loud the radio plays in percent.</summary>
        public byte volume;
        public bool hasGoal;
        public float goalX;
        public float goalZ;
        public FixedString64Bytes goalName;

        /// <summary>-1 for the home screen, else the app.</summary>
        public int Page => pagePlusOne - 1;

        /// <summary>-1 for no radio, else the place in the list of built-in stations.</summary>
        public int Station => stationPlusOne - 1;

        public string GoalName => goalName.ToString();

        /// <summary>
        /// What a request from a player becomes. Anything outside the possible values is cut to the nearest one, and a station that is not in
        /// the list stays as it was: -2 as the station means "something personal plays: leave the station as it is".
        /// </summary>
        public static CarScreenShare From(in CarScreenShare before, int page, int station, int volume, bool hasGoal, float goalX, float goalZ, string goalName, int stations)
        {
            CarScreenShare s = before;
            s.pagePlusOne = (byte)(Math.Max(-1, Math.Min(Apps - 1, page)) + 1);
            if (station != -2)
            {
                s.stationPlusOne = (short)(station < 0 || station >= stations ? 0 : station + 1);
            }
            s.volume = (byte)Math.Max(0, Math.Min(100, volume));
            bool finite = hasGoal && IsOk(goalX) && IsOk(goalZ);
            s.hasGoal = finite;
            s.goalX = finite ? goalX : 0f;
            s.goalZ = finite ? goalZ : 0f;
            string clean = finite ? Clean(goalName) : string.Empty;
            s.goalName = new FixedString64Bytes(clean);
            return s;
        }

        private static bool IsOk(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value) && Math.Abs(value) <= MaxCoordinate;
        }

        private static string Clean(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }
            System.Text.StringBuilder text = new System.Text.StringBuilder(Math.Min(name.Length, MaxNameLength));
            for (int i = 0; i < name.Length && text.Length < MaxNameLength; i++)
            {
                if (!char.IsControl(name[i]))
                {
                    text.Append(name[i]);
                }
            }
            return text.ToString().Trim();
        }

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref pagePlusOne);
            serializer.SerializeValue(ref stationPlusOne);
            serializer.SerializeValue(ref volume);
            serializer.SerializeValue(ref hasGoal);
            serializer.SerializeValue(ref goalX);
            serializer.SerializeValue(ref goalZ);
            serializer.SerializeValue(ref goalName);
        }

        public bool Equals(CarScreenShare other)
        {
            return pagePlusOne == other.pagePlusOne && stationPlusOne == other.stationPlusOne && volume == other.volume && hasGoal == other.hasGoal
                && goalX == other.goalX && goalZ == other.goalZ && goalName.Equals(other.goalName);
        }

        public override bool Equals(object obj)
        {
            return obj is CarScreenShare other && Equals(other);
        }

        public override int GetHashCode()
        {
            return pagePlusOne | stationPlusOne << 8 | volume << 16;
        }
    }
}
