using System.Collections.Generic;
using CityGame.Life;
using CityGame.Radio;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>What people do on board of a yacht: sit down, take the helm, the anchor, the music, the ladder, and sleep in the cabin.</summary>
    public sealed partial class BoatWorld
    {
        private const float AnchorSpeed = 2f;

        /// <summary>Who logged out in the cabin of which boat.</summary>
        private readonly Dictionary<long, long> beds = new Dictionary<long, long>();

        private void LoadBeds(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.BoatBeds))
            {
                beds[r.Long(0)] = r.Long(1);
            }
        }

        public string Use(ulong client, BoatEntry b, int id)
        {
            if (id >= 1 && id <= b.Spec.seats.Length)
            {
                return Sit(client, b, id - 1);
            }
            switch (id)
            {
                case YachtPlan.Anchor:
                    return Anchor(b);
                case YachtPlan.Ladder:
                    return Overboard(client, b.At + Quaternion.Euler(0f, b.pose.yaw, 0f) * new Vector3(1.3f, 0f, YachtPlan.PlatformEnd - 0.5f));
                case YachtPlan.Music:
                    b.net?.ServerMusic((b.net.Music + 1) % (RadioStations.All.Count + 1));
                    return null;
                case YachtPlan.Bed:
                    return b.Rented ? "A nice bed, but this boat is rented. Sleep at home." : "Log out down here and you wake up here, wherever the boat is by then.";
                default:
                    return id >= YachtPlan.Fish && id < YachtPlan.Fish + YachtPlan.FishingSpots.Length ? "A good spot to fish. There is no fishing yet." : null;
            }
        }

        private string Sit(ulong client, BoatEntry b, int place)
        {
            LifePlayer player = life.Player(client);
            int now = b.crew.SeatOf(client);
            if (player == null || now < 0 || b.crew[place] != BoatCrew.Empty)
            {
                return now < 0 ? null : "Somebody sits there.";
            }
            if (place == 0 && !HasKey(b, player.owner))
            {
                return "Only somebody with a key can take the helm.";
            }
            BoatCrew crew = b.crew;
            crew[now] = BoatCrew.Empty;
            crew[place] = client;
            Crew(b, crew);
            life.Notify(player.owner, LifeView.Task);
            return place > 0 ? null : b.anchored ? "You are at the helm. The anchor is down." : "You are at the helm. Steer it like a car.";
        }

        /// <summary>Up from a seat of a boat with room to walk. Null also when nobody can walk there.</summary>
        private bool StandUp(ulong client, BoatEntry b, int seat)
        {
            int place = seat < b.Spec.seats.Length ? FreeWalker(b) : -1;
            if (place < 0)
            {
                return false;
            }
            BoatCrew crew = b.crew;
            crew[seat] = BoatCrew.Empty;
            crew[place] = client;
            Crew(b, crew);
            LifePlayer player = life.Player(client);
            if (player != null)
            {
                life.Notify(player.owner, LifeView.Task);
            }
            return true;
        }

        private static int FreeWalker(BoatEntry b)
        {
            for (int i = b.Spec.seats.Length; i < b.Spec.Places; i++)
            {
                if (b.crew[i] == BoatCrew.Empty)
                {
                    return i;
                }
            }
            return -1;
        }

        private string Anchor(BoatEntry b)
        {
            if (!b.anchored && Mathf.Abs(b.pose.speed) > AnchorSpeed)
            {
                return "Too fast. Slow down before you drop the anchor.";
            }
            SetAnchor(b, !b.anchored);
            TellAboard(b, b.anchored ? "The anchor is down." : "The anchor is up.");
            return null;
        }

        private static void SetAnchor(BoatEntry b, bool down)
        {
            b.anchored = down && b.Spec.walkers > 0;
            b.net?.ServerAnchor(b.anchored);
        }

        /// <summary>Over the edge or down the ladder: on a quay when there is one right there, else in the water.</summary>
        public string Overboard(ulong client, Vector3 at)
        {
            BoatEntry b = AboardOf(client, out int place);
            if (b == null)
            {
                return null;
            }
            // Beside the hull, never in it.
            Quaternion turn = Quaternion.Euler(0f, b.pose.yaw, 0f);
            Vector3 local = Quaternion.Inverse(turn) * (at - b.At);
            float side = b.Spec.width * 0.5f + 0.55f;
            float end = b.Spec.length * 0.5f + 0.55f;
            if (Mathf.Abs(local.x) < side && Mathf.Abs(local.z) < end)
            {
                bool behind = end - Mathf.Abs(local.z) < side - Mathf.Abs(local.x);
                local = behind ? new Vector3(local.x, 0f, Mathf.Sign(local.z) * end) : new Vector3(Mathf.Sign(local.x) * side, 0f, local.z);
            }
            Vector3 spot = b.At + turn * new Vector3(local.x, 0f, local.z);
            if (DryStand(spot, out Vector3 ground))
            {
                spot = ground;
            }
            else
            {
                spot.y = World.MapLayout.WaterLevel - Player.Movement.SwimRules.FloatDepth;
            }
            Off(client, b, place, spot);
            return null;
        }

        // ---------------------------------------------------------------- sleeping on board

        /// <summary>Somebody disconnects: in the cabin of a boat they have a key of, they wake up there again.</summary>
        private void KeepBed(LifePlayer player)
        {
            BoatEntry b = AboardOf(player.client, out _);
            Vector3? at = b != null && b.net != null ? b.net.WalksAt(player.client) : null;
            if (at.HasValue && !b.Rented && HasKey(b, player.owner) && YachtPlan.InBedroom(at.Value))
            {
                beds[player.owner] = b.id;
                life.Store(new LifeChange().Write(LifeTables.BoatBeds, player.owner, b.id));
            }
        }

        /// <summary>Back in the world. The bed counts once: from now on it is the place where they are.</summary>
        public void Join(LifePlayer player)
        {
            if (!beds.TryGetValue(player.owner, out long id))
            {
                return;
            }
            beds.Remove(player.owner);
            LifeChange change = new LifeChange();
            change.Delete(LifeTables.BoatBeds, player.owner);
            life.Store(change);
            BoatEntry b = Find(id);
            int place = b != null && !b.sunk && b.Spec.walkers > 0 && HasKey(b, player.owner) && life.Blocked(player.client) == null ? FreeWalker(b) : -1;
            if (place < 0)
            {
                return;
            }
            if (b.net == null)
            {
                b.net = Spawner(b);
            }
            b.net?.ServerWalkFrom(YachtPlan.BesideBed, 0f);
            BoatCrew crew = b.crew;
            crew[place] = player.client;
            Crew(b, crew);
            life.Tell(player.client, "You wake up on board of your " + (b.owner == player.owner ? string.Empty : "friend's ") + "yacht.");
        }
    }
}
