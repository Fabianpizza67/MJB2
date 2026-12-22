using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using CityGame.Life;
using CityGame.Net;
using CityGame.Player;
using CityGame.Server;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Network.Server.EditorTools
{
    /// <summary>
    /// Daily life with real client programs: arriving at the harbour, a thing that changes hands over the ground, a cell that waits for somebody who
    /// left. And how much a server has to do with players all over the map (-loadclients 10).
    /// </summary>
    public static partial class OnlinePlayTest
    {
        private static async Task LifePlayThrough(ServerConfig settings, IGameStore store)
        {
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            string a = "La_" + tag;
            string b = "Lb_" + tag;
            ServerHost host = await StartServer(settings, store);
            Process clientA = StartClient("register " + a + " password1;login " + a + " password1;wait 15;logout;wait 3;login " + a + " password1;wait 90;quit", Path.GetFullPath("Temp/online-life-a.log"));
            Process clientB = StartClient("register " + b + " password1;login " + b + " password1;wait 90;quit", Path.GetFullPath("Temp/online-life-b.log"));
            try
            {
                LifeWorld life = LifeWorld.Current;
                await Until(() => Entry(host, a) != null && Entry(host, a).inWorld && Entry(host, b) != null && Entry(host, b).inWorld, "both in the world");
                ulong idA = host.Sessions.FindName(a).clientId;
                ulong idB = host.Sessions.FindName(b).clientId;
                await Until(() => life.Player(idA) != null && life.Player(idB) != null, "both have a daily life");
                long ownerA = life.Player(idA).owner;
                Check((Player(host, a).transform.position - Harbour.Landing).magnitude < 4f, "life: a new account walks off the ferry");
                Check(life.NextStep(ownerA) == 0, "life: with the first-hour list");
                LifeChange change = new LifeChange();
                life.Items.Give(ownerA, "apple", 3, change);
                life.Items.Done(ownerA, change);
                Pack pack = life.Items.PackOf(ownerA);
                int apples = 0;
                while (apples < Pack.Most && pack.ItemAt(apples) != "apple")
                {
                    apples++;
                }
                string put = life.Items.Drop(idA, apples, 2);
                Check(string.IsNullOrEmpty(put) || pack.CountAt(apples) == 1, "life: two apples on the ground: slot " + apples + ", " + put);
                long drop = 0;
                foreach (DroppedItem one in life.Items.Drops)
                {
                    drop = one.id;
                }
                Put(host, b, Player(host, a).transform.position + new Vector3(0.8f, 0.1f, 0f), 180f);
                await Task.Delay(600);
                string taken = life.Items.Take(idB, drop);
                string twice = life.Items.Take(idA, drop);
                Check(life.Items.PackOf(life.Player(idB).owner).Count("apple") == 2 && life.Items.PackOf(ownerA).Count("apple") == 1, "life: one of them has them: " + taken + " / " + twice);
                Check((await host.Admin.Execute("sentence " + a + " 20 test")).Contains("prison"), "life: an admin sends somebody to prison");
                await Task.Delay(700);
                Check(LawRooms.InPrisonBlock(Player(host, a).transform.position), "life: into a cell");
                await Until(() => Entry(host, a) == null, "A logs out", 30f);
                await Until(() => Entry(host, a) != null && Entry(host, a).inWorld && life.Player(host.Sessions.FindName(a).clientId) != null, "A back");
                await Task.Delay(1200);
                Check(LawRooms.InPrisonBlock(Player(host, a).transform.position) && life.IsDetained(ownerA), "life: still in the cell after logging out and in");
                Check((await host.Admin.Execute("release " + a)).Contains("free") && !life.IsDetained(ownerA), "life: and free again");
                Stop(clientA);
                await Until(() => Entry(host, a) == null, "A is gone without a word", 30f);
                await Task.Delay(3000);
                Check(Entry(host, b) != null, "life: somebody else stays connected when a player's computer stops");
            }
            finally
            {
                Stop(clientA);
                Stop(clientB);
            }
            await Until(() => Entry(host, a) == null && Entry(host, b) == null, "both clients gone", 30f);
            await StopServer(host);
        }

        /// <summary>Only when asked for (-onlineparts Load): it measures and has nothing that can fail but the logins.</summary>
        private static async Task LoadPlayThrough(ServerConfig settings, IGameStore store)
        {
            if (Argument("-onlineparts") == null)
            {
                return;
            }
            int count = int.TryParse(Argument("-loadclients"), out int asked) ? asked : 10;
            string tag = Guid.NewGuid().ToString("N").Substring(0, 6);
            // Straight into the store: one address may only register a few accounts an hour.
            byte[] salt = PasswordHasher.NewSalt();
            byte[] hash = PasswordHasher.Hash("password1", salt, PasswordHasher.Iterations);
            for (int i = 0; i < count; i++)
            {
                store.CreateAccount(new NewAccount { username = "Lo" + i + "_" + tag, email = "player@example.com", passwordHash = hash, passwordSalt = salt,
                    iterations = PasswordHasher.Iterations, rulesVersion = int.MaxValue }, out _);
            }
            mostPlayers = 32;
            ServerHost host = await StartServer(settings, store);
            mostPlayers = 4;
            List<Process> clients = new List<Process>();
            int before = Application.targetFrameRate;
            Application.targetFrameRate = -1;
            try
            {
                await Task.Delay(3000);
                string empty = await Measure(10);
                for (int i = 0; i < count; i++)
                {
                    string name = "Lo" + i + "_" + tag;
                    clients.Add(StartClient("login " + name + " password1;wait 120;quit", Path.GetFullPath("Temp/online-load-" + i + ".log")));
                    await Task.Delay(700);
                }
                await Until(() => LifeWorld.Current.Players.Count >= count, "everybody in the world", 60f);
                IslandBuilding[] all = IslandData.Current.buildings;
                Vector3[] places = new Vector3[count];
                for (int i = 0; i < count; i++)
                {
                    IslandBuilding house = all[(i * 2 + 1) * all.Length / (count * 2)];
                    places[i] = house.World(new Vector3(0f, 0.2f, 2.5f));
                    Put(host, "Lo" + i + "_" + tag, places[i], house.yaw);
                }
                await Task.Delay(3000);
                string standing = await Measure(10);
                bool running = true;
                async Task Walk()
                {
                    for (int step = 0; running; step++)
                    {
                        for (int i = 0; i < count; i++)
                        {
                            Player(host, "Lo" + i + "_" + tag)?.GetComponent<PlayerController>().ServerTeleport(places[i] + new Vector3(step % 20 < 10 ? step % 10 * 3f : 30f - step % 10 * 3f, 0f, 0f), 90f);
                        }
                        await Task.Delay(500);
                    }
                }
                Task walking = Walk();
                string moving = await Measure(10);
                running = false;
                await walking;
                UnityEngine.Debug.Log("SERVERLOAD " + count + " clients; empty: " + empty + "; standing: " + standing + "; moving 6 m/s: " + moving);
                Check(host.Sessions != null, "load: measured");
            }
            finally
            {
                Application.targetFrameRate = before;
                for (int i = 0; i < clients.Count; i++)
                {
                    Stop(clients[i]);
                }
            }
            await Until(() => LifeWorld.Current.Players.Count == 0, "all clients gone", 60f);
            await StopServer(host);
        }

        /// <summary>What a frame costs when nothing holds it back, and the memory in use (editor included, so compare the lines with each other).</summary>
        private static async Task<string> Measure(int seconds)
        {
            int frames = Time.frameCount;
            Stopwatch watch = Stopwatch.StartNew();
            await Task.Delay(seconds * 1000);
            double wall = watch.Elapsed.TotalSeconds;
            int made = Mathf.Max(1, Time.frameCount - frames);
            return (wall * 1000d / made).ToString("F2") + " ms a frame without a limit, " + UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024) + " MB + "
                + GC.GetTotalMemory(false) / (1024 * 1024) + " MB managed";
        }
    }
}
