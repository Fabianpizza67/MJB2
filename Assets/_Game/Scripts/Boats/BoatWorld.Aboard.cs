using CityGame.Life;
using CityGame.Player.Movement;
using CityGame.Vehicles;
using CityGame.World;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>Getting on and off. Somebody at the helm needs a key; others can come along when the boat is not locked.</summary>
    public sealed partial class BoatWorld
    {
        public static bool HasKey(BoatEntry b, long owner)
        {
            return owner != 0 && (b.owner == owner || b.keys.Contains(owner));
        }

        public BoatEntry AboardOf(ulong client, out int seat)
        {
            foreach (BoatEntry b in boats.Values)
            {
                seat = b.crew.SeatOf(client);
                if (seat >= 0)
                {
                    return b;
                }
            }
            seat = -1;
            return null;
        }

        private static void Crew(BoatEntry b, BoatCrew crew)
        {
            b.crew = crew;
            if (b.net != null)
            {
                b.net.ServerCrew(crew);
            }
        }

        /// <summary>Null when it worked, else why not. The caller has checked that the player is close.</summary>
        public string Enter(ulong client, BoatEntry b)
        {
            LifePlayer player = life.Player(client);
            string no = life.Blocked(client);
            if (player == null || b == null || b.sunk || no != null)
            {
                return no ?? "Not now.";
            }
            if (AboardOf(client, out _) != null)
            {
                return null;
            }
            bool key = HasKey(b, player.owner);
            if (b.locked && !key)
            {
                return "The boat is locked.";
            }
            if (b.Spec.walkers > 0)
            {
                int place = FreeWalker(b);
                if (place < 0)
                {
                    return "It is full on board.";
                }
                BoatCrew crew = b.crew;
                crew[place] = client;
                Crew(b, crew);
                return key ? "Welcome on board. The helm is inside, the bed is down the stairs." : "Welcome on board.";
            }
            for (int i = 0; i < b.Spec.seats.Length; i++)
            {
                if (b.crew[i] == BoatCrew.Empty && (i > 0 || key))
                {
                    BoatCrew crew = b.crew;
                    crew[i] = client;
                    Crew(b, crew);
                    life.Notify(player.owner, LifeView.Task);
                    return i == 0 ? "You are at the helm. Steer it like a car." : null;
                }
            }
            return key || b.crew[0] != BoatCrew.Empty ? "There is no free place." : "There is no free place. Only somebody with a key can take the helm.";
        }

        public string Exit(ulong client, bool force)
        {
            BoatEntry b = AboardOf(client, out int seat);
            if (b == null)
            {
                return null;
            }
            if (!force && StandUp(client, b, seat))
            {
                return null;
            }
            if (!force && Mathf.Abs(b.pose.speed) > 3f)
            {
                return "Slow down first.";
            }
            Off(client, b, seat, null);
            return null;
        }

        /// <summary>Off the boat, to a spot or to the nearest place to stand.</summary>
        private void Off(ulong client, BoatEntry b, int seat, Vector3? spot)
        {
            BoatCrew crew = b.crew;
            crew[seat] = BoatCrew.Empty;
            bool empty = crew.Count == 0;
            if (empty)
            {
                Moor(b);
            }
            // Moved out first, then the seat is free: nobody ever stands inside the hull.
            life.PutBeside(client, spot ?? OutSpot(b));
            Crew(b, crew);
            LifePlayer player = life.Player(client);
            if (player != null)
            {
                life.Notify(player.owner, LifeView.Task);
            }
            if (empty)
            {
                Store(b);
            }
        }

        /// <summary>The last one leaves: next to a dock it is tied up, elsewhere the anchor goes down.</summary>
        private void Moor(BoatEntry b)
        {
            int dock = DockAt(b.pose, DockReach);
            BoatPose at = b.pose;
            at.speed = 0f;
            at.turning = 0f;
            at.slip = 0f;
            if (dock >= 0 && Mathf.Abs(b.pose.speed) < 3f && World.Coast.CoastData.Current.docks[dock + 3] >= b.Spec.length && DockFree(dock, b))
            {
                at = DockPose(dock);
            }
            Put(b, at);
            SetAnchor(b, dock < 0);
        }

        private static void Put(BoatEntry b, BoatPose at)
        {
            b.pose = at;
            if (b.net != null)
            {
                b.net.ServerPlace(at);
            }
        }

        public void EmptyBoat(BoatEntry b, bool force)
        {
            for (int i = 0; i < BoatCrew.Max; i++)
            {
                if (b.crew[i] != BoatCrew.Empty)
                {
                    Exit(b.crew[i], force);
                }
            }
        }

        /// <summary>The nearest quay, pier or beach a step away, else in the water beside the boat.</summary>
        public static Vector3 OutSpot(BoatEntry b)
        {
            BoatSpec spec = b.Spec;
            Quaternion turn = Quaternion.Euler(0f, b.pose.yaw, 0f);
            Vector3 best = Vector3.zero;
            float near = float.MaxValue;
            for (int i = 0; i < 48; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                float reach = 0.8f + i / 12 * 0.9f;
                Vector3 local = new Vector3(Mathf.Sin(a) * (spec.width * 0.5f + reach), 0f, Mathf.Cos(a) * (spec.length * 0.5f + reach));
                Vector3 p = b.At + turn * local;
                if (reach < near && DryStand(p, out Vector3 ground))
                {
                    near = reach;
                    best = ground;
                }
            }
            if (near < float.MaxValue)
            {
                return best;
            }
            Vector3 swim = b.At + turn * new Vector3(spec.width * 0.5f + 0.7f, 0f, 0f);
            swim.y = MapLayout.WaterLevel - SwimRules.FloatDepth;
            return swim;
        }

        private static bool DryStand(Vector3 p, out Vector3 ground)
        {
            ground = p;
            if (!Physics.Raycast(new Vector3(p.x, 2.4f, p.z), Vector3.down, out RaycastHit hit, 3f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore)
                || hit.point.y < MapLayout.WaterLevel + 0.03f || hit.normal.y < 0.6f || hit.collider.GetComponentInParent<Unity.Netcode.NetworkObject>() != null)
            {
                return false;
            }
            ground = hit.point + Vector3.up * 0.05f;
            return !Physics.CheckCapsule(ground + Vector3.up * 0.45f, ground + Vector3.up * 1.45f, 0.33f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
        }
    }
}
