using System.Collections.Generic;
using CityGame.Rides;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Server: the way somebody runs to a goal that moves.</summary>
    public sealed class FootRoute
    {
        public readonly List<Vector3> points = new List<Vector3>(16);
        public int next;
        public float thinkIn;
        public bool straight = true;

        /// <summary>No way was found: they wait where they are.</summary>
        public bool lost;
    }

    /// <summary>Officers and dogs do not run through houses: straight on when there is room, else along the pavements.</summary>
    public sealed partial class TownWorld
    {
        private const float RouteSeconds = 0.5f;
        private const float StraightMost = 45f;
        private const int MostSteps = 900;

        private readonly List<int> heap = new List<int>(256);
        private float[] cost;
        private float[] guess;
        private int[] cameFrom;
        private int[] visit;
        private int visitNumber;

        private Vector3 RouteStep(TownAgent a, WalkBrain b, float dt)
        {
            FootRoute r = b.route;
            if ((r.thinkIn -= dt) <= 0f)
            {
                r.thinkIn = RouteSeconds + a.look.id % 7 * 0.02f;
                r.straight = RoomToRun(a.now.at, b.goal);
                r.lost = false;
                if (!r.straight && !FindWay(a.now.at, b.goal, r))
                {
                    r.lost = true;
                }
            }
            if (r.straight)
            {
                return b.goal;
            }
            while (r.next < r.points.Count && Flat(a.now.at, r.points[r.next]) < 1f)
            {
                r.next++;
            }
            return r.lost ? a.now.at : r.next < r.points.Count ? r.points[r.next] : b.goal;
        }

        /// <summary>No wall, fence or water between two places. Cars do not count: one runs round them.</summary>
        private static bool RoomToRun(Vector3 from, Vector3 to)
        {
            Vector3 way = to - from;
            way.y = 0f;
            float length = way.magnitude;
            if (length < 0.8f)
            {
                return true;
            }
            if (length > StraightMost)
            {
                return false;
            }
            way /= length;
            int n = Physics.SphereCastNonAlloc(from + Vector3.up * 0.95f, 0.28f, way, Rays, length, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Collider c = Rays[i].collider;
                if (!(c is CharacterController) && !VehiclePhysicsWorld.IsVehicle(c) && c.attachedRigidbody == null)
                {
                    return false;
                }
            }
            for (float d = 3f; d < length; d += 3f)
            {
                if (!StandSpots.Floor(from + way * d, 1f, 2f, out float y) || y < -0.25f)
                {
                    return false;
                }
            }
            return true;
        }

        /// <summary>The shortest way along the pavements (A*), into the route. False when there is none.</summary>
        private bool FindWay(Vector3 from, Vector3 to, FootRoute r)
        {
            r.points.Clear();
            r.next = 0;
            int start = walks.Nearest(from, 40f);
            int goal = walks.Nearest(to, 60f);
            if (start < 0 || goal < 0)
            {
                return false;
            }
            int count = walks.places.Count;
            if (cost == null || cost.Length < count)
            {
                cost = new float[count];
                guess = new float[count];
                cameFrom = new int[count];
                visit = new int[count];
            }
            visitNumber++;
            heap.Clear();
            cost[start] = 0f;
            guess[start] = Vector3.Distance(walks.places[start], walks.places[goal]);
            cameFrom[start] = -1;
            visit[start] = visitNumber;
            heap.Add(start);
            int nearest = start;
            float least = guess[start];
            for (int steps = 0; heap.Count > 0 && steps < MostSteps; steps++)
            {
                int at = Pop();
                if (at == goal)
                {
                    nearest = goal;
                    break;
                }
                float left = Vector3.Distance(walks.places[at], walks.places[goal]);
                if (left < least)
                {
                    least = left;
                    nearest = at;
                }
                List<WalkLink> links = walks.links[at];
                for (int i = 0; i < links.Count; i++)
                {
                    int next = links[i].to;
                    float total = cost[at] + Vector3.Distance(walks.places[at], walks.places[next]);
                    if (visit[next] == visitNumber && total >= cost[next])
                    {
                        continue;
                    }
                    visit[next] = visitNumber;
                    cost[next] = total;
                    guess[next] = total + Vector3.Distance(walks.places[next], walks.places[goal]);
                    cameFrom[next] = at;
                    Push(next);
                }
            }
            for (int at = nearest; at >= 0; at = cameFrom[at])
            {
                r.points.Add(walks.places[at]);
            }
            r.points.Reverse();
            // Not first back to the place behind them.
            while (r.points.Count > 1 && RoomToRun(from, r.points[1]))
            {
                r.points.RemoveAt(0);
            }
            return r.points.Count > 1 || nearest == goal;
        }

        private void Push(int place)
        {
            heap.Add(place);
            int i = heap.Count - 1;
            while (i > 0 && guess[heap[(i - 1) / 2]] > guess[heap[i]])
            {
                (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]);
                i = (i - 1) / 2;
            }
        }

        private int Pop()
        {
            int top = heap[0];
            heap[0] = heap[heap.Count - 1];
            heap.RemoveAt(heap.Count - 1);
            for (int i = 0; ;)
            {
                int small = i;
                for (int k = i * 2 + 1; k <= i * 2 + 2 && k < heap.Count; k++)
                {
                    small = guess[heap[k]] < guess[heap[small]] ? k : small;
                }
                if (small == i)
                {
                    return top;
                }
                (heap[i], heap[small]) = (heap[small], heap[i]);
                i = small;
            }
        }
    }
}
