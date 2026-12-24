using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Farms.Scene
{
    /// <summary>A cow or a chicken that walks a little over its field and stops to graze. Only to look at: everybody sees their own.</summary>
    public sealed class FieldAnimal : MonoBehaviour
    {
        private static Mesh cowMesh;
        private static Mesh chickenMesh;

        private Rect area;
        private bool cow;
        private float phase;
        private Vector3 from;
        private Vector3 to;
        private float leg;
        private float length;

        public static void Make(Transform parent, Rect area, bool cow, int seed)
        {
            if (cowMesh == null)
            {
                cowMesh = Cow();
                chickenMesh = Chicken();
            }
            GameObject go = IslandWorld.MeshObject(parent, cow ? "Cow" : "Chicken", cow ? cowMesh : chickenMesh, IslandWorld.Material, true);
            FieldAnimal a = go.AddComponent<FieldAnimal>();
            a.area = area;
            a.cow = cow;
            a.phase = seed * 0.618f % 1f;
            a.from = a.Spot(1);
            a.to = a.Spot(2);
            a.leg = a.phase * 20f;
            go.transform.position = a.from;
        }

        private Vector3 Spot(int n)
        {
            float x = Mathf.Repeat(phase * 7.13f + n * 0.379f, 1f);
            float z = Mathf.Repeat(phase * 3.77f + n * 0.617f, 1f);
            return new Vector3(Mathf.Lerp(area.xMin + 1.5f, area.xMax - 1.5f, x), 0.03f, Mathf.Lerp(area.yMin + 1.5f, area.yMax - 1.5f, z));
        }

        private int spot = 2;

        private void Update()
        {
            leg += Time.deltaTime;
            length = (to - from).magnitude / (cow ? 0.7f : 0.9f);
            float rest = cow ? 14f : 6f;
            if (leg > length + rest)
            {
                leg = 0f;
                spot++;
                from = to;
                to = Spot(spot);
                return;
            }
            float t = Mathf.Clamp01(leg / Mathf.Max(0.1f, length));
            transform.position = Vector3.Lerp(from, to, t);
            Vector3 way = to - from;
            if (t < 1f && way.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(way), 90f * Time.deltaTime);
            }
        }

        private static Mesh Cow()
        {
            CityMesh m = new CityMesh();
            Color32 white = new Color32(232, 228, 218, 0);
            Color32 black = new Color32(38, 36, 36, 0);
            Color32 pink = new Color32(214, 160, 148, 0);
            m.Place(Vector3.zero, 0f);
            m.Box(new Vector3(-0.32f, 0.7f, -0.85f), new Vector3(0.32f, 1.35f, 0.7f), white);
            m.Box(new Vector3(-0.33f, 0.95f, -0.5f), new Vector3(0.33f, 1.36f, 0.05f), black);
            m.Box(new Vector3(-0.33f, 0.9f, 0.35f), new Vector3(0.33f, 1.36f, 0.71f), black);
            m.Box(new Vector3(-0.17f, 1.05f, 0.7f), new Vector3(0.17f, 1.5f, 1.2f), black);
            m.Box(new Vector3(-0.12f, 1.05f, 1.2f), new Vector3(0.12f, 1.3f, 1.3f), pink);
            m.Box(new Vector3(-0.16f, 0.6f, -0.7f), new Vector3(0.16f, 0.72f, -0.35f), pink);
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -0.24f : 0.24f;
                float z = i < 2 ? -0.7f : 0.5f;
                m.Box(new Vector3(x - 0.08f, 0f, z - 0.08f), new Vector3(x + 0.08f, 0.72f, z + 0.08f), i % 3 == 0 ? black : white);
            }
            return m.ToMesh("Cow");
        }

        private static Mesh Chicken()
        {
            CityMesh m = new CityMesh();
            Color32 brown = new Color32(168, 98, 54, 0);
            Color32 red = new Color32(196, 48, 40, 0);
            Color32 yellow = new Color32(226, 172, 62, 0);
            m.Place(Vector3.zero, 0f);
            m.Box(new Vector3(-0.1f, 0.14f, -0.16f), new Vector3(0.1f, 0.36f, 0.14f), brown);
            m.Box(new Vector3(-0.05f, 0.3f, -0.26f), new Vector3(0.05f, 0.46f, -0.14f), new Color32(110, 62, 38, 0));
            m.Box(new Vector3(-0.055f, 0.34f, 0.1f), new Vector3(0.055f, 0.5f, 0.21f), brown);
            m.Box(new Vector3(-0.015f, 0.5f, 0.11f), new Vector3(0.015f, 0.56f, 0.19f), red);
            m.Box(new Vector3(-0.02f, 0.4f, 0.21f), new Vector3(0.02f, 0.44f, 0.26f), yellow);
            m.Box(new Vector3(-0.06f, 0f, -0.02f), new Vector3(-0.04f, 0.14f, 0f), yellow);
            m.Box(new Vector3(0.04f, 0f, -0.02f), new Vector3(0.06f, 0.14f, 0f), yellow);
            return m.ToMesh("Chicken");
        }
    }
}
