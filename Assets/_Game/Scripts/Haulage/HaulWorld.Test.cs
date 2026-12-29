using System;
using System.Collections.Generic;
using CityGame.CarTrade;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>The truck test in a truck of the school: starting it, looking every second how it goes, and the end. The rules are in <see cref="TruckTest"/>.</summary>
    public sealed partial class HaulWorld
    {
        private const double GetOutSeconds = 25d;

        /// <summary>Out of the yard, over the Kustweg and the Dijkstraat, and back. x, z, 1 for a checkpoint.</summary>
        public static readonly float[] Route =
        {
            966f, 96.5f, 0f, 992f, 95.5f, 1f, 992.5f, 70f, 0f, 986.5f, 58f, 0f, 983.5f, 40f, 1f, 983.5f, 0f, 1f, 983.5f, -55f, 1f, 981f, -76.5f, 0f, 983.5f, -100f, 1f, 983.5f, -140f, 1f, 981f, -158.5f, 0f,
            940f, -158.5f, 1f, 860f, -158.5f, 1f, 836f, -160.5f, 0f, 816f, -161f, 0f, 817f, -140f, 0f, 819.5f, -115f, 1f, 819.5f, -100f, 0f, 817f, -88f, 0f, 816.5f, -72.5f, 0f, 842f, -74f, 0f, 866f, -76.5f, 1f, 940f, -76.5f, 1f, 970f, -76.5f, 0f, 986.5f, -73f, 0f, 986.5f, -40f, 1f, 986.5f, 0f, 1f,
            986.5f, 40f, 1f, 990f, 66f, 0f, 992.5f, 84f, 1f
        };

        public sealed class TruckRun
        {
            public long owner;
            public ulong client;
            public VehicleEntry truck;
            public VehicleEntry trailer;
            public TruckTest test;
            public long paid;
            public double leavesAt;
        }

        private struct LeftTest
        {
            public long truck;
            public long trailer;
            public long owner;
            public long paid;
        }

        private readonly List<TruckRun> runs = new List<TruckRun>();
        private readonly List<LeftTest> left = new List<LeftTest>();
        private double lastLook;

        /// <summary>Replaceable for the self-tests.</summary>
        public Func<TruckRun, TruckMoment> Look = LookAtTruck;

        private void LoadTests(LifeData data)
        {
            foreach (LifeRow r in data.Rows(HaulTables.Tests))
            {
                left.Add(new LeftTest { truck = r.Long(0), trailer = r.Long(1), owner = r.Long(2), paid = r.Long(3) });
            }
        }

        public TruckRun TestOf(long owner)
        {
            return runs.Find(r => r.owner == owner && !r.test.Over);
        }

        /// <summary>A truck or trailer of the driving school.</summary>
        public bool IsSchool(long vehicle)
        {
            for (int i = 0; i < runs.Count; i++)
            {
                if (runs[i].truck.saved.id == vehicle || runs[i].trailer.saved.id == vehicle)
                {
                    return true;
                }
            }
            return left.Exists(l => l.truck == vehicle || l.trailer == vehicle);
        }

        private void OnHit(VehicleEntry car, float kmh)
        {
            runs.Find(r => r.truck == car || r.trailer == car)?.test.HitPerson();
        }

        private void OnRed(long car, int arm, double time)
        {
            runs.Find(r => r.truck.saved.id == car)?.test.RedLight();
        }

        public string StartTest(LifePlayer player)
        {
            TruckLicence l = LicenceOf(player.owner);
            if (l.Valid || !l.course.HasValue || !life.Cars.HasLicence(player.owner))
            {
                return l.Valid ? "You have a truck licence already." : l.course.HasValue ? "First you need a normal driving licence." : "Take the course first.";
            }
            if (runs.Exists(r => r.owner == player.owner))
            {
                return "The truck of your last test is still being put away. Wait a moment.";
            }
            if (JobOf(player.owner) != null)
            {
                return "First finish your freight job.";
            }
            if (Cars == null || !life.Cars.FreeTruckPlace(false, out Vector4 truckAt) || !life.Cars.FreeTruckPlace(true, out Vector4 trailerAt))
            {
                return "The truck yard is full. Try again later.";
            }
            LifeChange change = new LifeChange();
            string no = life.Cars.PayTown(player, Rules.test_cents, "driving school", "Truck test", change);
            if (no != null)
            {
                return no;
            }
            VehicleEntry truck = School("astrel_titan", truckAt, player.owner);
            VehicleEntry trailer = School("trailer_box", trailerAt, player.owner);
            truck.net?.ServerSetExaminer();
            TruckRun run = new TruckRun
            {
                owner = player.owner, client = player.client, truck = truck, trailer = trailer, paid = Rules.test_cents,
                test = new TruckTest(Route, Rules.test_minor_faults, new Vector3(trailerAt.x, trailerAt.z, trailerAt.w), Rules.park_side_metres, Rules.park_deep_metres, Rules.park_degrees)
            };
            runs.Add(run);
            change.Write(HaulTables.Tests, truck.saved.id, trailer.saved.id, player.owner, (long)Rules.test_cents, life.Now());
            life.Store(change);
            life.GoTo(string.Empty);
            life.Notify(player.owner, LifeView.Task);
            return "Truck " + truck.saved.plate + " and trailer " + trailer.saved.plate + " stand on the truck yard at the harbour. Get in behind the wheel; the examiner is there already.";
        }

        private VehicleEntry School(string model, Vector4 at, long owner)
        {
            int index = VehicleConfigStore.Current.ModelIndex(model);
            VehicleEntry car = Cars.Create(0, string.Empty, index, VehiclePaints.Default(VehicleConfigStore.Current.Model(index)), new Vector3(at.x, at.y, at.z), at.w, false);
            Cars.GiveKey(car.saved.id, owner);
            return car;
        }

        private void LeaveTest(LifePlayer player)
        {
            TruckRun run = TestOf(player.owner);
            if (run != null)
            {
                run.test.Fail("You left the city.");
                Finish(run);
            }
        }

        private void TestSecond()
        {
            TidyLeft();
            double now = life.Clock();
            float dt = Mathf.Clamp((float)(now - lastLook), 0f, 2f);
            lastLook = now;
            for (int i = runs.Count - 1; i >= 0; i--)
            {
                TruckRun run = runs[i];
                bool gone = Cars == null || Cars.FindId(run.truck.saved.id) != run.truck || Cars.FindId(run.trailer.saved.id) != run.trailer;
                if (gone)
                {
                    run.test.Fail("The truck is gone.");
                    Finish(run);
                    run.leavesAt = now;
                }
                if (run.leavesAt > 0d)
                {
                    if (gone || now >= run.leavesAt || !life.Cars.InUse(run.truck))
                    {
                        runs.RemoveAt(i);
                        Away(run.truck.saved.id);
                        Away(run.trailer.saved.id);
                    }
                    continue;
                }
                run.test.Step(Look(run), dt);
                if (run.test.Say != null)
                {
                    life.TellOwner(run.owner, "Examiner: " + run.test.Say);
                    run.test.Say = null;
                }
                if (run.test.Over)
                {
                    Finish(run);
                }
                life.Notify(run.owner, LifeView.Task);
            }
        }

        private void Away(long vehicle)
        {
            VehicleEntry car = Vehicle(vehicle);
            if (car != null)
            {
                Cars.Remove(car);
            }
        }

        /// <summary>The result, once.</summary>
        private void Finish(TruckRun run)
        {
            if (run.leavesAt > 0d)
            {
                return;
            }
            run.leavesAt = life.Clock() + GetOutSeconds;
            LifeChange change = new LifeChange();
            change.Delete(HaulTables.Tests, run.truck.saved.id);
            if (run.test.Passed)
            {
                GiveLicence(run.owner, change);
            }
            life.Store(change);
            life.TellOwner(run.owner, run.test.Passed ? "Examiner: You passed! " + run.test.Reason + " You have a truck licence now. The harbour office has a board with freight jobs."
                : "Examiner: You did not pass. " + run.test.Reason + " Please stop and get out. You can try again at the driving school.");
            LifeWorld.Log(life.Person(run.owner).username + (run.test.Passed ? " passed the truck test. " : " failed the truck test. ") + run.test.Reason);
            life.Notify(run.owner, LifeView.Task);
        }

        /// <summary>Tests that a restart cut off: truck and trailer go and the fee comes back.</summary>
        private void TidyLeft()
        {
            if (left.Count == 0 || Cars == null)
            {
                return;
            }
            LeftTest[] all = left.ToArray();
            left.Clear();
            foreach (LeftTest t in all)
            {
                LifeChange change = new LifeChange();
                change.Delete(HaulTables.Tests, t.truck);
                CompanyWorld.Ready(WalletAccounts.Government);
                string account = life.OpenAccount(t.owner);
                if (t.paid > 0 && CompanyWorld.Move(WalletAccounts.Government, MoneyKind.Bank, account, MoneyKind.Bank, t.paid, "Truck test paid back", change))
                {
                    Companies.BookTown(change, "driving school", -t.paid, 0, "Truck test paid back");
                }
                else
                {
                    // The town has nothing left: nobody loses the fee because of that.
                    CompanyWorld.Move(WalletAccounts.External, MoneyKind.Bank, account, MoneyKind.Bank, t.paid, "Truck test paid back", change);
                }
                life.Store(change);
                Away(t.truck);
                Away(t.trailer);
            }
        }

        private void TestTask(LifePlayer player, TaskView view)
        {
            TruckRun run = TestOf(player.owner);
            if (run == null)
            {
                return;
            }
            bool coupling = run.test.At == TruckTest.Part.Couple;
            Vector3 truck = life.Cars.CarAt(run.truck);
            Vector3 to = coupling ? life.Cars.InUse(run.truck) ? life.Cars.CarAt(run.trailer) : truck
                : run.test.At == TruckTest.Part.Park ? new Vector3(run.test.bay.x, truck.y, run.test.bay.y) : new Vector3(run.test.Goal.x, truck.y, run.test.Goal.y);
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + "Truck test: " + (coupling ? "couple trailer " + run.trailer.saved.plate + " behind truck " + run.truck.saved.plate
                : run.test.At == TruckTest.Part.Park ? "back the trailer into its place and uncouple it" : "follow the marker, " + run.test.ChecksDone + " of " + run.test.Checks)
                + ", " + run.test.Faults + (run.test.Faults == 1 ? " mistake" : " mistakes");
            view.spot = 0;
            view.prompt = string.Empty;
            view.marker = true;
            view.x = to.x;
            view.y = to.y;
            view.z = to.z;
        }

        private static TruckMoment LookAtTruck(TruckRun run)
        {
            VehicleNet net = run.truck.net;
            Vector3 at = VehicleService.PlaceOf(run.truck);
            Vector3 behind = VehicleService.PlaceOf(run.trailer);
            TruckMoment m = new TruckMoment
            {
                trailer = new Vector2(behind.x, behind.z), trailerYaw = run.trailer.net != null ? run.trailer.net.transform.eulerAngles.y : run.trailer.saved.yaw,
                truck = new DrivingMoment { at = new Vector2(at.x, at.z), damage = Mathf.RoundToInt(VehicleParts.Missing(run.truck.saved.damage) + VehicleParts.Missing(run.trailer.saved.damage)) }
            };
            if (net == null)
            {
                return m;
            }
            float kmh = net.Authority != null ? net.Authority.State.SpeedKmh : 0f;
            m.coupled = net.Trailer != null && net.Trailer == run.trailer.net;
            m.reversing = net.Authority != null && net.Authority.State.ForwardSpeed < -0.2f;
            m.truck.driving = net.Driver == run.client;
            m.truck.kmh = Mathf.Abs(kmh);
            m.truck.limit = SpeedZones.City.LimitAt(at.x, at.z);
            m.truck.belt = net.Cabin.Belted(0);
            m.truck.lights = (net.Lamps & (VehicleLamps.Headlights | VehicleLamps.Auto)) != 0;
            m.truck.dark = DayNightCycle.Instance != null && (DayNightCycle.Instance.ClockHours < 5f || DayNightCycle.Instance.ClockHours > 22.5f);
            return m;
        }
    }
}
