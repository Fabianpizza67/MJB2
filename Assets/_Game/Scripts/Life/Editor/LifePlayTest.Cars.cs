using System;
using System.Threading.Tasks;
using CityGame.CarTrade;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Life.UI;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>The dealer, a petrol station, the garage and the driving school, as the player sees them.</summary>
    public static partial class LifePlayTest
    {
        private static async Task GoToNamed(string building, Vector3 local, float yaw)
        {
            IslandBuilding b = CityPlaces.Named(building);
            await GoTo(b.World(local) + Vector3.up * 0.1f, b.yaw + yaw);
        }

        private static async Task Cars()
        {
            Wallets.Service.TryTransfer(WalletAccounts.External, MoneyKind.Bank, Life.WalletOf(Me), MoneyKind.Bank, 1000000, "play test");
            CarWorld trade = Life.Cars;
            trade.TakeLicence(Mine.owner);
            VehicleService cars = VehicleService.Current;
            await GoToNamed(CityPlaces.Dealer, new Vector3(4f, 0f, 13f), 195f);
            await Picture("dealer-front");
            await GoToNamed(CityPlaces.Dealer, new Vector3(0f, 0f, -1.6f), 180f);
            await Task.Delay(1000);
            await Picture("dealer");
            await GoToNamed(CityPlaces.Dealer, new Vector3(0f, 0f, -15.6f), 180f);
            await Open("dealer");
            await Picture("dealer-window");
            await Choose("Lindro Uno");
            await Picture("dealer-model");
            await Choose("Buy it in");
            Check(trade.BoughtBy(Mine.owner).Count == 1, "cars: bought at the dealer: " + LifeWindow.Page?.answer);
            VehicleEntry car = trade.BoughtBy(Mine.owner)[0];
            await GoTo(VehicleService.PlaceOf(car) + new Vector3(4f, 0.3f, -4f), 315f);
            await Picture("dealer-carpark");

            // A petrol station.
            FillingStation s = Array.Find(IslandData.Current.stations, x => x.id == 1);
            await GoTo(new Vector3(s.x - 9f, 0.3f, s.z + 13f), 145f);
            await Task.Delay(700);
            await Picture("petrol-far");
            Vector3 post = s.PostAt(0);
            car.net.ServerPlace(post + new Vector3(0f, 0.3f, 2.2f), 90f);
            car.saved.fuel = 12f;
            await GoTo(post + new Vector3(0.6f, 0.2f, 1.3f), 200f);
            await Picture("petrol-pump");
            await Open("pump:1.0");
            await Picture("petrol-window");
            await Choose("Fill it up");
            LifeWindow.Close();
            await Task.Delay(3500);
            await Picture("petrol-busy");
            trade.StopFilling(Me);
            Check(car.saved.fuel > 16f, "cars: petrol in the tank: " + car.saved.fuel);
            for (int i = 0; i < s.Posts; i++)
            {
                if (s.IsCharger(i))
                {
                    await GoTo(s.PostAt(i) + Quaternion.Euler(0f, s.PostYaw(i), 0f) * new Vector3(0.6f, 0.2f, 2.4f), s.PostYaw(i) + 190f);
                    await Picture("charger");
                    break;
                }
            }

            // The garage.
            await GoToNamed(CityPlaces.Garage, new Vector3(0f, 0f, -1.8f), 180f);
            await Task.Delay(1000);
            await Picture("garage");
            IslandBuilding garage = CityPlaces.Named(CityPlaces.Garage);
            car.net.ServerPlace(garage.World(new Vector3(7f, 0.4f, 6f)), 90f);
            car.saved.damage[0] = 40;
            await GoToNamed(CityPlaces.Garage, new Vector3(0f, 0f, -15.9f), 180f);
            await Task.Delay(500);
            await Open("garage");
            await Picture("garage-window");
            await Choose("Repair ");
            Check(car.saved.damage[0] == 100, "cars: repaired: " + LifeWindow.Page?.answer);

            // The driving school.
            await GoToNamed(CityPlaces.DrivingSchool, new Vector3(0f, 0f, -1.6f), 180f);
            await Task.Delay(800);
            await Picture("school");
            await GoToNamed(CityPlaces.DrivingSchool, new Vector3(-4.8f, 0f, -4.4f), 180f);
            await Open("school");
            await Choose("Take the course");
            await Choose("Start the theory");
            await Picture("school-question");
            for (int i = 0; i < 15; i++)
            {
                TheoryExam exam = trade.ExamOf(Mine.owner);
                await Choose(exam.Answer(exam.RightAnswer));
            }
            Check(LifeWindow.Page.answer.StartsWith("Passed"), "cars: theory: " + LifeWindow.Page.answer);
            await Picture("school-passed");
            await Until(() => !LifeClient.Waiting, "no request under way");
            string started = trade.StartTest(Mine);
            Check(trade.Tests.Count == 1, "cars: driving test: " + started);
            VehicleEntry school = trade.Tests[0].car;
            Vector3 at = VehicleService.PlaceOf(school);
            await GoTo(at + new Vector3(2.4f, 0.3f, 3.6f), 210f);
            await Task.Delay(1200);
            await Picture("examiner");
            Player.transform.position = at;
            string into = cars.TryEnter(school.net, Me, 1);
            await Until(() => cars.SeatOf(Me, out _) == 0, "behind the wheel: " + into);
            await Task.Delay(1800);
            await Picture("test-inside");
            Check(trade.Tests[0].test.Started, "cars: the test has started");
            trade.Tests[0].test.Fail("Play test.");
            await Task.Delay(1500);
            cars.TryExit(school.net, Me, true);
            await Until(() => trade.Tests.Count == 0, "the school car goes", 25f);
            Life.Admin("play test", "givelicence", new System.Collections.Generic.List<string> { Life.Person(Mine.owner).username });
            Check(trade.HasLicence(Mine.owner), "cars: a licence");
            await Task.Delay(1000);
            CharacterRecord me = CharacterService.Current.Find(Me).record;
            me.card = me.card ?? new IdCardRecord { version = 1, citizenNumber = me.citizenNumber, firstName = me.firstName, lastName = me.lastName, gender = me.looks.gender, issuedAtUtc = DateTime.UtcNow };
            me.card.status = IdCardStatus.Valid;
            await Until(() => PlayerCharacter.Local.OwnCard().licenceTicks > 0, "the licence on the card");
            trade.TakeLicence(Mine.owner);
            await Until(() => PlayerCharacter.Local.OwnCard().licenceTicks == 0, "a licence that was taken is off the card");
            Life.Admin("play test", "givelicence", new System.Collections.Generic.List<string> { Life.Person(Mine.owner).username });
            await Until(() => PlayerCharacter.Local.OwnCard().licenceTicks > 0 && PlayerCharacter.Local.OwnCard().citizenNumber.Length > 0, "and back on it");
            PlayerCharacter.ShowOwnCard();
            await Task.Delay(500);
            await Picture("licence-card");
        }
    }
}
