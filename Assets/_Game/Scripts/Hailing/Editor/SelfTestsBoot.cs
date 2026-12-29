using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Hailing.EditorTools
{
    /// <summary>Things in the boot: room by the size of the car, nothing lost and nothing twice.</summary>
    public static class SelfTestsBoot
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "boot: " + what);
        }

        private static int All(LifeRig rig, long car, string item)
        {
            return rig.Count(Ann, item) + rig.Count(Bob, item) + rig.life.Boot.CountIn(car, item);
        }

        public static void Run()
        {
            LifeRig.Money(10000, 10000);
            LifeRig rig = new LifeRig().Join(Ann, Bob);
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.Cars.Cars = () => cars;
            BootWorld boot = rig.life.Boot;
            string shut = null;
            boot.WhyShut = (player, id) => shut;
            VehicleConfig config = VehicleConfigStore.Current;
            int small = boot.PlacesOf(config.Model(config.ModelIndex("orvik_e")));
            int sedan = boot.PlacesOf(config.Model(config.ModelIndex("lindro_sedan")));
            int family = boot.PlacesOf(config.Model(config.ModelIndex("lindro_familia")));
            Check(small == 3 && sedan == 8 && family == 9 && boot.PlacesOf(config.Model(config.ModelIndex("lindro_vrachter"))) == 0, "a bigger car has more places, a van has its own room: " + small + ", " + sedan + ", " + family);
            VehicleEntry car = cars.Create(1, "100000001", config.ModelIndex("orvik_e"), 0, new Vector3(10f, 0f, 10f), 0f, false);
            long id = car.saved.id;
            string key = "boot:" + id;
            rig.Give(Ann, "tyre", 3);
            string put = rig.Choose(Ann, key, "Put in");
            Check(rig.Count(Ann, "tyre") < 3 && All(rig, id, "tyre") == 3, "into the boot: " + put);
            while (rig.Count(Ann, "tyre") > 0 && rig.Choose(Ann, key, "Put in").StartsWith("In the boot"))
            {
            }
            Check(boot.CountIn(id, "tyre") == 3, "all of it");
            LifeDatabase.Same("boot", rig);
            shut = "It is locked.";
            Check(rig.Read(Bob, key).Contains("locked"), "a locked car stays shut");
            shut = null;
            MenuPage page = rig.life.Open(Bob, key, out _);
            MenuRow row = page.rows.Find(r => r.text.StartsWith("Take:"));
            rig.life.Choose(Bob, page.key, page.serial, row.act, "", out _);
            rig.life.Choose(Ann, key, page.serial, row.act, "", out _);
            rig.life.Choose(Bob, page.key, page.serial, row.act, "", out _);
            Check(All(rig, id, "tyre") == 3, "two hands at once take nothing twice");
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data);
            Check(next.life.Boot.CountIn(id, "tyre") == boot.CountIn(id, "tyre"), "still there after a restart");
            // Fill it to the top with things that do not go together.
            string[] many = { "bread", "repair_kit", "lamp_set", "car_window", "paint_can" };
            for (int i = 0; i < many.Length; i++)
            {
                rig.Give(Ann, many[i], 1);
                string said = rig.Choose(Ann, key, "Put in");
                Check(boot.Used(id) <= small && rig.Count(Ann, many[i]) + boot.CountIn(id, many[i]) == 1, "nothing goes when it is full: " + said);
            }
            Check(boot.Used(id) == small && boot.LitresUsed(id) == small * 50f, "full is full");
            int lying = 0;
            foreach (DroppedItem d in rig.life.Items.Drops)
            {
                lying += d.count;
            }
            int inside = 0;
            foreach (string item in new[] { "tyre", "bread", "repair_kit", "lamp_set", "car_window", "paint_can" })
            {
                inside += boot.CountIn(id, item);
            }
            boot.CarGone(id, new Vector3(10f, 0f, 10f));
            int after = 0;
            foreach (DroppedItem d in rig.life.Items.Drops)
            {
                after += d.count;
            }
            Check(after == lying + inside && boot.Used(id) == 0, "when the car is gone its things lie on the ground: " + inside);
            LifeDatabase.Same("boot of a car that is gone", rig);
        }
    }
}
