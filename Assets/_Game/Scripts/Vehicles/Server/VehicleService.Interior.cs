using System.Collections.Generic;
using System.Text;

namespace CityGame.Vehicles
{
    /// <summary>The materials inside a car: the owner changes them on the car's screen, an admin with setinterior. Stored with the car.</summary>
    public sealed partial class VehicleService
    {
        private const string SetInteriorUse = "setinterior <plate> <part> <value>, or setinterior <plate> standard, or setinterior <plate> to see it";

        public static CabinLevel LevelOf(VehicleEntry entry)
        {
            return CarTuningRules.InteriorLevel(VehicleConfigStore.Current.Model(entry.modelIndex), TuningOf(entry));
        }

        /// <summary>What is inside this car now; anything it may not have is replaced by the standard.</summary>
        public static CarInterior InteriorOf(VehicleEntry entry)
        {
            return CarInteriorRules.Clean(LevelOf(entry), CarInterior.FromText(entry.saved.interior));
        }

        /// <summary>The owner changes one thing. Null when it worked, otherwise why not.</summary>
        public string TrySetInterior(VehicleNet net, ulong clientId, InteriorPart part, int value)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return "Not now.";
            }
            if (entry.saved.ownerAccountId == 0 || entry.saved.ownerAccountId != OwnerIdOf(clientId))
            {
                return "Only the owner can change the interior.";
            }
            if (net.Seats.SeatOf(clientId) < 0)
            {
                return "Sit in the car to change its interior.";
            }
            return SetInterior(entry, part, value) ? null : "This car cannot have that.";
        }

        public bool SetInterior(VehicleEntry entry, InteriorPart part, int value)
        {
            if (!CarInteriorRules.IsAllowed(LevelOf(entry), part, value))
            {
                return false;
            }
            StoreInterior(entry, CarInteriorRules.With(InteriorOf(entry), part, (byte)value));
            return true;
        }

        private void StoreInterior(VehicleEntry entry, CarInterior interior)
        {
            entry.saved.interior = interior.ToText();
            entry.net?.ServerSetInterior(interior);
            Save(entry);
        }

        private string AdminInterior(VehicleEntry entry, List<string> args, out bool changed)
        {
            changed = false;
            if (args.Count == 1)
            {
                return entry.saved.plate + ": " + Describe(InteriorOf(entry));
            }
            if (args[1].ToLowerInvariant() == "standard")
            {
                StoreInterior(entry, CarInteriorRules.Standard(LevelOf(entry)));
                changed = true;
                return entry.saved.plate + " has its standard interior again.";
            }
            int part = CarInteriorRules.ParsePart(args[1]);
            if (part < 0)
            {
                return "Parts: " + string.Join(", ", CarInteriorRules.PartIds) + ".";
            }
            InteriorPart chosen = (InteriorPart)part;
            int choices = CarInteriorRules.Choices(LevelOf(entry), chosen);
            int value = args.Count > 2 ? CarInteriorRules.ParseValue(chosen, args[2]) : -1;
            if (!SetInterior(entry, chosen, value))
            {
                StringBuilder text = new StringBuilder("This car can have: ");
                for (int i = 0; i < choices; i++)
                {
                    text.Append(i > 0 ? ", " : string.Empty).Append(i).Append(' ').Append(CarInteriorRules.ValueName(chosen, i));
                }
                return text.Append('.').ToString();
            }
            changed = true;
            return entry.saved.plate + ": " + CarInteriorRules.PartNames[part] + " is now " + CarInteriorRules.ValueName(chosen, value) + ".";
        }

        private static string Describe(CarInterior interior)
        {
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < CarInteriorRules.Parts; i++)
            {
                InteriorPart part = (InteriorPart)i;
                text.Append(i > 0 ? ", " : string.Empty).Append(CarInteriorRules.PartNames[i]).Append(' ').Append(CarInteriorRules.ValueName(part, CarInteriorRules.Get(interior, part)));
            }
            return text.ToString();
        }
    }
}
