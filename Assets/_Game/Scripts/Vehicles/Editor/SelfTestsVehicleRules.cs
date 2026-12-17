using System;
using System.Collections.Generic;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Net;
using CityGame.Network.Server;
using CityGame.Server;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Car rules without Play mode: plates, the config file (bad values and broken files), the store (a paid refill is saved with its
    /// money or not at all, cars come back after a restart, plates stay unique) and steering wheel calibration with a virtual joystick.
    /// </summary>
    public static class SelfTestsVehicleRules
    {
        public static void Run()
        {
            Plates();
            Config();
            Store();
            FailingStore();
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            SelfTestsVehicleStore.RunOn(memory, () => memory, "[-nodb] ");
            Wheel();
        }

        private static void Plates()
        {
            System.Random random = new System.Random(7);
            HashSet<string> used = new HashSet<string>();
            bool allValid = true;
            for (int i = 0; i < 2000; i++)
            {
                string plate = VehiclePlates.Next(random, used);
                allValid &= VehiclePlates.IsValid(plate) && plate.Length == 8 && plate[2] == '-' && plate[6] == '-';
                used.Add(plate);
            }
            SelfTests.Check(allValid && used.Count == 2000, "plates: 2000 new plates are all XX-999-X and all different");
            SelfTests.Check(!VehiclePlates.IsValid("AA-123-B") && !VehiclePlates.IsValid("GN-36-H") && VehiclePlates.IsValid("gn-365-h".ToUpperInvariant()),
                "plates: vowels, short numbers and other formats are refused");
            SelfTests.Check(VehiclePlates.Normalize(" gn 365 h ") == "GN-365-H", "plates: admin input is normalised");
        }

        private static void Config()
        {
            VehicleConfig good = VehicleConfigStore.Current;
            SelfTests.Check(good.models.Length == 8, "config: 8 models (" + good.models.Length + ")");
            int cheap = 0, mid = 0, top = 0, super = 0, police = 0, petrol = 0, electric = 0, hybrid = 0;
            for (int i = 0; i < good.models.Length; i++)
            {
                VehicleModelConfig m = good.models[i];
                cheap += m.Tier == VehicleTier.Cheap ? 1 : 0;
                mid += m.Tier == VehicleTier.Mid ? 1 : 0;
                top += m.Tier == VehicleTier.Top ? 1 : 0;
                super += m.Tier == VehicleTier.Super ? 1 : 0;
                police += m.Tier == VehicleTier.Police ? 1 : 0;
                petrol += m.Energy == EnergyKind.Petrol ? 1 : 0;
                electric += m.Energy == EnergyKind.Electric ? 1 : 0;
                hybrid += m.Energy == EnergyKind.Hybrid ? 1 : 0;
            }
            SelfTests.Check(cheap == 2 && mid == 2 && top == 2 && super == 1 && police == 1, "config: 2 cheap, 2 mid, 2 top, 1 supercar, 1 police car");
            SelfTests.Check(petrol > 0 && electric > 0 && hybrid > 0, "config: petrol, electric and hybrid cars");
            SelfTests.Check(good.economy.max_cars_per_account == 2, "config: 2 test cars per player");

            VehicleConfig edited = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            edited.economy.max_cars_per_account = 9999;
            edited.economy.fuel_cents_per_litre = -5;
            edited.models[0].fuel_litres = 5000f;
            VehicleConfig parsed = VehicleConfig.Parse(JsonUtility.ToJson(edited));
            SelfTests.Check(parsed.economy.max_cars_per_account == 100 && parsed.economy.fuel_cents_per_litre == 0 && parsed.models[0].fuel_litres <= 200f,
                "config: out-of-range values are clamped");
            int generation = VehicleConfigStore.Generation;
            bool applied = VehicleConfigStore.Apply("{ this is not json", out string problem);
            SelfTests.Check(!applied && !string.IsNullOrEmpty(problem) && VehicleConfigStore.Generation == generation && VehicleConfigStore.Current.models.Length == 8,
                "config: a broken file is refused with a reason and the old config stays (" + problem + ")");
            string noLevels = JsonUtility.ToJson(edited).Replace("\"handling_levels\"", "\"x_levels\"");
            bool missing = VehicleConfigStore.Apply(noLevels, out string missingProblem);
            SelfTests.Check(!missing && missingProblem.Contains("handling_levels"), "config: a file without the handling levels is refused");
        }

        private static SavedVehicle Car(long id, long owner, string plate)
        {
            return new SavedVehicle
            {
                id = id, ownerAccountId = owner, ownerCitizen = "123456789", model = "lindro_sedan", plate = plate, paint = 3,
                x = 1f, y = 2f, z = 3f, yaw = 90f, fuel = 10f, charge = 0f
            };
        }

        private static long Account(IGameStore store, string name)
        {
            store.CreateAccount(new NewAccount
            {
                username = name, email = "v@example.com", passwordHash = new byte[32], passwordSalt = new byte[16], iterations = 600000, rulesVersion = 1
            }, out long id);
            return id;
        }

        private static void Flush(WriteQueue queue)
        {
            queue.Publish();
            if (!queue.WaitUntilStored(10000))
            {
                throw new TimeoutException("the store did not take the changes");
            }
        }

        private static void Store()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            WriteQueue queue = new WriteQueue(store);
            try
            {
                long owner = Account(store, "V_car");
                VehicleSaver saver = new VehicleSaver(queue);
                SavedVehicle car = Car(1, owner, "GN-365-H");
                saver.SaveVehicle(car, null);
                saver.SaveKey(new SavedVehicleKey { id = 1, vehicleId = 1, holderAccountId = owner }, false);
                Flush(queue);
                car.fuel = 33f;
                car.damage[VehicleParts.Front] = 40;
                saver.SaveVehicle(car, null);
                Flush(queue);
                SavedVehicles loaded = store.LoadVehicles();
                SavedVehicle back = loaded.vehicles.Count == 1 ? loaded.vehicles[0] : null;
                SelfTests.Check(back != null && back.plate == "GN-365-H" && Mathf.Approximately(back.fuel, 33f) && back.damage[VehicleParts.Front] == 40
                    && back.ownerCitizen == "123456789", "store: a car comes back after a restart with its fuel, damage and owner");
                SelfTests.Check(loaded.keys.Count == 1 && loaded.keys[0].vehicleId == 1, "store: the key comes back");

                ServerLog.ExpectErrors = true;
                try
                {
                    saver.SaveVehicle(Car(2, owner, "GN-365-H"), null);
                    Flush(queue);
                }
                finally
                {
                    ServerLog.ExpectErrors = false;
                }
                SelfTests.Check(store.LoadVehicles().vehicles.Count == 1, "store: a second car with the same plate is refused");
                saver.DeleteVehicle(1);
                Flush(queue);
                SelfTests.Check(store.LoadVehicles().vehicles.Count == 0 && store.LoadVehicles().keys.Count == 0, "store: removing a car removes its key");
            }
            finally
            {
                queue.Dispose();
            }
        }

        /// <summary>The store fails while a paid refill is written: neither the money nor the fuel may be stored.</summary>
        private static void FailingStore()
        {
            MemoryStore store = new MemoryStore(() => DateTime.UtcNow);
            WriteQueue queue = new WriteQueue(store);
            try
            {
                long owner = Account(store, "V_fuel");
                string account = WalletAccounts.ForAccount(owner);
                DbWalletService wallet = new DbWalletService(queue);
                wallet.Load(account, 0, 0);
                wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, account, MoneyKind.Bank, 20000, "test money");
                VehicleSaver saver = new VehicleSaver(queue);
                SavedVehicle car = Car(5, owner, "BD-101-F");
                saver.SaveVehicle(car, null);
                Flush(queue);
                long bankBefore = store.LoadPlayer(owner).bankCents;

                car.fuel = 50f;
                store.FailNextVehicleJob = true;
                bool paid = wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 6000, "fuel BD-101-F",
                    move => saver.SaveVehicle(car.Copy(), move));
                ServerLog.ExpectErrors = true;
                try
                {
                    Flush(queue);
                }
                finally
                {
                    ServerLog.ExpectErrors = false;
                }
                SavedVehicle stored = store.LoadVehicles().vehicles[0];
                SelfTests.Check(paid && store.LoadPlayer(owner).bankCents == bankBefore && Mathf.Approximately(stored.fuel, 10f),
                    "atomic: a store failure during a refill stores neither the payment nor the fuel");

                bool again = wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 6000, "fuel BD-101-F",
                    move => saver.SaveVehicle(car.Copy(), move));
                Flush(queue);
                // Money moves are stored as moves: the refused one is simply not in the database, the next one is stored with its fuel.
                SelfTests.Check(again && store.LoadPlayer(owner).bankCents == bankBefore - 6000 && Mathf.Approximately(store.LoadVehicles().vehicles[0].fuel, 50f),
                    "atomic: the next refill stores the payment and the fuel together");
            }
            finally
            {
                queue.Dispose();
            }
        }

        private static void Wheel()
        {
            Joystick stick = InputSystem.AddDevice<Joystick>("Test Wheel");
            try
            {
                VehicleWheelInput.Axes(stick, new List<UnityEngine.InputSystem.Controls.AxisControl>());
                WheelCalibration c = new WheelCalibration
                {
                    steerPath = "stick/x", steerCentre = 0f, steerLeft = 0.9f, steerRight = -0.9f,
                    throttlePath = "stick/y", throttleRest = -1f, throttleFull = 1f
                };
                VehicleWheelInput wheel = VehicleWheelInput.Instance;
                wheel.Use(stick, c);
                Set(stick, new Vector2(0.45f, 0f));
                wheel.TryRead(out float throttle, out float brake, out float steer);
                SelfTests.Check(Mathf.Abs(steer + 0.5f) < 0.05f && Mathf.Abs(throttle - 0.48f) < 0.06f && brake == 0f,
                    "wheel: a reversed steering axis and a -1..1 pedal are read through the calibration (steer " + steer.ToString("0.00")
                    + ", throttle " + throttle.ToString("0.00") + ")");
                Set(stick, new Vector2(-0.9f, -1f));
                wheel.TryRead(out throttle, out brake, out steer);
                SelfTests.Check(Mathf.Abs(steer - 1f) < 0.02f && throttle == 0f, "wheel: full right and a released pedal (dead zone)");
                float t = 0f, b = 0f, s = 0.2f;
                VehicleInputProcessing.Apply(ref t, ref b, ref s);
                SelfTests.Check(s > 0.9f, "wheel: the stronger of keyboard and wheel steering wins");
                wheel.Forget(stick);
                SelfTests.Check(wheel.Device == null && WheelCalibration.Load(VehicleWheelInput.KeyOf(stick)) == null, "wheel: forgetting removes the calibration");
            }
            finally
            {
                InputSystem.RemoveDevice(stick);
            }
        }

        private static void Set(Joystick stick, Vector2 value)
        {
            UnityEngine.InputSystem.LowLevel.InputState.Change(stick.stick, value);
        }
    }
}
