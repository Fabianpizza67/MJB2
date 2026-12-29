using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>The hospital itself: beds, the doctor of the town for when nobody plays one, the reception, the pharmacy, and being cured while logged out.</summary>
    public sealed partial class MedicalWorld
    {
        /// <summary>Since when somebody who logged out lies in a hospital bed.</summary>
        private readonly Dictionary<long, DateTime> inBedSince = new Dictionary<long, DateTime>();
        private long nextNote = 1;

        private void LoadHospital(LifeData data)
        {
            foreach (LifeRow row in data.Rows(MedicalTables.Log))
            {
                nextNote = Math.Max(nextNote, row.Long(0) + 1);
            }
            LoadStaff(data);
            LoadStore(data);
            LoadChief(data);
            AddHandbook();
            AddTreatMenus();
            AddStaffMenus();
            life.AddMenu("hospital", (p, a) => life.CanReach(p.client, DeskKind.HospitalDesk) ? life.Blocked(p.client) : "Walk up to the reception first.", ReceptionPage, (p, a, act, t) => ReceptionAct(p, act));
            life.AddMenu("hospitalbed", null, BedPage, (p, a, act, t) => BedAct(p, act));
            life.AddMenu("pharmacy", (p, a) => life.CanReach(p.client, DeskKind.Pharmacy) ? life.Blocked(p.client) : "Walk up to the counter first.", PharmacyPage, (p, a, act, t) => PharmacyAct(p, act));
        }

        private void Note(LifeChange change, string kind, long owner, long doctor, long cents, string detail)
        {
            change.Write(MedicalTables.Log, nextNote++, life.Now(), kind, owner, doctor, cents, detail.Length > 120 ? detail.Substring(0, 120) : detail);
        }

        // ---------------------------------------------------------------- beds

        public static string BedName(int bed)
        {
            int number = HospitalPlaces.NumberOf(bed);
            switch (HospitalPlaces.KindOf(bed))
            {
                case BedKind.Ward: return "room " + (201 + (number - 1) / 2) + ", bed " + (1 + (number - 1) % 2);
                case BedKind.Emergency: return "emergency room, place " + number;
                case BedKind.Intensive: return "intensive care, bed " + number;
                case BedKind.Surgery: return "operating room " + number;
                case BedKind.Recovery: return "recovery, bed " + number;
                case BedKind.Plaster: return "the plaster room";
                case BedKind.XRay: return "the X-ray room";
                default: return "the scan room";
            }
        }

        private LifePlayer InBed(int bed)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].bed == bed)
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        /// <summary>Where new patients go: the emergency room, and when that is full a bed upstairs.</summary>
        private static readonly BedKind[] Arrivals = { BedKind.Emergency, BedKind.Ward, BedKind.Recovery, BedKind.Intensive };

        private bool IsFree(int bed)
        {
            return InBed(bed) == null && !townPatients.Exists(p => p.bed == bed);
        }

        private int FreeBed(bool forTown)
        {
            for (int k = 0; k < (forTown ? 2 : Arrivals.Length); k++)
            {
                // People of the town leave the last bed of every kind to players.
                int bed = FreeBed(Arrivals[k], forTown ? 1 : 0);
                if (bed >= 0)
                {
                    return bed;
                }
            }
            return -1;
        }

        /// <summary>A free bed of a kind, or -1 when no more than <paramref name="keep"/> are left.</summary>
        private int FreeBed(BedKind kind, int keep)
        {
            int free = 0;
            int first = -1;
            for (int i = 0; i < HospitalPlaces.Beds; i++)
            {
                if (HospitalPlaces.KindOf(i) == kind && IsFree(i))
                {
                    free++;
                    first = first < 0 ? i : first;
                }
            }
            return free > keep ? first : -1;
        }

        private void IntoBed(LifePlayer player, MedPerson p, int bed)
        {
            player.bed = bed;
            player.handsUp = false;
            player.heldSlot = -1;
            Vector3 at = HospitalPlaces.BesideBed(bed, out float yaw);
            life.Place(player.client, at, yaw);
            p.townDoctorUntil = 0d;
            p.note = string.Empty;
            Changed(p);
            // Without somebody who plays a doctor, the doctor of the town comes at once.
            if (DoctorsAtWork() == 0)
            {
                CallTownDoctor(p);
            }
        }

        private string OutOfBed(LifePlayer player, MedPerson p)
        {
            if (life.IsDetained(player.owner))
            {
                return "You are handcuffed to the bed. The police bring you to your cell when the doctor is done.";
            }
            int bed = player.bed;
            player.bed = -1;
            p.townDoctorUntil = 0d;
            p.note = string.Empty;
            life.ShowStatus(player);
            life.FreeBody(player.client);
            Vector3 at = HospitalPlaces.BesideBed(bed, out float yaw);
            life.Place(player.client, at, yaw);
            Settle(p);
            Changed(p);
            return p.body.NeedsDoctor ? "You are up again. You are not healed yet." : "You are up again.";
        }

        // ---------------------------------------------------------------- the doctor of the town

        /// <summary>How long the doctor of the town needs for everything that is wrong now.</summary>
        private float TownDoctorSeconds(BodyState body)
        {
            float seconds = body.sickness != Sickness.None ? Rules.npc_minor_seconds : 0f;
            for (int i = 0; i < body.injuries.Count; i++)
            {
                seconds += body.injuries[i].treated ? 0f : body.injuries[i].Serious ? Rules.npc_serious_seconds : Rules.npc_minor_seconds;
            }
            return seconds;
        }

        private int TownDoctorCents(BodyState body)
        {
            int cents = body.sickness != Sickness.None ? body.sickness >= Sickness.Pneumonia ? Rules.bill_serious_cents : Rules.bill_minor_cents : 0;
            for (int i = 0; i < body.injuries.Count; i++)
            {
                cents += body.injuries[i].treated ? 0 : body.injuries[i].Serious ? Rules.bill_serious_cents : Rules.bill_minor_cents;
            }
            return Priced(Mathf.RoundToInt(cents * (1f + Rules.npc_extra_percent * 0.01f)));
        }

        private void CallTownDoctor(MedPerson p)
        {
            float seconds = TownDoctorSeconds(p.body);
            if (seconds > 0f)
            {
                p.townDoctorUntil = life.Clock() + seconds;
                p.note = "The doctor of the town treats you.";
                life.Notify(p.owner, LifeView.Body);
            }
        }

        /// <summary>Everything is treated, not as well as a good player would: the normal healing time.</summary>
        private void TownDoctorDone(MedPerson p)
        {
            Owe(p, TownDoctorCents(p.body));
            TownDoctorUses(p.body);
            p.townDoctorUntil = 0d;
            p.note = string.Empty;
            p.body.sickness = Sickness.None;
            for (int i = 0; i < p.body.injuries.Count; i++)
            {
                if (!p.body.injuries[i].treated)
                {
                    BodyState.Treat(Rules, p.body.injuries[i], 1f);
                }
            }
        }

        /// <summary>The doctor of the town takes from the same store, but always finds a way when something is gone: nobody gets stuck.</summary>
        private void TownDoctorUses(BodyState body)
        {
            OpenStore();
            LifeChange change = new LifeChange();
            for (int i = -1; i < body.injuries.Count; i++)
            {
                Condition c = i < 0 ? ConditionBook.Of(body.sickness) : body.injuries[i].treated ? null : ConditionBook.Of(body.injuries[i]);
                for (int k = 0; c != null && k < c.plan.Length; k++)
                {
                    string id = c.plan[k].Substring(c.plan[k].IndexOf(':') + 1);
                    string[] uses = c.plan[k].StartsWith("med:", StringComparison.Ordinal) ? new[] { id } : c.plan[k].StartsWith("op:", StringComparison.Ordinal) ? OperationBook.Find(id).uses : ProcedureBook.Find(id).uses;
                    for (int u = 0; u < uses.Length; u++)
                    {
                        if (StockOf(uses[u]) > 0)
                        {
                            SetStock(change, uses[u], StockOf(uses[u]) - 1);
                        }
                    }
                }
            }
            if (!change.Empty)
            {
                life.Store(change);
            }
        }

        private void BedSecond(LifePlayer player, MedPerson p)
        {
            if (player.bed < 0)
            {
                return;
            }
            if (p.townDoctorUntil > 0d && life.Clock() >= p.townDoctorUntil)
            {
                TownDoctorDone(p);
                Raise(player.client, 80f);
                Settle(p);
                Changed(p);
                life.Tell(player.client, "The doctor of the town is done. You can get up, or rest: in bed you can also log out and heal.");
            }
            else if (p.townDoctorUntil == 0d && p.body.NeedsDoctor && DoctorsAtWork() == 0)
            {
                CallTownDoctor(p);
            }
        }

        // ---------------------------------------------------------------- logging out in bed

        private void LeaveHospital(LifePlayer player, MedPerson p)
        {
            life.Town.EndAmbulance(player.client);
            life.Town.EndRide(player.client);
            if (p.body.down)
            {
                // No way out, and no way to die either: somebody who leaves is found and brought to the hospital.
                p.body.down = false;
                p.body.Bandage();
                Owe(p, Priced(Rules.bill_visit_cents));
                player.bed = 0;
            }
            if (player.bed < 0)
            {
                return;
            }
            inBedSince[p.owner] = life.Now();
            p.lastBed = player.bed;
            if (p.body.NeedsDoctor)
            {
                TownDoctorDone(p);
            }
            player.bed = -1;
            Settle(p);
        }

        /// <summary>Somebody comes back who logged out in a hospital bed: the time there counts for healing.</summary>
        private void CuredInBed(LifePlayer player, MedPerson p)
        {
            if (!inBedSince.TryGetValue(player.owner, out DateTime since))
            {
                return;
            }
            inBedSince.Remove(player.owner);
            float away = (float)Math.Max(0d, (life.Now() - since).TotalSeconds);
            for (int i = p.body.injuries.Count - 1; i >= 0; i--)
            {
                p.body.injuries[i].left -= away;
                if (p.body.injuries[i].left <= 0f)
                {
                    p.body.injuries.RemoveAt(i);
                }
            }
            LifeChange change = new LifeChange();
            Save(p, change);
            life.Store(change);
            if (p.body.injuries.Count == 0)
            {
                Raise(player.client, 100f);
            }
            life.Tell(player.client, p.body.injuries.Count == 0 ? "You slept in the hospital and you are healthy again." : "You rested in the hospital. You are not completely healed yet.");
        }

        /// <summary>For the body of somebody who logs out: the bed they lie in.</summary>
        public bool LeavesInBed(long owner, out Vector3 position, out float yaw)
        {
            MedPerson p = Of(owner);
            LifePlayer player = life.Player(life.ClientOf(owner));
            int bed = player != null ? player.bed : p.lastBed;
            position = HospitalPlaces.Bed(Math.Max(0, bed), out yaw);
            return bed >= 0;
        }

        /// <summary>Somebody knocked out the body of a person who is not in the game. They hear it when they come back.</summary>
        public void WasKnockedOut(long owner, bool byCar)
        {
            Of(owner).missed = byCar ? "While you were away a car hit you. You were knocked out for a while, but you are all right." : "While you were away somebody knocked you out. You are all right.";
        }

        // ---------------------------------------------------------------- the pages

        private MenuPage ReceptionPage(LifePlayer player, string arg)
        {
            BodyState body = Of(player.owner).body;
            int doctors = DoctorsAtWork();
            MenuPage page = new MenuPage
            {
                title = "Hospital", text = doctors > 0 ? "Welcome. " + (doctors == 1 ? "One doctor is" : doctors + " doctors are") + " at work." : "Welcome. The doctor of the town is here. It takes a little longer and costs a little more."
            };
            if (body.NeedsDoctor)
            {
                for (int i = 0; i < body.injuries.Count; i++)
                {
                    page.Line(BodyText.Of(body.injuries[i]) + ".");
                }
                if (body.sickness != Sickness.None)
                {
                    page.Line(BodyText.Of(body.sickness) + ".");
                }
                page.Button("I need a doctor (a bed is ready for you)", "bed");
                page.Line("The bill is paid from your bank account. Without money the town helps you.");
            }
            else
            {
                page.Line("You are healthy. Visitors are welcome in the ward.");
            }
            life.Drugs.ReceptionRows(player, page);
            StaffRows(player, page);
            return page;
        }

        private string ReceptionAct(LifePlayer player, string act)
        {
            MedPerson p = Of(player.owner);
            if (act == "bed")
            {
                int bed = FreeBed(false);
                if (bed < 0 || !p.body.NeedsDoctor)
                {
                    return bed < 0 ? "All beds are taken. Please wait a moment." : null;
                }
                Owe(p, Priced(Rules.bill_visit_cents));
                life.GoTo(string.Empty);
                IntoBed(player, p, bed);
                LifePlayer doctor = AnyDoctor();
                if (doctor != null)
                {
                    life.Tell(doctor.client, life.NameOf(player.owner) + " is in " + BedName(bed) + " and needs you.");
                }
                return "This way please: " + BedName(bed) + ".";
            }
            return life.Drugs.ReceptionAct(player, act) ?? StaffAct(player, act);
        }

        /// <summary>At a bed: the doctor treats whoever lies in it, a patient lies down or talks to the doctor of the town.</summary>
        private MenuPage BedPage(LifePlayer player, string arg)
        {
            Vector3? at = life.Where(player.client);
            int bed = player.bed >= 0 ? player.bed : at.HasValue ? HospitalPlaces.NearestBed(at.Value, 2.6f) : -1;
            MenuPage page = new MenuPage { title = bed >= 0 ? "Hospital bed" : "Hospital" };
            if (bed < 0)
            {
                page.text = "There is no bed here.";
                return page;
            }
            BodyState mine = Of(player.owner).body;
            if (player.bed >= 0)
            {
                page.text = mine.NeedsDoctor ? "A doctor comes to you." : mine.injuries.Count > 0 ? "You are healing. Get up whenever you want, or log out here and heal while you are away." : "You are healthy.";
                if (mine.NeedsDoctor && Of(player.owner).townDoctorUntil == 0d)
                {
                    page.Button("Let the doctor of the town do it (slower, " + Mathf.RoundToInt(Rules.npc_extra_percent) + "% more)", "town");
                }
                return page.Button("Get up", "up");
            }
            LifePlayer inIt = InBed(bed);
            TownPatient town = townPatients.Find(t => t.bed == bed);
            if (inIt == null && town == null)
            {
                page.text = "The bed is free.";
                if (mine.injuries.Count > 0 || mine.sickness != Sickness.None)
                {
                    page.Button("Lie down", "lie " + bed);
                }
                return page;
            }
            page.text = (inIt != null ? life.NameOf(inIt.owner) : town.name) + " lies here.";
            if (AtWork(player))
            {
                page.Button("Examine and treat", "treat " + (inIt != null ? "p" + inIt.owner : "t" + town.id));
            }
            return page;
        }

        private string BedAct(LifePlayer player, string act)
        {
            MedPerson p = Of(player.owner);
            if (player.bed >= 0)
            {
                if (act == "town" && p.body.NeedsDoctor && p.townDoctorUntil == 0d)
                {
                    CallTownDoctor(p);
                    return "The doctor of the town is coming.";
                }
                life.GoTo(string.Empty);
                return act == "up" ? OutOfBed(player, p) : null;
            }
            string no = life.Blocked(player.client);
            if (no != null)
            {
                return no;
            }
            if (act.StartsWith("treat ", StringComparison.Ordinal))
            {
                life.GoTo("treat:" + act.Substring(6));
                return null;
            }
            Vector3? at = life.Where(player.client);
            if (act.StartsWith("lie ", StringComparison.Ordinal) && int.TryParse(act.Substring(4), out int bed) && at.HasValue && HospitalPlaces.NearestBed(at.Value, 2.6f) == bed && InBed(bed) == null)
            {
                if (p.body.NeedsDoctor)
                {
                    Owe(p, Priced(Rules.bill_visit_cents));
                }
                life.GoTo(string.Empty);
                IntoBed(player, p, bed);
                return "You lie down.";
            }
            return null;
        }

        // ---------------------------------------------------------------- the pharmacy

        private static readonly string[] Shelf = { Items.FirstAidKit, Items.Bandage, Items.Pills };

        private int PriceOf(string item)
        {
            return Priced(item == Items.FirstAidKit ? Rules.kit_cents : item == Items.Bandage ? Rules.bandage_cents : Rules.pills_cents);
        }

        private static string SupplyOf(string item)
        {
            return item == Items.FirstAidKit ? SupplyBook.Kits : item == Items.Bandage ? SupplyBook.Bandages : SupplyBook.Pills;
        }

        private MenuPage PharmacyPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Pharmacy", text = "A first aid kit stops bleeding and keeps you going, also for somebody else. A bandage only stops bleeding. Pills help against a cold, the flu and stomach ache. For the rest there is a doctor." };
            OpenStore();
            for (int i = 0; i < Shelf.Length; i++)
            {
                ItemDef def = Items.Find(Shelf[i]);
                if (StockOf(SupplyOf(def.id)) > 0)
                {
                    page.Item(def.name + ", " + Economy.Money.Format(PriceOf(def.id)), "buy " + def.id, def);
                }
                else
                {
                    page.Line(def.name + ": sold out. New ones are coming.");
                }
            }
            return page;
        }

        private string PharmacyAct(LifePlayer player, string act)
        {
            ItemDef def = act.StartsWith("buy ", StringComparison.Ordinal) && Array.IndexOf(Shelf, act.Substring(4)) >= 0 ? Items.Find(act.Substring(4)) : null;
            if (def == null)
            {
                return null;
            }
            if (life.Items.PackOf(player.owner).Room(def) < 1)
            {
                return "Your pockets are full.";
            }
            if (StockOf(SupplyOf(def.id)) < 1)
            {
                return "Sold out. New ones are coming.";
            }
            LifeChange change = new LifeChange();
            string no = life.Pay(player.client, PriceOf(def.id), player.payCash, "Pharmacy", change);
            if (no != null)
            {
                return no;
            }
            SetStock(change, SupplyOf(def.id), StockOf(SupplyOf(def.id)) - 1);
            Earn(change, "pharmacy", PriceOf(def.id));
            life.Items.Give(player.owner, def.id, 1, change);
            life.Items.Done(player.owner, change);
            return "Here you are: " + def.name.ToLowerInvariant() + ". Take it in your hand and use it with the left mouse button.";
        }
    }
}
