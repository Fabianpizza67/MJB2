using System.Text;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Parts that come off in a crash. The server decides with the rules in vehicles.config.json (loose_parts); which parts are gone is
    /// part of the car, goes to everybody and is stored. It only changes how the car looks and what the garage asks.
    /// </summary>
    public sealed partial class VehicleService
    {
        /// <summary>After a hit took health: the parts on that side whose zone is now below their limit fall off.</summary>
        private void LoseParts(VehicleEntry entry, float kmh, bool front, bool rear, bool left, bool right)
        {
            LoosePartsConfig config = VehicleConfigStore.Current.loose_parts;
            if (!config.enabled)
            {
                return;
            }
            int lost = entry.saved.missingParts;
            for (int part = 0; part < VehicleLooseParts.Count; part++)
            {
                int zone = VehicleLooseParts.ZoneOf(part);
                bool hit = zone == VehicleParts.Front ? front : zone == VehicleParts.Rear ? rear : zone == VehicleParts.Left ? left : right;
                LoosePartRule rule = hit ? config.Rule(part) : null;
                if (rule != null && kmh >= rule.min_hit_kmh && entry.saved.damage[zone] < rule.health_below)
                {
                    lost |= 1 << part;
                }
            }
            if (SetMissing(entry, (ushort)lost))
            {
                Save(entry);
            }
        }

        /// <summary>Changes which parts are gone, for everybody. Parts the model does not have are left out. True when something changed.</summary>
        public bool SetMissing(VehicleEntry entry, ushort missing)
        {
            if (VehicleConfigStore.Current.Model(entry.modelIndex).OpenSeat)
            {
                // An open body in one piece: nothing falls off.
                return false;
            }
            int seats = VehicleConfigStore.Current.Model(entry.modelIndex).seats;
            missing = VehicleLooseParts.WithAttached(missing, seats);
            if (VehicleConfigStore.Current.Model(entry.modelIndex).IsSemi)
            {
                // Behind the cab there is only the frame.
                missing = (ushort)(missing & ~(1 << VehicleLooseParts.Boot));
            }
            if (missing == entry.saved.missingParts)
            {
                return false;
            }
            entry.saved.missingParts = missing;
            entry.dirty = true;
            entry.net?.ServerSetMissingParts(missing);
            return true;
        }

        /// <summary>What the garage asks for putting the missing parts back.</summary>
        public static long PartsCost(ushort missing)
        {
            LoosePartsConfig config = VehicleConfigStore.Current.loose_parts;
            long cents = 0;
            for (int part = 0; part < VehicleLooseParts.Count; part++)
            {
                if (VehicleLooseParts.Has(missing, part))
                {
                    LoosePartRule rule = config.Rule(part);
                    cents += rule != null ? rule.repair_cents : 0;
                }
            }
            return cents;
        }

        /// <summary>"front bumper, left mirror", or an empty text.</summary>
        public static string PartNames(ushort missing)
        {
            StringBuilder text = new StringBuilder();
            for (int part = 0; part < VehicleLooseParts.Count; part++)
            {
                if (VehicleLooseParts.Has(missing, part))
                {
                    text.Append(text.Length > 0 ? ", " : string.Empty).Append(VehicleLooseParts.Names[part]);
                }
            }
            return text.ToString();
        }

        private string AdminDetach(VehicleEntry entry, string name, out bool changed)
        {
            changed = false;
            int part = VehicleLooseParts.Find(name);
            if (part < 0)
            {
                return "Unknown part. Parts: " + string.Join(", ", VehicleLooseParts.Ids) + ".";
            }
            int seats = VehicleConfigStore.Current.Model(entry.modelIndex).seats;
            if (!VehicleLooseParts.Has(VehicleLooseParts.Existing(seats), part))
            {
                return entry.saved.plate + " has no " + VehicleLooseParts.Names[part] + ".";
            }
            if (!SetMissing(entry, (ushort)(entry.saved.missingParts | 1 << part)))
            {
                return "The " + VehicleLooseParts.Names[part] + " of " + entry.saved.plate + " is already off.";
            }
            Save(entry);
            changed = true;
            return "The " + VehicleLooseParts.Names[part] + " of " + entry.saved.plate + " came off.";
        }

        private string AdminRestoreParts(VehicleEntry entry, out bool changed)
        {
            changed = SetMissing(entry, 0);
            if (!changed)
            {
                return entry.saved.plate + " misses no parts.";
            }
            Save(entry);
            return "All parts of " + entry.saved.plate + " are back on.";
        }
    }
}
