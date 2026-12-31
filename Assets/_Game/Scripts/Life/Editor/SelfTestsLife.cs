using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Items, hunger, shops, jobs and the law without a running game: this file has the items and the store.</summary>
    public static partial class SelfTestsLife
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        public static void Run()
        {
            IWalletService before = Wallets.Current;
            try
            {
                Migrations12();
                Slots();
                Dropping();
                Giving();
                Twice();
                Backpack();
                Eating();
                Storing();
                More();
            }
            finally
            {
                Wallets.SetService(before);
                LifeWorld.End();
            }
        }

        static partial void More();

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "life: " + what);
        }

        /// <summary>
        /// Whether a statement only gives a table new columns, each with a value for the rows that are there already. Adds them to the list as "table.column".
        /// </summary>
        private static bool AddsColumns(string statement, HashSet<string> columns)
        {
            string[] parts = System.Text.RegularExpressions.Regex.Replace(statement, @"\s+", " ").Split(new[] { " ADD COLUMN IF NOT EXISTS " }, StringSplitOptions.None);
            string[] start = parts[0].Split(' ');
            if (parts.Length < 2 || start.Length != 3 || start[0] != "ALTER" || start[1] != "TABLE")
            {
                return false;
            }
            for (int i = 1; i < parts.Length; i++)
            {
                string column = parts[i].Trim();
                column = i < parts.Length - 1 && column.EndsWith(",", StringComparison.Ordinal) ? column.Substring(0, column.Length - 1) : column;
                if (column.IndexOf(',') >= 0 || !column.Contains(" DEFAULT ") && column.Contains(" NOT NULL"))
                {
                    return false;
                }
                columns.Add(start[2] + "." + column.Substring(0, column.IndexOf(' ')));
            }
            return true;
        }

        /// <summary>035: the only column that changed, from 64 to 160 characters. Nothing that is stored gets another value.</summary>
        private const string WiderDamage = "ALTER TABLE VEHICLES MODIFY DAMAGE VARCHAR(160) NOT NULL DEFAULT ''";

        /// <summary>The new files only add tables and columns, and every table the code uses has its columns in one of them.</summary>
        private static void Migrations12()
        {
            List<Migration> all = Migrations.Read(ServerHost.MigrationsFolder);
            string sql = string.Empty;
            HashSet<string> added = new HashSet<string>();
            bool adds = true;
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].number < 12)
                {
                    continue;
                }
                foreach (string statement in all[i].statements)
                {
                    if (all[i].number == 44 && !statement.StartsWith("CREATE ", StringComparison.Ordinal) && !statement.StartsWith("ALTER ", StringComparison.Ordinal))
                    {
                        // The first supermarket is paid out there; SelfTestsMigration044 counts the money.
                        continue;
                    }
                    string upper = statement.ToUpperInvariant().Replace("ON DELETE ", string.Empty);
                    adds &= (upper.StartsWith("CREATE TABLE IF NOT EXISTS ", StringComparison.Ordinal) || AddsColumns(statement, added) || upper.Trim() == WiderDamage) && !upper.Contains("DROP ") && !upper.Contains("DELETE ")
                        && !upper.Contains("UPDATE ");
                    sql += statement + "\n;";
                }
            }
            Check(adds, "the migrations from 012 on only add tables and columns");
            for (int i = 0; i < LifeTables.All.Length; i++)
            {
                LifeTable table = LifeTables.All[i];
                int at = sql.IndexOf("CREATE TABLE IF NOT EXISTS " + table.name + " (", StringComparison.Ordinal);
                bool good = at >= 0;
                string body = good ? sql.Substring(at, sql.IndexOf("\n;", at, StringComparison.Ordinal) - at) : string.Empty;
                for (int c = 0; good && c < table.columns.Length; c++)
                {
                    good = body.Contains("    " + table.columns[c] + " ") || added.Contains(table.name + "." + table.columns[c]);
                }
                string keys = "PRIMARY KEY (" + string.Join(", ", table.columns, 0, table.keys) + ")";
                Check(good && body.Contains(keys), "table " + table.name + " has the columns and the key of the code");
            }
        }

        private static void Slots()
        {
            LifeRig rig = new LifeRig().Join(Ann);
            Pack pack = rig.life.Items.PackOf(1);
            rig.Give(Ann, "apple", 13);
            Check(pack.ItemAt(0) == "apple" && pack.CountAt(0) == 10 && pack.CountAt(1) == 3 && pack.Count("apple") == 13, "13 apples take two places of at most 10");
            rig.Give(Ann, "apple", 4);
            Check(pack.CountAt(1) == 7 && pack.ItemAt(2) == null, "more of the same goes on the stack that is there");
            Check(rig.life.Items.Move(Ann, 0, 5, 4) == null && pack.CountAt(0) == 6 && pack.CountAt(5) == 4 && pack.Count("apple") == 17, "a stack can be split");
            rig.Give(Ann, "water", 1);
            Check(rig.life.Items.Move(Ann, 2, 0, 1) == null && pack.ItemAt(0) == "water" && pack.ItemAt(2) == "apple" && pack.CountAt(2) == 6, "two different things change places");
            string[] wrong = { rig.life.Items.Move(Ann, 0, 0, 1), rig.life.Items.Move(Ann, 0, 9, 1), rig.life.Items.Move(Ann, -1, 3, 1), rig.life.Items.Move(Ann, 4, 3, 1), rig.life.Items.Move(Ann, 2, 3, 99), rig.life.Items.Move(Ann, 2, 3, -5) };
            Check(Array.TrueForAll(wrong, w => w != null) && pack.Count("apple") == 17 && pack.Count("water") == 1, "moves that make no sense change nothing");
            LifeChange change = new LifeChange();
            Check(!rig.life.Items.Give(1, "coffee", 9, change) && change.Empty && pack.Count("coffee") == 0, "what does not fit is not given at all");
        }

        private static void Dropping()
        {
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            rig.places[Ann] = new Vector3(500f, 400f, 500f);
            rig.places[Bob] = rig.places[Ann] + Vector3.right;
            rig.places[Cor] = rig.places[Ann] + Vector3.right * 30f;
            rig.Give(Ann, "sandwich", 3);
            rig.life.Items.Drop(Ann, 0, 2);
            DroppedItem drop = null;
            foreach (DroppedItem d in rig.life.Items.Drops)
            {
                drop = d;
            }
            Check(drop != null && drop.count == 2 && rig.Count(Ann, "sandwich") == 1, "two of three sandwiches lie on the ground");
            Check(rig.life.Items.Take(Cor, drop.id).Contains("too far") && rig.Count(Cor, "sandwich") == 0, "from far away nobody can take it");
            rig.life.Items.Take(Bob, drop.id);
            string late = rig.life.Items.Take(Ann, drop.id);
            Check(rig.Count(Bob, "sandwich") == 2 && late.Contains("gone") && rig.Count(Ann, "sandwich") == 1, "two people take the same thing: the first gets it, the second nothing");
            Check(rig.life.Items.Drop(Ann, 0, 5) != null && rig.life.Items.Drop(Ann, 3, 1) != null && rig.life.Items.Drop(Ann, 0, 0) != null && rig.Count(Ann, "sandwich") == 1, "nobody drops more than they have");
            // Full pockets: part of it is taken, the rest stays.
            for (int i = 0; i < 5; i++)
            {
                rig.Give(Cor, "pistol");
            }
            rig.Give(Cor, "bread_roll", 8);
            rig.places[Cor] = rig.places[Ann];
            rig.Give(Ann, "bread_roll", 5);
            rig.life.Items.Drop(Ann, 1, 5);
            foreach (DroppedItem d in rig.life.Items.Drops)
            {
                drop = d;
            }
            rig.life.Items.Take(Cor, drop.id);
            int left = 0;
            foreach (DroppedItem d in rig.life.Items.Drops)
            {
                left += d.count;
            }
            Check(rig.Count(Cor, "bread_roll") == 10 && left == 3, "with nearly full pockets the rest stays on the ground");
            rig.now = rig.now.AddMinutes(rig.life.config.items.drop_minutes + 1);
            rig.life.Items.Tidy();
            Check(new List<DroppedItem>(rig.life.Items.Drops).Count == 0, "after a while it is gone");
        }

        private static void Giving()
        {
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            rig.Give(Ann, "water", 2);
            Check(rig.life.Items.Give(Ann, 0, 1).Contains("Nobody") && rig.Count(Ann, "water") == 2, "handing over needs somebody in front");
            rig.inFront = Bob;
            rig.life.Items.Give(Ann, 0, 1);
            Check(rig.Count(Ann, "water") == 1 && rig.Count(Bob, "water") == 1, "one bottle goes to the other person");
            for (int i = 0; i < 5; i++)
            {
                rig.Give(Bob, "baton");
            }
            rig.Give(Ann, "taser");
            Check(rig.life.Items.Give(Ann, 1, 1).Contains("no free place") && rig.Count(Ann, "taser") == 1 && rig.Count(Bob, "taser") == 0, "somebody with full pockets gets nothing, and nothing is lost");
            Check(rig.life.Items.Destroy(Ann, 1, 1).Contains("Police equipment") && rig.Count(Ann, "taser") == 1, "police equipment is not destroyed");
            Check(rig.life.Items.Destroy(Ann, 0, 1) != null && rig.Count(Ann, "water") == 0, "a bottle can be destroyed");
            rig.life.Player(Ann).cuffed = true;
            Check(rig.life.Items.Drop(Ann, 1, 1).Contains("handcuffed") && rig.life.Items.Give(Ann, 1, 1).Contains("handcuffed") && rig.life.Items.Use(Ann, 1).Contains("handcuffed"), "in handcuffs nobody touches their things");
        }

        /// <summary>A double click or a repeated message: the second request was made for pockets that are different by now.</summary>
        private static void Twice()
        {
            LifeRig rig = new LifeRig().Join(Ann);
            GameObject go = new GameObject("LifeNetTest");
            try
            {
                LifeNet net = go.AddComponent<LifeNet>();
                net.UseForTest(rig.life);
                rig.places[Ann] = new Vector3(500f, 400f, 500f);
                rig.Give(Ann, "apple", 5);
                int serial = rig.life.Items.PackOf(1).Serial;
                net.Do(Ann, LifeAsk.Drop, serial, 0, 2, 0);
                net.Do(Ann, LifeAsk.Drop, serial, 0, 2, 0);
                Check(rig.Count(Ann, "apple") == 3 && new List<DroppedItem>(rig.life.Items.Drops).Count == 1, "a double click on Drop drops once");
                serial = rig.life.Items.PackOf(1).Serial;
                net.Do(Ann, LifeAsk.Move, serial, 0, 3, 1);
                net.Do(Ann, LifeAsk.Move, serial, 0, 3, 1);
                Check(rig.life.Items.PackOf(1).CountAt(3) == 1 && rig.Count(Ann, "apple") == 3, "a repeated move is done once");
                Check(net.Do(Ann, LifeAsk.Drop, rig.life.Items.PackOf(1).Serial, long.MaxValue, 1, 0) != null && net.Do(Ann, LifeAsk.Hold, 0, -7, 0, 0) == null, "impossible places do nothing");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        private static void Backpack()
        {
            LifeRig rig = new LifeRig().Join(Ann);
            rig.Give(Ann, "backpack");
            Pack pack = rig.life.Items.PackOf(1);
            Check(pack.Backpack && pack.Size == 18 && pack.Count("backpack") == 0, "a first backpack goes straight on the back: 18 places");
            rig.Give(Ann, "backpack");
            Check(pack.Count("backpack") == 1 && rig.life.Items.Use(Ann, 0).Contains("already"), "a second one is a thing in a pocket");
            rig.life.Items.Move(Ann, 0, 12, 1);
            Check(rig.life.Items.TakeOff(Ann).Contains("Empty") && pack.Backpack, "a backpack with something in it stays on");
            rig.life.Items.Move(Ann, 12, 0, 1);
            rig.life.Items.TakeOff(Ann);
            Check(!pack.Backpack && pack.Size == 6 && pack.Count("backpack") == 2, "an empty one comes off and is in a pocket");
        }

        private static void Eating()
        {
            LifeRig rig = new LifeRig().Join(Ann);
            Citizen c = rig.life.Of(1);
            c.hunger = 30f;
            c.thirst = 30f;
            rig.Give(Ann, "sandwich", 2);
            rig.life.Hold(Ann, 0);
            Check(rig.life.StatusOf(rig.life.Player(Ann)).item == Items.Find("sandwich").index + 1, "a sandwich from pocket 1 is in the hand");
            rig.life.UseHeld(Ann);
            string fast = rig.life.UseHeld(Ann);
            Check(Mathf.Abs(c.hunger - 70f) < 0.1f && rig.Count(Ann, "sandwich") == 1 && fast != null, "eating fills 40, and two bites in one moment do not count");
            rig.clock += 5d;
            rig.life.UseHeld(Ann);
            Check(c.hunger == 100f && rig.Count(Ann, "sandwich") == 0 && rig.life.Player(Ann).heldSlot == -1, "never more than full, and the hand is empty after the last one");
            c.hunger = 26f;
            c.thirst = 100f;
            rig.told.Clear();
            rig.Pass(600f, 5f);
            Check(rig.told.Count == 1 && rig.told[0].Contains("hungry") && !rig.life.IsFed(Ann), "one warning when it gets low (" + rig.told.Count + ")");
            c.hunger = 0f;
            rig.hurt.Clear();
            rig.Pass(300f);
            float hurt = rig.hurt.TryGetValue(Ann, out float h) ? h : 0f;
            Check(hurt > 4f && hurt < 6f, "with an empty stomach health goes down slowly: " + hurt + " in 5 minutes");
            float before = c.thirst;
            rig.life.Leave(Ann);
            rig.Pass(600f, 10f);
            Check(c.thirst == before, "nobody gets thirsty while logged out");
        }

        /// <summary>The same through the real queue and store: everything comes back, and a change that breaks halfway leaves nothing behind.</summary>
        private static void Storing()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            WriteQueue queue = new WriteQueue(store);
            try
            {
                long ann = Account(store, "Lann");
                long bob = Account(store, "Lbob");
                LifeRig rig = new LifeRig(new LifeSaver(queue), store.LoadLife());
                rig.owners[Ann] = ann;
                rig.owners[Bob] = bob;
                rig.places[Ann] = new Vector3(500f, 400f, 500f);
                rig.places[Bob] = rig.places[Ann];
                rig.Join(Ann, Bob);
                rig.Give(Ann, "backpack");
                rig.Give(Ann, "apple", 12);
                rig.life.Items.Move(Ann, 0, 10, 3);
                rig.life.Items.Drop(Ann, 1, 2);
                rig.life.Of(ann).hunger = 55f;
                // The connection breaks right after the last request.
                rig.life.Leave(Ann);
                Flush(queue);
                LifeRig again = new LifeRig(null, store.LoadLife());
                Pack pack = again.life.Items.PackOf(ann);
                List<DroppedItem> drops = new List<DroppedItem>(again.life.Items.Drops);
                Check(pack.Backpack && pack.CountAt(0) == 7 && pack.CountAt(10) == 3 && pack.Count("apple") == 10 && drops.Count == 1 && drops[0].count == 2 && Mathf.Abs(again.life.Of(ann).hunger - 55f) < 0.1f,
                    "pockets, backpack, hunger and the ground come back after a restart, together still 12 apples");
                Check(again.life.FindPerson("lann")?.id == ann && again.life.FindPerson("nobody") == null, "accounts are found by name");

                store.BreakNextLife = true;
                rig.life.Items.Take(Bob, drops[0].id);
                Flush(queue);
                again = new LifeRig(null, store.LoadLife());
                Check(again.life.Items.PackOf(bob).Count("apple") + new List<DroppedItem>(again.life.Items.Drops).Count * 2 == 2, "a change that breaks halfway in the store is done completely or not at all");
                Check(rig.life.Admin("test", "giveitem", new List<string> { "Ann", "water", "2" }).Contains("got") && rig.life.Items.PackOf(ann).Count("water") == 2
                    && rig.life.Admin("test", "takeitem", new List<string> { "Ann", "water", "3" }).Contains("does not have")
                    && rig.life.Admin("test", "giveitem", new List<string> { "Ann", "nonsense" }).Contains("no item") && rig.life.Admin("test", "inventory", new List<string> { "Ann" }).Contains("water"),
                    "an admin gives, takes and sees items, also of somebody who is away");
                Flush(queue);
            }
            finally
            {
                queue.Dispose();
            }
        }

        private static long Account(IGameStore store, string name)
        {
            store.CreateAccount(new NewAccount { username = name, email = "a@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 1, rulesVersion = 1 }, out long id);
            return id;
        }

        private static void Flush(WriteQueue queue)
        {
            queue.Publish();
            Check(queue.WaitUntilStored(8000), "the changes are stored");
        }
    }
}
