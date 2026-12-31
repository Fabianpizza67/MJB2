using System;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>Getting a load into a trailer and out of it: pallets by hand, machines with the forklift, containers with the crane, liquids through a hose.</summary>
    public sealed partial class HaulWorld
    {
        private const float HandReach = 3.6f;
        private const float LiftReach = 3.4f;
        private const float LiftSeconds = 3f;
        private const float HoseSlack = 2f;

        private static float Flat(Vector3 a, Vector3 b)
        {
            return new Vector2(a.x - b.x, a.z - b.z).magnitude;
        }

        /// <summary>A place seen from the trailer: x metres to its right, z metres in front of its middle.</summary>
        private Vector3 From(VehicleEntry car, float x, float z)
        {
            Vector3 at = life.Cars.CarAt(car);
            return at + Quaternion.Euler(0f, YawOf(car), 0f) * new Vector3(x, 0f, z);
        }

        private Vector3 DoorsOf(VehicleEntry trailer)
        {
            return From(trailer, 0f, -ModelOf(trailer).length * 0.5f - 0.9f);
        }

        /// <summary>Where the harbour puts the load: on the ground behind the trailer.</summary>
        public Vector3 LoadAt(VehicleEntry trailer)
        {
            return From(trailer, 0f, -ModelOf(trailer).length * 0.5f - 4.4f);
        }

        private Vector3 SideOf(VehicleEntry trailer)
        {
            return From(trailer, ModelOf(trailer).width * 0.5f + 0.9f, -1.5f);
        }

        /// <summary>Between the legs of the crane.</summary>
        public static bool UnderCrane(Vector3 at)
        {
            return Mathf.Abs(at.x - TruckYard.UnderCrane.x) <= 12f && Mathf.Abs(at.z - TruckYard.UnderCrane.z) <= 4f;
        }

        private bool Still(VehicleEntry car)
        {
            VehicleEntry partner = PartnerOf(car);
            return KmhOf(car) <= StillKmh && (partner == null || KmhOf(partner) <= StillKmh);
        }

        private bool AtPlace(HaulJob j, VehicleEntry trailer)
        {
            return Flat(life.Cars.CarAt(trailer), j.place.at) <= HaulPlaces.Reach;
        }

        private bool Liftable(HaulJob j)
        {
            int model = VehicleConfigStore.Current.ModelIndex(LifterModel);
            return j.cargo.look == 4 && model >= 0 && j.unitKg <= VehicleConfigStore.Current.Model(model).load_kg * 1.01f;
        }

        // ---------------------------------------------------------------- the lines in the corner

        /// <summary>What to do next, with the place of the marker and what E does there (empty: nothing).</summary>
        public string TextOf(HaulJob j, VehicleEntry trailer, LifePlayer player, out Vector3 place, out string prompt)
        {
            prompt = string.Empty;
            Vector3 at = life.Cars.CarAt(trailer);
            place = at;
            string plate = trailer.saved.plate;
            string left = j.secondsLeft >= 0f ? Mathf.CeilToInt(j.secondsLeft / 60f) + " min left" : Mathf.CeilToInt(-j.secondsLeft / 60f) + " min too late";
            string head = "Freight: " + j.What + " to " + j.place.name + ", " + left + (j.quality < Rules.whole_from_percent ? ", " + Mathf.FloorToInt(j.quality) + "% good" : string.Empty) + "\n";
            if (j.Stolen)
            {
                return head + "Somebody took trailer " + plate + "! Call the police, or have it brought back at the harbour office.";
            }
            bool coupled = PartnerOf(trailer) != null;
            if (!j.Unloading)
            {
                if (!InYard(at))
                {
                    place = TruckYard.Middle;
                    return head + "Bring trailer " + plate + " to the truck yard at the harbour.";
                }
                return head + LoadText(j, trailer, ref place, ref prompt);
            }
            string warm = Warms(j, trailer) ? "It is getting warm! " + (DoorsOpen(trailer) ? "Close the back doors. " : "Switch the cooling on (E at the trailer). ") : string.Empty;
            if (!AtPlace(j, trailer))
            {
                place = coupled ? j.place.at : at;
                return head + warm + (coupled ? "Drive to " + j.place.name + "." : "Couple trailer " + plate + " to a truck.");
            }
            return head + warm + UnloadText(j, trailer, ref place, ref prompt);
        }

        private string LoadText(HaulJob j, VehicleEntry trailer, ref Vector3 place, ref string prompt)
        {
            if (j.Liquid)
            {
                place = SideOf(trailer);
                prompt = j.hose ? "E: Take the hose off" : "E: Connect the hose";
                return j.hose ? "Filling: " + j.loaded + "%. Do not drive off." : "Connect the hose at the side of " + trailer.saved.plate + ".";
            }
            if (j.Big)
            {
                if (UnderCrane(life.Cars.CarAt(trailer)))
                {
                    place = SideOf(trailer);
                    prompt = "E: Signal the crane";
                    return "Signal the crane from beside the trailer.";
                }
                if (!Liftable(j))
                {
                    place = TruckYard.UnderCrane;
                    return "Bring trailer " + trailer.saved.plate + " under the crane on the quay.";
                }
                place = j.lifter != 0 ? SideOf(trailer) : LoadAt(trailer);
                return j.lifter != 0 ? "Put it on the trailer: drive the forklift against its side and stand still."
                    : "Fetch it with the yellow forklift: stop at the marker behind " + trailer.saved.plate + ". Or drive the trailer under the crane.";
            }
            place = j.carrying ? DoorsOf(trailer) : LoadAt(trailer);
            prompt = j.carrying ? "E: Put the pallet in the trailer" : "E: Take a pallet";
            return j.loaded + " of " + j.units + " pallets are in trailer " + trailer.saved.plate + ".";
        }

        private string UnloadText(HaulJob j, VehicleEntry trailer, ref Vector3 place, ref string prompt)
        {
            if (j.Liquid)
            {
                place = SideOf(trailer);
                prompt = j.hose ? "E: Take the hose off" : "E: Connect the hose";
                return j.hose ? "The tank is running empty: " + (100 - j.delivered) + "% left." : "Connect the hose at the side of the trailer.";
            }
            if (j.Big)
            {
                place = life.Cars.CarAt(trailer);
                return j.busy > 0f ? "They are taking it off. Stand still." : "Stop here. They take it off the trailer.";
            }
            place = j.carrying ? j.place.at : DoorsOf(trailer);
            prompt = j.carrying ? "E: Put the pallet down" : "E: Take a pallet out";
            return j.delivered + " of " + j.units + " pallets delivered.";
        }

        // ---------------------------------------------------------------- E

        /// <summary>E at the marker, or at the back of the trailer.</summary>
        public string UseSpot(LifePlayer player)
        {
            HaulJob j = JobOf(player.owner);
            VehicleEntry trailer = j != null ? Vehicle(j.trailer) : null;
            Vector3? here = life.Where(player.client);
            if (trailer == null || !here.HasValue || j.Stolen)
            {
                life.Notify(player.owner, LifeView.Task);
                return null;
            }
            string no = life.Blocked(player.client);
            if (no != null || Seated(player.client))
            {
                return no ?? "Get out first.";
            }
            TextOf(j, trailer, player, out Vector3 place, out string prompt);
            if (prompt.Length == 0)
            {
                life.Notify(player.owner, LifeView.Task);
                return null;
            }
            if (Flat(here.Value, place) > HandReach)
            {
                return "Walk to the marker first.";
            }
            if (!Still(trailer))
            {
                return "Wait until the trailer stands still.";
            }
            string answer = j.Liquid ? HoseUse(j, trailer) : j.Big ? CraneUse(j) : PalletUse(j, trailer, player);
            life.Notify(player.owner, LifeView.Task);
            ShowLoad(trailer);
            return answer;
        }

        private string PalletUse(HaulJob j, VehicleEntry trailer, LifePlayer player)
        {
            if (!j.carrying && (player.crate || player.parcel))
            {
                return "Your hands are full.";
            }
            bool atTrailer = j.carrying != j.Unloading;
            if (atTrailer && !DoorsOpen(trailer))
            {
                // Nobody with a pallet in their hands wants to look for a handle.
                string shut = OpenDoors(trailer, player.client);
                if (shut != null)
                {
                    return shut;
                }
            }
            if (!j.carrying)
            {
                Hold(j, player, true);
                return null;
            }
            if (j.Unloading)
            {
                j.delivered++;
            }
            else
            {
                j.loaded++;
            }
            Hold(j, player, false);
            if (j.delivered >= j.units)
            {
                return Deliver(j);
            }
            Save(j);
            return !j.Full || j.delivered > 0 ? null : "That was the last one. " + (j.cargo.look == 2 && !j.cooling ? "Switch on the cooling (E at the trailer), close the doors and drive carefully." : "Close the doors, and drive carefully.");
        }

        private void Hold(HaulJob j, LifePlayer player, bool on)
        {
            j.carrying = on;
            player.pallet = on;
            life.ShowStatus(player);
        }

        /// <summary>A pallet is put back when somebody sits down in a car, falls, or walks off with it.</summary>
        private void Hands(HaulJob j, LifePlayer player)
        {
            if (!j.carrying || player == null)
            {
                return;
            }
            VehicleEntry trailer = Vehicle(j.trailer);
            Vector3? here = life.Where(player.client);
            if (life.Blocked(player.client) != null || Seated(player.client) || !here.HasValue || Flat(here.Value, life.Cars.CarAt(trailer)) > HaulPlaces.Reach + 18f)
            {
                Hold(j, player, false);
                life.Tell(player.client, "You let go of the pallet. It is back where you took it.");
            }
        }

        // ---------------------------------------------------------------- the hose

        private string HoseUse(HaulJob j, VehicleEntry trailer)
        {
            j.hose = !j.hose;
            j.hoseAt = life.Cars.CarAt(trailer);
            if (!j.hose)
            {
                Save(j);
            }
            return j.hose ? "Connected. It runs by itself; take the hose off before you drive." : "The hose is off.";
        }

        private void Hose(HaulJob j, VehicleEntry trailer)
        {
            if (!j.hose)
            {
                return;
            }
            Vector3 at = life.Cars.CarAt(trailer);
            if (Flat(at, j.hoseAt) > HoseSlack)
            {
                j.hose = false;
                j.Spoil(Rules.crane_bump_percent);
                Save(j);
                life.TellOwner(j.owner, "You drove off with the hose on. It tore, and a part of the load is on the street.");
                return;
            }
            int parts = Mathf.Max(1, Mathf.RoundToInt(Rules.hose_kg_per_second / j.unitKg));
            if (!j.Unloading)
            {
                j.loaded = Mathf.Min(j.units, j.loaded + parts);
                if (j.Full)
                {
                    j.hose = false;
                    Save(j);
                    life.TellOwner(j.owner, "The tank is full and the hose is off. Drive carefully: a full tank pushes in the bends.");
                }
                return;
            }
            j.delivered = Mathf.Min(j.units, j.delivered + parts);
            if (j.delivered >= j.units)
            {
                j.hose = false;
                life.TellOwner(j.owner, Deliver(j));
            }
        }

        // ---------------------------------------------------------------- the forklift and the crane

        private void Lifter(HaulJob j, VehicleEntry trailer)
        {
            if (j.Unloading || !Liftable(j) || !InYard(life.Cars.CarAt(trailer)))
            {
                j.lifter = j.Unloading ? 0 : j.lifter;
                return;
            }
            VehicleEntry car = j.lifter != 0 ? Vehicle(j.lifter) : LifterOf(j.owner);
            if (car == null)
            {
                j.lifter = 0;
                return;
            }
            float health = HealthOf(car);
            if (j.lifter != 0 && health < j.lifterHealth)
            {
                j.Spoil((j.lifterHealth - health) * j.cargo.fragile);
            }
            j.lifterHealth = health;
            Vector3 at = life.Cars.CarAt(car);
            bool right = KmhOf(car) <= StillKmh && (j.lifter == 0 ? Flat(at, LoadAt(trailer)) <= LiftReach : BesideBed(at, trailer));
            j.busy = right ? j.busy + 1f : 0f;
            if (j.busy < LiftSeconds)
            {
                return;
            }
            j.busy = 0f;
            if (j.lifter == 0)
            {
                j.lifter = car.saved.id;
                life.TellOwner(j.owner, "It is on the forks. Drive slowly to the side of the trailer.");
            }
            else
            {
                j.lifter = 0;
                j.loaded = j.units;
                Save(j);
                ShowLoad(trailer);
                life.TellOwner(j.owner, "It stands on the trailer and is tied down. Bring the forklift out of the way.");
            }
            ShowLoad(car);
        }

        /// <summary>The forklift this person drives, when nobody else has a load on it.</summary>
        private VehicleEntry LifterOf(long owner)
        {
            ulong client = life.ClientOf(owner);
            foreach (HaulRent r in rents.Values)
            {
                VehicleEntry car = r.owner == 0 ? Vehicle(r.vehicle) : null;
                if (car != null && DriverOf(car) == client && !jobs.Exists(o => o.lifter == r.vehicle))
                {
                    return car;
                }
            }
            return null;
        }

        private bool BesideBed(Vector3 at, VehicleEntry trailer)
        {
            VehicleModelConfig m = ModelOf(trailer);
            Vector3 local = Quaternion.Euler(0f, -YawOf(trailer), 0f) * (at - life.Cars.CarAt(trailer));
            float side = Mathf.Abs(local.x) - m.width * 0.5f;
            return Mathf.Abs(local.z) < m.length * 0.5f - 1f && side > 0f && side < LiftReach;
        }

        private string CraneUse(HaulJob j)
        {
            if (j.lifter != 0)
            {
                return "It is on the forklift now.";
            }
            j.crane = j.crane ?? new SkillGame(life.random, 2, 3.2f, 0.12f, 0.3f, 1f);
            life.GoTo("crane");
            return null;
        }

        private string AtCrane(LifePlayer player, string arg)
        {
            HaulJob j = JobOf(player.owner);
            VehicleEntry trailer = j != null ? Vehicle(j.trailer) : null;
            Vector3? here = life.Where(player.client);
            if (trailer == null || j.crane == null || j.Unloading || !UnderCrane(life.Cars.CarAt(trailer)) || !Still(trailer))
            {
                return "The trailer has to stand still under the crane.";
            }
            return !here.HasValue || Flat(here.Value, SideOf(trailer)) > HandReach + 2f ? "Stand beside the trailer." : life.Blocked(player.client);
        }

        private MenuPage CranePage(LifePlayer player, string arg)
        {
            HaulJob j = JobOf(player.owner);
            MenuPage page = new MenuPage
            {
                title = "Harbour crane", text = (j.crane.Round == 0 ? "Over the load: tell the crane when to stop." : "Over the trailer: tell the crane when to let it down.") + " A bad moment costs quality."
            };
            j.crane.Show(page, j.crane.Round == 0 ? "Start the crane" : "Swing to the trailer", "Stop!");
            return page;
        }

        private string CraneAct(LifePlayer player, string arg, string act, string typed)
        {
            HaulJob j = JobOf(player.owner);
            if (act == "bar")
            {
                j.crane.Start(life.Clock());
                return null;
            }
            string word = j.crane.Stop(SkillGame.BarOf(act), life.Clock());
            if (word == null || !j.crane.Done)
            {
                return word;
            }
            float lost = (1f - j.crane.Skill) * Rules.crane_bump_percent * 2f;
            j.Spoil(lost);
            j.crane = null;
            j.loaded = j.units;
            Save(j);
            VehicleEntry trailer = Vehicle(j.trailer);
            ShowLoad(trailer);
            life.Notify(player.owner, LifeView.Task);
            life.GoTo(string.Empty);
            return word + (lost > 0.5f ? " It came down hard: " + Mathf.FloorToInt(j.quality) + "% is still good." : " It stands on the trailer and is tied down.");
        }

        /// <summary>Containers and machines are taken off by whoever gets them: the driver only has to stand still.</summary>
        private void Receiver(HaulJob j, VehicleEntry trailer)
        {
            if (!j.Big || !j.Unloading || !AtPlace(j, trailer))
            {
                return;
            }
            j.busy = Still(trailer) ? j.busy + 1f : 0f;
            if (j.busy >= Rules.unload_seconds)
            {
                j.delivered = j.units;
                life.TellOwner(j.owner, Deliver(j));
            }
        }

        // ---------------------------------------------------------------- damage and food

        /// <summary>A hit of the trailer, or of the truck in front of it, breaks a part of the load.</summary>
        private void Damage(HaulJob j, VehicleEntry trailer)
        {
            VehicleEntry truck = PartnerOf(trailer);
            float now = HealthOf(trailer);
            float front = truck != null ? HealthOf(truck) : 0f;
            long with = truck != null ? truck.saved.id : 0;
            float lost = j.health >= 0f ? Mathf.Max(0f, j.health - now) : 0f;
            lost += with != 0 && with == j.truckBefore ? Mathf.Max(0f, j.truckHealth - front) * 0.5f : 0f;
            j.health = now;
            j.truckBefore = with;
            j.truckHealth = front;
            if (lost <= 0f || j.InTrailer <= 0)
            {
                return;
            }
            float before = j.quality;
            j.Spoil(lost * j.cargo.fragile);
            if (Mathf.FloorToInt(before / 10f) != Mathf.FloorToInt(j.quality / 10f))
            {
                Save(j);
                life.TellOwner(j.owner, "That broke something in the trailer: " + Mathf.FloorToInt(j.quality) + "% of the load is still good.");
            }
        }

        private bool Cold(VehicleEntry trailer)
        {
            HaulJob j = JobWith(trailer.saved.id);
            return j != null && Cold(trailer, j);
        }

        private bool Cold(VehicleEntry trailer, HaulJob j)
        {
            return j.cooling && trailer.saved.fuel > 0.05f && !DoorsOpen(trailer);
        }

        private void Food(HaulJob j, VehicleEntry trailer)
        {
            if (j.cooling && trailer.saved.fuel > 0f)
            {
                trailer.saved.fuel = Mathf.Max(0f, trailer.saved.fuel - Rules.cooling_litres_per_hour / 3600f);
                if (trailer.saved.fuel <= 0f)
                {
                    life.TellOwner(j.owner, "The cooling of the trailer stopped: its tank is empty. Fill it at a petrol pump.");
                }
            }
            // On the yard, with the doors open to load, nothing goes bad.
            if (j.cargo.look != 2 || j.InTrailer <= 0 || Cold(trailer, j) || !j.Unloading)
            {
                j.warm = Mathf.Max(0f, j.warm - 1f);
                return;
            }
            j.warm += 1f;
            if (Mathf.Approximately(j.warm, 10f) || Mathf.Approximately(j.warm, Rules.warm_free_minutes * 60f))
            {
                life.TellOwner(j.owner, j.warm < 11f ? "The food in the trailer is not cooled now." : "The food in the trailer is going bad!");
            }
            // Once it stands at the customer the last pallets are not a race against the clock.
            if (j.warm > Rules.warm_free_minutes * 60f && !AtPlace(j, trailer))
            {
                j.Spoil(Rules.spoil_percent_per_minute / 60f);
            }
        }

        // ---------------------------------------------------------------- E at the trailer: what is in it, and the cooling

        private void AddTrailerMenus()
        {
            life.AddMenu("crane", AtCrane, CranePage, CraneAct);
            life.AddMenu("trailer", AtTrailer, TrailerPage, TrailerAct);
        }

        /// <summary>"12" is the number of a vehicle, "n12" its number on the network: the only one that a player's computer knows.</summary>
        private VehicleEntry TrailerOf(string arg)
        {
            bool network = arg.StartsWith("n", StringComparison.Ordinal);
            return !ulong.TryParse(network ? arg.Substring(1) : arg, out ulong id) ? null : network ? Cars?.FindNetwork(id) : Vehicle((long)id);
        }

        private string AtTrailer(LifePlayer player, string arg)
        {
            VehicleEntry t = TrailerOf(arg);
            Vector3? here = life.Where(player.client);
            return t == null || !ModelOf(t).IsTrailer || !here.HasValue || Flat(here.Value, life.Cars.CarAt(t)) > 11f ? "Walk up to the trailer first." : life.Blocked(player.client);
        }

        private MenuPage TrailerPage(LifePlayer player, string arg)
        {
            VehicleEntry t = TrailerOf(arg);
            HaulJob j = JobWith(t.saved.id);
            VehicleModelConfig m = ModelOf(t);
            MenuPage page = new MenuPage { title = "Trailer " + t.saved.plate, text = m.FullName + ", " + CarTrade.CarWorld.KindOf(m) + "." };
            bool key = Cars.HasKey(player.owner, t.saved.id);
            page.Line(j != null && j.InTrailer > 0 ? "Load: " + (key ? j.What + ", " + HaulJob.Tons(j.Kg) + " of " + HaulJob.Tons(m.load_kg) + " allowed, " + Mathf.FloorToInt(j.quality) + "% good." : "something heavy.")
                : life.Freight.InVehicle(t.saved.id) > 0 ? life.Freight.InVehicle(t.saved.id) + " crates." : "It is empty.");
            if (m.body == "fridge")
            {
                page.Line("Tank of the cooling: " + t.saved.fuel.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " of " + m.fuel_litres.ToString("0") + " litres. Fill it at a petrol pump.");
                if (j != null && key)
                {
                    page.Button(j.cooling ? "Switch the cooling off (it runs now)" : "Switch the cooling on", "cool");
                }
                else if (key)
                {
                    page.Line("The cooling only runs with food in it.");
                }
            }
            return page.Button("Close", "close");
        }

        private string TrailerAct(LifePlayer player, string arg, string act, string typed)
        {
            VehicleEntry t = TrailerOf(arg);
            HaulJob j = JobWith(t.saved.id);
            if (act != "cool")
            {
                life.GoTo(string.Empty);
                return null;
            }
            if (j == null || ModelOf(t).body != "fridge" || !Cars.HasKey(player.owner, t.saved.id))
            {
                return null;
            }
            if (!j.cooling && t.saved.fuel <= 0.05f)
            {
                return "Its tank is empty. Fill it at a petrol pump first.";
            }
            j.cooling = !j.cooling;
            Save(j);
            ShowLoad(t);
            return j.cooling ? "The cooling hums. Keep the back doors closed." : "The cooling is off.";
        }

        /// <summary>Food in a trailer that does not cool.</summary>
        private bool Warms(HaulJob j, VehicleEntry trailer)
        {
            return j.Unloading && !j.Stolen && j.cargo.look == 2 && j.InTrailer > 0 && !Cold(trailer, j);
        }

        public void FillTask(LifePlayer player, TaskView view)
        {
            HaulJob j = JobOf(player.owner);
            VehicleEntry trailer = j != null ? Vehicle(j.trailer) : null;
            if (trailer == null)
            {
                TestTask(player, view);
                return;
            }
            string text = TextOf(j, trailer, player, out Vector3 place, out string prompt);
            view.Todo(text);
            if (j.hose && !j.Unloading)
            {
                view.Say("Filling: " + j.loaded + "%. Do not drive off.");
            }
            if (Warms(j, trailer))
            {
                view.Say("The load is getting warm!");
            }
            if (!view.marker)
            {
                view.marker = true;
                view.x = place.x;
                view.y = place.y;
                view.z = place.z;
                view.prompt = prompt;
                view.spot = prompt.Length > 0 ? Spot : 0;
            }
        }
    }
}
