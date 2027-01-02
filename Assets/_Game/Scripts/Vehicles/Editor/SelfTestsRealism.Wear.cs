using System.Collections.Generic;
using System.Text;
using CityGame.Vehicles.Screens;
using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>Tyre wear: how long a set lasts in quiet and in wild driving, the warning, what a garage offers and what the driver sees.</summary>
    public static partial class SelfTestsRealism
    {
        private static void TyreWear()
        {
            TyreConfig rules = config.tyres;
            StringBuilder table = new StringBuilder("REALISM tyres, percent of the worst pair: 10 km of town driving, 20 full stops from 80, 20 full throttle starts, 1 minute of hard corners, 20 handbrake turns from 60 (level 5)");
            foreach (string id in new[] { "zeppa_uno", "lindro_sedan", "corvane_eq", "velcore_fulmine", "lindro_vrachter", "astrel_kolos", "astrel_titan" })
            {
                float town = Town(id);
                float stops = Repeat(id, false);
                float starts = Repeat(id, true);
                float corners = Corners(id);
                float turns = Turns(id);
                table.Append('\n').Append(id.PadRight(17)).Append(town.ToString("0.00")).Append("   ").Append(stops.ToString("0.00")).Append("   ").Append(starts.ToString("0.00")).Append("   ").Append(corners.ToString("0.00")).Append("   ").Append(turns.ToString("0.00"));
                Check(turns > 20f * 0.05f && turns < 25f && turns > corners * 2f, id + ": sliding sideways with the handbrake rubs the rear tyres off (" + turns.ToString("0.0") + " %)");
                Check(town > 1f && town < 4f, id + ": 10 km of town driving costs little (" + town.ToString("0.00") + " %)");
                Check(stops < 25f && starts < 25f && corners < 15f, id + ": wild driving costs more but no set in ten minutes (" + stops.ToString("0.0") + ", " + starts.ToString("0.0") + ", " + corners.ToString("0.0") + " %)");
            }
            Debug.Log(table.ToString());
            Check(Repeat("velcore_fulmine", true, true) > Repeat("velcore_fulmine", true) * 1.5f, "without traction control the same starts cost the supercar far more rubber");

            SavedVehicle v = new SavedVehicle();
            Check(v.tyreFront == TyreRules.New && v.tyreRear == TyreRules.New, "a car starts with new tyres");
            string said = null;
            int times = 0;
            for (int i = 0; i < 200; i++)
            {
                string now = VehicleService.Wear(rules, v, rules.life_km * 5f, 0f, 1f);
                said = now ?? said;
                times += now != null ? 1 : 0;
            }
            Check(times == 2 && v.tyreFront < 1f && v.tyreRear == 0f, "the driver is warned once for the front and once for the rear, and nothing goes below zero (" + times + ", last " + said + ")");
            OfferedTyres(rules);
        }

        private static void OfferedTyres(TyreConfig rules)
        {
            VehicleService service = new VehicleService(null, null);
            VehicleEntry car = service.Create(5, "100000001", config.ModelIndex("lindro_sedan"), 1, Vector3.zero, 0f, true);
            List<VehicleService.Broken> jobs = new List<VehicleService.Broken>();
            VehicleService.WornOf(car, jobs);
            Check(jobs.Count == 0, "new tyres are not for sale to somebody who has them");
            car.saved.tyreFront = 62.4f;
            car.saved.tyreRear = 12f;
            VehicleService.WornOf(car, jobs);
            Check(jobs.Count == 2 && jobs[0].cents + jobs[1].cents == rules.mid_cents, "two pairs cost what four tyres cost: " + (jobs.Count == 2 ? jobs[0].cents + jobs[1].cents : 0));
            Check(service.RepairCost(car) == 0, "worn tyres are no damage: a repair does not get dearer by them");
            VehicleStatus status = service.StatusOf(car, 3);
            VehicleCondition felt = status.Condition;
            Check(status.TyresLeft == 12 && status.TyresWorn && Mathf.Abs(felt.wornFront - 0.37f) < 0.011f && Mathf.Abs(felt.wornRear - 0.88f) < 0.011f, "the players get the condition, and the same number makes the grip: " + status.TyresLeft);
            Check((CarWarnings.Of(default, status, 0, 0, false, true, false, 0, false) & CarWarning.Tyres) != 0, "and a lamp");
            service.RepairOne(car, VehicleService.RearTyres, 100);
            Check(car.saved.tyreRear == 100f && car.saved.tyreFront == 62.4f && !service.StatusOf(car, 3).TyresWorn, "new rear tyres leave the front alone, and the lamp goes out");
            VehicleEntry trailer = service.Create(5, "100000001", config.ModelIndex("trailer_box"), 1, Vector3.zero, 0f, true);
            trailer.saved.tyreRear = 5f;
            jobs.Clear();
            VehicleService.WornOf(trailer, jobs);
            Check(jobs.Count == 0, "a trailer has no tyres to replace");
        }

        private static float Used(VehicleSimulator sim, float front, float rear, float rolled)
        {
            return 100f - Mathf.Min(TyreRules.After(config.tyres, 100f, rolled, front), TyreRules.After(config.tyres, 100f, rolled, rear));
        }

        /// <summary>A kilometre of pulling away to 50, a corner and braking gently, times ten.</summary>
        private static float Town(string id)
        {
            VehicleSimulator sim = Sim(id, 5);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f);
            float front = 0f, rear = 0f, rolled = 0f;
            for (int i = 0; i < 60 * 400 && rolled < 1000f; i++)
            {
                float t = i * Dt % 40f;
                float kmh = s.ForwardSpeed * 3.6f;
                float throttle = t < 32f && kmh < 50f ? 0.45f : 0f;
                s = sim.Step(s, new VehicleCommand(0, Dt, throttle, t > 34f ? 0.35f : 0f, t > 18f && t < 21f ? 0.25f : 0f, false));
                front += sim.WearFront;
                rear += sim.WearRear;
                rolled += s.velocity.magnitude * Dt;
            }
            return Used(sim, front, rear, rolled) * 10f;
        }

        private static float Repeat(string id, bool start, bool aidsOff = false)
        {
            VehicleSimulator sim = Sim(id, 5);
            float front = 0f, rear = 0f, rolled = 0f;
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, start ? 0f : Mathf.Min(80f / 3.6f, sim.Tuning.topSpeed)));
            for (int i = 0; i < (start ? 300 : 900) && (start || s.velocity.magnitude > 0.2f); i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, start ? 1f : 0f, start ? 0f : 1f, 0f, false, false, GearShift.None, GearMode.Automatic, 0f, aidsOff));
                front += sim.WearFront;
                rear += sim.WearRear;
                rolled += s.velocity.magnitude * Dt;
            }
            return Used(sim, front, rear, rolled) * 20f;
        }

        private static float Turns(string id)
        {
            VehicleSimulator sim = Sim(id, 5);
            float front = 0f, rear = 0f, rolled = 0f;
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, Mathf.Min(60f / 3.6f, sim.Tuning.topSpeed)));
            for (int i = 0; i < 600 && s.velocity.magnitude > 0.5f; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, 0f, 0f, 0.7f, true));
                front += sim.WearFront;
                rear += sim.WearRear;
                rolled += s.velocity.magnitude * Dt;
            }
            return Used(sim, front, rear, rolled) * 20f;
        }

        private static float Corners(string id)
        {
            VehicleSimulator sim = Sim(id, 5);
            VehicleState s = VehicleState.InDrive(Vector3.zero, 0f, new Vector2(0f, 14f));
            float front = 0f, rear = 0f, rolled = 0f;
            for (int i = 0; i < 3600; i++)
            {
                s = sim.Step(s, new VehicleCommand(0, Dt, s.velocity.magnitude < 15f ? 1f : 0f, 0f, 1f, false));
                front += sim.WearFront;
                rear += sim.WearRear;
                rolled += s.velocity.magnitude * Dt;
            }
            return Used(sim, front, rear, rolled);
        }
    }
}
