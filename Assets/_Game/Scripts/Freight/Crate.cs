using System;
using System.Collections.Generic;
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

        /// <summary>Since when it stands outside. Null for one that is not outside, or that waits until its owner has been in the city.</summary>
        public DateTime? since;

        /// <summary>The piece of furniture that is packed in it with its colours and contents (above zero), or the fitting of a company (below zero). 0 for ordinary goods.</summary>
        public long piece;

        // ---- not stored: worked out from the place

        /// <summary>For one on the ground: the home, or the room of a company, that it stands in. 0 = outside.</summary>
        public int inside;

        /// <summary>Where the index of crates has it now.</summary>
        internal List<Crate> byCompany;
        internal List<Crate> byHolder;
        internal List<Crate> byCell;
        internal List<Crate> byOrder;
        internal Vector3 seen;

        public bool Outside => place == CratePlace.Ground && inside == 0;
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
