using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What a garage does to a car: one broken thing at a time, another colour, and tuning. Who may do it and what it costs is not decided here.</summary>
    public sealed partial class VehicleService
    {
        private const string TuneCarUse = "tunecar <plate> <part> <step>, tunecar <plate> standard, or tunecar <plate> to see it";

        /// <summary>What was changed about a car; anything it cannot have is standard.</summary>
        public static CarTuning TuningOf(VehicleEntry entry)
        {
            return CarTuningRules.Clean(VehicleConfigStore.Current.Model(entry.modelIndex), CarTuning.FromText(entry.saved.tuning));
        }

        /// <summary>The numbers this car drives with at the middle handling level (for what a garage tells about it).</summary>
        public static VehicleTuning NumbersOf(VehicleEntry entry, CarTuning tuning)
        {
            return VehicleConfigStore.Tuning(entry.modelIndex, 3, tuning);
        }

        /// <summary>Puts one part on. False when this car cannot have it.</summary>
        public bool SetTuning(VehicleEntry entry, TuningPart part, int value)
        {
            if (!CarTuningRules.IsAllowed(VehicleConfigStore.Current.Model(entry.modelIndex), part, value))
            {
                return false;
            }
            CarTuning tuning = TuningOf(entry);
            tuning[part] = (byte)value;
            StoreTuning(entry, tuning);
            return true;
        }

        private void StoreTuning(VehicleEntry entry, CarTuning tuning)
        {
            entry.saved.tuning = tuning.ToText();
            entry.net?.ServerSetTuning(tuning);
            // Another inside can have other materials.
            CarInterior inside = InteriorOf(entry);
            entry.net?.ServerSetInterior(inside);
            Save(entry);
        }

        public bool SetPaint(VehicleEntry entry, int paint)
        {
            if (paint < 0 || paint >= VehiclePaints.Count)
            {
                return false;
            }
            entry.saved.paint = paint;
            entry.net?.ServerSetPaint(paint);
            Save(entry);
            return true;
        }

        /// <summary>"Spoiler: Big wing, Engine: Stage 2", or an empty text for a car as it left the factory.</summary>
        public static string Describe(CarTuning tuning)
        {
            StringBuilder text = new StringBuilder();
            for (int i = 0; i < CarTuning.Parts; i++)
            {
                TuningPart part = (TuningPart)i;
                if (tuning[part] != 0)
                {
                    text.Append(text.Length > 0 ? ", " : string.Empty).Append(CarTuningRules.NameOf(part, tuning[part]).ToLowerInvariant());
                }
            }
            return text.ToString();
        }

        private string AdminTune(VehicleEntry entry, List<string> args, out bool changed)
        {
            changed = false;
            if (args.Count == 1)
            {
                string now = Describe(TuningOf(entry));
                return entry.saved.plate + ": " + (now.Length > 0 ? now : "nothing was changed") + ".";
            }
            if (args[1].ToLowerInvariant() == "standard")
            {
                StoreTuning(entry, default);
                changed = true;
                return entry.saved.plate + " is as it left the factory again.";
            }
            int part = CarTuningRules.ParsePart(args[1]);
            if (part < 0)
            {
                return "Parts: " + string.Join(", ", CarTuningRules.PartIds) + ".";
            }
            if (args.Count < 3 || !int.TryParse(args[2], out int value) || !SetTuning(entry, (TuningPart)part, value))
            {
                VehicleModelConfig model = VehicleConfigStore.Current.Model(entry.modelIndex);
                StringBuilder text = new StringBuilder("This car can have: ");
                for (int i = 0; i < CarTuningRules.Choices(model, (TuningPart)part); i++)
                {
                    if (CarTuningRules.IsAllowed(model, (TuningPart)part, i))
                    {
                        text.Append(i > 0 ? ", " : string.Empty).Append(i).Append(' ').Append(CarTuningRules.NameOf((TuningPart)part, i));
                    }
                }
                return text.Append('.').ToString();
            }
            changed = true;
            return entry.saved.plate + ": " + CarTuningRules.PartNames[part].ToLowerInvariant() + " is now " + CarTuningRules.NameOf((TuningPart)part, value).ToLowerInvariant() + ".";
        }

        // ---------------------------------------------------------------- one repair at a time

        /// <summary>One broken thing: a health group ("h5"), all glass ("glass") or a part that fell off ("p3").</summary>
        public struct Broken
        {
            public string kind;
            public string name;

            /// <summary>What the damage itself costs, as the garage of the town reckons.</summary>
            public long cents;
        }

        public const string GlassRepair = "glass";

        /// <summary>Everything that is broken on a car, one line for every job. Nothing is ever beyond repair.</summary>
        public static void BrokenOf(VehicleEntry entry, List<Broken> all)
        {
            all.Clear();
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            byte[] health = entry.saved.damage;
            int glass = 0;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                int missing = 100 - health[i];
                bool engine = i == VehicleParts.Engine && entry.saved.engineBroken;
                if (i == VehicleParts.Windows || i >= VehicleParts.FirstWindow)
                {
                    glass += missing;
                }
                else if (missing > 0 || engine)
                {
                    all.Add(new Broken { kind = "h" + i, name = engine ? "broken engine" : VehicleParts.Names[i], cents = (long)missing * prices.repair_cents_per_point + (engine ? prices.engine_repair_cents : 0) });
                }
            }
            if (glass > 0)
            {
                all.Add(new Broken { kind = GlassRepair, name = "windows", cents = (long)glass * prices.repair_cents_per_point });
            }
            LoosePartsConfig loose = VehicleConfigStore.Current.loose_parts;
            for (int part = 0; part < VehicleLooseParts.Count; part++)
            {
                if (VehicleLooseParts.Has(entry.saved.missingParts, part))
                {
                    LoosePartRule rule = loose.Rule(part);
                    all.Add(new Broken { kind = "p" + part, name = "missing " + VehicleLooseParts.Names[part], cents = rule != null ? rule.repair_cents : 0 });
                }
            }
        }

        /// <summary>Why this one cannot be done yet, or null. A mirror hangs on its door.</summary>
        public static string WhyNotYet(VehicleEntry entry, string kind)
        {
            ushort missing = entry.saved.missingParts;
            bool waits = kind == "p" + VehicleLooseParts.MirrorLeft && VehicleLooseParts.Has(missing, VehicleLooseParts.DoorFrontLeft)
                || kind == "p" + VehicleLooseParts.MirrorRight && VehicleLooseParts.Has(missing, VehicleLooseParts.DoorFrontRight);
            return waits ? "Put the door on first: the mirror hangs on it." : null;
        }

        /// <summary>One thing is repaired. <paramref name="health"/>: how well it was done, 100 is as new. A part never gets worse by it.</summary>
        public void RepairOne(VehicleEntry entry, string kind, int health)
        {
            health = Mathf.Clamp(health, 1, 100);
            byte[] parts = entry.saved.damage;
            if (kind == GlassRepair)
            {
                for (int i = VehicleParts.Windows; i < VehicleParts.Count; i++)
                {
                    // Glass is whole or it is not.
                    parts[i] = 100;
                }
            }
            else if (kind == FrontTyres)
            {
                entry.saved.tyreFront = TyreRules.New;
            }
            else if (kind == RearTyres)
            {
                entry.saved.tyreRear = TyreRules.New;
            }
            else if (kind.Length > 1 && int.TryParse(kind.Substring(1), out int number))
            {
                if (kind[0] == 'p' && number < VehicleLooseParts.Count)
                {
                    SetMissing(entry, (ushort)(entry.saved.missingParts & ~(1 << number)));
                }
                else if (kind[0] == 'h' && number < VehicleParts.Windows)
                {
                    parts[number] = (byte)Mathf.Max(parts[number], health);
                    entry.saved.engineBroken &= number != VehicleParts.Engine;
                }
            }
            AfterRepair(entry);
            Save(entry);
        }

        /// <summary>Everything is as new, for a price that was paid somewhere else.</summary>
        public void RepairAll(VehicleEntry entry)
        {
            entry.saved.damage = VehicleParts.Full();
            entry.saved.engineBroken = false;
            NewTyres(entry);
            SetMissing(entry, 0);
            AfterRepair(entry);
            Save(entry);
        }

        /// <summary>Where on the car (its own space) something of this kind is, to stand beside.</summary>
        public static Vector3 PlaceOn(VehicleEntry entry, string kind)
        {
            VehicleModelConfig m = VehicleConfigStore.Current.Model(entry.modelIndex);
            float x = m.width * 0.5f;
            float z = m.length * 0.5f;
            float axle = m.wheelbase * 0.5f;
            switch (kind)
            {
                case "h1":
                case "h0":
                case "h9":
                case "p0":
                case "p2":
                case "t1":
                case "t3": return new Vector3(0f, 0f, z);
                case "h2":
                case "p1":
                case "p3":
                case "t0":
                case "t4": return new Vector3(0f, 0f, -z);
                case "h3":
                case "p4":
                case "p8": return new Vector3(-x, 0f, 0.3f);
                case "p6": return new Vector3(-x, 0f, -0.8f);
                case "h4":
                case "p5":
                case "p9": return new Vector3(x, 0f, 0.3f);
                case "p7": return new Vector3(x, 0f, -0.8f);
                case FrontTyres:
                case "h5": return new Vector3(-x, 0f, axle);
                case "h6": return new Vector3(x, 0f, axle);
                case RearTyres:
                case "h7": return new Vector3(-x, 0f, -axle);
                case "h8": return new Vector3(x, 0f, -axle);
                default: return new Vector3(-x, 0f, 0f);
            }
        }

        /// <summary>Words for <see cref="PlaceOn"/>.</summary>
        public static string SideOf(Vector3 place)
        {
            if (Mathf.Abs(place.x) < 0.01f)
            {
                return place.z > 0f ? "in front of the car" : "behind the car";
            }
            return (place.x < 0f ? "on the left side" : "on the right side") + (place.z > 0.9f ? ", by the front wheel" : place.z < -0.9f ? ", by the rear wheel" : string.Empty);
        }
    }
}
