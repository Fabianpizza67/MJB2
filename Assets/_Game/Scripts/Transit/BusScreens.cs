using CityGame.World;
using CityGame.World.Island;
using TMPro;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>The two screens for passengers under the ceiling: line, destination, the next stop and the minutes to the three after it.</summary>
    public sealed class BusScreens
    {
        private const int After = 3;
        private const float Wide = 1.02f;
        private const float High = 0.46f;
        private static readonly Vector3[] Places = { new Vector3(0f, 2.51f, 2.5f), new Vector3(0f, 2.51f, -1.05f) };
        private static readonly Color Grey = new Color(0.62f, 0.7f, 0.76f);

        private readonly GameObject root;
        private readonly TextMeshPro[] head = new TextMeshPro[Places.Length];
        private readonly TextMeshPro[] state = new TextMeshPro[Places.Length];
        private readonly TextMeshPro[] next = new TextMeshPro[Places.Length];
        private readonly TextMeshPro[] names = new TextMeshPro[Places.Length];
        private readonly TextMeshPro[] minutes = new TextMeshPro[Places.Length];
        private int shown = -1;

        public BusScreens(Transform bus)
        {
            root = new GameObject("Screens");
            root.transform.SetParent(bus, false);
            Quaternion facing = Quaternion.identity;
            for (int i = 0; i < Places.Length; i++)
            {
                Vector3 c = Places[i];
                float left = -Wide * 0.5f + 0.04f;
                head[i] = DashParts.Text(root.transform, c + new Vector3(left, 0.175f, 0f), facing, 0.05f, Color.white, TextAlignmentOptions.Left);
                state[i] = DashParts.Text(root.transform, c + new Vector3(-left, 0.175f, 0f), facing, 0.04f, Color.white, TextAlignmentOptions.Right);
                next[i] = DashParts.Text(root.transform, c + new Vector3(left, 0.075f, 0f), facing, 0.075f, DashParts.Amber, TextAlignmentOptions.Left);
                names[i] = DashParts.Text(root.transform, c + new Vector3(left, -0.105f, 0f), facing, 0.05f, DashParts.Ink, TextAlignmentOptions.Left);
                minutes[i] = DashParts.Text(root.transform, c + new Vector3(-left, -0.105f, 0f), facing, 0.05f, Grey, TextAlignmentOptions.Right);
            }
        }

        /// <summary>The cases of the screens, as a part of the inside of the bus.</summary>
        public static void Cases(CityMesh m)
        {
            foreach (Vector3 c in Places)
            {
                DashParts.Block(m, c, Quaternion.identity, new Vector3(Wide, High, 0.06f), DashParts.Panel);
                DashParts.Plate(m, c, Quaternion.identity, new Vector2(Wide - 0.03f, High - 0.03f), DashParts.Glow, true, 0.002f);
                DashParts.Plate(m, c + new Vector3(0f, 0.175f, 0f), Quaternion.identity, new Vector2(Wide - 0.03f, 0.08f), new Color32(18, 92, 98, 0), true, 0.003f);
                m.Box(c + new Vector3(-0.3f, High * 0.5f, 0.01f), c + new Vector3(-0.27f, BusBody.Roof - 0.07f - c.y, 0.04f), DashParts.Panel);
                m.Box(c + new Vector3(0.27f, High * 0.5f, 0.01f), c + new Vector3(0.3f, BusBody.Roof - 0.07f - c.y, 0.04f), DashParts.Panel);
            }
        }

        public void Show(bool on)
        {
            if (root.activeSelf != on)
            {
                root.SetActive(on);
            }
        }

        /// <summary>A few times per second; the texts are only made again when one of them changes.</summary>
        public void Refresh(BusNet bus)
        {
            if (!root.activeSelf)
            {
                return;
            }
            BusLine line = BusLine.City;
            int count = line.stops.Length;
            int first = bus.Stopped >= 0 ? bus.Stopped : bus.Next;
            int hash = first + (bus.Stopped >= 0 ? 100 : 0) + (bus.Off ? 200 : 0) + (bus.Doors ? 400 : 0);
            for (int i = 1; i <= After; i++)
            {
                hash = hash * 61 + Mathf.RoundToInt(Due(bus, line, (first + i) % count) / 60f);
            }
            if (hash == shown)
            {
                return;
            }
            shown = hash;
            string to = bus.Off ? "Not in service" : BusLine.Name + "   " + line.stops[line.Destination(bus.Next)].name;
            string now = (bus.Stopped >= 0 ? "This is " : "Next stop: ") + line.stops[first].name;
            string list = string.Empty;
            string when = string.Empty;
            for (int i = 1; i <= After; i++)
            {
                int stop = (first + i) % count;
                string end = i < After ? "\n" : string.Empty;
                list += line.stops[stop].name + end;
                when += BusTimes.Text(Due(bus, line, stop)) + end;
            }
            for (int i = 0; i < Places.Length; i++)
            {
                head[i].text = to;
                state[i].text = bus.Doors ? "Doors open" : string.Empty;
                next[i].text = now;
                names[i].text = list;
                minutes[i].text = when;
            }
        }

#if UNITY_EDITOR
        /// <summary>For a picture without a game.</summary>
        public void Sample()
        {
            for (int i = 0; i < Places.Length; i++)
            {
                head[i].text = "1   Town hall";
                state[i].text = "Doors open";
                next[i].text = "Next stop: Winkelstraat";
                names[i].text = "Town hall\nParkweg\nPolderlaan";
                minutes[i].text = "2 min\n4 min\n5 min";
            }
        }
#endif

        private static float Due(BusNet bus, BusLine line, int stop)
        {
            return BusTimes.Seconds(line, stop, bus.Next, bus.Stopped, bus.LapStart, bus.Late, bus.Now2);
        }
    }
}
