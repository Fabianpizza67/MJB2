using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Town
{
    public enum WalkState : byte
    {
        Walk = 0,
        /// <summary>At the kerb, until the light or the traffic lets them.</summary>
        Wait = 1,
        /// <summary>To their place in a group, and then in it.</summary>
        Chat = 2,
        Bench = 3,
        /// <summary>Into a shop, looking around there, and out again.</summary>
        Visit = 4,
        Flee = 5,
        /// <summary>On the phone with the police.</summary>
        Call = 6,
        Scared = 7,
        Down = 8,
        /// <summary>Told what to do from outside: police and medics.</summary>
        Orders = 9,
        /// <summary>In a hospital bed: does nothing at all.</summary>
        Bed = 10
    }

    /// <summary>A few people who stand and talk.</summary>
    public sealed class TownGroup
    {
        public readonly List<TownAgent> members = new List<TownAgent>(3);
        public Vector3 middle;
        public double until;
        public double turnAt;
        public TownAgent speaks;
    }

    /// <summary>Server: what a person of the town is up to.</summary>
    public sealed class WalkBrain
    {
        public WalkState state;

        /// <summary>The link they walk on: from one place on the pavement to the next.</summary>
        public int from = -1;
        public int to = -1;
        public bool crossing;
        public int arm = -1;

        /// <summary>Metres per second when nothing is the matter, and metres to the right of the line.</summary>
        public float pace = 1.3f;
        public float side = 0.35f;

        /// <summary>Pushed off the line by somebody in the way.</summary>
        public Vector3 aside;
        public float feelIn;
        public float floor;
        public double until;
        public double nextIdea;
        public double nextEmote;

        // Somebody honks: where they go to be out of the way, from when on, and how long they stay there.
        public Vector3 waySpot;
        public double wayFrom;
        public double wayUntil;

        // A group, a bench or a shop.
        public TownGroup group;
        public Vector3 spot;
        public int seat = -1;
        public int visit = -1;
        public int step;

        // Danger.
        public Vector3 danger;
        public TownIncident incident;
        public bool calls;
        public float reaction;
        public float carFor;

        // Hit by something.
        public Vector3 slide;
        public bool helped;

        // Orders (police, medics).
        public Vector3 goal;
        public float hurry;
        public float faceYaw;
        public bool there;

        /// <summary>Finds the way round houses to the goal. Null: straight on.</summary>
        public FootRoute route;
    }

    /// <summary>Something that happened in the street and that people and police of the town react to.</summary>
    public sealed class TownIncident
    {
        public string kind;
        public Vector3 at;
        public double time;

        /// <summary>The account of who did it, or 0.</summary>
        public long actor;
        public ulong client;
        public int witnesses;
        public bool reported;
    }
}
