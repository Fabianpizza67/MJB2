using System.Threading.Tasks;
using CityGame.Characters;
using CityGame.Core;
using CityGame.Economy;
using CityGame.Homes;
using CityGame.Homes.UI;
using CityGame.Player;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.World.EditorTools
{
    /// <summary>The bank, the locksmith, the town hall and the own apartment, asked over the network like a player does.</summary>
    public static partial class IslandPlayTest
    {
        private static string lastAnswer;

        private static void OnAnswer(bool ok, string text)
        {
            lastAnswer = text;
        }

        private static async Task<string> Ask(HomeRequest what, int number)
        {
            lastAnswer = null;
            CityServicesNet.Instance.Ask(what, number);
            await Until(() => lastAnswer != null, "an answer to " + what, 5f);
            return lastAnswer;
        }

        private static async Task<string> Money(bool deposit, long cents)
        {
            lastAnswer = null;
            await Task.Delay(450);
            CityServicesNet.Instance.MoveMoney(deposit, cents);
            await Until(() => lastAnswer != null, "an answer of the machine", 5f);
            return lastAnswer;
        }

        private static async Task Window(CityPage page, int number, string picture)
        {
            CityWindow.Open(page, number);
            await Task.Delay(200);
            Check(CityWindow.IsOpen, "window: " + page + " opens");
            await Picture(picture);
            CityWindow.Close();
            await Task.Delay(50);
            Check(!UiFocus.IsOpen, "window: " + page + " gives the mouse back");
        }

        private static async Task Homes()
        {
            CityServicesNet.Answered += OnAnswer;
            string account = Wallets.PlayerAccount(Me);
            await Until(() => HomeClient.OwnFlat != 0, "the own apartment", 5f);
            int flat = HomeClient.OwnFlat;
            Check(HomeClient.HasKey(flat) && HomeService.Current.OfOwner(HomeService.Current.OwnerOf(Me)).number == flat, "home: everybody in the world has an apartment and its key");

            IslandBuilding bank = IslandData.Current.Find("bank");
            await Go(bank.World(new Vector3(2.4f, 0.1f, 1.8f)), bank.yaw + 180f);
            long cash = Wallets.Service.GetCash(account);
            long inBank = Wallets.Service.GetBank(account);
            await Money(false, 2500);
            Check(Wallets.Service.GetCash(account) == cash + 2500 && Wallets.Service.GetBank(account) == inBank - 2500, "bank: the machine outside gives cash");
            await Money(true, 2500);
            Check(Wallets.Service.GetCash(account) == cash && Wallets.Service.GetBank(account) == inBank, "bank: and takes it back");
            await Window(CityPage.CashMachine, 0, "window-atm");

            Check((await Ask(HomeRequest.BuyCopy, flat)).Contains("locksmith"), "keys: no copy at the bank");
            IslandBuilding shop = IslandData.Current.Find("keys");
            await Go(shop.World(new Vector3(0.5f, 0.1f, -3.2f)), shop.yaw + 180f);
            await Ask(HomeRequest.BuyCopy, flat);
            Check(HomeClient.Keys.Length == 2 && Wallets.Service.GetBank(account) == inBank - 500, "keys: a copy at the locksmith for 5 euro (" + lastAnswer + ")");
            await Window(CityPage.Locksmith, 0, "window-locksmith");

            IslandBuilding hall = IslandData.Current.Find("hall");
            await Go(hall.World(new Vector3(-8.9f, hall.FloorY + 0.1f, -4.4f)), hall.yaw + 180f);
            Check(CivicStations.CanReach(Me, CivicStation.TownHallCounter), "town hall: the ID desk inside is the service desk");
            await Ask(HomeRequest.ReplaceLost, 0);
            Check(HomeClient.Keys.Length == 1 && HomeClient.HasKey(flat) && Wallets.Service.GetBank(account) == inBank - 1500, "town hall: a new key for 10 euro, the copy is dead (" + lastAnswer + ")");

            DoorSpec door = DoorPlan.Flat(flat);
            Vector3 outside = door.World + Quaternion.Euler(0f, door.Yaw, 0f) * new Vector3(0f, 0.1f, 0.75f);
            Check(FlatRooms.At(outside) == 0, "home: outside the door is not inside");
            await Go(outside, door.Yaw + 180f);
            Check(HomeClient.IsLocked(door), "home: the door is locked");
            int rang = 0;
            System.Action<DoorSpec, bool> count = (d, knock) => rang += d == door ? 1 : 0;
            CityServicesNet.Rang += count;
            await Ask(HomeRequest.Ring, flat);
            await Task.Delay(1100);
            await Ask(HomeRequest.Knock, flat);
            await Task.Delay(100);
            CityServicesNet.Rang -= count;
            Check(rang == 2, "home: the bell and the knock are heard");
            await Window(CityPage.FlatDoor, flat, "window-door");
            await Window(CityPage.Keys, 0, "window-keys");
            Check((await Ask(HomeRequest.Ring, flat + 40)).Contains("Stand at"), "home: no ringing at a door far away");

            await Ask(HomeRequest.Drop, flat);
            Check(CityDoorsNet.Instance.ServerToggle(Me, door.index) != null && !CityDoors.IsOpen(door), "home: locked out without the key");
            HomeService.Current.AdminReset("test", HomeService.Current.At(flat));
            await Until(() => HomeClient.HasKey(flat), "the new key", 3f);
            CityDoorsNet.Instance.Request(door);
            await Task.Delay(400);
            Check(CityDoors.IsOpen(door), "home: the key opens the door");
            FlatRooms.BedSpot(flat, out Vector3 bed, out float yaw);
            await Go(bed, yaw);
            Check(FlatRooms.At(Player.transform.position) == flat, "home: the bed spot is inside the own apartment");
            LeftBehindNet.Instance.Leave(777, CharacterService.Current.Find(Me).record.looks, bed + new Vector3(0f, 0f, 0.6f), yaw, 60f);
            FlatRooms.InBed(flat, out Vector3 lie, out _);
            HomeService.Current.Ensure(778, "Sleeper");
            LeftBehindNet.Instance.Leave(HomeService.Current.OwnerOf(Me), CharacterService.Current.Find(Me).record.looks, lie, yaw, 60f);
            Check(LeftBehindNet.Instance.Count == 2, "left: two bodies are there");
            Player.GetComponent<PlayerView>().enabled = true;
            await Until(() => LeftBehindNet.Instance.Drawn > 0, "bodies are drawn", 3f);
            await Task.Delay(700);
            Check(LeftBehindNet.Instance.Count == 1, "left: the body of somebody who is back goes at once");
            await Picture("home");
            CityServicesNet.Answered -= OnAnswer;
        }

        /// <summary>Music through the cafe's door, water at the canal, and no traffic without driving cars.</summary>
        private static async Task Sounds()
        {
            Ambience.CityAmbience city = Ambience.CityAmbience.Instance;
            Check(city != null, "sound: the city has sound");
            IslandBuilding cafe = IslandData.Current.Find("cafe");
            DoorSpec front = null;
            foreach (DoorSpec d in DoorPlan.All)
            {
                front = d.kind == DoorKind.Entrance && d.building == cafe ? d : front;
            }
            await Go(cafe.World(new Vector3(cafe.door, 0.1f, -3f)), cafe.yaw);
            await Until(() => city.MusicOf("cafe", out _) > 0.1f, "music in the cafe", 15f);
            float inside = city.MusicOf("cafe", out float clear);
            await Go(cafe.World(new Vector3(cafe.door, 0.1f, 2.5f)), cafe.yaw + 180f);
            if (CityDoors.IsOpen(front))
            {
                CityDoorsNet.Instance.Request(front);
            }
            await Task.Delay(1500);
            float closed = city.MusicOf("cafe", out float dull);
            CityDoorsNet.Instance.Request(front);
            await Task.Delay(1500);
            float open = city.MusicOf("cafe", out float half);
            Check(CityDoors.IsOpen(front) && inside > open && open > closed * 2f && clear > half && half > dull * 2f,
                "sound: cafe music inside " + inside.ToString("0.000") + ", open door " + open.ToString("0.000") + ", closed door " + closed.ToString("0.000") + ", filter " + clear + " / " + half + " / " + dull);
            await Go(new Vector3(260f, 0.3f, 7f), 180f);
            await Task.Delay(800);
            Check(city.WaterVolume > 0.01f, "sound: water at the canal (" + city.WaterVolume + ")");
            Check(city.TrafficVolume == 0f, "sound: no traffic when nobody drives");
        }
    }
}
