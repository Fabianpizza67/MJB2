using CityGame.World;
using CityGame.World.Coast;
using CityGame.World.Island;
using TMPro;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>
    /// What one sees at the helm of a boat with an engine: dials for the speed and the engine, a screen with the heading, the depth and the fuel, a lamp for
    /// the anchor, and the wheel that turns along. Only drawn close by.
    /// </summary>
    public sealed class BoatDash
    {
        private struct Plan
        {
            public Vector3 speed;
            public Vector3 engine;
            public Vector3 screen;
            public Quaternion facing;
            public float dial;
            public Vector2 size;
            public Vector3 wheel;
            public Quaternion column;
            public float wheelRadius;
            public float topKmh;
            public Vector3 back;
            public bool anchor;
        }

        private const float RefreshSeconds = 0.25f;
        private const float WheelTurn = 200f;
        private const float DeepMetres = 99f;
        private const float ShallowMetres = 1.6f;
        private static readonly string[] Ways = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
        private static readonly Color Dim = new Color(0.55f, 0.64f, 0.7f);
        private static readonly Color Alarm = new Color(1f, 0.3f, 0.18f);
        private static readonly Color Off = new Color(0.2f, 0.24f, 0.27f);
        private static readonly Mesh[] Panels = new Mesh[2];

        private readonly GameObject root;
        private readonly Plan plan;
        private readonly BoatSpec spec;
        private readonly Transform speed;
        private readonly Transform engine;
        private readonly Transform wheel;
        private readonly TextMeshPro kmh;
        private readonly TextMeshPro heading;
        private readonly TextMeshPro way;
        private readonly TextMeshPro depth;
        private readonly TextMeshPro fuel;
        private readonly TextMeshPro anchor;
        private float refreshIn;
        private float revs;
        private float turned;
        private int wayShown = -1;

        public BoatDash(Transform boat, BoatSpec spec)
        {
            this.spec = spec;
            bool big = spec.walkers > 0;
            plan = big ? Big() : Small();
            root = new GameObject("Dash");
            root.transform.SetParent(boat, false);
            int kind = big ? 1 : 0;
            Panels[kind] = Panels[kind] != null ? Panels[kind] : Panel(plan).ToMesh("Boat dash");
            IslandWorld.MeshObject(root.transform, "Panel", Panels[kind], IslandWorld.Material, false);
            Transform r = root.transform;
            speed = DashParts.Needle(r, plan.speed, plan.facing, plan.dial);
            engine = DashParts.Needle(r, plan.engine, plan.facing, plan.dial);
            wheel = DashParts.Wheel(r, plan.wheel, plan.column, plan.wheelRadius);
            float t = plan.dial;
            kmh = DashParts.Text(r, On(plan.speed, 0f, -t * 0.56f), plan.facing, t * 0.32f, DashParts.Ink);
            Label(On(plan.speed, 0f, t * 0.36f), "km/h", t * 0.2f);
            Label(On(plan.engine, 0f, t * 0.36f), "x100 rpm", t * 0.2f);
            anchor = DashParts.Text(r, On(plan.engine, 0f, -t * 0.6f), plan.facing, t * 0.2f, Off);
            anchor.text = plan.anchor ? "ANCHOR" : "ENGINE";
            float x = plan.size.x * 0.5f - 0.012f;
            float row = plan.size.y / 3f;
            float high = row * 0.42f;
            Label(On(plan.screen, -x, row), "HEADING", high * 0.74f, TextAlignmentOptions.Left);
            Label(On(plan.screen, -x, 0f), "DEPTH", high * 0.74f, TextAlignmentOptions.Left);
            Label(On(plan.screen, -x, -row), "FUEL", high * 0.74f, TextAlignmentOptions.Left);
            way = DashParts.Text(r, On(plan.screen, x * 0.18f, row), plan.facing, high, DashParts.Amber);
            heading = DashParts.Text(r, On(plan.screen, x, row), plan.facing, high, DashParts.Ink, TextAlignmentOptions.Right);
            depth = DashParts.Text(r, On(plan.screen, x, 0f), plan.facing, high, DashParts.Ink, TextAlignmentOptions.Right);
            fuel = DashParts.Text(r, On(plan.screen, x, -row), plan.facing, high, DashParts.Ink, TextAlignmentOptions.Right);
        }

        private static Plan Small()
        {
            Quaternion facing = Quaternion.Euler(30f, 0f, 0f);
            return new Plan
            {
                facing = facing, speed = new Vector3(-0.565f, 0.835f, 0.775f), engine = new Vector3(-0.375f, 0.835f, 0.775f), screen = new Vector3(-0.17f, 0.835f, 0.775f), dial = 0.078f,
                size = new Vector2(0.19f, 0.15f), wheel = new Vector3(-0.45f, 0.665f, 0.57f), column = Quaternion.Euler(28f, 0f, 0f), wheelRadius = 0.165f, topKmh = 60f,
                back = new Vector3(0.68f, 0.19f, 0.1f)
            };
        }

        private static Plan Big()
        {
            Quaternion facing = Quaternion.Euler(26f, 0f, 0f);
            return new Plan
            {
                facing = facing, speed = new Vector3(-0.98f, 1.885f, 1.84f), engine = new Vector3(-0.735f, 1.885f, 1.84f), screen = new Vector3(-0.44f, 1.885f, 1.84f), dial = 0.1f,
                size = new Vector2(0.28f, 0.19f), wheel = YachtPlan.Wheel, column = Quaternion.Euler(32f, 0f, 0f), wheelRadius = 0.2f, topKmh = 50f, back = new Vector3(0.94f, 0.25f, 0.12f), anchor = true
            };
        }

        private Vector3 On(Vector3 centre, float x, float y)
        {
            return centre + plan.facing * new Vector3(x, y, 0f);
        }

        private void Label(Vector3 at, string text, float height, TextAlignmentOptions side = TextAlignmentOptions.Center)
        {
            DashParts.Text(root.transform, at, plan.facing, height, Dim, side).text = text;
        }

        private static CityMesh Panel(in Plan p)
        {
            CityMesh m = new CityMesh { Kind = SurfaceKind.Plain };
            m.Place(Vector3.zero, 0f);
            Vector3 left = p.speed - p.facing * Vector3.right * (p.dial * 1.2f);
            Vector3 right = p.screen + p.facing * Vector3.right * (p.size.x * 0.5f + p.dial * 0.2f);
            Vector3 middle = (left + right) * 0.5f;
            DashParts.Block(m, middle, p.facing, p.back, DashParts.Panel);
            DashParts.Block(m, middle + p.facing * new Vector3(0f, p.back.y * 0.5f + 0.008f, -0.05f), p.facing, new Vector3(p.back.x + 0.03f, 0.016f, 0.16f), new Color32(18, 19, 22, 0));
            DashParts.Dial(m, p.speed, p.facing, p.dial, 12, 0.92f);
            DashParts.Dial(m, p.engine, p.facing, p.dial, 12, 0.84f);
            DashParts.Plate(m, p.screen, p.facing, p.size, DashParts.Glow, true, 0.002f);
            // The column of the wheel and the handle of the throttle.
            BoatMesh.Beam(m, p.wheel + p.column * Vector3.forward * 0.03f, p.wheel + p.column * Vector3.forward * 0.3f, 0.022f, new Color32(60, 62, 68, 0));
            return m;
        }

        public void Show(bool on)
        {
            if (root.activeSelf != on)
            {
                root.SetActive(on);
            }
        }

        /// <summary>Every frame: what moves. A few times per second: the numbers.</summary>
        public void Move(BoatNet boat, float shownSpeed, float yaw, float dt)
        {
            if (!root.activeSelf)
            {
                return;
            }
            float follow = 1f - Mathf.Exp(-dt * 8f);
            revs = Mathf.Lerp(revs, boat.Revs, follow);
            turned = Mathf.Lerp(turned, boat.Helm.Turn, follow);
            float fast = Mathf.Abs(shownSpeed) * 3.6f;
            DashParts.Point(speed, plan.facing, fast / plan.topKmh);
            DashParts.Point(engine, plan.facing, revs);
            DashParts.Steer(wheel, plan.column, turned * WheelTurn);
            if ((refreshIn -= dt) > 0f)
            {
                return;
            }
            refreshIn = RefreshSeconds;
            int degrees = Mathf.RoundToInt(Mathf.Repeat(yaw, 360f)) % 360;
            kmh.SetText("{0}", Mathf.RoundToInt(fast));
            heading.SetText("{0:000}", degrees);
            int name = Mathf.RoundToInt(degrees / 45f) % Ways.Length;
            if (name != wayShown)
            {
                wayShown = name;
                way.text = Ways[name];
            }
            float deep = Mathf.Clamp(CoastData.SeaDepth(boat.transform.position.x, boat.transform.position.z), 0f, DeepMetres);
            depth.SetText("{0:1} m", deep);
            depth.color = deep < spec.draft + ShallowMetres ? Alarm : DashParts.Ink;
            int left = boat.Helm.fuel;
            fuel.SetText("{0} %", left);
            fuel.color = left <= 15 ? Alarm : DashParts.Ink;
            anchor.color = plan.anchor ? boat.Anchored ? Alarm : Off : boat.Revs > 0f ? new Color(0.4f, 0.95f, 0.5f) : Off;
        }

#if UNITY_EDITOR
        /// <summary>For a picture without a game.</summary>
        public void Sample()
        {
            DashParts.Point(speed, plan.facing, 31f / plan.topKmh);
            DashParts.Point(engine, plan.facing, 0.66f);
            DashParts.Steer(wheel, plan.column, 25f);
            kmh.text = "31";
            heading.text = "047";
            way.text = "NE";
            depth.text = "6.4 m";
            fuel.text = "82 %";
            anchor.color = Alarm;
        }
#endif
    }
}
