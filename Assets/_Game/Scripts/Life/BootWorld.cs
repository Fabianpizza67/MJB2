using System;
using System.Collections.Generic;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Things in the boot of a car. How many places there are depends on the litres of the car, and crates in the boot take places too. The things belong to
    /// the car: they stay in it when it is sold, towed or stolen, and lie on the ground when the car does not exist any more. Vans and trucks carry crates
    /// in the back instead.
    /// </summary>
    public sealed class BootWorld
    {
        private sealed class Slot
        {
            public string item;
            public int amount;
            public int mark;
        }

        private readonly LifeWorld life;
        private readonly Dictionary<long, SortedDictionary<int, Slot>> boots = new Dictionary<long, SortedDictionary<int, Slot>>();

        /// <summary>May this person reach into this car now? Null = yes. Replaceable for the self-tests.</summary>
        public Func<LifePlayer, long, string> WhyShut;

        public BootWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            WhyShut = (player, car) => life.Freight.WhyBootShut(player, car);
            foreach (LifeRow r in data.Rows(RoadTables.Boot))
            {
                if (Items.Find(r.Text(2)) != null && r.Int(3) > 0)
                {
                    Of(r.Long(0))[r.Int(1)] = new Slot { item = r.Text(2), amount = r.Int(3), mark = r.Int(4) };
                }
            }
            life.AddMenu("boot", (p, a) => IdOf(a, out long car) ? WhyShut(p, car) : "That is not a car.", BootPage, BootAct);
        }

        private BootRules Rules => life.config.boot;

        private SortedDictionary<int, Slot> Of(long car)
        {
            if (!boots.TryGetValue(car, out SortedDictionary<int, Slot> slots))
            {
                boots[car] = slots = new SortedDictionary<int, Slot>();
            }
            return slots;
        }

        private static bool IdOf(string text, out long id)
        {
            return long.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out id);
        }

        // ---------------------------------------------------------------- room

        /// <summary>A car with a boot for loose things.</summary>
        public static bool HasBoot(VehicleModelConfig model)
        {
            return model != null && model.crates <= 0 && model.boot_litres > 0f;
        }

        /// <summary>Places in an empty boot.</summary>
        public int PlacesOf(VehicleModelConfig model)
        {
            return HasBoot(model) ? Mathf.Clamp(Mathf.FloorToInt(model.boot_litres / Rules.litres_per_place), 1, Rules.most_places) : 0;
        }

        public int Used(long car)
        {
            return boots.TryGetValue(car, out SortedDictionary<int, Slot> slots) ? slots.Count : 0;
        }

        /// <summary>Litres that loose things take, for how many crates still fit.</summary>
        public float LitresUsed(long car)
        {
            return Used(car) * Rules.litres_per_place;
        }

        /// <summary>Places that crates leave for loose things.</summary>
        private int PlacesNow(VehicleModelConfig model, long car)
        {
            float left = model.boot_litres - life.Freight.InVehicle(car) * life.config.freight.car_litres_per_crate;
            return Mathf.Min(PlacesOf(model), Mathf.Max(0, Mathf.FloorToInt(left / Rules.litres_per_place)));
        }

        public int CountIn(long car, string item)
        {
            int n = 0;
            if (boots.TryGetValue(car, out SortedDictionary<int, Slot> slots))
            {
                foreach (Slot s in slots.Values)
                {
                    n += s.item == item ? s.amount : 0;
                }
            }
            return n;
        }

        // ---------------------------------------------------------------- in and out

        private static void Write(LifeChange change, long car, int place, Slot s)
        {
            if (s.amount > 0)
            {
                change.Write(RoadTables.Boot, car, place, s.item, s.amount, s.mark);
            }
            else
            {
                change.Delete(RoadTables.Boot, car, place);
            }
        }

        /// <summary>From one pocket into the boot. <paramref name="item"/> and <paramref name="number"/>: what the player saw there.</summary>
        public string PutIn(LifePlayer player, VehicleModelConfig model, long car, int pocket, string item, int number)
        {
            Pack pack = life.Items.PackOf(player.owner);
            ItemDef def = Items.Find(item);
            if (def == null || pack.ItemAt(pocket) != item || pack.CountAt(pocket) != number || number <= 0)
            {
                return "That is not in your pocket any more.";
            }
            string no = life.Items.Keep(player.client, def);
            if (no != null)
            {
                return no;
            }
            int mark = pack.MarkAt(pocket);
            SortedDictionary<int, Slot> slots = Of(car);
            LifeChange change = new LifeChange();
            int left = number;
            foreach (KeyValuePair<int, Slot> s in slots)
            {
                if (s.Value.item == item && s.Value.amount < def.stack && left > 0)
                {
                    int part = Math.Min(left, def.stack - s.Value.amount);
                    s.Value.mark = Marks.Join(s.Value.amount, s.Value.mark, part, mark);
                    s.Value.amount += part;
                    left -= part;
                    Write(change, car, s.Key, s.Value);
                }
            }
            if (left > 0 && slots.Count < PlacesNow(model, car))
            {
                int free = 0;
                while (slots.ContainsKey(free))
                {
                    free++;
                }
                Slot made = new Slot { item = item, amount = left, mark = mark };
                slots[free] = made;
                left = 0;
                Write(change, car, free, made);
            }
            int moved = number - left;
            if (moved == 0)
            {
                return "The boot is full.";
            }
            pack.TakeFrom(pocket, moved, change);
            life.Items.Done(player.owner, change);
            return "In the boot: " + ItemService.Amount(item, moved) + (left > 0 ? ". The rest does not fit." : ".");
        }

        /// <summary>As much as fits in the pockets comes out of one place of the boot.</summary>
        public string TakeOut(LifePlayer player, long car, int place, string item, int number)
        {
            SortedDictionary<int, Slot> slots = Of(car);
            if (!slots.TryGetValue(place, out Slot s) || s.item != item || s.amount != number)
            {
                return "Somebody was faster. Have another look.";
            }
            ItemDef def = Items.Find(item);
            Pack pack = life.Items.PackOf(player.owner);
            int part = Math.Min(number, pack.Room(def));
            LifeChange change = new LifeChange();
            if (part <= 0 || !pack.Put(def, part, change, s.mark))
            {
                return "Your pockets are full.";
            }
            s.amount -= part;
            Write(change, car, place, s);
            if (s.amount <= 0)
            {
                slots.Remove(place);
            }
            life.Items.Done(player.owner, change);
            return "You have " + ItemService.Amount(item, part) + (part < number ? ". The rest does not fit in your pockets." : ".");
        }

        /// <summary>The car does not exist any more: its things lie where it stood.</summary>
        public void CarGone(long car, Vector3 at)
        {
            if (!boots.TryGetValue(car, out SortedDictionary<int, Slot> slots))
            {
                return;
            }
            boots.Remove(car);
            LifeChange change = new LifeChange();
            foreach (KeyValuePair<int, Slot> s in slots)
            {
                life.Items.PutDown(s.Value.item, s.Value.amount, at + new Vector3(0.5f * (s.Key % 4) - 0.75f, 0f, 0.5f * (s.Key / 4 % 4) - 0.75f), change, null, s.Value.mark);
                change.Delete(RoadTables.Boot, car, s.Key);
            }
            life.Store(change);
        }

        // ---------------------------------------------------------------- the page

        private static VehicleModelConfig ModelOf(VehicleEntry car)
        {
            return VehicleConfigStore.Current.Model(car.modelIndex);
        }

        private MenuPage BootPage(LifePlayer player, string arg)
        {
            IdOf(arg, out long id);
            VehicleEntry car = life.Cars.Cars()?.FindId(id);
            if (car == null || !HasBoot(ModelOf(car)))
            {
                return new MenuPage { title = "Boot" }.Line("There is no boot here.");
            }
            int crates = life.Freight.InVehicle(id);
            MenuPage page = new MenuPage { title = "Boot of " + ModelOf(car).FullName + ", " + car.saved.plate };
            page.text = Used(id) + " of " + PlacesNow(ModelOf(car), id) + " places are used" + (crates > 0 ? ", and there " + (crates == 1 ? "is a crate" : "are " + crates + " crates") + " in it." : ".");
            if (crates > 0)
            {
                page.Button("Take out a crate", "crate");
            }
            foreach (KeyValuePair<int, Slot> s in Of(id))
            {
                page.Item("Take: " + ItemService.Amount(s.Value.item, s.Value.amount), "out " + s.Key + " " + s.Value.item + " " + s.Value.amount, Items.Find(s.Value.item));
            }
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < pack.Size; i++)
            {
                if (pack.ItemAt(i) != null)
                {
                    page.Item("Put in: " + ItemService.Amount(pack.ItemAt(i), pack.CountAt(i)), "in " + i + " " + pack.ItemAt(i) + " " + pack.CountAt(i), Items.Find(pack.ItemAt(i)));
                }
            }
            return page;
        }

        private string BootAct(LifePlayer player, string arg, string act, string typed)
        {
            IdOf(arg, out long id);
            VehicleEntry car = life.Cars.Cars()?.FindId(id);
            if (car == null || !HasBoot(ModelOf(car)))
            {
                return "There is no boot here.";
            }
            if (act == "crate")
            {
                string said = life.Freight.CrateFromBoot(player, car, out string page);
                life.GoTo(page ?? string.Empty);
                return said;
            }
            string[] parts = act.Split(' ');
            if (parts.Length != 4 || !IdOf(parts[1], out long place) || !IdOf(parts[3], out long number) || place > 1000 || number > 100000)
            {
                return null;
            }
            return parts[0] == "in" ? PutIn(player, ModelOf(car), id, (int)place, parts[2], (int)number) : parts[0] == "out" ? TakeOut(player, id, (int)place, parts[2], (int)number) : null;
        }
    }
}
