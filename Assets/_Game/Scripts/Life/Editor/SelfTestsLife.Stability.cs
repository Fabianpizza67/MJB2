using System.Collections.Generic;
using CityGame.Economy;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>What goes wrong when things happen at the same time, in the middle of something, or a little late.</summary>
    public static partial class SelfTestsLife
    {
        private static void Stability()
        {
            ClockKeepsTime();
            RestOfAStack();
            LeavingInTheMiddle();
            WorkAfterReconnect();
            StolenCarGone();
            LongPage();
        }

        /// <summary>A page with hundreds of rows is cut before it is sent: too long a message would not arrive at all.</summary>
        private static void LongPage()
        {
            MenuPage page = new MenuPage { key = "test", title = "A very long list", text = "Everything in one page." };
            for (int i = 0; i < 1500; i++)
            {
                page.Button("Row number " + i + " with a text that is about as long as most of them are", "choose " + i);
            }
            page.Button("Back", "back");
            string json = LifeNet.Json(page);
            MenuPage there = JsonUtility.FromJson<MenuPage>(json);
            int n = there.rows.Count;
            Check(json.Length * 2 < 60000 && n > 50 && there.rows[n - 1].act == "back" && there.rows[0].act == "choose 0" && there.rows[n - 2].text.Contains("more"), "a page of 1500 rows is cut to " + n + " rows, and the way back is still there");
            MenuPage small = new MenuPage { title = "Short" };
            small.Button("One", "one").Button("Back", "back");
            Check(JsonUtility.FromJson<MenuPage>(LifeNet.Json(small)).rows.Count == 2, "a short page stays as it is");
        }

        private static void ClockKeepsTime()
        {
            float last = 0f;
            int ticks = 0;
            float now = 0f;
            while (now < 600f)
            {
                now += 0.27f;
                ticks += LifeNet.SecondsDue(now, ref last);
            }
            Check(Mathf.Abs(ticks - now) <= 1f, "ten minutes on the clock are ten minutes of work: " + ticks + " of " + now);
            Check(LifeNet.SecondsDue(now + 300f, ref last) == 5 && LifeNet.SecondsDue(now + 300.5f, ref last) == 0, "after a long stop only a few seconds are made up for");
        }

        private static void RestOfAStack()
        {
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            rig.places[Ann] = rig.places[Bob] = new Vector3(500f, 400f, 500f);
            rig.Give(Ann, "apple", 10);
            rig.life.Items.Drop(Ann, 0, 10);
            while (rig.life.Items.PackOf(2).Room(Items.Find("apple")) > 0)
            {
                rig.Give(Bob, "apple");
            }
            rig.life.Items.Destroy(Bob, 0, 4);
            rig.Pass(rig.life.config.items.drop_minutes * 60f - 120f, 10f);
            DroppedItem Lying()
            {
                foreach (DroppedItem d in rig.life.Items.Drops)
                {
                    return d;
                }
                return null;
            }
            rig.life.Items.Take(Bob, Lying().id);
            Check(Lying() != null && Lying().count == 6 && rig.Count(Bob, "apple") == 60, "what does not fit stays on the ground");
            rig.Pass(200f, 10f);
            Check(Lying() == null, "and is gone at the same time as without touching it");
        }

        private static void LeavingInTheMiddle()
        {
            TestWalletService wallet = LifeRig.Money(5000, 0);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            rig.life.Of(1).onlineSeconds = rig.life.Of(2).onlineSeconds = 100000d;
            rig.life.IsBehind = (a, b) => true;
            rig.places[Ann] = rig.places[Bob] = Vector3.zero;
            rig.life.StartStealing(rig.life.Player(Ann), rig.life.Player(Bob));
            Check(rig.life.Player(Ann).doing != null, "a hand goes to a pocket");
            rig.life.Leave(Bob);
            rig.Pass(20f);
            Check(wallet.GetCash(Wallets.PlayerAccount(Bob)) == 5000 && wallet.GetCash(Wallets.PlayerAccount(Ann)) == 5000, "when the victim logs out nothing is stolen");
            rig.life.Join(Bob);
            rig.clock += 100000d;
            rig.life.StartStealing(rig.life.Player(Ann), rig.life.Player(Bob));
            rig.life.Leave(Ann);
            rig.Pass(20f);
            Check(wallet.GetCash(Wallets.PlayerAccount(Bob)) == 5000 && wallet.GetCash(Wallets.PlayerAccount(Ann)) == 5000, "nor when the thief does");
        }

        private static void WorkAfterReconnect()
        {
            TestWalletService wallet = LifeRig.Money(0, 0);
            LifeRig rig = new LifeRig().Join(Ann);
            rig.life.TakeJob(1, Jobs.Port);
            Work(rig, Ann, Jobs.Port, 10);
            // The connection dies and somebody logs in again on another line: the same person with another number.
            rig.life.Leave(Ann);
            const ulong again = 201;
            rig.owners.Remove(Ann);
            rig.owners[again] = 1;
            rig.life.WalletOf = id => Wallets.PlayerAccount(id == again ? Ann : id);
            rig.life.Join(again);
            Check(!rig.life.OnDuty(again, Jobs.Port) && rig.life.MinutesToday(1, Jobs.Port) == 10, "after a reconnect the work stopped but the minutes are still there");
            rig.desk = Jobs.Find(Jobs.Port).desk;
            rig.life.ClockIn(rig.life.Player(again), Jobs.Port);
            for (int i = 0; i < 6; i++)
            {
                rig.life.Player(again).idle = 0f;
                rig.Pass(60f);
            }
            rig.now = rig.now.AddDays(1);
            rig.Pass(2f);
            rig.life.Leave(again);
            rig.life.Join(again);
            rig.Pass(2f);
            Check(wallet.GetBank(Wallets.PlayerAccount(Ann)) == rig.life.config.jobs.PayFor(960d), "and the day is paid once: " + wallet.GetBank(Wallets.PlayerAccount(Ann)));
        }

        private static void StolenCarGone()
        {
            LifeRig rig = new LifeRig().Join(Ann);
            rig.life.SetStolen(77, true, 1);
            rig.life.CarGone(77);
            List<RowChange> rows = rig.stored[rig.stored.Count - 1].rows;
            Check(!rig.life.IsStolen(77) && rows.Count == 1 && rows[0].delete && rows[0].table == LifeTables.Stolen, "a car that is removed is no longer reported stolen");
        }
    }
}
