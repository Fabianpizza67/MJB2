using System;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>A job on the board of the harbour that nobody has taken. Only in memory: after a restart there are others.</summary>
    public sealed class HaulOffer
    {
        public int id;
        public HaulCargo cargo;
        public HaulPlace place;
        public float km;
        public double until;
    }

    /// <summary>A freight job somebody took, from the board to the delivery. Stored after every step (haul_jobs).</summary>
    public sealed class HaulJob
    {
        /// <summary>A tank is counted in hundredths.</summary>
        public const int TankParts = 100;

        public long id;
        public long owner;

        /// <summary>The company that gets the pay and paid the deposit, 0 for the driver.</summary>
        public long company;
        public HaulCargo cargo;
        public HaulPlace place;
        public float km;
        public int units;
        public float unitKg;
        public bool overload;
        public long pay;
        public long deposit;
        public int loaded;
        public int delivered;

        /// <summary>0 to 100.</summary>
        public float quality = 100f;

        /// <summary>Below zero: too late.</summary>
        public float secondsLeft;
        public long trailer;
        public bool cooling;

        /// <summary>How long the food was warm in a row.</summary>
        public float warm;

        /// <summary>The scales in the road looked at it once.</summary>
        public bool weighed;
        public long thief;
        public DateTime? stolenAt;

        /// <summary>The last time the driver was in the city.</summary>
        public DateTime seenAt;
        public DateTime takenAt;

        // ---- not stored: after a restart a pallet in somebody's hands is back where it came from

        public bool carrying;
        public bool hose;
        public Vector3 hoseAt;
        public float health = -1f;

        /// <summary>The truck that was in front of the trailer a second ago, and how whole it was.</summary>
        public long truckBefore;
        public float truckHealth;

        /// <summary>The forklift that has the load on its forks, or 0.</summary>
        public long lifter;
        public float lifterHealth;

        /// <summary>Seconds that the receiver is busy, or that a forklift stands right.</summary>
        public float busy;
        public SkillGame crane;
        public float saveIn;
        public string told = string.Empty;

        public int InTrailer => loaded - delivered;
        public bool Liquid => cargo.look == 5;
        public bool Big => cargo.look == 3 || cargo.look == 4;
        public bool Full => loaded >= units;

        /// <summary>From the first pallet that is delivered on, nothing is loaded any more.</summary>
        public bool Unloading => Full || delivered > 0;
        public bool Stolen => thief != 0;
        public float Kg => InTrailer * unitKg;
        public string What => cargo.name;

        public void Spoil(float percent)
        {
            quality = Mathf.Clamp(quality - Mathf.Max(0f, percent), 0f, 100f);
        }

        /// <summary>"6 pallets, 6.6 t".</summary>
        public string Size
        {
            get
            {
                string tons = Tons(units * unitKg);
                return Big || Liquid ? tons : units + " pallets, " + tons;
            }
        }

        public static string Tons(float kg)
        {
            return (kg / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " t";
        }
    }

    /// <summary>A truck or trailer that the harbour hired out (haul_rents). Without a person it is the forklift of the yard.</summary>
    public sealed class HaulRent
    {
        public long vehicle;
        public long owner;

        /// <summary>The job it is for, 0 when that is over: then it is fetched.</summary>
        public long job;
        public long paid;
        public DateTime since;

        /// <summary>Not stored: seconds that nobody sat in it.</summary>
        public float idle;
    }
}
