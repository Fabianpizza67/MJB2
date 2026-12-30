using UnityEngine;

namespace CityGame.Town
{
    /// <summary>What a driver does wrong for a moment. Mostly nothing.</summary>
    public enum DriveSlip : byte
    {
        None = 0,
        Speeds = 1,
        LateRed = 2,
        NoIndicator = 3,
        Wanders = 4,
        BrakesLate = 5
    }

    /// <summary>What is in front of a driver.</summary>
    public enum InTheWay : byte
    {
        Nothing = 0,
        /// <summary>Waits or drives like everybody.</summary>
        Traffic = 1,
        /// <summary>Slow, and one may pass it: a bike, a car that stopped for good, something that was left there.</summary>
        Pass = 2,
        Person = 3
    }

    /// <summary>Server: somebody who drives along the lanes: a car, a police car, an ambulance or a bike.</summary>
    public sealed class DriveBrain
    {
        public TownRoads net;
        public bool bike;

        /// <summary>The line it is on, the one before it (its tail can still be there) and the next one.</summary>
        public DrivePiece before;
        public DrivePiece on;
        public DrivePiece next;

        /// <summary>Metres of the nose along <see cref="on"/>.</summary>
        public float s;
        public float speed;
        public float length;
        public float width;
        public float height;
        public float frontOver;
        public float wheelbase;

        /// <summary>What it can reach at most, and how quickly it speeds up.</summary>
        public float top = 1000f;
        public float push = 2.1f;

        /// <summary>A trailer behind it, and the nose of the truck to the tail of that.</summary>
        public TownTow tow;
        public float Whole => tow != null ? tow.rig.Whole : length;

        /// <summary>A semi: the turn after the next, taken together with it because there is no room to wait in between.</summary>
        public DrivePiece then;
        /// <summary>A semi: metres since the bend that it holds ended.</summary>
        public float past;
        /// <summary>Until then the others let it go first at a crossing: it can go now, and that does not last.</summary>
        public double first;
        /// <summary>How long it waits for somebody beside its trailer.</summary>
        public float squeezed;

        /// <summary>Metres to the left of the line, now and where it wants to be.</summary>
        public float aside;
        public float wantAside;
        public bool passing;

        // The driver.
        public float eager = 1f;
        public DriveSlip slip;
        public double slipUntil;
        public double nextSlip;

        // Looking ahead.
        public float lookIn;
        public float clear = 1000f;
        public InTheWay inTheWay;

        /// <summary>The vehicle of the town it waits for, if that is what is in the way.</summary>
        public TownAgent behind;
        public float blocked;
        public double hornAt;
        public bool honks;

        /// <summary>It may drive this bend; nobody whose bend touches it may.</summary>
        public DrivePiece holds;
        public float waits;

        /// <summary>It goes through what is in the way, because it stood there for ages.</summary>
        public bool ghost;
        public double standsUntil;

        // The ground.
        public float feelIn;
        public float floor;

        // On a job: metres to drive to the goal from every crossing, and the place on the lane there.
        public float[] plan;
        public int goalLane = -1;
        public float goalS;
        public bool arrived;
        public bool urgent;

        /// <summary>In a hurry with blue lights but without the siren.</summary>
        public bool quiet;

        public BoxCollider body;
    }

    /// <summary>A vehicle that a player (or the bus line) moves, as the town sees it this frame.</summary>
    public struct TownMover
    {
        public Vector3 at;
        public Vector3 velocity;
        public float speed;
        public float yaw;
        public float halfWidth;
        public float halfLength;
        public Vehicles.VehicleNet car;
        public ulong driver;
        public bool bike;
        public bool bus;

        /// <summary>The driver has the horn down now.</summary>
        public bool honks;
    }
}
