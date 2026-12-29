using System.Collections.Generic;
using CityGame.Core;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Housing.Scene
{
    /// <summary>
    /// The signs beside the doors of homes that are for rent or for sale. Only the nearest ones exist: a home of the town that nobody has is always
    /// offered, so there are many.
    /// </summary>
    public static class HomeSigns
    {
        private const float Metres = 38f;
        private const int Most = 14;
        private const float LookEvery = 0.4f;

        /// <summary>The rent and price of homes that are not simply homes of the town.</summary>
        private static readonly Dictionary<int, Vector2Int> Asked = new Dictionary<int, Vector2Int>();
        private static readonly Dictionary<int, GameObject> Signs = new Dictionary<int, GameObject>();
        private static readonly List<int> Gone = new List<int>();
        private static readonly int[] townRents = new int[4];
        private static readonly int[] townPrices = new int[4];
        private static bool known;
        private static float nextLook;
        private static int next;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Clear()
        {
            foreach (GameObject sign in Signs.Values)
            {
                Free(sign);
            }
            Signs.Clear();
            Asked.Clear();
            known = false;
            nextLook = 0f;
        }

        /// <summary>What the town asks, in the order of <see cref="HomeType"/>.</summary>
        public static void SetTown(int[] rents, int[] prices)
        {
            for (int i = 0; i < townRents.Length && i < rents.Length && i < prices.Length; i++)
            {
                townRents[i] = rents[i];
                townPrices[i] = prices[i];
            }
            known = true;
        }

        public static void Set(int number, int rent, int price)
        {
            Asked[number] = new Vector2Int(rent, price);
            Drop(number);
        }

        public static Vector2Int AskedFor(int number)
        {
            HomeSpot spot = HomeBook.Of(number);
            return spot == null ? Vector2Int.zero : Asked.TryGetValue(number, out Vector2Int asked) ? asked : new Vector2Int(townRents[(int)spot.type], townPrices[(int)spot.type]);
        }

        private static void Drop(int number)
        {
            if (Signs.TryGetValue(number, out GameObject sign))
            {
                Signs.Remove(number);
                Free(sign);
            }
        }

        private static void Free(GameObject sign)
        {
            if (sign != null)
            {
                foreach (MeshFilter filter in sign.GetComponentsInChildren<MeshFilter>())
                {
                    Object.Destroy(filter.sharedMesh);
                }
                Object.Destroy(sign);
            }
        }

        /// <summary>Now and then: at most one new sign at a time.</summary>
        public static void Tick()
        {
            if (!known || HeadlessMode.Active || Time.unscaledTime < nextLook)
            {
                return;
            }
            nextLook = Time.unscaledTime + LookEvery;
            Camera eye = Camera.main;
            if (eye == null)
            {
                return;
            }
            Vector3 at = eye.transform.position;
            Gone.Clear();
            foreach (KeyValuePair<int, GameObject> pair in Signs)
            {
                if (Far(pair.Key, at) > Metres * Metres * 1.4f)
                {
                    Gone.Add(pair.Key);
                }
            }
            for (int i = 0; i < Gone.Count; i++)
            {
                Drop(Gone[i]);
            }
            IReadOnlyList<HomeSpot> all = HomeBook.All;
            for (int i = 0; i < all.Count && Signs.Count < Most; i++)
            {
                next = (next + 1) % all.Count;
                HomeSpot spot = all[next];
                if (!Signs.ContainsKey(spot.number) && AskedFor(spot.number) != Vector2Int.zero && Far(spot.number, at) < Metres * Metres)
                {
                    Signs[spot.number] = Hang(spot, AskedFor(spot.number));
                    // The next one soon, so a street is there before somebody walks into it.
                    nextLook = Time.unscaledTime + 0.05f;
                    return;
                }
            }
        }

        private static float Far(int number, Vector3 at)
        {
            IslandBuilding b = HomeBook.Of(number).building;
            float x = b.x - at.x;
            float z = b.z - at.z;
            return x * x + z * z;
        }

        private static GameObject Hang(HomeSpot spot, Vector2Int asked)
        {
            IslandBuilding b = spot.building;
            DoorSpec door = DoorPlan.Flat(spot.number);
            CityMesh m = new CityMesh();
            m.Place(b.Origin, b.yaw);
            m.Kind = SurfaceKind.Lit;
            float yaw = spot.inward + 180f;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            Vector3 along = turn * Vector3.right;
            Vector3 way = turn * Vector3.forward;
            // On the side of the door where the most wall is.
            float side = spot.side != 0 ? Mathf.Sign(Vector3.Dot(along, -door.local)) : Vector3.Dot(along, door.local) > 0f ? -1f : 1f;
            Vector3 middle = door.local + along * side * (door.width * 0.5f + 0.62f) + way * 0.14f + Vector3.up * 1.62f;
            Color32 board = asked.y > 0 && asked.x <= 0 ? new Color32(166, 54, 44, 0) : new Color32(34, 92, 140, 0);
            Vector3 half = new Vector3(Mathf.Abs(along.x), 0f, Mathf.Abs(along.z)) * 0.42f + new Vector3(Mathf.Abs(way.x), 0f, Mathf.Abs(way.z)) * 0.02f + Vector3.up * 0.33f;
            m.Box(middle - half, middle + half, board, false, Faces.None);
            Vector3 face = middle + way * 0.027f;
            m.Text(asked.x > 0 && asked.y > 0 ? "RENT OR BUY" : asked.x > 0 ? "FOR RENT" : "FOR SALE", face + Vector3.up * 0.19f, yaw, new Vector2(0.74f, 0.15f), Color.white);
            if (asked.x > 0)
            {
                m.Text(Money.Format(asked.x) + " a day", face + Vector3.up * 0.0f, yaw, new Vector2(0.74f, 0.12f), Color.white);
            }
            if (asked.y > 0)
            {
                m.Text(Money.Format(asked.y), face + Vector3.up * (asked.x > 0 ? -0.18f : 0f), yaw, new Vector2(0.74f, 0.12f), Color.white);
            }
            GameObject root = new GameObject("HomeSign_" + spot.number);
            GameObject seen = IslandWorld.MeshObject(root.transform, "Board", m.ToMesh("Board"), IslandWorld.Material, false);
            BoxCollider box = seen.AddComponent<BoxCollider>();
            box.isTrigger = false;
            seen.AddComponent<HomeSignUse>().Number = spot.number;
            SignTexts texts = new SignTexts(m.texts);
            texts.Step(m.texts.Count);
            texts.ToObject(root.transform);
            return root;
        }
    }

    /// <summary>A sign to aim at: it opens the page of the home.</summary>
    public sealed class HomeSignUse : Interactable
    {
        public int Number { get; set; }

        public override string Prompt => "E: About " + HomeBook.Address(Number);

        public override void Interact(bool repeat)
        {
            LifeNet.Instance?.OpenPage("home:" + Number);
        }
    }
}
