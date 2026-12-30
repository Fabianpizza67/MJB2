using System.Collections.Generic;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>The ground around the crossings as small squares, felt out once so that thousands of turns can be tried on it.</summary>
    public sealed class SemiGround
    {
        public const byte Road = 0;
        public const byte Verge = 1;
        public const byte Kerb = 2;
        private const float Around = 24f;
        private const float Cell = 0.25f;
        private const int Size = 193;

        private readonly List<Vector2> corners = new List<Vector2>();
        private readonly List<byte[]> grids = new List<byte[]>();

        public void Add(Vector2 middle)
        {
            byte[] grid = new byte[Size * Size];
            for (int z = 0; z < Size; z++)
            {
                for (int x = 0; x < Size; x++)
                {
                    grid[z * Size + x] = At(middle + new Vector2(x * Cell - Around, z * Cell - Around));
                }
            }
            corners.Add(middle - new Vector2(Around, Around));
            grids.Add(grid);
        }

        /// <summary>Only the crossings within some metres, so that a look at the ground is quick.</summary>
        public SemiGround Near(Vector2 at, float metres)
        {
            SemiGround near = new SemiGround();
            for (int i = 0; i < corners.Count; i++)
            {
                if ((corners[i] + new Vector2(Around, Around) - at).sqrMagnitude < metres * metres)
                {
                    near.corners.Add(corners[i]);
                    near.grids.Add(grids[i]);
                }
            }
            return near;
        }

        /// <summary>What was felt there; a lane further away was looked at by itself.</summary>
        public byte Under(Vector2 p)
        {
            for (int i = 0; i < corners.Count; i++)
            {
                int x = Mathf.RoundToInt((p.x - corners[i].x) / Cell);
                int z = Mathf.RoundToInt((p.y - corners[i].y) / Cell);
                if (x >= 0 && z >= 0 && x < Size && z < Size)
                {
                    return grids[i][z * Size + x];
                }
            }
            return Road;
        }

        /// <summary>
        /// <see cref="Road"/>: a road, bike lane or parking place with nothing on it or over it, up to the height of the highest trailer. <see cref="Verge"/>:
        /// flat grass beside it. <see cref="Kerb"/>: everything else.
        /// </summary>
        public static byte At(Vector2 p)
        {
            if (!Physics.Raycast(new Vector3(p.x, 1.2f, p.y), Vector3.down, out RaycastHit hit, 2f, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore) || hit.point.y > 0.1f || hit.point.y < -0.05f
                || Physics.CheckBox(new Vector3(p.x, 2.1f, p.y), new Vector3(0.1f, 1.8f, 0.1f), Quaternion.identity, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
            {
                return Kerb;
            }
            string name = hit.collider.name;
            return name.StartsWith("Grass", System.StringComparison.Ordinal) || name.StartsWith("Ground", System.StringComparison.Ordinal) ? Verge : Road;
        }
    }

    /// <summary>
    /// Finds the best way to drive one turn with a truck and trailer: tries a few hundred curves, goes on with the best one and a little less spread, and so
    /// on. No Unity objects in here, so the turns can be worked out side by side.
    /// </summary>
    public sealed class SemiTurns
    {
        private const float Step = 0.5f;
        private const float LeastRadius = 5.6f;
        /// <summary>A truck cannot fold up further than this.</summary>
        private const float MostFold = TrailerShape.MostDegrees - 6f;
        private const int Rounds = 28;
        private const int Tries = 140;

        /// <summary>From the side of the body to the outside of the tyres, about: so much may hang over a flat verge.</summary>
        public const float Overhang = 0.3f;

        /// <summary>So far over the middle of the next street its body may come at most, where cars from the other side wait or drive.</summary>
        public const float MostOver = 1f;
        /// <summary>The same in a corner where only two streets meet: nobody waits at a stop line there, and who comes the other way is kept back.</summary>
        public const float MostInCorner = 1.8f;
        /// <summary>Up to here a car on the other lane has room beside it.</summary>
        public const float FreeOver = 0.35f;

        private readonly SemiRig rig;
        private readonly float most;
        private readonly SemiGround ground;
        private readonly List<SemiPlace> places = new List<SemiPlace>(256);
        private readonly DrivePiece[] three = new DrivePiece[3];

        /// <summary>What the last curve touched, how far it came over the middle, and until how far before the stop line.</summary>
        public int Hits { get; private set; }
        public float Over { get; private set; }
        public float Deep { get; private set; }

        /// <summary>The same for the short lane in the middle, when it was two turns.</summary>
        public float DeepBetween { get; private set; }

        /// <summary>Further over the middle than this is another street.</summary>
        private const float OwnStreet = 5f;

        /// <param name="at">The crossing; the ones around it count too.</param>
        public SemiTurns(SemiRig rig, SemiGround ground, Vector2 at, bool crossing)
        {
            most = crossing ? MostOver : MostInCorner;
            this.rig = rig;
            this.ground = ground.Near(at, 60f);
        }

        public bool Fits => Hits == 0 && Over <= most;

        /// <summary>The usual way of the cars, for straight on.</summary>
        public bool Try(DrivePiece a, DrivePiece bend, DrivePiece b)
        {
            three[0] = a;
            three[1] = bend;
            three[2] = b;
            Cost(three);
            return Fits;
        }

        public float Cost(IReadOnlyList<DrivePiece> way)
        {
            rig.Follow(way, Step, places);
            Hits = 0;
            Over = Deep = DeepBetween = 0f;
            float near = 0f;
            for (int i = 0; i < places.Count; i++)
            {
                SemiPlace p = places[i];
                Hits += Mathf.Abs(Mathf.DeltaAngle(p.truckYaw, p.trailerYaw)) > MostFold ? 5 : 0;
                Part(p.truck, p.truckYaw, rig.truckLength, rig.truckWidth, way, ref near);
                Part(p.trailer, p.trailerYaw, rig.trailerLength, rig.trailerWidth, way, ref near);
            }
            return Hits * 4f + near + Mathf.Max(0f, Over - 0.25f) * 3f + Mathf.Max(0f, Over - most) * 40f;
        }

        /// <summary>The rim of one half against the ground.</summary>
        private void Part(Vector2 at, float yaw, float length, float width, IReadOnlyList<DrivePiece> way, ref float near)
        {
            Vector2 along = SemiRig.Way(yaw);
            Vector2 right = new Vector2(along.y, -along.x);
            int n = Mathf.CeilToInt(length / 0.7f);
            for (int i = 0; i <= n; i++)
            {
                float z = length * ((float)i / n - 0.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector2 p = at + along * z + right * (side * width * 0.5f);
                    // The body may hang a little over a flat verge, the wheels under it never leave the road.
                    byte under = ground.Under(p);
                    if (under == SemiGround.Kerb || under == SemiGround.Verge && ground.Under(p - right * (side * Overhang) - along * (Mathf.Sign(z) * Overhang)) != SemiGround.Road)
                    {
                        Hits++;
                    }
                    near += under != SemiGround.Road || ground.Under(p + right * (side * 0.17f)) != SemiGround.Road ? 0.02f : 0f;
                    for (int k = 2; k < way.Count; k += 2)
                    {
                        Middle(p, way[k], k == way.Count - 1);
                    }
                }
            }
        }

        /// <summary>How far a point comes over the middle of a street, behind the stop line of who comes the other way.</summary>
        private void Middle(Vector2 p, DrivePiece lane, bool last)
        {
            Vector2 next = (lane.points[1] - lane.points[0]).normalized;
            Vector2 inside = p - lane.points[0];
            float deep = Vector2.Dot(inside, next);
            float over = inside.x * -next.y + inside.y * next.x - TownRoads.CarOffset;
            if (deep <= 0f || over > OwnStreet || !last && deep > lane.length)
            {
                return;
            }
            Over = Mathf.Max(Over, over);
            if (over > FreeOver)
            {
                Deep = last ? Mathf.Max(Deep, deep) : Deep;
                DeepBetween = last ? DeepBetween : Mathf.Max(DeepBetween, deep);
            }
        }

        /// <summary>
        /// The best curve from the end of a lane into the next one, for a semi that comes from any of these ways (each a lane, or a lane, a bend and the
        /// short lane this turn starts from). Null when none stays on the road.
        /// </summary>
        public DrivePiece Best(IReadOnlyList<DrivePiece[]> comes, DrivePiece b, float deepest, int seed)
        {
            System.Random random = new System.Random(seed);
            DrivePiece a = comes[0][comes[0].Length - 1];
            Vector2 start = a.points[1];
            Vector2 wayA = (start - a.points[0]).normalized;
            Vector2 wayB = (b.points[1] - b.points[0]).normalized;
            Vector2 rightA = new Vector2(wayA.y, -wayA.x);
            Vector2 rightB = new Vector2(wayB.y, -wayB.x);
            float far = Vector2.Distance(start, b.points[0]);
            // How long it goes on straight, how early it is straight again, a point on the way in, one on the way out (along and aside), how far into the lane it ends.
            float[] now = { 0.3f, 0.3f, 0.6f * far, 1f, 0.6f * far, 1f, Mathf.Min(3f, deepest) };
            float[] spread = { 0.15f, 0.15f, 3f, 1.5f, 3f, 1.5f, 3f };
            float[] made = new float[7];
            List<DrivePiece[]> ways = new List<DrivePiece[]>();
            foreach (DrivePiece[] come in comes)
            {
                DrivePiece[] way = new DrivePiece[come.Length + 2];
                come.CopyTo(way, 0);
                way[come.Length + 1] = b;
                ways.Add(way);
            }
            DrivePiece best = null;
            float least = float.MaxValue;
            bool fits = false;
            for (int round = 0; round < Rounds; round++)
            {
                bool better = false;
                float[] from = (float[])now.Clone();
                for (int k = 0; k < Tries; k++)
                {
                    for (int i = 0; i < made.Length; i++)
                    {
                        made[i] = from[i] + (k == 0 ? 0f : Normal(random) * spread[i]);
                    }
                    made[0] = Mathf.Clamp(made[0], 0.03f, 0.9f);
                    made[1] = Mathf.Clamp(made[1], 0.03f, 0.9f);
                    made[6] = Mathf.Clamp(made[6], 0f, deepest);
                    Vector2 end = b.At(made[6]);
                    DrivePiece bend = Curve(start, start + wayA * (made[0] * far), start + wayA * made[2] + rightA * made[3], end - wayB * made[4] + rightB * made[5], end - wayB * (made[1] * far), end);
                    bend.skip = made[6];
                    float cost = Mathf.Max(0f, 8f - Radius(bend)) * 0.4f + Mathf.Max(0f, LeastRadius - Radius(bend)) * 60f + bend.length * 0.02f;
                    if (cost >= least)
                    {
                        continue;
                    }
                    bool good = Radius(bend) >= LeastRadius;
                    float deep = 0f;
                    for (int i = 0; i < ways.Count && cost < least; i++)
                    {
                        ways[i][ways[i].Length - 2] = bend;
                        cost += Cost(ways[i]);
                        good &= Fits;
                        deep = Mathf.Max(deep, Deep);
                    }
                    if (cost < least)
                    {
                        least = cost;
                        best = bend;
                        best.clear = deep > 0f ? deep + 1.5f : 0f;
                        fits = good;
                        better = true;
                        made.CopyTo(now, 0);
                    }
                }
                for (int i = 0; !better && i < spread.Length; i++)
                {
                    spread[i] *= 0.78f;
                }
                if (round == 4 && least > 500f || round == 10 && least > 100f)
                {
                    // Nowhere near: a corner that is far too tight.
                    return null;
                }
            }
            return fits ? best : null;
        }

        private static float Normal(System.Random random)
        {
            return Mathf.Sqrt(-2f * Mathf.Log(1f - (float)random.NextDouble())) * Mathf.Cos(2f * Mathf.PI * (float)random.NextDouble());
        }

        private static DrivePiece Curve(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Vector2 e, Vector2 f)
        {
            Vector2[] points = new Vector2[29];
            for (int i = 0; i < points.Length; i++)
            {
                float t = i / 28f;
                float u = 1f - t;
                points[i] = u * u * u * u * u * a + 5f * u * u * u * u * t * b + 10f * u * u * u * t * t * c + 10f * u * u * t * t * t * d + 5f * u * t * t * t * t * e + t * t * t * t * t * f;
            }
            return DrivePiece.Of(points);
        }

        /// <summary>The tightest part.</summary>
        public static float Radius(DrivePiece bend)
        {
            float least = 1000f;
            for (int i = 1; i + 1 < bend.points.Length; i++)
            {
                Vector2 a = bend.points[i] - bend.points[i - 1];
                Vector2 b = bend.points[i + 1] - bend.points[i];
                float turn = Mathf.Abs(Vector2.SignedAngle(a, b)) * Mathf.Deg2Rad;
                least = Mathf.Min(least, (a.magnitude + b.magnitude) * 0.5f / Mathf.Max(0.0001f, turn));
            }
            return least;
        }
    }
}
