using System.Collections.Generic;
using CityGame.Core;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.Scene
{
    /// <summary>What everybody knows about a rented building: the name on it, the logo and whether it is open.</summary>
    public struct ShopFront
    {
        public string name;
        public byte icon;
        public byte colour;
        public byte colourB;
        public bool open;

        /// <summary>The owner bought a sign: with the logo and in the colours of the company.</summary>
        public bool sign;
        public byte from;
        public byte until;
    }

    /// <summary>The boards on the outside of rented buildings. They hang over the old name, which is part of the street.</summary>
    public static class ShopFronts
    {
        private const float BoardHeight = 0.62f;
        private static readonly Dictionary<int, ShopFront> Fronts = new Dictionary<int, ShopFront>();
        private static readonly Dictionary<int, GameObject> Boards = new Dictionary<int, GameObject>();

        public static IReadOnlyDictionary<int, ShopFront> All => Fronts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            Fronts.Clear();
            Boards.Clear();
        }

        /// <summary>On the server and on every client.</summary>
        public static void Set(int building, ShopFront front)
        {
            IslandBuilding b = ShopFloor.Of(building);
            if (b == null)
            {
                return;
            }
            Fronts[building] = front;
            RentedRooms.Set(b, true);
            if (!HeadlessMode.Active)
            {
                TakeDown(building);
                Boards[building] = Hang(b, front);
            }
        }

        public static void Remove(int building)
        {
            if (Fronts.Remove(building))
            {
                TakeDown(building);
                ShopScene.Forget(building);
                RentedRooms.Set(ShopFloor.Of(building), false);
            }
        }

        public static void Clear()
        {
            foreach (int building in new List<int>(Fronts.Keys))
            {
                Remove(building);
            }
        }

        private static void TakeDown(int building)
        {
            if (Boards.TryGetValue(building, out GameObject old))
            {
                Boards.Remove(building);
                if (old != null)
                {
                    foreach (MeshFilter filter in old.GetComponentsInChildren<MeshFilter>())
                    {
                        Object.Destroy(filter.sharedMesh);
                    }
                    Object.Destroy(old);
                }
            }
        }

        private static GameObject Hang(IslandBuilding b, ShopFront front)
        {
            CityMesh m = new CityMesh();
            m.Place(b.Origin, b.yaw);
            m.Kind = SurfaceKind.Lit;
            float half = b.width * 0.5f;
            float logo = front.sign ? 0.7f : 0f;
            float oldWidth = 0.35f + (b.name ?? string.Empty).Length * 0.17f;
            float w = Mathf.Min(half - 0.25f, Mathf.Max(oldWidth + 0.04f, 0.4f + front.name.Length * 0.17f + logo * 0.5f));
            float middle = Mathf.Clamp(b.door, -half + w + 0.2f, half - w - 0.2f);
            float y = Mathf.Max(DoorPlan.EntranceTop(b) + 0.2f, b.floorHeight - 0.45f) - 0.03f;
            Color32 board = front.sign ? Matt(CompanyLogos.Colour(front.colour)) : new Color32(236, 232, 220, 0);
            Color32 ink = front.sign ? CompanyLogos.Colour(front.colourB) : new Color32(52, 54, 62, 255);
            m.Box(new Vector3(middle - w, y, 0.02f), new Vector3(middle + w, y + BoardHeight, 0.2f), board, false, Faces.Back);
            // Somebody who looks at the front has the high x at the left hand.
            m.Text(front.name, new Vector3(middle - logo * 0.5f, y + BoardHeight * 0.5f, 0.215f), 0f, new Vector2(2f * w - 0.3f - logo, 0.42f), SignTexts.Ink(ink));
            if (front.sign)
            {
                Logo(m, new Vector3(middle + w - 0.4f, y + BoardHeight * 0.5f, 0.21f), 0.23f, front.icon, Matt(CompanyLogos.Colour(front.colourB)));
            }
            // Open or closed, at the side of the door where the number is not.
            float side = b.door > 0f ? 1f : -1f;
            float x = Mathf.Clamp(b.door + side * (DoorPlan.EntranceWidth(b) * 0.5f + 0.42f), -half + 0.35f, half - 0.35f);
            m.Box(new Vector3(x - 0.27f, 1.42f, 0f), new Vector3(x + 0.27f, 1.82f, 0.05f), front.open ? new Color32(48, 124, 72, 0) : new Color32(150, 48, 44, 0), false, Faces.Back);
            m.Text(front.open ? "OPEN" : "CLOSED", new Vector3(x, 1.68f, 0.056f), 0f, new Vector2(0.46f, 0.15f), Color.white);
            m.Text(front.from == front.until ? "all day" : front.from + " - " + front.until, new Vector3(x, 1.51f, 0.056f), 0f, new Vector2(0.46f, 0.1f), Color.white);

            GameObject root = new GameObject("ShopFront_" + b.street + b.number);
            Renderer seen = IslandWorld.MeshObject(root.transform, "Board", m.ToMesh("Board"), IslandWorld.Material, false).GetComponent<Renderer>();
            SignTexts texts = new SignTexts(m.texts);
            texts.Step(m.texts.Count);
            Renderer letters = texts.ToObject(root.transform).GetComponent<Renderer>();
            LODGroup far = root.AddComponent<LODGroup>();
            far.SetLODs(new[] { new LOD(0.012f, new[] { seen, letters }) });
            far.RecalculateBounds();
            return root;
        }

        internal static Color32 Matt(Color32 c)
        {
            return new Color32(c.r, c.g, c.b, 0);
        }

        internal static void Logo(CityMesh m, Vector3 at, float size, int icon, Color32 colour)
        {
            Vector2[] shape = CompanyLogos.Shape(icon);
            for (int i = 0; i < shape.Length; i++)
            {
                Vector2 a = shape[i] * size;
                Vector2 b = shape[(i + 1) % shape.Length] * size;
                m.Triangle(at, at + new Vector3(a.x, a.y, 0f), at + new Vector3(b.x, b.y, 0f), Vector3.forward, colour);
            }
        }
    }
}
