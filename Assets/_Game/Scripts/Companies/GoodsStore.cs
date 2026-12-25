using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Companies
{
    /// <summary>A place where goods of a company are, from which crates can be packed and into which they can be emptied.</summary>
    public interface IGoodsStore
    {
        Company Company { get; }
        string Name { get; }

        /// <summary>Where somebody or a vehicle has to be near.</summary>
        Vector3 Place { get; }

        /// <summary>Orders arrive here and are fetched here. False for a stall of the market, where only crates of the company itself are used.</summary>
        bool Main { get; }

        /// <summary>What is there now.</summary>
        List<KeyValuePair<string, int>> Goods { get; }

        /// <summary>How many more of something fit.</summary>
        int Room(string item);

        /// <summary>Takes goods out as part of a change. False, and nothing done, when there are not enough.</summary>
        bool Take(LifeChange change, string item, int amount, out int mark);

        /// <summary>Puts goods in as part of a change. False, and nothing done, when they do not fit.</summary>
        bool Put(LifeChange change, string item, int amount, int mark);

        /// <summary>After the change is stored: show it to who is there.</summary>
        void Changed();
    }

    /// <summary>The storage crates in the building of a company.</summary>
    public sealed class PremisesStore : IGoodsStore
    {
        private readonly CompanyWorld all;

        public PremisesStore(CompanyWorld all, Company company)
        {
            this.all = all;
            Company = company;
        }

        public Company Company { get; }

        public string Name => Company.name;

        public Vector3 Place => Company.premises != null ? ShopFloor.Of(Company.premises.building).Origin : Vector3.zero;

        public bool Main => true;

        public List<KeyValuePair<string, int>> Goods
        {
            get
            {
                List<KeyValuePair<string, int>> list = new List<KeyValuePair<string, int>>();
                HashSet<string> seen = new HashSet<string>();
                for (int i = 0; i < Company.fittings.Count; i++)
                {
                    Fitting f = Company.fittings[i];
                    for (int p = 0; CompanyWorld.Stores(f.kind) && f.placed && p < f.places.Length; p++)
                    {
                        if (f.places[p] != null && f.places[p].amount > 0 && seen.Add(f.places[p].item))
                        {
                            list.Add(new KeyValuePair<string, int>(f.places[p].item, all.InCrates(Company, f.places[p].item)));
                        }
                    }
                }
                return list;
            }
        }

        public int Room(string item)
        {
            return all.CrateRoom(Company, item);
        }

        public bool Take(LifeChange change, string item, int amount, out int mark)
        {
            mark = 0;
            if (amount <= 0 || all.InCrates(Company, item) < amount)
            {
                return false;
            }
            all.TakeFromCrates(change, Company, item, amount, out mark);
            return true;
        }

        public bool Put(LifeChange change, string item, int amount, int mark)
        {
            if (amount <= 0 || all.CrateRoom(Company, item) < amount)
            {
                return false;
            }
            all.PutInCrates(change, Company, item, amount, mark);
            return true;
        }

        public void Changed()
        {
            all.ShowFloor(Company);
        }
    }
}
