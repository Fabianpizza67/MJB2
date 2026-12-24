using System.Collections.Generic;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.Interiors
{
    /// <summary>
    /// The building kit for rooms. This part has the light, the shapes and the way to put something down facing any side; walls, furniture, lamps
    /// and small things are in the other files. Everything goes into one mesh; the light of the lamps and the soft dark in corners are worked out
    /// per corner, so a bright room needs no real lights. Runs on any thread.
    /// </summary>
    public sealed partial class RoomKit
    {
        public static readonly Look White = new Look(238, 234, 224);
        public static readonly Look Oak = new Look(186, 138, 92, RoomSkin.WoodGrain);
        public static readonly Look DarkWood = new Look(104, 68, 46, RoomSkin.WoodGrain);
        public static readonly Look Pine = new Look(214, 178, 128, RoomSkin.WoodGrain);
        public static readonly Look Steel = new Look(156, 162, 166, RoomSkin.Metal);
        public static readonly Look Black = new Look(40, 40, 44);
        public static readonly Look Brass = new Look(206, 170, 96, RoomSkin.Metal);
        public static readonly Look Chrome = new Look(206, 212, 216, RoomSkin.Metal);

        private const float FloorLift = 0.012f;

        public readonly CityMesh mesh;

        private struct RoomLamp
        {
            public Vector3 at;
            public float power;
        }

        private struct Spot
        {
            public Vector3 at;
            public float turn;
        }

        private readonly IslandBuilding building;
        private readonly List<RoomLamp> lamps = new List<RoomLamp>();
        private readonly Stack<Spot> spots = new Stack<Spot>();
        private readonly float ambient;
        private Spot spot;
        private float sin;
        private float cos = 1f;

        // The room that is made now, for the dark in its corners, and its floor for the shadows under furniture.
        private Vector3 roomMin;
        private Vector3 roomMax;
        private bool hasRoom;
        private Look floorLook = White;
        private Look roomFloor = White;
        /// <summary>Corners of small round goods on shelves; fewer where there are hundreds.</summary>
        public int Sides = 8;
        private float floorHigh = FloorLift;

        /// <summary>The kind of plain surfaces: a normal room, or one with a tired lamp.</summary>
        public SurfaceKind Surface { get; set; } = SurfaceKind.Room;

        /// <summary>Skirting boards, door frames and the strip at the ceiling.</summary>
        public Look Trim { get; set; } = White;

        /// <summary>Skirting boards along the walls that are made from now on.</summary>
        public bool Skirting { get; set; } = true;

        public RoomKit(CityMesh mesh, IslandBuilding b, float ambient)
        {
            this.mesh = mesh;
            this.ambient = ambient;
            building = b;
            mesh.Place(b.Origin, b.yaw);
            mesh.Cut = 1.6f;
            mesh.EdgeCut = 0.3f;
            mesh.Light = LightAt;
            mesh.Kind = SurfaceKind.Room;
        }

        // ---------------------------------------------------------------- light

        /// <summary>Says where light comes from; do this before the walls are made.</summary>
        public void LightFrom(Vector3 at, float power, bool real = true)
        {
            lamps.Add(new RoomLamp { at = at, power = power });
            if (real)
            {
                mesh.Lamp(at);
            }
        }

        private float LightAt(Vector3 p, Vector3 n)
        {
            p = ToRoom(p);
            n = new Vector3(n.x * cos + n.z * sin, n.y, -n.x * sin + n.z * cos);
            float sum = ambient * 0.5f + 0.05f * n.y;
            for (int i = 0; i < lamps.Count; i++)
            {
                Vector3 to = lamps[i].at - p;
                float d2 = to.sqrMagnitude;
                if (d2 > 90f)
                {
                    continue;
                }
                float d = Mathf.Sqrt(d2) + 0.01f;
                float facing = Vector3.Dot(n, to) / d * 0.6f + 0.4f;
                if (facing > 0f)
                {
                    sum += lamps[i].power * 1.2f * facing / (1f + d2 * 0.24f);
                }
            }
            // Bright places come close to white but never quite get there, so a wall beside a lamp keeps its colour.
            sum = 1.22f * (1f - Mathf.Exp(-1.05f * sum));
            if (hasRoom)
            {
                if (Mathf.Abs(n.x) < 0.7f) sum *= Edge(p.x - roomMin.x) * Edge(roomMax.x - p.x);
                if (Mathf.Abs(n.z) < 0.7f) sum *= Edge(p.z - roomMin.z) * Edge(roomMax.z - p.z);
                if (Mathf.Abs(n.y) < 0.7f) sum *= Edge(p.y - roomMin.y) * Edge(roomMax.y - p.y);
            }
            return sum;
        }

        /// <summary>The dark close to another surface: 1 far away, 0.74 in the corner.</summary>
        private static float Edge(float distance)
        {
            return distance < -0.05f || distance > 1f ? 1f : 1f - 0.26f * Mathf.Exp(-Mathf.Max(distance, 0f) * 5f);
        }

        // ---------------------------------------------------------------- where things stand

        private Vector3 ToRoom(Vector3 p)
        {
            return spot.at + new Vector3(p.x * cos + p.z * sin, p.y, -p.x * sin + p.z * cos);
        }

        /// <summary>From here everything is relative to a place on the floor and turned: 0 looks to +z (the street), 90 to +x, 180 to the back.</summary>
        public void Begin(float x, float y, float z, float turn)
        {
            spots.Push(spot);
            Vector3 at = ToRoom(new Vector3(x, y, z));
            Set(new Spot { at = at, turn = spot.turn + turn });
        }

        public void End()
        {
            Set(spots.Pop());
        }

        private void Set(Spot s)
        {
            spot = s;
            sin = Mathf.Sin(s.turn * Mathf.Deg2Rad);
            cos = Mathf.Cos(s.turn * Mathf.Deg2Rad);
            mesh.Place(building.World(s.at), building.yaw + s.turn);
        }

        // ---------------------------------------------------------------- shapes

        public void Use(Look look)
        {
            mesh.Kind = Surface;
            mesh.Skin = (int)look.skin;
        }

        public void Box(float x0, float x1, float y0, float y1, float z0, float z1, Look look, bool solid = false, Faces hide = Faces.None)
        {
            Use(look);
            mesh.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), look.colour, solid, hide);
        }

        public void Glow(float x0, float x1, float y0, float y1, float z0, float z1, Look look)
        {
            mesh.Kind = SurfaceKind.Lit;
            mesh.Box(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1), look.colour);
            mesh.Kind = Surface;
        }

        public void Post(Vector3 bottom, float radius, float height, Look look, int sides = 6, bool top = true)
        {
            Use(look);
            mesh.Post(bottom, radius, height, look.colour, sides, top);
        }

        /// <summary>A box with round upright and top edges: cushions, table tops, fronts. The bottom is left out.</summary>
        public void Soft(float x0, float x1, float y0, float y1, float z0, float z1, float r, Look look)
        {
            if (mesh.OnlySolids)
            {
                return;
            }
            Use(look);
            r = Mathf.Min(r, Mathf.Min(x1 - x0, z1 - z0) * 0.49f, (y1 - y0) * 0.9f);
            Color32 c = look.colour;
            float t = y1 - r;
            // The four sides and the top keep flat normals; the strips between them blend, which reads as a round edge.
            int[] low = new int[8];
            int[] high = new int[8];
            int[] top = new int[4];
            for (int i = 0; i < 4; i++)
            {
                // Corner i in the order (-,-) (+,-) (+,+) (-,+); its two sides have the normals before and after it.
                float sx = i == 1 || i == 2 ? 1f : -1f;
                float sz = i >= 2 ? 1f : -1f;
                float x = sx > 0f ? x1 : x0;
                float z = sz > 0f ? z1 : z0;
                Vector3 nx = new Vector3(sx, 0f, 0f);
                Vector3 nz = new Vector3(0f, 0f, sz);
                Vector3 onX = new Vector3(x, 0f, z - sz * r);
                Vector3 onZ = new Vector3(x - sx * r, 0f, z);
                low[i * 2] = mesh.Corner(onX + Vector3.up * y0, nx, c);
                low[i * 2 + 1] = mesh.Corner(onZ + Vector3.up * y0, nz, c);
                high[i * 2] = mesh.Corner(onX + Vector3.up * t, nx, c);
                high[i * 2 + 1] = mesh.Corner(onZ + Vector3.up * t, nz, c);
                top[i] = mesh.Corner(new Vector3(x - sx * r, y1, z - sz * r), Vector3.up, c);
                Vector3 slant = new Vector3(sx, 0f, sz);
                Quad(low[i * 2], low[i * 2 + 1], high[i * 2 + 1], high[i * 2], slant);
                mesh.Join(high[i * 2], high[i * 2 + 1], top[i], slant + Vector3.up);
            }
            Quad(low[1], low[3], high[3], high[1], Vector3.back);
            Quad(low[5], low[7], high[7], high[5], Vector3.forward);
            Quad(low[2], low[4], high[4], high[2], Vector3.right);
            Quad(low[6], low[0], high[0], high[6], Vector3.left);
            Quad(high[1], high[3], top[1], top[0], Vector3.back + Vector3.up);
            Quad(high[5], high[7], top[3], top[2], Vector3.forward + Vector3.up);
            Quad(high[2], high[4], top[2], top[1], Vector3.right + Vector3.up);
            Quad(high[6], high[0], top[0], top[3], Vector3.left + Vector3.up);
            Quad(top[0], top[1], top[2], top[3], Vector3.up);
        }

        private void Quad(int a, int b, int c, int d, Vector3 outward)
        {
            mesh.Join(a, b, c, outward);
            mesh.Join(a, c, d, outward);
        }

        /// <summary>A round shape that gets wider or thinner upwards: legs, vases, lamp shades, bottles. Smooth around.</summary>
        public void Round(float x, float y, float z, float r0, float r1, float height, Look look, int sides = 8, bool top = true, bool lit = false, bool inside = false)
        {
            if (mesh.OnlySolids)
            {
                return;
            }
            Use(look);
            if (lit)
            {
                mesh.Kind = SurfaceKind.Lit;
            }
            float slope = (r0 - r1) / Mathf.Max(height, 0.01f);
            int first = mesh.vertices.Count;
            for (int i = 0; i <= sides; i++)
            {
                float a = i * 2f * Mathf.PI / sides;
                Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 n = (way + Vector3.up * slope).normalized;
                mesh.Corner(new Vector3(x, y, z) + way * r0, n, look.colour);
                mesh.Corner(new Vector3(x, y + height, z) + way * r1, n, look.colour);
                if (i > 0)
                {
                    int at = first + i * 2;
                    Quad(at - 2, at, at + 1, at - 1, way);
                    if (inside)
                    {
                        Quad(at - 2, at, at + 1, at - 1, -way);
                    }
                }
            }
            if (top && r1 > 0.004f)
            {
                int middle = mesh.Corner(new Vector3(x, y + height, z), Vector3.up, look.colour);
                int last = -1;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * 2f * Mathf.PI / sides;
                    int now = mesh.Corner(new Vector3(x + Mathf.Cos(a) * r1, y + height, z + Mathf.Sin(a) * r1), Vector3.up, look.colour);
                    if (last >= 0)
                    {
                        mesh.Join(middle, last, now, Vector3.up);
                    }
                    last = now;
                }
            }
            mesh.Kind = Surface;
        }

        /// <summary>The soft shadow of something that stands on the floor: the same floor again, darker in the middle and equal at the edge.</summary>
        public void Shadow(float x0, float x1, float z0, float z1, float spread = 0.16f, float dark = 0.42f)
        {
            if (mesh.OnlySolids || !hasRoom)
            {
                return;
            }
            Use(floorLook);
            float y = floorHigh + 0.004f;
            int[] inner = new int[4];
            int[] outer = new int[4];
            for (int i = 0; i < 4; i++)
            {
                float sx = i == 1 || i == 2 ? 1f : -1f;
                float sz = i >= 2 ? 1f : -1f;
                Vector3 p = new Vector3(sx > 0f ? x1 : x0, y, sz > 0f ? z1 : z0);
                Vector3 q = p + new Vector3(sx, 0f, sz) * spread;
                inner[i] = mesh.Corner(p, Vector3.up, floorLook.colour, LightAt(p, Vector3.up) * (1f - dark));
                outer[i] = mesh.Corner(q, Vector3.up, floorLook.colour, LightAt(q, Vector3.up));
            }
            Quad(inner[0], inner[1], inner[2], inner[3], Vector3.up);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                Quad(inner[i], inner[j], outer[j], outer[i], Vector3.up);
            }
        }

        /// <summary>Another floor on a part of the room. What is put down from now on throws its shadow on this one, until <see cref="FloorAgain"/>.</summary>
        public void FloorOn(float x0, float x1, float z0, float z1, Look look)
        {
            floorLook = look;
            floorHigh = 0.021f;
            Box(x0, x1, FloorLift, floorHigh, z0, z1, look, false, Faces.Bottom);
        }

        /// <summary>The shadows from here on fall on a floor that was made already, like a balcony, until <see cref="FloorAgain"/>.</summary>
        public void ShadowsOn(Look look)
        {
            floorLook = look;
        }

        /// <summary>The shadows fall on the first floor of the room again.</summary>
        public void FloorAgain()
        {
            floorLook = roomFloor;
            floorHigh = FloorLift;
        }

        /// <summary>A solid block that is not drawn, from the floor of the current place.</summary>
        public void Block(float x0, float x1, float y0, float y1, float z0, float z1)
        {
            mesh.Solid(new Vector3(x0, y0, z0), new Vector3(x1, y1, z1));
        }
    }
}
