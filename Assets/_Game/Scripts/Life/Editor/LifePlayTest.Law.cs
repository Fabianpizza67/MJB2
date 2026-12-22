using System;
using System.Threading.Tasks;
using CityGame.Life.UI;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>The police part of the daily life play test: lockers, gear, police cars, a lock that is broken open, a cell and going free.</summary>
    public static partial class LifePlayTest
    {
        private static async Task Law()
        {
            foreach (string item in new[] { "sandwich", "bread_roll", "apple", "coffee" })
            {
                LifeChange change = new LifeChange();
                Life.Items.PackOf(Mine.owner).Take(item, Count(item), change);
                Life.Items.Done(Mine.owner, change);
            }
            Life.EndDuty(Mine);
            Life.QuitJob(Mine.owner, Jobs.Port);
            LifeChange licence = new LifeChange();
            Life.Cars.GiveLicence(Mine.owner, licence);
            Life.Store(licence);
            Life.TakeJob(Mine.owner, Jobs.Police);
            await GoTo(LawRooms.StationFront, LawRooms.Station.yaw + 180f);
            await Picture("station-front");
            await GoTo("police", new Vector3(0f, 0f, -3f), 180f);
            await Picture("station");
            GameObject lockers = GameObject.Find("Desk_" + DeskKind.PoliceLocker);
            Vector3 there = LawRooms.Station.Local(lockers.transform.position);
            Vector3 size = lockers.GetComponent<BoxCollider>().size;
            bool deep = size.z > size.x;
            float side = there.x > -10f ? -1f : 1f;
            await GoTo("police", new Vector3(there.x + (deep ? side * 1.5f : 0f), 0f, there.z + (deep ? 0f : 1.5f)), deep ? -90f * side : 180f);
            await Picture("lockers");
            await Open("locker");
            await Choose("Start work");
            Check(Life.OnDuty(Me, Jobs.Police) && Count("pistol") == 1 && Count("handcuffs") == 1, "police: gear from the locker: " + LifeWindow.Page?.answer);
            await Choose("radar");
            await Picture("locker-window");
            LifeWindow.Close();
            for (int i = 0; i < Pack.Pockets; i++)
            {
                if (LifeClient.ItemAt(i)?.id == "pistol")
                {
                    LifeNet.Instance.Ask(LifeAsk.Hold, i);
                }
            }
            await Until(() => Mine.heldSlot >= 0, "the gun in the hand");
            await Picture("gun");
            int rounds = Count("ammo");
            LifeNet.Instance.Ask(LifeAsk.UseHeld);
            await Until(() => Count("ammo") == rounds - 1, "one shot");
            Check(Voice.VoiceClient.RadioAllowed, "police: the radio works at work");
            int cars = 0;
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                cars += LifeWorld.IsPoliceCar(car) ? 1 : 0;
            }
            Check(cars == 4, "police: four cars at the station (" + cars + ")");
            await GoTo(new Vector3(724.5f, 0.3f, -59f), 270f);
            await Picture("police-cars");
            VehicleEntry mine = VehicleService.Current.NearestCar(Me, Player.transform.position, 8f);
            Check(mine != null && VehicleService.Current.HasKey(Mine.owner, mine.saved.id), "police: an officer at work has the key of a police car");
            string no = VehicleService.Current.TryEnter(mine.net, Me, 0);
            VehicleService.Current.SetLocked(mine, false);
            no = VehicleService.Current.TryEnter(mine.net, Me, 0);
            Check(VehicleService.Current.SeatOf(Me, out _) >= 0, "police: an officer gets in: " + no);
            await Task.Delay(1200);
            Screens().Show(Vehicles.Screens.CarTile.Police);
            await Task.Delay(700);
            await Picture("police-screen");
            VehicleService.Current.TryExit(mine.net, Me, true);
            await Task.Delay(500);

            // After work a citizen breaks open the car of somebody else.
            Life.EndDuty(Mine);
            Check(Count("pistol") == 0 && !VehicleService.Current.HasKey(Mine.owner, mine.saved.id), "police: after work the gear and the key are gone");
            Life.Of(Mine.owner).onlineSeconds = Life.Of(777).onlineSeconds = 100000d;
            VehicleEntry other = VehicleService.Current.Create(777, "Other", 0, 0, new Vector3(728.5f, 0.3f, -50f), 0f, true);
            await Task.Delay(800);
            await GoTo(new Vector3(726.4f, 0.3f, -50f), 90f);
            await Open("person");
            await Choose("Break open");
            await Until(() => LifeWindow.Page != null && LifeWindow.Page.key.StartsWith("lock:"), "the lock");
            await Picture("lock");
            string[] places = { "Far left", "Left", "Middle", "Right", "Far right" };
            int low = 0, high = 4, tries = 0;
            while (LifeWindow.Page != null && tries++ < 12)
            {
                int at = (low + high) / 2;
                string before = LifeWindow.Page.title;
                LifeNet.Instance.Choose(false, LifeWindow.Page, "try " + at, string.Empty);
                await Until(() => !LifeClient.Waiting, "an answer from the lock");
                await Frames(3);
                if (LifeWindow.Page == null || LifeWindow.Page.title != before)
                {
                    low = 0;
                    high = 4;
                }
                else if (LifeWindow.Page.text.Contains("to the left"))
                {
                    high = at - 1;
                }
                else
                {
                    low = at + 1;
                }
            }
            Check(!other.saved.locked == Life.IsStolen(other.saved.id), "crime: open and stolen go together");
            Check(Life.Crimes.Count > 0 && Life.Crimes[Life.Crimes.Count - 1].kind == "car_theft", "crime: it is in the crime log");
            if (Life.IsStolen(other.saved.id))
            {
                Check(VehicleService.Current.CanStart(Mine.owner, other), "crime: and the thief can start it");
            }

            // A cell.
            Life.Detain(Mine.owner, "play test", 30f, "test", true);
            await Task.Delay(1500);
            Check(LawRooms.InPrisonBlock(Player.transform.position), "prison: in a cell");
            await Picture("cell");
            await GoToRaw(LawRooms.PrisonGate);
            await Task.Delay(1800);
            Check(LawRooms.InPrisonBlock(Player.transform.position), "prison: who gets out is put back");
            Life.Release(Mine.owner, "You are free to go.");
            await Task.Delay(1200);
            Check(!LawRooms.InPrisonBlock(Player.transform.position), "prison: free");
            await GoTo("prison", new Vector3(0f, 0f, -3f), 180f);
            await Picture("prison");
            SpeedCameraLine line = SpeedZones.City.cameras[0];
            await GoTo(new Vector3(line.x - 9f, 0.3f, line.z + line.halfWidth + 0.8f), 90f);
            await Picture("speed-camera");
            Life.GiveFine(Mine.owner, "speeding", 6000, line.name, "Speed camera");
            await GoTo("hall", new Vector3(-9f, 0f, -3.6f), 180f);
        }

        private static async Task GoToRaw(Vector3 place)
        {
            Life.Place(Me, place, 0f);
            await Task.Delay(100);
        }

        private static Vehicles.Screens.CarScreen Screens()
        {
            return Vehicles.Screens.CarScreenController.Instance.Screen;
        }
    }
}
