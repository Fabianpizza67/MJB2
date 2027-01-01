using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Freight
{
    /// <summary>
    /// The index of all crates: by company, by vehicle, by who carries them and by square of the map. There can be thousands, and nothing that happens every
    /// second looks at all of them. <see cref="Track"/> is called whenever a crate is written, so the lists are always right.
    /// </summary>
    public sealed partial class FreightWorld
    {
        /// <summary>The side of one square of the map, in metres. Players hear of the crates in the squares around them.</summary>
        public const float CellMetres = 64f;

        private static readonly List<Crate> None = new List<Crate>();
        private readonly Dictionary<long, List<Crate>> ofCompany = new Dictionary<long, List<Crate>>();
        private readonly Dictionary<long, List<Crate>> inCar = new Dictionary<long, List<Crate>>();
        private readonly Dictionary<long, List<Crate>> inArms = new Dictionary<long, List<Crate>>();
        private readonly Dictionary<long, List<Crate>> ofOrder = new Dictionary<long, List<Crate>>();
        private readonly Dictionary<long, List<Crate>> inCell = new Dictionary<long, List<Crate>>();

        public int Count => crates.Count;

        public static long CellOf(Vector3 at)
        {
            return CellKey(Mathf.FloorToInt(at.x / CellMetres), Mathf.FloorToInt(at.z / CellMetres));
        }

        public static long CellKey(int x, int z)
        {
            return ((long)x << 32) ^ (uint)z;
        }

        /// <summary>The crates on the ground in one square of the map.</summary>
        public IReadOnlyList<Crate> InCell(long cell)
        {
            return inCell.TryGetValue(cell, out List<Crate> list) ? list : None;
        }

        private static List<Crate> Of(Dictionary<long, List<Crate>> lists, long key)
        {
            return lists.TryGetValue(key, out List<Crate> list) ? list : None;
        }

        private static void Put(Dictionary<long, List<Crate>> lists, long key, Crate c, ref List<Crate> now)
        {
            if (!lists.TryGetValue(key, out List<Crate> list))
            {
                lists.Add(key, list = new List<Crate>());
            }
            if (now == list)
            {
                return;
            }
            now?.Remove(c);
            now = list;
            list.Add(c);
        }

        private static void Out(Crate c, ref List<Crate> now)
        {
            now?.Remove(c);
            now = null;
        }

        /// <summary>Puts a crate in the right lists for what it is now.</summary>
        private void Track(Crate c)
        {
            if (c.company != 0)
            {
                Put(ofCompany, c.company, c, ref c.byCompany);
            }
            else
            {
                Out(c, ref c.byCompany);
            }
            if (c.freight > 0)
            {
                Put(ofOrder, c.freight, c, ref c.byOrder);
            }
            else
            {
                Out(c, ref c.byOrder);
            }
            if (c.place != CratePlace.Ground)
            {
                Put(c.place == CratePlace.Vehicle ? inCar : inArms, c.holder, c, ref c.byHolder);
                Out(c, ref c.byCell);
                c.inside = 0;
                return;
            }
            Out(c, ref c.byHolder);
            if (c.byCell == null || c.seen != c.at)
            {
                c.seen = c.at;
                c.inside = HomeBook.PlaceAt(c.at);
            }
            Put(inCell, CellOf(c.at), c, ref c.byCell);
        }

        private void Untrack(Crate c)
        {
            Out(c, ref c.byCompany);
            Out(c, ref c.byHolder);
            Out(c, ref c.byCell);
            Out(c, ref c.byOrder);
        }

        /// <summary>A new crate, as part of a change.</summary>
        private Crate Make(LifeChange change, string item, int amount, int mark, long company, long freight, CratePlace place, long holder, Vector3 at, float yaw = 0f)
        {
            Crate c = new Crate
            {
                id = nextCrate++, item = item, amount = amount, mark = mark, company = company, freight = freight, place = place, holder = holder, at = at, yaw = yaw, made = life.Now()
            };
            crates.Add(c.id, c);
            Write(change, c);
            return c;
        }

        // ---------------------------------------------------------------- where crates are

        /// <summary>What somebody has in their arms or on their hand truck. Do not change crates while going through it.</summary>
        public IReadOnlyList<Crate> AllCarriedBy(long owner)
        {
            return Of(inArms, owner);
        }

        /// <summary>What somebody carries: the one that was taken last. Null for empty hands.</summary>
        public Crate CarriedBy(long owner)
        {
            List<Crate> list = Of(inArms, owner);
            return list.Count > 0 ? list[list.Count - 1] : null;
        }

        public int InVehicle(long vehicle)
        {
            return Of(inCar, vehicle).Count;
        }

        /// <summary>Everything of a company, wherever it is. A copy, so the crates can be changed.</summary>
        public List<Crate> AllOf(long company)
        {
            return new List<Crate>(Of(ofCompany, company));
        }

        private readonly List<Crate> near = new List<Crate>();

        /// <summary>The crates on the ground within some metres of a place. The same list every time: use it at once.</summary>
        private List<Crate> Near(Vector3 at, float metres)
        {
            near.Clear();
            int x0 = Mathf.FloorToInt((at.x - metres) / CellMetres);
            int x1 = Mathf.FloorToInt((at.x + metres) / CellMetres);
            int z0 = Mathf.FloorToInt((at.z - metres) / CellMetres);
            int z1 = Mathf.FloorToInt((at.z + metres) / CellMetres);
            for (int x = x0; x <= x1; x++)
            {
                for (int z = z0; z <= z1; z++)
                {
                    List<Crate> list = Of(inCell, CellKey(x, z));
                    for (int i = 0; i < list.Count; i++)
                    {
                        if ((list[i].at - at).sqrMagnitude <= metres * metres)
                        {
                            near.Add(list[i]);
                        }
                    }
                }
            }
            return near;
        }
    }
}
