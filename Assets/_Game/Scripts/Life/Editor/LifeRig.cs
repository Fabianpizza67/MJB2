using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>A daily life world where the test says who stands where and what time it is.</summary>
    public sealed class LifeRig
    {
        public const ulong Ann = 101;
        public const ulong Bob = 102;
        public const ulong Cor = 103;

        public readonly LifeWorld life;
        public readonly Dictionary<ulong, long> owners = new Dictionary<ulong, long> { { Ann, 1 }, { Bob, 2 }, { Cor, 3 } };
        public readonly Dictionary<ulong, Vector3> places = new Dictionary<ulong, Vector3>();
        public readonly List<string> told = new List<string>();
        public readonly Dictionary<ulong, float> hurt = new Dictionary<ulong, float>();
        public readonly List<LifeChange> stored = new List<LifeChange>();
        public DeskKind? desk;
        public ulong inFront = ulong.MaxValue;
        public double clock = 100d;
        public DateTime now = new DateTime(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

        private sealed class Keep : ILifePersistence
        {
            public LifeRig rig;
            public ILifePersistence next;

            public void Store(LifeChange change)
            {
                rig.stored.Add(change);
                next?.Store(change);
            }

            public void LogAdmin(string by, string action)
            {
                next?.LogAdmin(by, action);
            }
        }

        public LifeRig(ILifePersistence persistence = null, LifeData data = null, LifeConfig config = null)
        {
            life = new LifeWorld(new Keep { rig = this, next = persistence }, data, config ?? TestPrices.Make())
            {
                OwnerOf = id => owners.TryGetValue(id, out long owner) ? owner : 0, CanReach = (id, kind) => desk == kind, InFrontOf = id => inFront,
                Tell = (id, text) => told.Add(id + ": " + text), Now = () => now, Clock = () => clock, Collapsed = id => false,
                Hurt = (id, amount, why) => hurt[id] = (hurt.TryGetValue(id, out float before) ? before : 0f) + amount,
                Place = (id, position, yaw) => places[id] = position
            };
            // Most tests are not about driving.
            life.config.cars.police_requires_licence = false;
            life.Where = id => places.TryGetValue(id, out Vector3 place) ? place : Vector3.zero;
            life.ClientOf = owner =>
            {
                foreach (KeyValuePair<ulong, long> pair in owners)
                {
                    if (pair.Value == owner && life.Player(pair.Key) != null)
                    {
                        return pair.Key;
                    }
                }
                return ulong.MaxValue;
            };
        }

        /// <summary>Everybody walks in, with some money.</summary>
        public LifeRig Join(params ulong[] who)
        {
            for (int i = 0; i < who.Length; i++)
            {
                life.Know(owners[who[i]], who[i] == Ann ? "Ann" : who[i] == Bob ? "Bob" : "Cor", who[i] == Ann ? "Ann Bakker" : who[i] == Bob ? "Bob Smit" : "Cor Vos", "10000000" + owners[who[i]] % 10);
                life.Join(who[i]);
            }
            return this;
        }

        public void Give(ulong who, string item, int number = 1)
        {
            LifeChange change = new LifeChange();
            SelfTests.Check(life.Items.Give(owners[who], item, number, change), "life: the test gives " + number + " x " + item);
            life.Items.Done(owners[who], change);
        }

        public int Count(ulong who, string item)
        {
            return life.Items.PackOf(owners[who]).Count(item);
        }

        public void Pass(float seconds, float step = 1f)
        {
            for (float t = 0f; t < seconds; t += step)
            {
                clock += step;
                now = now.AddSeconds(step);
                life.Tick(step);
            }
        }

        /// <summary>Opens a page and chooses the first row that has the text in it. Returns the answer.</summary>
        public string Choose(ulong who, string key, string text, string typed = "")
        {
            MenuPage page = life.Open(who, key, out string no);
            if (page == null)
            {
                return no;
            }
            MenuRow row = page.rows.Find(r => r.act.Length > 0 && r.text.Contains(text));
            if (row == null)
            {
                return "no row with " + text;
            }
            life.Choose(who, page.key, page.serial, row.act, typed, out string answer);
            return answer;
        }

        public string Read(ulong who, string key)
        {
            MenuPage page = life.Open(who, key, out string no);
            if (page == null)
            {
                return "(closed) " + no;
            }
            string all = page.title + "\n" + page.text;
            for (int i = 0; i < page.rows.Count; i++)
            {
                all += "\n" + page.rows[i].text;
            }
            return all;
        }

        public static TestWalletService Money(long cash, long bank)
        {
            TestWalletService wallet = new TestWalletService();
            Wallets.SetService(wallet);
            wallet.Open(Wallets.PlayerAccount(Ann), cash, bank);
            wallet.Open(Wallets.PlayerAccount(Bob), cash, bank);
            wallet.Open(Wallets.PlayerAccount(Cor), cash, bank);
            return wallet;
        }
    }
}
