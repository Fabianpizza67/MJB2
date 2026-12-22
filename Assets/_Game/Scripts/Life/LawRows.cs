using System;

namespace CityGame.Life
{
    public sealed class Fine
    {
        public long id;
        public long owner;
        public string offence;
        public long cents;
        public string place;
        public string officer;
        public DateTime at;
        public float secondsLeft;

        /// <summary>0 open, 1 paid, 2 taken back or served.</summary>
        public int status;
        public DateTime? closed;
        public float remindIn;
    }

    public sealed class CrimeRecord
    {
        public long id;
        public long owner;
        public string offence;
        public string note;
        public string officer;
        public DateTime at;
    }

    public sealed class Detention
    {
        public const string AtStation = "station";
        public const string InPrison = "prison";

        public long id;
        public long owner;
        public string reason;
        public string officer;
        public string place;
        public int cell;
        public DateTime from;
        public DateTime until;
        public DateTime? released;
    }

    public sealed class Crime
    {
        public long id;
        public DateTime at;
        public string kind;
        public float x;
        public float z;
        public long actor;
        public long victim;
        public string detail;
    }

    /// <summary>Something that takes a while and stops when somebody walks away.</summary>
    public sealed class Doing
    {
        public string kind;
        public ulong target;
        public string shop;
        public double until;
    }
}
