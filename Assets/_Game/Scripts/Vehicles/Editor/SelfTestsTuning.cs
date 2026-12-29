using System.Collections.Generic;
using CityGame.Core.EditorTools;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Tuned cars: how they are stored, which car can have what, and that every part really does something.</summary>
    public static class SelfTestsTuning
    {
        public static void Run()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            Text(config);
            Driving(config);
            Looks(config);
            OnTheCar(config);
        }

        private static CarTuning With(TuningPart part, byte value, CarTuning on = default)
        {
            on[part] = value;
            return on;
        }

        private static void Text(VehicleConfig config)
        {
            CarTuning t = With(TuningPart.Spoiler, 3, With(TuningPart.Windows, 2, With(TuningPart.Interior, 1)));
            CarTuning back = CarTuning.FromText(t.ToText());
            SelfTests.Check(back.Equals(t) && CarTuning.Unpack(t.Pack()).Equals(t) && t.ToText() == "3,0,0,0,0,2,1" && t.ToText().Length <= 64, "tuning: what is stored comes back the same (" + t.ToText() + ")");
            SelfTests.Check(default(CarTuning).ToText().Length == 0 && CarTuning.FromText(null).IsStandard && CarTuning.FromText("x,,9999,-1").IsStandard && CarTuning.FromText("1").ToText() == "1,0,0,0,0,0,0",
                "tuning: an empty or broken text is a standard car");
            VehicleModelConfig electric = config.Model(config.ModelIndex("orvik_e"));
            VehicleModelConfig cheap = config.Model(config.ModelIndex("zeppa_uno"));
            VehicleModelConfig sedan = config.Model(config.ModelIndex("lindro_sedan"));
            VehicleModelConfig police = config.Model(config.ModelIndex("politie"));
            CarTuning all = With(TuningPart.Exhaust, 2, With(TuningPart.Engine, 3, With(TuningPart.Interior, 1)));
            SelfTests.Check(CarTuningRules.Clean(electric, all)[TuningPart.Exhaust] == 0 && CarTuningRules.Clean(electric, all)[TuningPart.Engine] == 3, "tuning: an electric car has no exhaust, but its motor can be tuned");
            SelfTests.Check(CarTuningRules.Clean(police, all).IsStandard && !CarTuningRules.CanTune(config.Model(config.ModelIndex("lindro_vrachter"))), "tuning: police cars and vans stay as they are");
            SelfTests.Check(CarTuningRules.InteriorLevel(cheap, all) == CabinLevel.Mid && CarTuningRules.InteriorLevel(cheap, default) == CabinLevel.Cheap && !CarTuningRules.IsAllowed(sedan, TuningPart.Interior, 1)
                && CarTuningRules.IsAllowed(sedan, TuningPart.Interior, 2), "tuning: a comfort interior gives a simple car the materials that a better one already has");
            VehicleConfig odd = VehicleConfig.Parse(JsonUtility.ToJson(new VehicleConfig { handling_levels = config.handling_levels, surfaces = config.surfaces, models = config.models,
                tuning = new TuningConfig { spoiler_downforce = new float[0], engine_power_percent = new[] { 900f } } }));
            SelfTests.Check(odd.tuning.spoiler_downforce.Length == 3 && odd.tuning.engine_power_percent[2] == 100f, "tuning: numbers in the file that cannot be right are put within their limits");
        }

        private static void Driving(VehicleConfig config)
        {
            int sedan = config.ModelIndex("lindro_sedan");
            VehicleTuning plain = VehicleConfigStore.Tuning(sedan, 3);
            VehicleTuning wing = VehicleConfigStore.Tuning(sedan, 3, With(TuningPart.Spoiler, 3));
            VehicleTuning strong = VehicleConfigStore.Tuning(sedan, 3, With(TuningPart.Engine, 3));
            VehicleTuning light = VehicleConfigStore.Tuning(sedan, 3, With(TuningPart.Interior, CarTuning.InteriorRace));
            SelfTests.Check(ReferenceEquals(plain, VehicleConfigStore.Tuning(sedan, 3, With(TuningPart.Windows, 2))) && ReferenceEquals(wing, VehicleConfigStore.Tuning(sedan, 3, With(TuningPart.Spoiler, 3, With(TuningPart.Exhaust, 2)))),
                "tuning: cars that drive alike share their numbers");
            int before = CarTuningRules.DownforceKilograms(plain, 150f);
            int after = CarTuningRules.DownforceKilograms(wing, 150f);
            SelfTests.Check(after > before + 250 && wing.dragK > plain.dragK, "tuning: a big wing presses the sedan down with " + after + " kg at 150 km/h instead of " + before + ", and costs some air");
            SelfTests.Check(strong.power > plain.power * 1.2f && strong.topSpeed > plain.topSpeed && strong.thirst > 1f && light.mass < plain.mass * 0.96f, "tuning: more power, more thirst, less weight");
            float slow = Corner(plain, 130f);
            float fast = Corner(wing, 130f);
            SelfTests.Check(fast > slow * 1.08f, "tuning: with the wing the sedan holds " + (fast / 9.81f).ToString("0.00") + " g in a corner at 130 km/h, without it " + (slow / 9.81f).ToString("0.00") + " g");
            float standard = Seconds(plain, 100f);
            float tuned = Seconds(strong, 100f);
            SelfTests.Check(tuned < standard * 0.95f, "tuning: 0 to 100 in " + tuned.ToString("0.0") + " s instead of " + standard.ToString("0.0") + " s");
            for (int m = 0; m < config.models.Length; m++)
            {
                VehicleModelConfig model = config.models[m];
                VehicleTuning most = VehicleConfigStore.Tuning(m, 1, With(TuningPart.Engine, 3));
                if (most.Rpm(most.topSpeed, most.gears) > model.redline_rpm * 1.01f)
                {
                    SelfTests.Check(false, "tuning: " + model.id + " reaches its new top speed before the red line");
                }
            }
            int super = config.ModelIndex("velcore_fulmine");
            VehicleTuning own = VehicleConfigStore.Tuning(super, 3);
            SelfTests.Check(CarTuningRules.DownforceKilograms(own, 150f) >= 400 && VehicleConfigStore.Tuning(super, 3, With(TuningPart.Spoiler, 1)).downforceK >= own.downforceK
                && VehicleConfigStore.Tuning(super, 3, With(TuningPart.Spoiler, 3)).downforceK > own.downforceK * 1.2f,
                "tuning: the spoiler of the supercar presses with " + CarTuningRules.DownforceKilograms(own, 150f) + " kg at 150 km/h, a big wing with more");
        }

        /// <summary>The most side acceleration at a speed, slowly turning in.</summary>
        private static float Corner(VehicleTuning tuning, float kmh)
        {
            float best = 0f;
            for (float steer = 0.1f; steer <= 1f; steer += 0.1f)
            {
                VehicleSimulator sim = new VehicleSimulator(tuning, new FlatVehicleWorld());
                VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, kmh / 3.6f));
                float sum = 0f;
                for (int i = 0; i < 90; i++)
                {
                    s = sim.Step(s, new VehicleCommand(0, 0.02f, 0.4f, 0f, steer * Mathf.Min(1f, i / 30f), false));
                    // After the first swing: what it really holds.
                    sum += i >= 60 ? Mathf.Abs(s.accelSide) : 0f;
                }
                best = Mathf.Max(best, sum / 30f);
            }
            return best;
        }

        private static float Seconds(VehicleTuning tuning, float kmh)
        {
            VehicleSimulator sim = new VehicleSimulator(tuning, new FlatVehicleWorld());
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, Vector2.zero);
            for (int i = 0; i < 2000; i++)
            {
                if (s.velocity.magnitude * 3.6f >= kmh)
                {
                    return i * 0.02f;
                }
                s = sim.Step(s, new VehicleCommand(0, 0.02f, 1f, 0f, 0f, false));
            }
            return 99f;
        }

        private static void Looks(VehicleConfig config)
        {
            int parts = 0;
            for (int m = 0; m < config.models.Length; m++)
            {
                if (!CarTuningRules.CanTune(config.models[m]))
                {
                    continue;
                }
                VehicleModelMeshes plain = VehicleModelMeshes.Get(m, 1);
                CarTuning kit = With(TuningPart.Spoiler, 3, With(TuningPart.Splitter, 1, With(TuningPart.Skirts, 1)));
                VehicleModelMeshes tuned = VehicleModelMeshes.Get(m, 1, kit);
                int more = tuned.Body(CarDetail.Simple).Triangles - plain.Body(CarDetail.Simple).Triangles;
                bool cheap = more > 20 && more < 200 && tuned.Body(CarDetail.Far).Triangles - plain.Body(CarDetail.Far).Triangles < 90;
                SelfTests.Check(cheap && !ReferenceEquals(plain, tuned) && ReferenceEquals(tuned, VehicleModelMeshes.Get(m, 1, With(TuningPart.Engine, 2, kit))), "tuning: " + config.models[m].id + " with a wing, a splitter and skirts has " + more + " triangles more");
                parts++;
            }
            SelfTests.Check(parts >= 8, "tuning: " + parts + " models can be tuned");
            VehicleMaterials materials = VehicleMaterials.Get();
            Material dark = materials.GlassOf(false, CarTuning.WindowsDark, false);
            SelfTests.Check(dark != materials.glass && dark.GetColor("_Tint").a > 0.95f && materials.GlassOf(false, CarTuning.WindowsDark, true).GetColor("_Tint").a < 0.7f && materials.GlassOf(false, 0, false) == materials.glass
                && materials.GlassOf(true, CarTuning.WindowsDark, false).IsKeywordEnabled("_BROKEN") && ReferenceEquals(dark, materials.GlassOf(false, CarTuning.WindowsDark, false)),
                "tuning: dark windows hide who is inside, the driver still sees the road, and all cars share the glass");
        }

        private static void OnTheCar(VehicleConfig config)
        {
            VehicleService service = new VehicleService(null, null);
            VehicleEntry car = service.Create(5, "100000001", config.ModelIndex("zeppa_uno"), 1, Vector3.zero, 0f, true);
            SelfTests.Check(service.SetTuning(car, TuningPart.Engine, 2) && !service.SetTuning(car, TuningPart.Engine, 4) && car.saved.tuning == "0,0,0,2,0,0,0" && VehicleService.Describe(VehicleService.TuningOf(car)) == "stage 2", "tuning: the car keeps what was put on");
            car.saved.damage[VehicleParts.Left] = 40;
            car.saved.damage[VehicleParts.WindowFront] = 0;
            car.saved.damage[VehicleParts.Windows] = 70;
            car.saved.engineBroken = true;
            service.SetMissing(car, 1 << VehicleLooseParts.DoorFrontLeft);
            List<VehicleService.Broken> broken = new List<VehicleService.Broken>();
            VehicleService.BrokenOf(car, broken);
            long sum = 0;
            broken.ForEach(b => sum += b.cents);
            SelfTests.Check(broken.Count == 5 && sum == service.RepairCost(car), "tuning: a wreck is " + broken.Count + " jobs that together cost as much as the garage asks for the whole");
            SelfTests.Check(VehicleService.WhyNotYet(car, "p8") != null && VehicleService.WhyNotYet(car, "p4") == null, "tuning: the mirror waits for its door");
            broken.Sort((a, b) => string.CompareOrdinal(a.kind, b.kind));
            for (int i = 0; i < broken.Count; i++)
            {
                service.RepairOne(car, broken[i].kind, broken[i].kind == "h3" ? 90 : 100);
            }
            VehicleService.BrokenOf(car, broken);
            SelfTests.Check(broken.Count == 1 && broken[0].kind == "h3" && car.saved.damage[VehicleParts.Left] == 90 && !car.saved.engineBroken && car.saved.missingParts == 0, "tuning: every job repairs its own part, as well as it was done");
            service.RepairOne(car, "h3", 60);
            SelfTests.Check(car.saved.damage[VehicleParts.Left] == 90, "tuning: bad work never makes a part worse");
        }
    }
}
