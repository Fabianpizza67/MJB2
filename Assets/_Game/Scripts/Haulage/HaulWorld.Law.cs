using System;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>The scales in the road, and what an officer beside a truck can look at: its weight, the papers of the load, and the licence of the driver.</summary>
    public sealed partial class HaulWorld
    {
        private const float OfficerReach = 30f;
        private const float ScalesReach = 14f;

        /// <summary>So much too heavy is not looked at.</summary>
        private const float Margin = 1.02f;

        /// <summary>The scales in the road weigh a truck once in a job.</summary>
        private void Scales(HaulJob j, VehicleEntry trailer)
        {
            VehicleEntry truck = PartnerOf(trailer);
            if (j.weighed || j.InTrailer <= 0 || truck == null || KmhOf(truck) < 5f || j.Stolen)
            {
                return;
            }
            Vector3 at = life.Cars.CarAt(trailer);
            for (int i = 0; i < HaulPlaces.Scales.Length; i++)
            {
                if ((new Vector2(at.x, at.z) - HaulPlaces.Scales[i]).magnitude > ScalesReach)
                {
                    continue;
                }
                j.weighed = true;
                Save(j);
                if (TooHeavy(trailer, out float kg, out float most) && life.random.NextDouble() * 100d < Rules.scales_percent)
                {
                    OffenceEntry offence = life.config.Offence(LawRules.Overloaded);
                    if (offence != null && offence.cents > 0)
                    {
                        life.GiveFine(j.owner, offence.id, offence.cents, LifeWorld.PlaceName(at) + ", " + trailer.saved.plate + ", " + HaulJob.Tons(kg) + " of " + HaulJob.Tons(most), "Scales in the road");
                    }
                }
                return;
            }
        }

        /// <summary>What is in a vehicle against what it may carry.</summary>
        public bool TooHeavy(VehicleEntry car, out float kg, out float most)
        {
            HaulJob j = JobWith(car.saved.id);
            kg = (j != null ? j.Kg : 0f) + life.Freight.InVehicle(car.saved.id) * CrateKg;
            most = ModelOf(car).load_kg;
            return most > 0f && kg > most * Margin;
        }

        /// <summary>The trailer to look at when somebody types this plate: itself, or what hangs behind the truck.</summary>
        private VehicleEntry TrailerFor(VehicleEntry car)
        {
            return ModelOf(car).IsTrailer ? car : ModelOf(car).IsSemi ? PartnerOf(car) : null;
        }

        /// <summary>On the tablet of the police, for trucks and trailers.</summary>
        public void PoliceRows(VehicleEntry car, MenuPage page)
        {
            if (!ModelOf(car).IsBig)
            {
                return;
            }
            HaulRent rent = RentOf(car.saved.id);
            if (rent != null && rent.owner != 0)
            {
                page.Line("Hired from the harbour by " + life.NameOf(rent.owner) + ".");
            }
            page.Button("Check the weight, the papers and the driver", "haul");
        }

        private const string Fine = "haulfine ";

        /// <summary>The page of a check, and its fines. Null for a choice that is not of this part.</summary>
        public string PoliceAct(LifePlayer officer, VehicleEntry car, string act)
        {
            if (act == "haul")
            {
                string no = WhyNoCheck(officer, car);
                if (no == null)
                {
                    life.GoTo("truckcheck:" + car.saved.plate);
                }
                return no;
            }
            return null;
        }

        private string WhyNoCheck(LifePlayer officer, VehicleEntry car)
        {
            Vector3? at = life.Where(officer.client);
            return officer.duty != Life.Jobs.Police ? "Only for the police." : car == null ? "There is no car with this plate."
                : !at.HasValue || Flat(at.Value, life.Cars.CarAt(car)) > OfficerReach ? "Go to the truck first." : KmhOf(car) > StillKmh ? "It has to stand still first." : life.Blocked(officer.client);
        }

        private VehicleEntry Plate(string plate)
        {
            return Cars?.FindPlate(plate);
        }

        /// <summary>Whom a check is about: who sits behind the wheel, else who has the job or hired it, else the owner.</summary>
        private long PersonOf(VehicleEntry car, VehicleEntry trailer)
        {
            VehicleEntry truck = ModelOf(car).IsTrailer ? PartnerOf(car) : car;
            long driver = truck != null ? life.OwnerOf(DriverOf(truck)) : 0;
            HaulJob j = trailer != null ? JobWith(trailer.saved.id) : null;
            return driver != 0 ? driver : j != null ? j.owner : RentOf(car.saved.id)?.owner ?? car.saved.ownerAccountId;
        }

        private MenuPage CheckPage(LifePlayer officer, string plate)
        {
            VehicleEntry car = Plate(plate);
            VehicleEntry trailer = TrailerFor(car);
            long person = PersonOf(car, trailer);
            MenuPage page = new MenuPage { title = "Check of " + car.saved.plate, text = "Driver: " + (person != 0 ? life.NameOf(person) : "nobody here") + "." };
            if (ModelOf(car).IsSemi || person != 0)
            {
                page.Line(LicenceLine(person));
            }
            if (trailer == null)
            {
                page.Line("There is no trailer behind it.");
            }
            else
            {
                HaulJob j = JobWith(trailer.saved.id);
                bool heavy = TooHeavy(trailer, out float kg, out float most);
                page.Line("Trailer " + trailer.saved.plate + ": " + HaulJob.Tons(kg) + ", allowed " + HaulJob.Tons(most) + (heavy ? ". TOO HEAVY." : "."));
                page.Line(j == null ? kg > 0f ? "Crates of a company; no papers needed." : "Empty." : "Papers: " + j.What + " for " + j.place.name + ", driver " + life.NameOf(j.owner) + (NoPapers(j, person) ? ". NOT the one who drives." : "."));
                if (heavy)
                {
                    Row(page, LawRules.Overloaded);
                }
                if (NoPapers(j, person))
                {
                    Row(page, j.Stolen ? "cargo_theft" : LawRules.NoFreightPapers);
                }
            }
            if (NoLicence(car, person))
            {
                Row(page, LawRules.NoTruckLicence);
            }
            return page.Button("Back", "back");
        }

        /// <summary>Goods of a job in the hands of somebody else than its driver. Who has a key of the trailer helps them.</summary>
        private bool NoPapers(HaulJob j, long person)
        {
            return j != null && j.InTrailer > 0 && person != 0 && person != j.owner && (j.Stolen || !Cars.HasKey(person, j.trailer));
        }

        private bool NoLicence(VehicleEntry car, long person)
        {
            VehicleEntry truck = ModelOf(car).IsTrailer ? PartnerOf(car) : car;
            return truck != null && person != 0 && life.OwnerOf(DriverOf(truck)) == person && !HasLicence(person) && !IsSchool(truck.saved.id);
        }

        private void Row(MenuPage page, string offence)
        {
            OffenceEntry entry = life.config.Offence(offence);
            if (entry != null && entry.cents > 0)
            {
                page.Button("Fine: " + entry.name + ", " + Money.Format(entry.cents), Fine + offence, true);
            }
        }

        private string CheckAct(LifePlayer officer, string plate, string act, string typed)
        {
            VehicleEntry car = Plate(plate);
            if (!act.StartsWith(Fine, StringComparison.Ordinal))
            {
                life.GoTo("plate:" + plate);
                return null;
            }
            string offence = act.Substring(Fine.Length);
            VehicleEntry trailer = TrailerFor(car);
            long person = PersonOf(car, trailer);
            HaulJob j = trailer != null ? JobWith(trailer.saved.id) : null;
            bool right = offence == LawRules.Overloaded ? trailer != null && TooHeavy(trailer, out _, out _) : offence == LawRules.NoTruckLicence ? NoLicence(car, person)
                : offence == LawRules.NoFreightPapers ? NoPapers(j, person) && !j.Stolen : offence == "cargo_theft" && NoPapers(j, person) && j.Stolen;
            OffenceEntry entry = life.config.Offence(offence);
            if (!right || entry == null || person == 0)
            {
                return "That is in order.";
            }
            if (person == officer.owner)
            {
                return "You cannot fine yourself.";
            }
            if (life.FinedFor(person, offence, car.saved.plate))
            {
                return "They got that fine less than an hour ago.";
            }
            life.GiveFine(person, offence, entry.cents, LifeWorld.PlaceName(life.Cars.CarAt(car)) + ", " + car.saved.plate, life.NameOf(officer.owner));
            if (entry.serious)
            {
                life.AddRecord(person, offence, "caught with trailer " + trailer.saved.plate, life.NameOf(officer.owner));
            }
            if (j != null && j.Stolen)
            {
                BringBack(j, "The police found your trailer. It is back on the truck yard, locked, with everything in it.");
                return "The fine is written, and the trailer goes back to its driver.";
            }
            return "The fine is written: " + entry.name + ", " + Money.Format(entry.cents) + ".";
        }
    }
}
