using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using CityGame.Economy;
using CityGame.Haulage;
using CityGame.Life.UI;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEditor;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>A freight job for real: the board, pallets, coupling, the road of the truck test with a trailer, reversing, and delivering.</summary>
    public static partial class LifePlayTest
    {
        private static async Task Haul()
        {
            Wallets.Service.TryTransfer(WalletAccounts.External, MoneyKind.Bank, Life.WalletOf(Me), MoneyKind.Bank, 1000000, "play test");
            // The road for itself: traffic that waits for the truck would hold up the test.
            Life.config.town.traffic_percent = 0;
            Life.config.town.police_percent = 0;
            string username = Life.Person(Mine.owner).username;
            Life.Admin("play test", "givelicence", new List<string> { username });
            Life.Admin("play test", "trucklicence", new List<string> { username, "give" });
            Check(Life.Haul.HasLicence(Mine.owner), "haul: a truck licence");
            await GoTo("harbour", new Vector3(0f, 0f, -3.8f), 180f);
            await Open("port");
            await Choose("Freight board");
            await Picture("haul-board");
            HaulOffer offer = null;
            foreach (HaulOffer o in Life.Haul.Offers)
            {
                offer = offer == null && o.cargo.look != 3 && o.cargo.look != 4 && o.cargo.look != 5 && o.cargo.body.Contains("box") ? o : offer;
            }
            Check(offer != null, "haul: something for a box trailer");
            await Open("hauloffer:" + offer.id);
            await Picture("haul-offer");
            await Choose("Take the job");
            HaulJob job = Life.Haul.JobOf(Mine.owner);
            Check(job != null, "haul: taken: " + LifeWindow.Page?.answer);
            LifeWindow.Close();
            VehicleService cars = VehicleService.Current;
            VehicleEntry trailer = cars.FindId(job.trailer);
            VehicleEntry truck = null;
            foreach (HaulRent r in Life.Haul.Rents)
            {
                VehicleEntry e = cars.FindId(r.vehicle);
                truck = e != null && e.net.Model.IsSemi ? e : truck;
            }
            Check(truck != null, "haul: a hired truck");
            await GoTo(TruckYard.Middle + new Vector3(8f, 0.4f, -12f), 300f);
            await Task.Delay(1200);
            await Picture("haul-yard");

            Quaternion turned = Quaternion.Euler(0f, trailer.net.transform.eulerAngles.y, 0f);
            Vector3 middle = VehicleService.PlaceOf(trailer);
            for (int i = 0; i < 40 && !job.Full; i++)
            {
                Life.Haul.TextOf(job, trailer, Mine, out Vector3 spot, out _);
                Player.ServerTeleport(spot + Vector3.up * 0.2f, turned.eulerAngles.y);
                await Task.Delay(250);
                string no = Life.Haul.UseSpot(Mine);
                if (i == 0)
                {
                    await Task.Delay(700);
                    await Picture("haul-pallet");
                }
                if (no != null && !job.Full)
                {
                    Check(false, "haul: loading: " + no);
                    break;
                }
            }
            Check(job.Full, "haul: everything is in the trailer: " + job.loaded + " of " + job.units);
            await GoTo(middle + turned * new Vector3(0f, 0.3f, -9f), turned.eulerAngles.y);
            await Picture("haul-loaded");
            if (trailer.net.RearOpen)
            {
                cars.BackDoors(trailer.net, Me);
            }

            // The truck in front of it, a little too far: backing up closes the plate.
            VehicleModelConfig t = trailer.net.Model;
            float gap = TrailerShape.Pin(t.length) - TrailerShape.Plate(truck.net.Model.wheelbase);
            truck.net.ServerPlace(middle + turned * new Vector3(0.1f, 0.2f, gap + 3f), turned.eulerAngles.y);
            await Task.Delay(500);
            await GetIn(truck);
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestThrottle = 0f;
            await Task.Delay(2500);
            await Picture("haul-cab");
            VehicleNet.TestAutoDrive = true;
            VehicleNet.TestThrottle = 0.35f;
            VehicleNet.TestShift = GearShift.Reverse;
            await Until(() => truck.net.TrailerInReach() == trailer.net, "backing up to the trailer: " + truck.net.Authority.State.SpeedKmh, 20f);
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 1f;
            VehicleNet.TestHandbrake = true;
            await Task.Delay(1200);
            truck.net.RequestCoupling();
            await Until(() => truck.net.Trailer == trailer.net, "coupled", 5f);
            await Task.Delay(500);
            await Picture("haul-coupled");
            VehicleNet.TestHandbrake = false;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestShift = GearShift.Drive;
            await Task.Delay(300);

            await DriveRoute(truck);
            await Picture("haul-road");
            float yaw = truck.net.transform.eulerAngles.y;
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestBrake = 1f;
            await Until(() => Mathf.Abs(truck.net.Authority.State.SpeedKmh) < 1f, "standing still", 10f);
            VehicleNet.TestSteer = 0.5f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestThrottle = 0.35f;
            VehicleNet.TestShift = GearShift.Reverse;
            await Task.Delay(5000);
            float bend = Mathf.DeltaAngle(truck.net.transform.eulerAngles.y, trailer.net.transform.eulerAngles.y);
            Debug.Log("HAUL reversing: truck turned " + Mathf.DeltaAngle(yaw, truck.net.transform.eulerAngles.y).ToString("0") + ", bend " + bend.ToString("0"));
            Check(Mathf.Abs(bend) > 5f, "haul: reversing with the wheel turned bends truck and trailer: " + bend);
            VehicleNet.TestSteer = 0f;
            VehicleNet.TestBrake = 0f;
            VehicleNet.TestThrottle = 0f;
            VehicleNet.TestHandbrake = true;
            await Task.Delay(1500);

            // To the customer, and out with it.
            cars.TryExit(truck.net, Me, true);
            await Until(() => cars.SeatOf(Me, out _) < 0, "out of the truck", 5f);
            trailer.net.ServerPlace(job.place.at + new Vector3(0f, 0.3f, 6f), 90f);
            await Task.Delay(500);
            long before = Wallets.Service.GetBank(Life.WalletOf(Me));
            for (int i = 0; i < 40 && Life.Haul.JobOf(Mine.owner) == job; i++)
            {
                Life.Haul.TextOf(job, trailer, Mine, out Vector3 spot, out _);
                Player.ServerTeleport(spot + Vector3.up * 0.2f, 0f);
                await Task.Delay(250);
                string no = Life.Haul.UseSpot(Mine);
                if (no != null && Life.Haul.JobOf(Mine.owner) == job)
                {
                    Debug.Log("HAUL unloading: " + no);
                    await Task.Delay(700);
                }
            }
            long got = Wallets.Service.GetBank(Life.WalletOf(Me)) - before;
            Check(Life.Haul.JobOf(Mine.owner) == null && got > job.deposit, "haul: delivered and paid: " + got + " for " + job.pay + " and the deposit " + job.deposit);
            VehicleNet.TestHandbrake = false;
            VehicleNet.TestThrottle = float.NaN;
        }

        private static async Task GetIn(VehicleEntry truck)
        {
            Player.ServerTeleport(truck.net.transform.TransformPoint(truck.net.Layout.exit[0]), 0f);
            await Task.Delay(500);
            string no = VehicleService.Current.TryEnter(truck.net, Me, 1);
            await Until(() => VehicleService.Current.SeatOf(Me, out _) == 0, "behind the wheel of the truck: " + no);
            await Task.Delay(1500);
        }

        /// <summary>The road of the truck test, steering at a point ahead. The trailer has to come round every corner without a hard knock.</summary>
        private static async Task DriveRoute(VehicleEntry truck)
        {
            float[] route = HaulWorld.Route;
            int at = 1;
            int hits = 0;
            float health = Life.Haul.HealthOf(truck);
            double end = EditorApplication.timeSinceStartup + 240d;
            double moved = EditorApplication.timeSinceStartup;
            Vector3 last = truck.net.transform.position;
            float bend = 0f;
            float top = 0f;
            bool pictured = false;
            while (at * 3 < route.Length && EditorApplication.timeSinceStartup < end)
            {
                Vector3 here = truck.net.transform.position;
                Vector2 target = new Vector2(route[at * 3], route[at * 3 + 1]);
                Vector2 from = new Vector2(route[at * 3 - 3], route[at * 3 - 2]);
                Vector2 me = new Vector2(here.x, here.z);
                Vector2 along = (target - from).normalized;
                float left = Vector2.Dot(target - me, along);
                if (left < 7f)
                {
                    at++;
                    continue;
                }
                Vector2 aim = target - along * Mathf.Max(left - 9f, 0f);
                float turn = Mathf.DeltaAngle(truck.net.transform.eulerAngles.y, Mathf.Atan2(aim.x - me.x, aim.y - me.y) * Mathf.Rad2Deg);
                float kmh = truck.net.Authority.State.SpeedKmh;
                float want = left < 28f || Mathf.Abs(turn) > 12f ? 13f : 42f;
                VehicleNet.TestSteer = Mathf.Clamp(turn / 32f, -1f, 1f);
                VehicleNet.TestThrottle = kmh < want ? 0.6f : 0f;
                VehicleNet.TestBrake = kmh > want + 5f ? 0.5f : 0f;
                bend = Mathf.Max(bend, Mathf.Abs(Mathf.DeltaAngle(truck.net.transform.eulerAngles.y, truck.net.Authority.State.trailerYaw)));
                top = Mathf.Max(top, kmh);
                if (!pictured && kmh > 38f)
                {
                    pictured = true;
                    await Picture("haul-drive");
                }
                if ((here - last).magnitude > 1f)
                {
                    last = here;
                    moved = EditorApplication.timeSinceStartup;
                }
                else if (EditorApplication.timeSinceStartup > moved + 8d)
                {
                    await Picture("haul-stuck");
                    Check(false, "haul: stuck before point " + at + " (" + target + ") at " + here + ", yaw " + truck.net.transform.eulerAngles.y.ToString("0") + ", trailer " + truck.net.Authority.State.trailerYaw.ToString("0"));
                    return;
                }
                float now = Life.Haul.HealthOf(truck);
                if (now < health - 0.5f)
                {
                    hits++;
                    Debug.Log("HAUL knock at " + here + " before point " + at + ": " + health + " to " + now);
                    health = now;
                }
                await Task.Delay(15);
            }
            Debug.Log("HAUL route: " + at + " of " + route.Length / 3 + " points, top " + top.ToString("0") + " km/h, most bend " + bend.ToString("0") + ", knocks " + hits);
            Check(at * 3 >= route.Length, "haul: the whole road of the test, point " + at);
            Check(hits == 0, "haul: without a knock");
        }
    }
}
