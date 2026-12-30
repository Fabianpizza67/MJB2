using CityGame.Rides;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Server: a police car that leaves its lane: it follows somebody, and afterwards finds back to the lane.</summary>
    public sealed class ChaseBrain
    {
        /// <summary>A strong car with good tyres. It obeys the same walls as everybody.</summary>
        public static readonly RideSpec Spec = new RideSpec
        {
            topSpeed = 38f, reverseSpeed = 5f, acceleration = 7f, braking = 10f, roll = 1f, hills = 2f, front = 1.35f, rear = -1.35f, maxSteer = 36f, steerSpeed = 170f, sideGrip = 9f, footTurn = 0f, width = 1.8f,
            height = 1.5f, back = -2.35f, nose = 2.35f, stepUp = 0.3f, stepDown = 0.8f, falls = false, wobble = 0f
        };

        public RideState state;
        public RideWorld world;
        public float rest;
        public float thinkIn;
        public float reverse;

        /// <summary>Where the wheel goes while it reverses.</summary>
        public float backTurn;
        public float stuck;
        public int stuckTimes;
        public bool direct;
        public readonly RoadRoute route = new RoadRoute();

        /// <summary>Metres to keep, and how hard it drives (0 to 1).</summary>
        public float keep = 7f;
        public float effort = 1f;
        public bool returns;
        public TownCase work;

        /// <summary>While they search: where this car has a look now, and until when.</summary>
        public Vector3? look;
        public double lookUntil;

        /// <summary>It brings somebody to a door that no lane goes past: calmly, over the last bit of road.</summary>
        public Vector3? drop;

        /// <summary>Officers in the car besides the driver, who always stays behind the wheel.</summary>
        public int crew = Crew;
        public const int Crew = 2;

        /// <summary>The next one may get out from here on.</summary>
        public double outAt;

        /// <summary>It waits this long for officers who run back to it.</summary>
        public double waitsUntil;

        /// <summary>It stands across a road.</summary>
        public bool blocks;
    }

    public enum CaseStep : byte
    {
        /// <summary>Blue lights behind the driver: stop, please.</summary>
        Signal = 0,
        /// <summary>The driver stopped, an officer walks up.</summary>
        Talk = 1,
        Chase = 2
    }

    /// <summary>One player the police of the town are busy with.</summary>
    public sealed class TownCase
    {
        public ulong client;
        public long owner;
        public CaseStep step;
        public double since;
        public double stepSince;
        public double seenAt;
        public Vector3 lastPlace;

        /// <summary>How they moved when they were last seen.</summary>
        public Vector3 lastWay;
        /// <summary>Where they were a frame ago, to know how fast somebody on foot goes.</summary>
        public Vector3 before;
        public Vector3 pace;

        /// <summary>Nobody sees them: the cars search around <see cref="lastPlace"/>.</summary>
        public bool searching;
        public Vector3 stoppedAt;
        public bool serious;

        /// <summary>See <see cref="PoliceForce.Level"/>, and how many seconds they have been running.</summary>
        public int level = 1;
        public float ran;

        /// <summary>Cars of the army that were sent, when the next one may come, and when they last warned that they shoot.</summary>
        public int army;
        public double armyAt;
        public double warnedAt = -1000d;

        // How they looked when somebody last saw them: another car or other clothes help when nobody was looking.
        public long carSeen;
        public int clothesSeen;
        public bool disguised;

        // Getting somebody out of a car that stands still.
        public int door;
        public double doorAt;

        // The dog, and where somebody walked.
        public TownAgent dog;
        public double dogAgain;
        public readonly System.Collections.Generic.List<Vector3> trail = new System.Collections.Generic.List<Vector3>(64);
        public int trailFrom;
        public double trailAt;

        public TownAgent helicopter;
        public double helicopterUntil;
        public double helicopterAgain;
        public double blockAgain;
        public int blocks;
        public double joinAt;
        public double talksSince;
        public float stands;
        public float caught;
        public double backupAt;
        public readonly System.Collections.Generic.List<TownAgent> units = new System.Collections.Generic.List<TownAgent>(4);
        public readonly System.Collections.Generic.List<TownAgent> officers = new System.Collections.Generic.List<TownAgent>(4);
        public readonly System.Collections.Generic.List<string> offences = new System.Collections.Generic.List<string>(4);
        public readonly System.Collections.Generic.List<long> cents = new System.Collections.Generic.List<long>(4);
    }
}
