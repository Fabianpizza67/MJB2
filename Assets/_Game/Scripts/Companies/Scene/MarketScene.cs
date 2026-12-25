using System.Collections.Generic;
using CityGame.Boats;
using CityGame.Life.Scene;
using CityGame.World;
using CityGame.World.Expansion;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Companies.Scene
{
    /// <summary>
    /// The market as a player sees it: one mesh for each stall, made again when something on it changes, the box to aim at, the town worker behind a stall
    /// and the town people who walk up to one. What they buy is decided and counted on the server. Only the tables and poles are solid, everywhere alike.
    /// </summary>
    public static class MarketScene
    {
        private const float WalkSpeed = 1.3f;

        /// <summary>A busy stall is drawn anew at most this often.</summary>
        private const float RedrawSeconds = 0.5f;

        /// <summary>From further away nobody is seen at the stalls.</summary>
        private const float PeopleFrom = 90f;

        private sealed class Guest
        {
            public int stall;
            public TownPerson person;
            public Vector3[] leave;
            public float leavesAt;
        }

        private static readonly StallLook[] Looks = new StallLook[MarketPlan.Count];
        private static readonly GameObject[] Drawn = new GameObject[MarketPlan.Count];
        private static readonly float[] DrawnAt = new float[MarketPlan.Count];
        private static readonly bool[] Stale = new bool[MarketPlan.Count];
        private static readonly TownPerson[] Helpers = new TownPerson[MarketPlan.Count];
        private static readonly Dictionary<int, Guest> Guests = new Dictionary<int, Guest>();
        private static readonly List<int> Gone = new List<int>();
        private static GameObject root;

        public static int GuestCount => Guests.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            root = null;
            Guests.Clear();
            System.Array.Clear(Looks, 0, Looks.Length);
            System.Array.Clear(Drawn, 0, Drawn.Length);
            System.Array.Clear(DrawnAt, 0, DrawnAt.Length);
            System.Array.Clear(Helpers, 0, Helpers.Length);
        }

        /// <summary>What nobody walks through, on the server and every client. It is not drawn: the mesh of the stall is.</summary>
        public static void Solids(Transform parent, CityPalette p)
        {
            Material wood = p.Get("Wood_Bench");
            for (int i = 0; i < MarketPlan.Count; i++)
            {
                Transform stall = PropKit.Group(parent, "MarketStall");
                stall.SetPositionAndRotation(MarketPlan.At(i), Quaternion.Euler(0f, MarketPlan.Yaw(i), 0f));
                Hidden(PropKit.Block(stall, "Table", -MarketPlan.HalfWidth, MarketPlan.HalfWidth, 0f, MarketPlan.TableTop, -MarketPlan.HalfDeep, MarketPlan.HalfDeep, wood));
                Hidden(PropKit.Block(stall, "Pole", StallMesh.PoleX - 0.04f, StallMesh.PoleX + 0.04f, 0f, StallMesh.BackTop, StallMesh.BackZ - 0.04f, StallMesh.BackZ + 0.04f, wood));
                Hidden(PropKit.Block(stall, "Pole", -StallMesh.PoleX - 0.04f, -StallMesh.PoleX + 0.04f, 0f, StallMesh.BackTop, StallMesh.BackZ - 0.04f, StallMesh.BackZ + 0.04f, wood));
            }
        }

        private static void Hidden(GameObject block)
        {
            block.GetComponent<MeshRenderer>().enabled = false;
        }

        /// <summary>From the server: how a stall looks.</summary>
        public static void Set(StallLook look)
        {
            if (look.stall < Looks.Length)
            {
                Looks[look.stall] = look;
                Stale[look.stall] = true;
            }
        }

        /// <summary>What this computer knows of a stall.</summary>
        public static StallLook LookOf(int stall)
        {
            return Looks[stall];
        }

        /// <summary>Once a second on the computer of a player.</summary>
        public static void Make()
        {
            if (root == null)
            {
                root = new GameObject("Market");
                for (int i = 0; i < MarketPlan.Count; i++)
                {
                    Use(i);
                    Stale[i] = true;
                }
            }
            for (int i = 0; i < Helpers.Length; i++)
            {
                bool there = Looks[i].helped && Near(i);
                if (there && Helpers[i] == null)
                {
                    Helpers[i] = TownPerson.Create(root.transform, MarketPlan.Front(i, -0.5f, 0.6f), MarketPlan.Yaw(i), 7100 + i * 13, 0);
                }
                else if (!there && Helpers[i] != null)
                {
                    Object.Destroy(Helpers[i].gameObject);
                    Helpers[i] = null;
                }
            }
        }

        private static void Use(int stall)
        {
            GameObject go = new GameObject("Stall " + (stall + 1));
            go.transform.SetParent(root.transform, false);
            go.transform.SetPositionAndRotation(MarketPlan.At(stall) + Vector3.up * 0.85f, Quaternion.Euler(0f, MarketPlan.Yaw(stall), 0f));
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.size = new Vector3(2.5f, 1.2f, 1.2f);
            box.isTrigger = true;
            go.AddComponent<PageUse>().Set("stall:" + stall, "E: Market stall");
        }

        private static bool Near(int stall)
        {
            Camera eye = Camera.main;
            return eye != null && (eye.transform.position - MarketPlan.At(stall)).sqrMagnitude < PeopleFrom * PeopleFrom;
        }

        /// <summary>Every frame: draws what changed, one stall at a time, and moves the customers on.</summary>
        public static void Tick()
        {
            for (int i = 0; root != null && i < Stale.Length; i++)
            {
                if (Stale[i] && (Drawn[i] == null || Time.unscaledTime - DrawnAt[i] >= RedrawSeconds))
                {
                    Stale[i] = false;
                    DrawnAt[i] = Time.unscaledTime;
                    if (Drawn[i] != null)
                    {
                        IslandWorld.Free(Drawn[i]);
                    }
                    Drawn[i] = StallMesh.Make(root.transform, i, Looks[i]);
                    break;
                }
            }
            if (Guests.Count > 0)
            {
                MoveGuests();
            }
        }

        // ---------------------------------------------------------------- customers

        public static void Come(int id, int stall, int seed)
        {
            if (Guests.ContainsKey(id) || stall >= MarketPlan.Count || !Near(stall))
            {
                return;
            }
            Vector3[] way = MarketPlan.Way(stall, seed, out Vector3[] back);
            TownPerson person = TownPerson.Create(null, way[0], MarketPlan.Yaw(stall) + 180f, seed, 0);
            person.Walk(way, MarketPlan.Yaw(stall) + 180f, false);
            Guests.Add(id, new Guest { stall = stall, person = person, leave = back, leavesAt = Time.time + ShopFloor.Length(way) / WalkSpeed + 5f });
        }

        /// <summary>The stall is gone, or what they wanted is: turn around.</summary>
        public static void TurnAround(int id)
        {
            if (Guests.TryGetValue(id, out Guest guest))
            {
                guest.leavesAt = 0f;
            }
        }

        private static void MoveGuests()
        {
            Gone.Clear();
            foreach (KeyValuePair<int, Guest> pair in Guests)
            {
                Guest g = pair.Value;
                if (g.person == null)
                {
                    Gone.Add(pair.Key);
                }
                else if (g.leave != null && Time.time >= g.leavesAt)
                {
                    if (g.leavesAt > 0f)
                    {
                        g.person.Nod();
                    }
                    g.person.Walk(ShopFloor.Rest(g.leave, g.person.transform.position), 0f, true);
                    g.leave = null;
                }
            }
            for (int i = 0; i < Gone.Count; i++)
            {
                Guests.Remove(Gone[i]);
            }
        }

        /// <summary>The connection ended.</summary>
        public static void Clear()
        {
            foreach (Guest guest in Guests.Values)
            {
                if (guest.person != null)
                {
                    Object.Destroy(guest.person.gameObject);
                }
            }
            Guests.Clear();
            System.Array.Clear(Looks, 0, Looks.Length);
            System.Array.Clear(Helpers, 0, Helpers.Length);
            if (root != null)
            {
                IslandWorld.Free(root);
                root = null;
            }
        }
    }
}
