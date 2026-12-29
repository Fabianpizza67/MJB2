using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Phones;
using CityGame.Server;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Brands, screens and apps per tier, auto-unlock, parts that come off, and how older config files are read.</summary>
    public static class SelfTestsCarParts
    {
        public static void Run()
        {
            Equipment();
            OldConfigs();
            AutoUnlock();
            Parts();
            Shapes();
            BrandRules();
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, what);
        }

        private static VehicleConfig Config => VehicleConfigStore.Current;

        private static VehicleModelConfig Model(string id)
        {
            return Config.models[Config.ModelIndex(id)];
        }

        private static void Equipment()
        {
            string example = File.ReadAllText("server/vehicles.config.example.json").Replace("\r\n", "\n");
            Check(example == VehicleConfigStore.DefaultsJson().Replace("\r\n", "\n"), "car config: the example file is the same as the defaults in the game");
            bool tiers = true;
            foreach (VehicleModelConfig m in Config.models)
            {
                if (m.IsBig)
                {
                    // A truck for long roads has a wide screen, and a trailer has none.
                    tiers &= m.IsTrailer ? m.Screen == VehicleScreen.None : m.driver_map;
                    continue;
                }
                bool cheap = m.Tier == VehicleTier.Cheap;
                bool top = m.Tier == VehicleTier.Top || m.Tier == VehicleTier.Super;
                tiers &= cheap ? m.Screen <= VehicleScreen.Small && !m.driver_display : top ? m.Screen >= VehicleScreen.Big && m.driver_display : m.Screen == VehicleScreen.Centre && !m.driver_display;
                tiers &= VehicleEquipment.HasApp(m) == (VehicleEquipment.AppOf(Config, m) != null);
                tiers &= !cheap || VehicleEquipment.AppOf(Config, m) == null;
            }
            Check(tiers, "equipment: cheap none or small and no app, mid a centre screen, top a big one with a driver display");
            Check(Config.brands.Length == 3 && VehicleEquipment.AppOf(Config, Model("corvane_eq")) == "car_corvane" && VehicleEquipment.AppOf(Config, Model("orvik_e")) == null,
                "equipment: 3 brands; the big Corvane has the app, the cheap one does not");
        }

        private static void OldConfigs()
        {
            VehicleConfig two = JsonUtility.FromJson<VehicleConfig>(VehicleConfigStore.DefaultsJson());
            string json = JsonUtility.ToJson(two).Replace("\"version\":" + VehicleConfig.CurrentVersion, "\"version\":2").Replace("\"brands\":", "\"x_brands\":").Replace("\"loose_parts\":", "\"x_parts\":")
                .Replace("\"screen\":", "\"x_screen\":").Replace("\"driver_display\":", "\"x_display\":");
            VehicleConfig read = VehicleConfig.Parse(VehicleConfigStore.Upgraded(json));
            Check(read.brands.Length == 3 && read.loose_parts.rules.Length == VehicleLooseParts.Count, "car config: a version 2 file gets the brands and the part rules");
            Check(read.models[Config.ModelIndex("corvane_eq")].Screen == VehicleScreen.Big && read.models[Config.ModelIndex("corvane_eq")].driver_display
                && read.models[0].Screen == VehicleScreen.None, "car config: and the screens of its models");
            VehicleConfig wrong = VehicleConfig.Parse(VehicleConfigStore.DefaultsJson());
            wrong.loose_parts.rules[0].part = "roof";
            bool refused = !VehicleConfigStore.Apply(JsonUtility.ToJson(wrong), out string why);
            Check(refused && why.Contains("unknown part"), "car config: a rule for an unknown part is refused (" + why + ")");
        }

        private static void AutoUnlock()
        {
            bool near;
            Check(AutoUnlockRules.Decide(true, false, 2.9f, false, out near) == AutoUnlockAction.Unlock && near, "auto-unlock: opens at 3 metres");
            Check(AutoUnlockRules.Decide(true, false, 3.1f, false, out near) == AutoUnlockAction.None && !near, "auto-unlock: not farther away");
            Check(AutoUnlockRules.Decide(true, false, 1f, true, out near) == AutoUnlockAction.None, "auto-unlock: a car locked by hand stays locked while its owner stands there");
            Check(AutoUnlockRules.Decide(false, false, 4f, true, out near) == AutoUnlockAction.None && near, "auto-unlock: nothing happens between 3 and 5 metres");
            Check(AutoUnlockRules.Decide(false, false, 5.1f, true, out near) == AutoUnlockAction.Lock && !near, "auto-unlock: locks behind its owner");
            Check(AutoUnlockRules.Decide(false, true, 50f, true, out near) == AutoUnlockAction.None && near, "auto-unlock: not while somebody is still inside");
            Check(AutoUnlockRules.Decide(false, false, float.PositiveInfinity, true, out near) == AutoUnlockAction.Lock, "auto-unlock: locks when its owner leaves the game");
            Check(AutoUnlockRules.Decide(false, false, 50f, false, out near) == AutoUnlockAction.None, "auto-unlock: a car left open by somebody far away is not touched");
        }

        private static void Parts()
        {
            Check(VehicleLooseParts.Find("Front-Bumper") == VehicleLooseParts.FrontBumper && VehicleLooseParts.Find("mirror_right") == VehicleLooseParts.MirrorRight && VehicleLooseParts.Find("roof") < 0,
                "parts: found by name");
            Check(VehicleLooseParts.WithAttached(0xFFFF, 2) == (0x3FF & ~0xC0) && VehicleLooseParts.WithAttached(1 << VehicleLooseParts.DoorFrontLeft, 5) == (1 << VehicleLooseParts.DoorFrontLeft | 1 << VehicleLooseParts.MirrorLeft),
                "parts: a two-seater has no rear doors, and a front door takes its mirror along");
            VehicleService service = new VehicleService(null, new SavedVehicles());
            VehicleEntry car = Entry("lindro_sedan");
            service.ApplyHit(car, 12f, new Vector2(0f, 1f));
            Check(car.saved.missingParts == 0, "parts: a bump takes nothing off");
            service.ApplyHit(car, 70f, new Vector2(0f, 1f));
            Check(VehicleLooseParts.Has(car.saved.missingParts, VehicleLooseParts.FrontBumper) && !VehicleLooseParts.Has(car.saved.missingParts, VehicleLooseParts.RearBumper)
                && !VehicleLooseParts.Has(car.saved.missingParts, VehicleLooseParts.DoorFrontLeft), "parts: a hard hit in front takes the front bumper, nothing at the back or sides (" + VehicleService.PartNames(car.saved.missingParts) + ")");
            service.ApplyHit(car, 90f, new Vector2(1f, 0f));
            Check(VehicleLooseParts.Has(car.saved.missingParts, VehicleLooseParts.DoorFrontRight) && VehicleLooseParts.Has(car.saved.missingParts, VehicleLooseParts.MirrorRight)
                && !VehicleLooseParts.Has(car.saved.missingParts, VehicleLooseParts.DoorFrontLeft), "parts: a very hard hit on the right takes the doors and mirror there");
            long with = service.RepairCost(car);
            ushort missing = car.saved.missingParts;
            service.SetMissing(car, 0);
            long without = service.RepairCost(car);
            Check(with - without == VehicleService.PartsCost(missing) && VehicleService.PartsCost(missing) > 0, "parts: the garage asks more for missing parts (" + with + " instead of " + without + " cents)");
            VehicleEntry coupe = Entry("velcore_fulmine");
            service.ApplyHit(coupe, 150f, new Vector2(-1f, 0f));
            Check(!VehicleLooseParts.Has(coupe.saved.missingParts, VehicleLooseParts.DoorRearLeft) && VehicleLooseParts.Has(coupe.saved.missingParts, VehicleLooseParts.DoorFrontLeft), "parts: a coupe loses only the door it has");
            bool enabled = Config.loose_parts.enabled;
            try
            {
                Config.loose_parts.enabled = false;
                VehicleEntry safe = Entry("lindro_sedan");
                service.ApplyHit(safe, 150f, new Vector2(0f, 1f));
                Check(safe.saved.missingParts == 0 && VehicleParts.Missing(safe.saved.damage) > 0, "parts: switched off in the config, only damage is left");
            }
            finally
            {
                Config.loose_parts.enabled = enabled;
            }
        }

        private static VehicleEntry Entry(string model)
        {
            return new VehicleEntry { modelIndex = Config.ModelIndex(model), saved = new SavedVehicle { id = 1, model = model, plate = "GN-365-H", ownerAccountId = 5 } };
        }

        /// <summary>Every model has every part it should have as its own geometry, and nothing else disappears with it.</summary>
        private static void Shapes()
        {
            for (int i = 0; i < Config.models.Length; i++)
            {
                VehicleModelMeshes meshes = VehicleModelMeshes.Get(i, 1);
                if (meshes.style.Open && meshes.style.room == null)
                {
                    Check(meshes.BodyWithout(0xFFFF).Count == meshes.BodyWithout(0).Count, "parts: nothing falls off a tractor");
                    continue;
                }
                if (meshes.style.Open)
                {
                    Check(meshes.HasPart(VehicleLooseParts.Boot) && meshes.Loose(VehicleLooseParts.Boot) != null, "parts: the back doors of " + Config.models[i].id + " open");
                    continue;
                }
                ushort existing = VehicleLooseParts.Existing(Config.models[i].seats);
                if (Config.models[i].IsSemi)
                {
                    existing = (ushort)(existing & ~(1 << VehicleLooseParts.Boot));
                }
                bool right = true;
                string wrong = string.Empty;
                int whole = meshes.BodyWithout(0).Count;
                int sum = 0;
                for (int part = 0; part < VehicleLooseParts.Count; part++)
                {
                    bool has = VehicleLooseParts.Has(existing, part);
                    LoosePieceMesh loose = meshes.Loose(part);
                    right &= meshes.HasPart(part) == has && loose != null == has;
                    sum += whole - meshes.BodyWithout((ushort)(1 << part)).Count;
                    right &= !has || loose.size.x < 3f && loose.size.y < (meshes.style.room != null && meshes.style.room.tall ? 2f : 1.5f) && loose.size.z < (meshes.style.shape == VehicleShape.Truck ? 4f : 3f);
                    wrong += right ? string.Empty : " " + VehicleLooseParts.Ids[part] + (loose != null ? loose.size.ToString("0.00") : " none");
                }
                Check(right && sum == whole - meshes.BodyWithout(0xFFFF).Count && sum > 0 && sum < whole * 0.6f, "parts: " + Config.models[i].id + " is drawn with all its loose parts" + wrong);
            }
        }

        private static void BrandRules()
        {
            Dictionary<string, bool> none = new Dictionary<string, bool>();
            PhoneAppInfo app = PhoneApps.Find("car_corvane");
            HashSet<string> fits = new HashSet<string> { "car_corvane" };
            Dictionary<string, bool> installed = new Dictionary<string, bool> { { "car_corvane", true } };
            Check(app != null && app.needsCar && !PhoneApps.IsInstalled(app, none, fits), "brand apps: a compatible car alone does not install the app");
            Check(PhoneApps.IsInstalled(app, installed, fits), "brand apps: installed with a compatible car");
            Check(!PhoneApps.IsInstalled(app, installed, new HashSet<string>()), "brand apps: gone from the phone once the car is sold");
        }
    }
}
