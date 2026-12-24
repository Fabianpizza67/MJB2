using System;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Freight
{
    public enum CratePlace
    {
        Ground = 0,
        Vehicle = 1,
        Carried = 2
    }

    /// <summary>A wooden crate with one kind of goods. What is in it is nowhere else.</summary>
    public sealed class Crate
    {
        public long id;

        /// <summary>Whose goods it are, 0 for nobody's.</summary>
        public long company;
        public string item;
        public int amount;
        public int mark;
        public CratePlace place;

        /// <summary>The number of the vehicle, or the account of who carries it.</summary>
        public long holder;
        public Vector3 at;
        public float yaw;

        /// <summary>The delivery it belongs to, 0 for none.</summary>
        public long freight;
        public DateTime made;
    }

    public enum FreightState
    {
        Asked = 0,
        Accepted = 1,
        Riding = 2
    }

    public enum FreightWay
    {
        Fetch = 0,
        Carrier = 1,
        Board = 2,
        Courier = 3
    }

    /// <summary>
    /// An order from one company to another that is not finished, with the way it travels. Money that waits: <see cref="unit"/> for everything that is not
    /// packed yet, the fee and the guarantee.
    /// </summary>
    public sealed class FreightOrder
    {
        public long id;
        public long seller;
        public long buyer;
        public string item;
        public int amount;
        public long unit;
        public FreightState state;
        public FreightWay way;
        public long carrier;
        public long driver;
        public long fee;
        public long guarantee;
        public int packed;
        public int arrived;
        public int lost;
        public int mark;
        public DateTime made;
        public DateTime due;

        public int Open => amount - packed;
        public int Travelling => packed - arrived - lost;
        public long Waiting => unit * Open + fee + guarantee;
    }

    /// <summary>The back of a vehicle that somebody stands at.</summary>
    public struct CargoSpace
    {
        public long vehicle;
        public string name;
        public int room;

        /// <summary>Not locked, or this person has a key.</summary>
        public bool open;
        public bool hasKey;
    }
}
