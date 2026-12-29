using System;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>Lying on the ground: waiting for help, being carried or driven, and at last the hospital. Nobody dies for good.</summary>
    public sealed partial class MedicalWorld
    {
        /// <summary>Somebody has no health left. True when they wait for help now; <paramref name="safe"/> is true for a new player, who loses nothing.</summary>
        public bool Falls(ulong client, string cause, out bool safe)
        {
            LifePlayer player = life.Player(client);
            safe = player != null && IsNew(player.owner);
            if (player == null || safe || !HospitalPlaces.Exists || life.IsDetained(player.owner))
            {
                // A cell has no ambulance: a few seconds and up again, like before.
                return false;
            }
            MedPerson p = Of(player.owner);
            p.body.down = true;
            p.body.cause = cause;
            p.downSince = life.Clock();
            p.downUntil = p.downSince + Rules.down_seconds;
            p.extra = 0f;
            p.rideCalled = false;
            p.byAmbulance = false;
            p.townDoctorUntil = 0d;
            p.note = string.Empty;
            player.handsUp = false;
            player.heldSlot = -1;
            player.doing = null;
            life.LetGoAll(player);
            if (VehicleService.Exists)
            {
                VehicleService.Current.OffTheWheel(client);
            }
            Changed(p);
            string place = LifeWorld.PlaceName(life.Where(client));
            bool told = false;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer doctor = life.Players[i];
                if (doctor != player && AtWork(doctor))
                {
                    told = true;
                    life.Tell(doctor.client, "Emergency: somebody is badly hurt at " + place + ". Bring them to the hospital, or treat them there.");
                    life.Notify(doctor.owner, LifeView.Task);
                }
            }
            p.note = told ? "A doctor was called." : "Help is on its way.";
            return true;
        }

        private void DownSecond(LifePlayer player, MedPerson p)
        {
            double now = life.Clock();
            if (player.Riding)
            {
                string way = life.Town.RideText(player.client) + ".";
                if (way != p.note)
                {
                    p.note = way;
                    life.Notify(p.owner, LifeView.Body);
                }
                return;
            }
            Vector3? at = life.Where(player.client);
            bool rides = InCar(player.client);
            bool helped = player.Led || rides || BeingTreated(player.owner);
            string note = p.note;
            if (helped)
            {
                note = player.Led ? "Somebody carries you." : rides ? "You are in a vehicle." : "Somebody is helping you.";
                if (p.extra < Rules.down_extra_seconds)
                {
                    p.extra += 1f;
                    p.downUntil += 1d;
                }
                if (at.HasValue && HospitalPlaces.AtDoor(at.Value) && !BeingTreated(player.owner))
                {
                    ulong by = player.escortedBy;
                    Admit(player, p, "You are in the hospital. Somebody brought you here just in time.");
                    if (by != ulong.MaxValue)
                    {
                        life.Tell(by, "The nurses take over. You saved somebody today!");
                    }
                    return;
                }
            }
            else if (DoctorsAtWork() == 0)
            {
                if (!p.rideCalled && now > p.downSince + Rules.npc_ambulance_after_seconds && at.HasValue)
                {
                    p.rideCalled = true;
                    p.byAmbulance = life.Town.SendAmbulance(player.client, at.Value);
                    note = p.byAmbulance ? "An ambulance is on its way." : note;
                }
                else if (p.byAmbulance && (life.Town.AmbulanceReady(player.client) || now > p.downSince + Rules.npc_ambulance_after_seconds + Rules.npc_ambulance_seconds))
                {
                    Fetch(player, p, "The ambulance brought you to the hospital.");
                    return;
                }
            }
            if (now >= p.downUntil)
            {
                Fetch(player, p, "You are in the hospital. The ambulance found you.");
                return;
            }
            if (note != p.note || helped && (int)p.extra % 5 == 0)
            {
                p.note = note;
                life.Notify(p.owner, LifeView.Body);
            }
        }

        private static bool DefaultInCar(ulong client)
        {
            return VehicleService.Exists && (VehicleService.Current.SeatOf(client, out _) >= 0 || VehicleService.Current.CargoOf(client, out _) >= 0);
        }

        public Func<ulong, bool> InCar = DefaultInCar;

        /// <summary>The key for it: on the ground, straight to the hospital; in a bed, up again.</summary>
        public string GiveUp(ulong client)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return null;
            }
            MedPerson p = Of(player.owner);
            if (p.body.down)
            {
                if (life.Clock() < p.downSince + Rules.give_up_seconds || player.Riding)
                {
                    return null;
                }
                Fetch(player, p, "You gave up waiting. The ambulance brought you to the hospital.");
                return null;
            }
            return player.bed >= 0 ? OutOfBed(player, p) : null;
        }

        /// <summary>The ambulance of the town takes somebody along. Only when it cannot come, or when they are in a car or in somebody's arms, they are there at once.</summary>
        private void Fetch(LifePlayer player, MedPerson p, string words)
        {
            p.arrivalWords = words;
            if (player.Led || InCar(player.client) || !life.Town.StartRide(player, Town.RideGoal.Hospital, true))
            {
                Admit(player, p, words);
                return;
            }
            p.byAmbulance = true;
        }

        /// <summary>The ambulance is there. False for somebody who does not lie on a stretcher.</summary>
        public bool ArrivesDown(LifePlayer player)
        {
            MedPerson p = Of(player.owner);
            if (!p.body.down)
            {
                return false;
            }
            Admit(player, p, p.arrivalWords);
            return true;
        }

        /// <summary>Hurt so badly that a prisoner sees a doctor before the cell.</summary>
        public bool NeedsHospital(long owner)
        {
            BodyState body = Of(owner).body;
            return HospitalPlaces.Exists && (body.down || body.sickness >= Sickness.Pneumonia || body.injuries.Exists(n => n.Serious && !n.treated));
        }

        public bool NeedsDoctor(long owner)
        {
            return Of(owner).body.NeedsDoctor;
        }

        /// <summary>A prisoner at the hospital: into a bed, handcuffed to it. False without a free bed.</summary>
        public bool PrisonerArrives(LifePlayer player)
        {
            int bed = FreeBed(false);
            if (bed < 0)
            {
                return false;
            }
            MedPerson p = Of(player.owner);
            Owe(p, Priced(Rules.bill_visit_cents));
            IntoBed(player, p, bed);
            player.cuffed = true;
            life.ShowStatus(player);
            life.Tell(player.client, "You are handcuffed to the bed. When the doctor is done the police bring you to your cell. Your time runs.");
            LifePlayer doctor = AnyDoctor();
            if (doctor != null)
            {
                life.Tell(doctor.client, "The police brought a prisoner: " + life.NameOf(player.owner) + " is in " + BedName(bed) + " and needs you.");
            }
            return true;
        }

        /// <summary>Out of the bed without a place to stand yet.</summary>
        public void LeaveBed(LifePlayer player)
        {
            MedPerson p = Of(player.owner);
            player.bed = -1;
            p.townDoctorUntil = 0d;
            p.note = string.Empty;
            life.ShowStatus(player);
            life.FreeBody(player.client);
            Settle(p);
            Changed(p);
        }

        /// <summary>Back on their feet without a hospital.</summary>
        private void BringRound(LifePlayer player, MedPerson p, float health, string words)
        {
            p.body.down = false;
            p.note = string.Empty;
            life.Town.EndAmbulance(player.client);
            Vector3? beside = life.Town.BesideRide(player.client);
            if (life.Town.EndRide(player.client))
            {
                Vector3? here = beside ?? life.Where(player.client);
                life.FreeBody(player.client);
                life.Place(player.client, here ?? HospitalPlaces.Hall(out _), 0f);
            }
            if (player.Led)
            {
                life.StopLeading(player, true);
            }
            Raise(player.client, health);
            life.Tell(player.client, words);
            life.ShowStatus(player);
            life.Notify(player.owner, LifeView.Body);
        }

        /// <summary>Into the hospital: a free bed, else the hall. The blackout is on the screen of the player.</summary>
        private void Admit(LifePlayer player, MedPerson p, string words)
        {
            p.body.down = false;
            p.note = string.Empty;
            life.Town.EndAmbulance(player.client);
            life.Town.EndRide(player.client);
            if (player.Led)
            {
                life.StopLeading(player, false);
            }
            p.body.Bandage();
            Raise(player.client, Rules.hospital_health);
            Owe(p, Priced(Rules.bill_visit_cents + (p.byAmbulance ? Rules.bill_ambulance_cents : 0)));
            p.byAmbulance = false;
            life.Tell(player.client, words);
            int bed = FreeBed(false);
            if (bed < 0)
            {
                Vector3 hall = HospitalPlaces.Hall(out float yaw);
                life.Place(player.client, hall, yaw);
                Changed(p);
                return;
            }
            IntoBed(player, p, bed);
            LifePlayer doctor = AnyDoctor();
            if (doctor != null)
            {
                life.Tell(doctor.client, life.NameOf(player.owner) + " is in " + BedName(bed) + " and needs you.");
            }
        }

        /// <summary>Where somebody is saved who leaves the game while they lie on the ground: at the hospital.</summary>
        public bool SavedPlace(out Vector3 position, out float yaw)
        {
            position = HospitalPlaces.Hall(out yaw);
            return HospitalPlaces.Exists;
        }

        // ---------------------------------------------------------------- the menu for people: carrying, examining

        /// <summary>The ambulance that is close enough to take a stretcher from.</summary>
        private bool StretcherNear(LifePlayer player)
        {
            Vector3? at = life.Where(player.client);
            if (!at.HasValue)
            {
                return false;
            }
            if (HospitalPlaces.AtDoor(at.Value))
            {
                return true;
            }
            foreach (VehicleEntry car in VehicleService.Exists ? VehicleService.Current.Entries : Array.Empty<VehicleEntry>())
            {
                if (IsAmbulance(car) && car.net != null && (car.net.transform.position - at.Value).sqrMagnitude < 25f * 25f)
                {
                    return true;
                }
            }
            return false;
        }

        private LifePlayer CarriedBy(LifePlayer player)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].escortedBy == player.client && Of(life.Players[i].owner).body.down)
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        public void PersonRows(LifePlayer player, MenuPage page)
        {
            LifePlayer carried = CarriedBy(player);
            if (carried != null)
            {
                page.Line("You carry somebody who is badly hurt. Bring them to the hospital: it is on the map of your phone.");
                page.Button("Put them in the car close by", "med seat " + carried.owner);
                page.Button("Put them down", "med down " + carried.owner);
                return;
            }
            LifePlayer hurt = NearestDown(player);
            if (hurt != null)
            {
                page.Line("Somebody lies on the ground, badly hurt.");
                if (AtWork(player))
                {
                    page.Button("Examine and treat them", "med treat " + hurt.owner);
                    page.Button(StretcherNear(player) ? "Put them on the stretcher" : "Carry them (a stretcher is in the ambulance)", "med carry " + hurt.owner);
                }
                else
                {
                    page.Button("Carry them", "med carry " + hurt.owner);
                }
                page.Line("A first aid kit in your hand brings them round.");
            }
            TownPatient town = AtWork(player) ? TownPatientNear(player) : null;
            if (town != null)
            {
                page.Button("Examine and treat " + town.name, "med town " + town.id);
            }
            LifePlayer near = life.Player(life.InFrontOf(player.client));
            if (near != null && near != hurt && AtWork(player) && Of(near.owner).body.NeedsDoctor)
            {
                page.Button("Examine and treat this person", "med treat " + near.owner);
            }
            foreach (LifePlayer rider in Riders(player))
            {
                page.Button("Lift " + life.NameOf(rider.owner) + " out of the car", "med out " + rider.owner);
            }
        }

        private static bool IsIn(VehicleEntry car, ulong client)
        {
            return car.net.Seats.SeatOf(client) >= 0 || car.net.HasCargoSpace && car.net.Cargo.SeatOf(client) >= 0;
        }

        /// <summary>Badly hurt people in the car beside somebody.</summary>
        private System.Collections.Generic.IEnumerable<LifePlayer> Riders(LifePlayer player)
        {
            VehicleEntry car = life.CarNear(player.client);
            for (int i = 0; car != null && car.net != null && i < life.Players.Count; i++)
            {
                if (Of(life.Players[i].owner).body.down && IsIn(car, life.Players[i].client))
                {
                    yield return life.Players[i];
                }
            }
        }

        public string PersonAct(LifePlayer player, string act)
        {
            string[] parts = act.Split(' ');
            if (parts.Length == 2 && parts[0] == "town" && long.TryParse(parts[1], out _))
            {
                life.GoTo("treat:t" + parts[1]);
                return null;
            }
            LifePlayer target = parts.Length == 2 && long.TryParse(parts[1], out long owner) ? life.Player(life.ClientOf(owner)) : null;
            if (target == null || target == player)
            {
                return "They are gone.";
            }
            Vector3? here = life.Where(player.client);
            Vector3? there = life.Where(target.client);
            if (!here.HasValue || !there.HasValue || (here.Value - there.Value).sqrMagnitude > 5f * 5f)
            {
                return "They are too far away.";
            }
            bool down = Of(target.owner).body.down;
            switch (parts[0])
            {
                case "treat":
                    life.GoTo("treat:p" + target.owner);
                    return null;
                case "carry":
                    if (!down || target.Led)
                    {
                        return down ? "Somebody is already helping them." : "They can walk by themselves.";
                    }
                    string sore = WhyNoCarry(player.owner);
                    if (sore != null)
                    {
                        return sore;
                    }
                    if (player.crate || player.parcel)
                    {
                        return "Your hands are full.";
                    }
                    bool stretcher = AtWork(player) && StretcherNear(player);
                    string no = life.TakeAlong(player, target, stretcher);
                    life.GoTo(string.Empty);
                    return no ?? (stretcher ? "They are on the stretcher." : "You carry them. Open this menu at a car to put them in it.");
                case "down":
                    if (target.escortedBy != player.client)
                    {
                        return null;
                    }
                    life.StopLeading(target, true);
                    return "You put them down carefully.";
                case "seat":
                    if (!down || target.escortedBy != player.client)
                    {
                        return null;
                    }
                    life.GoTo(string.Empty);
                    return life.PutIn(player, target);
                case "out":
                    VehicleEntry car = life.CarNear(player.client);
                    if (!down || car == null || car.net == null || !IsIn(car, target.client))
                    {
                        return "They are not in a car close by.";
                    }
                    VehicleService.Current.LeaveCargo(target.client);
                    VehicleService.Current.TryExit(car.net, target.client, true);
                    life.TakeAlong(player, target, AtWork(player));
                    return "You have them.";
                default: return null;
            }
        }
    }
}
