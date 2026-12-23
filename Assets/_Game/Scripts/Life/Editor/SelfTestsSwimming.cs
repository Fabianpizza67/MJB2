using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Health;
using CityGame.Phones;
using CityGame.Player.Movement;
using CityGame.Vehicles;
using CityGame.World;
using UnityEngine;

namespace CityGame.Life.EditorTools
{
    /// <summary>Swimming, getting tired, drowning, being pulled out, cars that sink and what the tow service costs.</summary>
    public static class SelfTestsSwimming
    {
        private const float Water = MapLayout.WaterLevel;

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "water: " + what);
        }

        public static void Run()
        {
            Strength();
            Swim();
            Rescue();
            Sinking();
            Tow();
        }

        private static void Strength()
        {
            HealthConfig config = new HealthConfig();
            Breath breath = new Breath();
            float seconds = 0f;
            float hurt = 0f;
            while (hurt <= 0f && seconds < 1000f)
            {
                hurt = breath.Tick(config, 0.25f, true, false);
                seconds += 0.25f;
            }
            Check(Mathf.Abs(seconds - config.swim_seconds) < 2f, "somebody swims " + seconds + " s before it hurts");
            float left = config.max_health / (hurt / 0.25f);
            Check(left > 30f && left < 60f, "then there are " + left.ToString("0") + " s left to reach the shore");
            breath.Tick(config, 5f, false, false);
            Check(breath.Left > 0.2f && !breath.InWater && breath.Tick(config, 1f, true, false) == 0f, "rest on land helps at once");
            Breath diver = new Breath();
            for (float t = 0f; t < config.dive_seconds + 0.5f; t += 0.25f)
            {
                hurt = diver.Tick(config, 0.25f, true, true);
            }
            Check(hurt > 0f, "under the water it goes much faster");
        }

        /// <summary>A deep basin far outside the map with a quay beside it, walked by the real simulation.</summary>
        private static void Swim()
        {
            Vector3 at = new Vector3(3000f, 0f, 3000f);
            GameObject bed = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bed.transform.position = at + new Vector3(0f, -6.5f, 0f);
            bed.transform.localScale = new Vector3(40f, 1f, 40f);
            GameObject quay = GameObject.CreatePrimitive(PrimitiveType.Cube);
            quay.transform.position = at + new Vector3(0f, -3f, 12f);
            quay.transform.localScale = new Vector3(40f, 6.2f, 10f);
            GameObject body = new GameObject("Swimmer");
            try
            {
                CharacterController c = body.AddComponent<CharacterController>();
                c.height = 1.8f;
                c.center = new Vector3(0f, 0.92f, 0f);
                c.radius = 0.3f;
                c.stepOffset = 0.35f;
                WalkSimulator sim = new WalkSimulator(c, 4f, 6.5f, 1.1f, 20f) { Water = Water };
                MoveState s = new MoveState(at + new Vector3(0f, 8f, 0f));
                MoveAuthority authority = new MoveAuthority(sim, s) { Water = Water };
                float fell = 0f;
                authority.Landed += metres => fell = metres;
                Physics.SyncTransforms();
                sim.Restore(s);
                uint n = 0;
                float deepest = 0f;
                void Go(float time, Vector2 move, bool sprint, bool jump = false)
                {
                    for (float t = 0f; t < time; t += 0.02f)
                    {
                        authority.RunOwn(new MoveCommand(++n, 0.02f, move, 0f, jump, sprint));
                        jump = false;
                        deepest = Mathf.Min(deepest, authority.State.position.y);
                    }
                }
                Go(6f, Vector2.zero, false);
                float rest = authority.State.position.y;
                Check(Mathf.Abs(rest - (Water - SwimRules.FloatDepth)) < 0.1f && !authority.State.grounded, "after a fall from 8 m somebody floats with the eyes above the water (" + rest.ToString("0.00") + ", deepest " + deepest.ToString("0.00") + ")");
                Check(fell == 0f && deepest > -5.9f, "the water breaks the fall");
                Vector3 before = authority.State.position;
                Go(1f, Vector2.up, false);
                float speed = authority.State.position.z - before.z;
                Check(speed > 1.6f && speed < 2.6f, "swimming goes " + speed.ToString("0.0") + " m/s");
                Go(1.5f, Vector2.zero, true);
                Check(SwimRules.HeadUnder(authority.State.position.y, Water), "sprint dives (" + authority.State.position.y.ToString("0.00") + ")");
                Go(2.5f, Vector2.zero, false);
                Go(0.6f, Vector2.zero, false, true);
                Check(authority.State.position.y < Water - 0.5f, "in open water a jump is only a hop");
                Go(3.5f, Vector2.up, false);
                Check(authority.State.position.y < Water - 1f, "the quay stops a swimmer");
                Go(1.6f, Vector2.up, false, true);
                Check(authority.State.grounded && authority.State.position.y > 0.05f, "and a jump climbs onto it (" + authority.State.position.y.ToString("0.00") + ")");
            }
            finally
            {
                Object.DestroyImmediate(bed);
                Object.DestroyImmediate(quay);
                Object.DestroyImmediate(body);
                Physics.SyncTransforms();
            }
            Check(!SwimRules.Swimming(-60f, Water) && !SwimRules.Swimming(0f, float.NegativeInfinity), "rooms far below the map are dry");
        }

        private static void Rescue()
        {
            LifeRig.Money(0, 0);
            LifeRig rig = new LifeRig().Join(LifeRig.Ann, LifeRig.Bob);
            Breath bob = new Breath();
            rig.life.BreathOf = c => c == LifeRig.Bob ? bob : new Breath();
            // On the quay of the main canal, and in the water before it.
            Vector3 dry = Vector3.zero;
            bool found = World.Coast.SafeSpots.ForThing(new Vector3(20f, -1.9f, 0f), out dry);
            rig.places[LifeRig.Ann] = dry;
            rig.places[LifeRig.Bob] = new Vector3(dry.x, Water - 1.35f, dry.z > 0f ? dry.z - 2f : dry.z + 2f);
            HealthConfig config = new HealthConfig();
            bob.Tick(config, 1f, true, false);
            Check(found && !rig.Read(LifeRig.Ann, "person").Contains("drowning"), "somebody who swims well is left alone");
            bob.Tick(config, config.swim_seconds * 0.7f, true, false);
            string answer = rig.Choose(LifeRig.Ann, "person", "Pull them out");
            Check(answer.StartsWith("You pulled") && rig.places[LifeRig.Bob].y > -0.1f && !bob.InWater && bob.Left >= 0.3f, "a tired swimmer is pulled out: " + answer);
            bob.Tick(config, config.swim_seconds * 0.7f, true, false);
            rig.places[LifeRig.Bob] = new Vector3(dry.x + 40f, Water - 1.35f, 0f);
            Check(!rig.Read(LifeRig.Ann, "person").Contains("drowning"), "not from far away");
        }

        private static void Sinking()
        {
            VehicleTuning tuning = VehicleConfigStore.Tuning(VehicleConfigStore.Current.ModelIndex("lindro_sedan"), 3);
            VehicleSimulator sim = new VehicleSimulator(tuning, new FlatVehicleWorld { height = -6f }) { Water = Water };
            VehicleState s = new VehicleState(new Vector3(0f, 0.3f, 0f), 0f) { velocity = new Vector2(0f, 15f), grounded = false };
            float drowned = -1f;
            float gone = -1f;
            float bottom = -1f;
            for (float t = 0f; t < 40f; t += 0.02f)
            {
                s = sim.Step(s, new VehicleCommand(0, 0.02f, 0f, 0f, 0f, false, false, GearShift.None, 0, 0f));
                float depth = VehicleSimulator.Depth(s.position.y, Water);
                drowned = drowned < 0f && depth > VehicleSimulator.EngineDepth ? t : drowned;
                gone = gone < 0f && depth > tuning.height ? t : gone;
                bottom = bottom < 0f && s.position.y < -5.9f ? t : bottom;
            }
            Check(gone > 5f && gone < 15f && drowned < gone, "a car floats " + gone.ToString("0.0") + " s before it is under (engine off after " + drowned.ToString("0.0") + " s)");
            Check(bottom > gone && s.SpeedKmh < 1f && s.IsFinite() && sim.Recoveries == 0, "then it lies on the bottom after " + bottom.ToString("0.0") + " s");
        }

        private static void Tow()
        {
            TestWalletService wallet = LifeRig.Money(5000, 10000);
            LifeRig rig = new LifeRig().Join(LifeRig.Ann, LifeRig.Bob);
            VehicleService cars = new VehicleService(null, new SavedVehicles());
            rig.life.TowCars = () => cars;
            ulong ann = LifeRig.Ann;
            long owner = VehicleService.OwnerIdOf(ann);
            // The car service knows people by their connection here; the rig by its own numbers. Both have to mean the same person.
            rig.owners[ann] = owner != 0 ? owner : rig.owners[ann];
            VehicleEntry car = cars.Create(owner, "100000001", 0, 1, new Vector3(-240f, -5f, -20f), 0f, true);
            long cents = rig.life.config.water.tow_cents;
            string account = Wallets.PlayerAccount(ann);
            string other = cars.TryTow(LifeRig.Bob, car.saved.id, cents);
            Check(other.Contains("not your car") && wallet.GetBank(Wallets.PlayerAccount(LifeRig.Bob)) == 10000, "nobody tows the car of somebody else: " + other);
            string first = cars.TryTow(ann, car.saved.id, cents);
            Check(wallet.GetBank(account) == 10000 - cents && car.saved.y > -0.1f && !World.Coast.SafeSpots.InWater(new Vector3(car.saved.x, car.saved.y, car.saved.z)), "one fee and the car is parked: " + first);
            string again = cars.TryTow(ann, car.saved.id, cents);
            Check(wallet.GetBank(account) == 10000 - cents && again.Contains("not in the water"), "a second click pays nothing: " + again);
            Vector3 parked = new Vector3(car.saved.x, car.saved.y, car.saved.z);
            car.saved.x = -240f;
            car.saved.y = -5f;
            wallet.TryTransfer(account, MoneyKind.Cash, WalletAccounts.External, MoneyKind.Bank, 5000, "test");
            string poor = cars.TryTow(ann, car.saved.id, cents);
            Check(wallet.GetBank(account) == 10000 - cents && car.saved.y < -4f, "without money nothing moves: " + poor);
            Check(VehicleService.Drowned(car) && cars.StatusOf(car, 3).power == 0, "a car in the water has no engine");
            car.saved.x = parked.x;
            car.saved.y = parked.y;
            car.saved.z = parked.z;
            Check(!VehicleService.Drowned(car) && cars.StatusOf(car, 3).power > 0, "and drives again when it is out");
            car.saved.y = -5f;
            Check(cars.MoveToSafety(car) && car.saved.y > -0.1f && !cars.MoveToSafety(car), "after a restart a car in the water stands on a parking place");
        }
    }
}
