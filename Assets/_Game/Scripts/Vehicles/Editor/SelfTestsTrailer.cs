using CityGame.Player.Deck;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>A truck with a trailer: weight, braking, wide turns, reversing, folding, and that the server and the driver work it out the same.</summary>
    public static class SelfTestsTrailer
    {
        private const float Dt = 0.02f;

        public static void Run()
        {
            Models();
            Weight();
            Bends();
            Reverse();
            Folded();
            SameTwice();
            Coupling();
            Rooms();
        }

        private static void Check(bool ok, string what)
        {
            CityGame.Core.EditorTools.SelfTests.Check(ok, "trailer: " + what);
        }

        private static VehicleModelConfig Model(string id)
        {
            return VehicleConfigStore.Current.Model(VehicleConfigStore.Current.ModelIndex(id));
        }

        private static VehicleSimulator Truck(string trailer, float tonnes, int level = 3)
        {
            VehicleModelConfig own = Model("astrel_titan");
            VehicleSimulator sim = new VehicleSimulator(VehicleConfigStore.Tuning(VehicleConfigStore.Current.ModelIndex(own.id), level), new FlatVehicleWorld());
            sim.Rig = VehicleRig.Of(own, 0f, trailer != null ? Model(trailer) : null, tonnes * 1000f);
            return sim;
        }

        private static VehicleCommand Drive(float throttle, float brake, float steer, GearShift shift = GearShift.None)
        {
            return new VehicleCommand(0, Dt, throttle, brake, steer, false, false, shift);
        }

        private static void Models()
        {
            foreach (string id in new[] { "astrel_titan", "trailer_box", "trailer_fridge", "trailer_flat", "trailer_tank", "yard_lifter" })
            {
                Check(VehicleConfigStore.Current.ModelIndex(id) >= 0, id + " exists");
            }
            VehicleModelConfig truck = Model("astrel_titan");
            Check(truck.gears <= 7, "a shifter with seven gears reaches every gear");
            float swing = Mathf.Sqrt(Mathf.Pow(Model("trailer_box").length * 0.5f - TrailerShape.Pin(10f), 2f) + 1.25f * 1.25f);
            Check(TrailerShape.Plate(truck.wheelbase) + swing < VehicleStyle.SleeperRear + 0.02f, "the front corners of a trailer swing round behind the cab");
        }

        private static float To(VehicleSimulator sim, float kmh, out float metres)
        {
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, Vector2.zero);
            for (float t = 0f; t < 90f; t += Dt)
            {
                s = sim.Step(s, Drive(1f, 0f, 0f));
                if (s.ForwardSpeed * 3.6f >= kmh)
                {
                    metres = s.position.z;
                    return t;
                }
            }
            metres = s.position.z;
            return 99f;
        }

        private static float Stop(VehicleSimulator sim, float kmh)
        {
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, kmh / 3.6f));
            for (float t = 0f; t < 30f && s.ForwardSpeed > 0.2f; t += Dt)
            {
                s = sim.Step(s, Drive(0f, 1f, 0f));
            }
            return s.position.z;
        }

        private static void Weight()
        {
            float alone = To(Truck(null, 0f), 60f, out _);
            float empty = To(Truck("trailer_box", 0f), 60f, out _);
            float full = To(Truck("trailer_box", 14f), 60f, out _);
            float stopAlone = Stop(Truck(null, 0f), 60f);
            float stopEmpty = Stop(Truck("trailer_box", 0f), 60f);
            float stopFull = Stop(Truck("trailer_box", 14f), 60f);
            Debug.Log("OK trailer 0-60: " + alone.ToString("0.0") + " / " + empty.ToString("0.0") + " / " + full.ToString("0.0") + " s; stop from 60: " + stopAlone.ToString("0") + " / " + stopEmpty.ToString("0") + " / " + stopFull.ToString("0") + " m");
            Check(alone < empty && empty < full && full > alone * 1.8f && full < 40f, "a full trailer makes it slow to 60 (" + alone.ToString("0.0") + ", " + empty.ToString("0.0") + ", " + full.ToString("0.0") + " s)");
            Check(stopAlone < stopFull && stopFull > stopAlone * 1.25f && stopFull < 75f, "a full trailer needs longer to stop (" + stopAlone.ToString("0") + ", " + stopEmpty.ToString("0") + ", " + stopFull.ToString("0") + " m)");
            VehicleModelConfig kolos = Model("astrel_kolos");
            VehicleSimulator box = new VehicleSimulator(VehicleConfigStore.Tuning(VehicleConfigStore.Current.ModelIndex(kolos.id), 3), new FlatVehicleWorld());
            float light = To(box, 60f, out _);
            box.Rig = VehicleRig.Of(kolos, 4200f, null, 0f);
            float heavy = To(box, 60f, out _);
            Check(heavy > light * 1.3f, "a loaded truck without a trailer is slower too (" + light.ToString("0.0") + " and " + heavy.ToString("0.0") + " s)");
        }

        private static void Bends()
        {
            VehicleSimulator sim = Truck("trailer_box", 8f);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 3f));
            float cut = 0f;
            float lowest = float.MaxValue;
            float highest = float.MinValue;
            for (float t = 0f; t < 30f; t += Dt)
            {
                s = sim.Step(s, Drive(s.ForwardSpeed < 3f ? 0.4f : 0f, 0f, 1f));
                if (t > 14f)
                {
                    lowest = Mathf.Min(lowest, s.position.x);
                    highest = Mathf.Max(highest, s.position.x);
                    cut = Mathf.DeltaAngle(s.yaw, s.trailerYaw);
                }
            }
            float circle = highest - lowest;
            Debug.Log("OK trailer circle " + circle.ToString("0.0") + " m across, trailer angle " + cut.ToString("0"));
            Check(circle > 9f && circle < 19f, "full lock drives a circle of " + circle.ToString("0.0") + " m");
            Check(cut < -30f && cut > -TrailerShape.MostDegrees - 0.5f, "the trailer cuts the corner (" + cut.ToString("0") + " degrees behind)");
            for (float t = 0f; t < 12f; t += Dt)
            {
                s = sim.Step(s, Drive(s.ForwardSpeed < 6f ? 0.6f : 0f, 0f, 0f));
            }
            Check(Mathf.Abs(Mathf.DeltaAngle(s.yaw, s.trailerYaw)) < 2f, "driving straight pulls it straight again");
        }

        private static VehicleState Backwards()
        {
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, Vector2.zero);
            s.selector = GearSelector.Reverse;
            s.gear = -1;
            return s;
        }

        private static void Reverse()
        {
            // Steering right in reverse turns the tail of the trailer to the left: the other way round than a car.
            VehicleSimulator sim = Truck("trailer_box", 0f);
            VehicleState s = Backwards();
            for (float t = 0f; t < 4f; t += Dt)
            {
                s = sim.Step(s, Drive(0.5f, 0f, 0f));
            }
            Check(s.ForwardSpeed < -1f && s.ForwardSpeed > -4.2f, "reverse with a trailer goes at a walking pace (" + (s.ForwardSpeed * 3.6f).ToString("0.0") + " km/h)");
            for (float t = 0f; t < 1.5f; t += Dt)
            {
                s = sim.Step(s, Drive(0.5f, 0f, 0.6f));
            }
            Check(Mathf.DeltaAngle(s.yaw, s.trailerYaw) > 3f && Mathf.DeltaAngle(0f, s.yaw) < 0f, "steering to the right in reverse swings the trailer to the other side");
            // Somebody who catches it can keep it straight: steer after the tail.
            s = Backwards();
            s.trailerYaw = 6f;
            float worst = 0f;
            for (float t = 0f; t < 25f; t += Dt)
            {
                float bend = Mathf.DeltaAngle(s.yaw, s.trailerYaw);
                float aim = Mathf.DeltaAngle(0f, s.trailerYaw);
                float wanted = Mathf.Clamp(aim * -1.2f, -25f, 25f);
                float steer = Mathf.Clamp((wanted - bend) * 0.09f, -1f, 1f);
                s = sim.Step(s, Drive(0.4f, 0f, steer));
                worst = t > 12f ? Mathf.Max(worst, Mathf.Abs(aim)) : worst;
            }
            Check(s.position.z < -25f && worst < 9f, "a driver who corrects can back up straight (" + (-s.position.z).ToString("0") + " m, " + worst.ToString("0.0") + " degrees off)");
        }

        private static void Folded()
        {
            VehicleSimulator sim = Truck("trailer_box", 0f);
            VehicleState s = Backwards();
            for (float t = 0f; t < 25f; t += Dt)
            {
                s = sim.Step(s, Drive(0.6f, 0f, 1f));
            }
            float bend = Mathf.Abs(Mathf.DeltaAngle(s.yaw, s.trailerYaw));
            Check(bend <= TrailerShape.MostDegrees + 0.1f && bend > 60f && Mathf.Abs(s.ForwardSpeed) < 0.6f, "folded against the cab it stops (" + bend.ToString("0") + " degrees, " + (s.ForwardSpeed * 3.6f).ToString("0.0") + " km/h)");
            s.selector = GearSelector.Drive;
            s.gear = 1;
            for (float t = 0f; t < 14f; t += Dt)
            {
                s = sim.Step(s, Drive(0.6f, 0f, 0f));
            }
            Check(Mathf.Abs(Mathf.DeltaAngle(s.yaw, s.trailerYaw)) < 6f && s.ForwardSpeed > 2f, "and driving forward frees it");
            Check(s.IsFinite(), "the numbers stay real numbers");
        }

        private static void SameTwice()
        {
            VehicleSimulator a = Truck("trailer_tank", 12f);
            VehicleSimulator b = Truck("trailer_tank", 12f);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 30f, Vector2.zero);
            VehicleState k = s;
            System.Random random = new System.Random(5);
            for (int i = 0; i < 1500; i++)
            {
                VehicleCommand c = Drive((float)random.NextDouble(), i % 300 > 260 ? 0.8f : 0f, (float)random.NextDouble() * 2f - 1f);
                s = a.Step(s, c);
                k = b.Step(k, c);
            }
            Check(VehiclePredictor.Close(s, k) && s.trailerYaw == k.trailerYaw, "the server and the driver work out the same");
            k.trailerYaw += 5f;
            Check(!VehiclePredictor.Close(s, k), "a trailer that is elsewhere counts as a difference");
            VehicleSimulator rest = Truck("trailer_box", 14f);
            VehicleState still = new VehicleState(Vector3.zero, 0f);
            for (int i = 0; i < 500; i++)
            {
                still = rest.Step(still, new VehicleCommand(0, Dt, 0f, 0f, 0f, true, false));
            }
            Check(still.position.magnitude < 0.02f, "a parked truck with a trailer stays where it is");
        }

        private static void Coupling()
        {
            VehicleModelConfig truck = Model("astrel_titan");
            VehicleModelConfig box = Model("trailer_box");
            Vector3 pin = new Vector3(0f, 0f, TrailerShape.Plate(truck.wheelbase));
            Vector3 straight = TrailerShape.Behind(pin, 0f, box.length);
            Check(TrailerShape.Fits(Vector3.zero, 0f, truck.wheelbase, straight, 0f, box.length), "the plate under the pin closes");
            Check(!TrailerShape.Fits(Vector3.zero, 0f, truck.wheelbase, straight + new Vector3(0f, 0f, -3f), 0f, box.length), "not from three metres away");
            Check(!TrailerShape.Fits(Vector3.zero, 0f, truck.wheelbase, straight + new Vector3(1.2f, 0f, 0f), 0f, box.length), "not beside it");
            Vector3 crooked = TrailerShape.Behind(pin, 90f, box.length);
            Check(!TrailerShape.Fits(Vector3.zero, 0f, truck.wheelbase, crooked, 90f, box.length), "not with the trailer across");
            VehicleSimulator sim = Truck("trailer_box", 0f);
            VehicleState s = new VehicleState(Vector3.zero, 0f) { trailerYaw = 40f };
            sim.TrailerPose(s, out Vector3 at, out Quaternion turned);
            Check((at + turned * new Vector3(0f, 0f, TrailerShape.Pin(box.length)) - pin).magnitude < 0.05f, "the pin always sits in the plate");
        }

        private static void Rooms()
        {
            foreach (string id in new[] { "astrel_kolos", "trailer_box", "trailer_fridge" })
            {
                VehicleModelConfig model = Model(id);
                CargoRoom room = CargoRoom.Of(model);
                DeckShape shape = VanCargo.Shape(model);
                Check(room.ceiling - room.floor > 1.8f && shape.height < room.ceiling - room.floor, id + ": somebody can stand up in it");
                Vector3 last = VanCargo.CrateAt(model, model.crates - 1);
                Check(last.z - 0.3f > room.rear, id + ": all " + model.crates + " crates stand inside");
                Check(VanCargo.Room(model, 0) == VanCargo.MostPeople && VanCargo.Room(model, model.crates) == 0, id + ": room for people until it is full");
            }
            VehicleModelConfig box = Model("trailer_box");
            Vector3 pallet = VanCargo.PalletAt(box, VanCargo.MostPallets - 1);
            Check(pallet.z - 0.6f > CargoRoom.Of(box).rear, "fourteen pallets fit in a trailer");
            Check(!CargoRoom.Has(Model("trailer_tank")) && !CargoRoom.Has(Model("trailer_flat")), "nobody walks into a tank");
        }
    }
}
