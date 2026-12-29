using CityGame.Economy;
using CityGame.Vehicles;

namespace CityGame.Life
{
    /// <summary>What the town allows on its roads: loud exhausts and dark windows. Not allowed at the start; a council (now the admins) can change it.</summary>
    public sealed partial class LifeWorld
    {
        public const string LoudExhaustRule = "loud_exhausts_allowed";
        public const string DarkWindowsRule = "dark_windows_allowed";

        private void AddTuningRules()
        {
            TownRules.Add(LoudExhaustRule, "Loud exhausts are allowed on the road: 1 yes, 0 no (the police can fine them)", 0d, 1d, () => 0d);
            TownRules.Add(DarkWindowsRule, "Dark car windows are allowed on the road: 1 yes, 0 no (the police can fine them)", 0d, 1d, () => 0d);
        }

        /// <summary>The police can write a fine for a car with this now.</summary>
        public bool IsIllegal(TuningPart part, int value)
        {
            return part == TuningPart.Exhaust && value == CarTuning.ExhaustLoud && !TownRules.On(LoudExhaustRule) || part == TuningPart.Windows && value == CarTuning.WindowsDark && !TownRules.On(DarkWindowsRule);
        }

        /// <summary>The words for what the town does not allow now, empty when all is allowed.</summary>
        public string WhyIllegal()
        {
            string loud = TownRules.On(LoudExhaustRule) ? string.Empty : "loud exhausts";
            string dark = TownRules.On(DarkWindowsRule) ? string.Empty : "dark windows";
            return loud + (loud.Length > 0 && dark.Length > 0 ? " and " : string.Empty) + dark;
        }

        /// <summary>For an officer who looks up a plate: what was changed about the car, and a button for each thing that is not allowed.</summary>
        private void TuningRows(VehicleEntry car, MenuPage page)
        {
            CarTuning tuning = VehicleService.TuningOf(car);
            string text = VehicleService.Describe(tuning);
            if (text.Length == 0)
            {
                return;
            }
            page.Line("Changed: " + text + ".");
            FineRow(page, tuning, TuningPart.Exhaust, "loud_exhaust");
            FineRow(page, tuning, TuningPart.Windows, "dark_windows");
        }

        private void FineRow(MenuPage page, CarTuning tuning, TuningPart part, string offence)
        {
            OffenceEntry o = config.Offence(offence);
            if (o != null && o.cents > 0 && IsIllegal(part, tuning[part]))
            {
                page.Button("Not allowed: " + CarTuningRules.NameOf(part, tuning[part]).ToLowerInvariant() + ". Write a fine of " + Money.Format(o.cents), "part " + (int)part + " " + offence, true);
            }
        }

        /// <summary>The fine for something on the car itself. Once an hour for the same thing, and only from beside the car.</summary>
        /// <summary>Did somebody get this fine with this plate in the last hour?</summary>
        internal bool FinedFor(long owner, string offence, string plate)
        {
            return fines.Exists(f => f.owner == owner && f.offence == offence && f.at > Now().AddHours(-1) && f.place.EndsWith(plate, System.StringComparison.Ordinal));
        }

        internal string FineTuning(LifePlayer officer, VehicleEntry car, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length != 3 || !int.TryParse(parts[1], out int part) || part != (int)TuningPart.Exhaust && part != (int)TuningPart.Windows)
            {
                return null;
            }
            TuningPart p = (TuningPart)part;
            string offence = p == TuningPart.Exhaust ? "loud_exhaust" : "dark_windows";
            OffenceEntry entry = config.Offence(offence);
            long owner = car.saved.ownerAccountId;
            if (entry == null || entry.cents <= 0 || !IsIllegal(p, VehicleService.TuningOf(car)[p]))
            {
                return "That is allowed.";
            }
            if (owner == officer.owner)
            {
                return "You cannot fine yourself.";
            }
            UnityEngine.Vector3? at = Where(officer.client);
            UnityEngine.Vector3 there = Cars.CarAt(car);
            if (!at.HasValue || new UnityEngine.Vector2(at.Value.x - there.x, at.Value.z - there.z).magnitude > 30f)
            {
                return "Go to the car first: you have to see or hear it.";
            }
            if (FinedFor(owner, offence, car.saved.plate))
            {
                return "They got that fine for this car less than an hour ago.";
            }
            GiveFine(owner, offence, entry.cents, PlaceName(there) + ", " + car.saved.plate, NameOf(officer.owner));
            return "The fine is written: " + entry.name + ", " + Money.Format(entry.cents) + ".";
        }
    }
}
