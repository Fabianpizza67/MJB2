using CityGame.World;
using CityGame.World.Island;
using TMPro;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>
    /// What the driver looks at: a dial for the speed, one for early and late, lamps for the doors and the sign, a screen with the timetable, and the wheel
    /// that turns along. Only drawn close by.
    /// </summary>
    public sealed class BusDash
    {
        private const float TopKmh = 80f;
        private const float LateMinutes = 5f;
        private const float WheelTurns = 9f;
        private static readonly Quaternion Cluster = Quaternion.Euler(20f, 0f, 0f);
        private static readonly Quaternion Screen = Quaternion.Euler(18f, 30f, 0f);
        private static readonly Quaternion Column = Quaternion.Euler(52f, 0f, 0f);
        private static readonly Vector3 Speed = new Vector3(-0.755f, 1.345f, 4.1f);
        private static readonly Vector3 Lateness = new Vector3(-0.485f, 1.345f, 4.1f);
        private static readonly Vector3 Table = new Vector3(0.03f, 1.36f, 4.05f);
        private static readonly Vector3 WheelAt = new Vector3(BusBody.Driver.x, 1.17f, 3.86f);
        private static readonly Color Off = new Color(0.2f, 0.22f, 0.24f);
        private static readonly Color Alarm = new Color(1f, 0.25f, 0.16f);
        private static readonly Color Good = new Color(0.4f, 0.95f, 0.5f);

        private readonly GameObject root;
        private readonly Transform speed;
        private readonly Transform late;
        private readonly Transform wheel;
        private readonly TextMeshPro digits;
        private readonly TextMeshPro lateText;
        private readonly TextMeshPro doors;
        private readonly TextMeshPro sign;
        private readonly TextMeshPro title;
        private readonly TextMeshPro names;
        private readonly TextMeshPro times;
        private readonly TextMeshPro foot;
        private int kmh = -1;
        private int shown = -1;
        private float shownSpeed;
        private float shownLate;

        public BusDash(Transform bus)
        {
            root = new GameObject("Dash");
            root.transform.SetParent(bus, false);
            Transform r = root.transform;
            speed = DashParts.Needle(r, Speed, Cluster, 0.1f);
            late = DashParts.Needle(r, Lateness, Cluster, 0.1f);
            wheel = DashParts.Wheel(r, WheelAt, Column, 0.23f);
            digits = DashParts.Text(r, Speed + Cluster * new Vector3(0f, -0.058f, 0f), Cluster, 0.032f, DashParts.Ink);
            lateText = DashParts.Text(r, Lateness + Cluster * new Vector3(0f, -0.058f, 0f), Cluster, 0.018f, DashParts.Ink);
            Vector3 lamps = (Speed + Lateness) * 0.5f;
            doors = DashParts.Text(r, lamps + Cluster * new Vector3(0f, 0.1f, 0f), Cluster, 0.017f, Off);
            sign = DashParts.Text(r, lamps + Cluster * new Vector3(0f, 0.065f, 0f), Cluster, 0.017f, DashParts.Amber);
            doors.text = "DOORS";
            Fixed(r, Speed + Cluster * new Vector3(0f, 0.035f, 0f), "km/h");
            Fixed(r, Lateness + Cluster * new Vector3(0f, 0.035f, 0f), "TIME");
            Fixed(r, Lateness + Cluster * new Vector3(-0.055f, -0.012f, 0f), "early");
            Fixed(r, Lateness + Cluster * new Vector3(0.057f, -0.012f, 0f), "late");
            title = DashParts.Text(r, On(-0.165f, 0.088f), Screen, 0.027f, DashParts.Amber, TextAlignmentOptions.Left);
            names = DashParts.Text(r, On(-0.165f, 0.002f), Screen, 0.024f, DashParts.Ink, TextAlignmentOptions.Left);
            times = DashParts.Text(r, On(0.165f, 0.002f), Screen, 0.024f, DashParts.Ink, TextAlignmentOptions.Right);
            foot = DashParts.Text(r, On(-0.165f, -0.09f), Screen, 0.02f, Good, TextAlignmentOptions.Left);
        }

        private static Vector3 On(float x, float y)
        {
            return Table + Screen * new Vector3(x, y, 0f);
        }

        private static void Fixed(Transform root, Vector3 at, string text)
        {
            DashParts.Text(root, at, Cluster, 0.013f, new Color(0.7f, 0.74f, 0.78f)).text = text;
        }

        /// <summary>The parts that do not move, as a part of the inside of the bus.</summary>
        public static void Panel(CityMesh m)
        {
            Color32 black = new Color32(24, 26, 28, 0);
            m.Box(new Vector3(-1.14f, 0.6f, 4.1f), new Vector3(0.9f, 1.16f, 4.52f), black);
            Vector3 middle = (Speed + Lateness) * 0.5f;
            DashParts.Block(m, middle, Cluster, new Vector3(0.62f, 0.27f, 0.16f), DashParts.Panel);
            DashParts.Block(m, middle + Cluster * new Vector3(0f, 0.15f, -0.07f), Cluster, new Vector3(0.66f, 0.025f, 0.2f), black);
            DashParts.Dial(m, Speed, Cluster, 0.1f, 16, 0.76f);
            DashParts.Dial(m, Lateness, Cluster, 0.1f, 10, 0.7f);
            DashParts.Block(m, Table, Screen, new Vector3(0.38f, 0.26f, 0.05f), black);
            DashParts.Plate(m, Table, Screen, new Vector2(0.355f, 0.235f), DashParts.Glow, true, 0.002f);
            m.Box(new Vector3(0.02f, 1.14f, 4.12f), new Vector3(0.1f, 1.28f, 4.2f), black);
            m.Box(new Vector3(WheelAt.x - 0.04f, 0.6f, 3.92f), new Vector3(WheelAt.x + 0.04f, 1.12f, 4.0f), black);
            // Switches left of the driver, a ticket machine to the right, and the pedals.
            for (int i = 0; i < 6; i++)
            {
                m.Box(new Vector3(-1.1f + i % 3 * 0.06f, 1.16f, 4.2f + i / 3 * 0.09f), new Vector3(-1.06f + i % 3 * 0.06f, 1.185f, 4.25f + i / 3 * 0.09f), i == 1 ? new Color32(190, 40, 34, 0) : new Color32(92, 96, 102, 0));
            }
            m.Box(new Vector3(0.42f, 1.16f, 4.12f), new Vector3(0.66f, 1.4f, 4.3f), new Color32(70, 74, 80, 0));
            m.Box(new Vector3(-0.78f, BusBody.Floor + 0.12f, 4.0f), new Vector3(-0.68f, BusBody.Floor + 0.3f, 4.04f), black);
            m.Box(new Vector3(-0.56f, BusBody.Floor + 0.12f, 4.0f), new Vector3(-0.49f, BusBody.Floor + 0.3f, 4.04f), black);
        }

        public void Show(bool on)
        {
            if (root.activeSelf != on)
            {
                root.SetActive(on);
            }
        }

        /// <summary>Every frame: what moves.</summary>
        public void Move(BusNet bus, float dt)
        {
            if (!root.activeSelf)
            {
                return;
            }
            float follow = 1f - Mathf.Exp(-dt * 9f);
            float now = Mathf.Abs(bus.Shown.speed) * 3.6f;
            shownSpeed = Mathf.Lerp(shownSpeed, now, follow);
            shownLate = Mathf.Lerp(shownLate, bus.Late / 60f, follow);
            DashParts.Point(speed, Cluster, shownSpeed / TopKmh);
            DashParts.Point(late, Cluster, 0.5f + shownLate / (LateMinutes * 2f));
            DashParts.Steer(wheel, Column, bus.Shown.steer * WheelTurns);
            int whole = Mathf.RoundToInt(now);
            if (whole != kmh)
            {
                kmh = whole;
                digits.SetText("{0}", whole);
            }
        }

#if UNITY_EDITOR
        /// <summary>For a picture without a game.</summary>
        public void Sample()
        {
            DashParts.Point(speed, Cluster, 47f / TopKmh);
            DashParts.Point(late, Cluster, 0.62f);
            DashParts.Steer(wheel, Column, 30f);
            digits.text = "47";
            lateText.text = "1:10 late";
            doors.color = Alarm;
            sign.text = "LINE 1";
            title.text = "Winkelstraat  340 m";
            names.text = "Winkelstraat\nTown hall\nParkweg\nPolderlaan";
            times.text = "0:35\n1:50\n3:20\n5:05";
            foot.text = "4 on board";
        }
#endif

        /// <summary>A few times per second: the lamps and the timetable.</summary>
        public void Refresh(BusNet bus)
        {
            if (!root.activeSelf)
            {
                return;
            }
            BusLine line = BusLine.City;
            float far = line.Ahead(line.Near(new Vector2(bus.Shown.x, bus.Shown.z), 0f, 0f, out _), line.stops[bus.Next].at);
            int tens = Mathf.RoundToInt(far / 10f);
            int hash = bus.Next + (bus.Stopped + 1) * 31 + (bus.Doors ? 1009 : 0) + (bus.Off ? 2003 : 0) + Mathf.RoundToInt(bus.Late) * 4001 + tens * 97 + bus.Aboard * 13 + (int)(bus.Now2 / 5d) * 7;
            if (hash == shown)
            {
                return;
            }
            shown = hash;
            doors.color = bus.Doors ? Alarm : Off;
            sign.text = bus.Off ? "NOT IN SERVICE" : "LINE " + BusLine.Name;
            lateText.text = BusTimes.LateText(bus.Late);
            title.text = bus.Stopped >= 0 ? "At " + line.stops[bus.Stopped].name : line.stops[bus.Next].name + "  " + tens * 10 + " m";
            string list = string.Empty;
            string when = string.Empty;
            for (int i = 0; i < 4; i++)
            {
                int stop = (bus.Next + i) % line.stops.Length;
                string end = i < 3 ? "\n" : string.Empty;
                list += line.stops[stop].name + end;
                int due = Mathf.RoundToInt(BusTimes.Seconds(line, stop, bus.Next, bus.Stopped, bus.LapStart, 0f, bus.Now2) / 5f) * 5;
                when += due / 60 + ":" + (due % 60).ToString("00") + end;
            }
            names.text = list;
            times.text = when;
            foot.text = (bus.IsLocalDriver ? bus.Aboard - 1 : bus.Aboard) + " on board";
        }
    }
}
