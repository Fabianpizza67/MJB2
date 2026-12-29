using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Life;
using CityGame.Vehicles;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>Somebody of the town who is hurt: in a bed of the ward, or on the pavement somewhere near.</summary>
    public sealed class TownPatient
    {
        public long id;
        public string name;
        public BodyState body;

        /// <summary>-1 for somebody in the street.</summary>
        public int bed = -1;
        public Vector3 place;
        public Town.TownAgent agent;

        /// <summary>The ambulance of a player that brings them to the hospital.</summary>
        public VehicleEntry car;
        public double since;

        /// <summary>On the clock of LifeWorld: when they are gone after the treatment; 0 = not treated yet.</summary>
        public double goesAt;

        public float rideSeconds;

        public Vector3 At => car != null && car.net != null ? car.net.transform.position : bed < 0 && agent != null && !agent.gone ? agent.now.at : place;
    }

    /// <summary>Work for doctors when no player is hurt, the ambulances of the hospital, what the corner of the screen says, and the commands for admins.</summary>
    public sealed partial class MedicalWorld
    {
        public const string AmbulanceModel = "ambulance";
        private const double GoneAfter = 25d;
        private const double WaitsAtMost = 1500d;

        private static readonly string[] Names = { "Sanne", "Joost", "Meral", "Bram", "Lotte", "Yusuf", "Femke", "Hugo", "Noor", "Pieter", "Amina", "Teun", "Iris", "Kees", "Fleur", "Daan" };

        private readonly List<TownPatient> townPatients = new List<TownPatient>();
        private long nextPatient = 1;
        private float patientIn = 40f;
        private bool ambulancesChecked;

        public IReadOnlyList<TownPatient> TownPatients => townPatients;

        private void HospitalSecond()
        {
            if (!HospitalPlaces.Exists)
            {
                return;
            }
            CheckAmbulances();
            StaffSecond();
            StoreSecond();
            RosterSecond();
            CareSecond();
            double now = life.Clock();
            for (int i = townPatients.Count - 1; i >= 0; i--)
            {
                TownPatient t = townPatients[i];
                Riding(t);
                bool over = t.goesAt > 0d ? now >= t.goesAt : now - t.since > WaitsAtMost || t.bed < 0 && t.agent != null && t.agent.gone;
                if (over)
                {
                    Gone(t);
                }
            }
            if (Rules.town_patient_minutes <= 0f || DoctorsAtWork() == 0)
            {
                return;
            }
            if ((patientIn -= 1f) > 0f)
            {
                return;
            }
            patientIn = Rules.town_patient_minutes * 60f;
            if (townPatients.Count < Rules.town_patients)
            {
                NewTownPatient(life.random.NextDouble() < 0.4d);
            }
        }

        private void Gone(TownPatient t)
        {
            townPatients.Remove(t);
            cases.Remove("t" + t.id);
            life.Town.LetGo(t.agent);
            TaskForDoctors();
        }

        /// <summary>Somebody of the town needs a doctor. Null when there is no room.</summary>
        public TownPatient NewTownPatient(bool street)
        {
            TownPatient t = new TownPatient { id = nextPatient, name = Names[life.random.Next(Names.Length)], body = new BodyState(), since = life.Clock() };
            string where;
            if (street && life.Town.LieInStreet(HospitalPlaces.Hall(out _), 90f, 420f, out t.agent))
            {
                t.place = t.agent.now.at;
                where = "Somebody fell at " + LifeWorld.PlaceName(t.place) + ". Take an ambulance and help them there.";
            }
            else
            {
                t.bed = FreeBed(true);
                if (t.bed < 0)
                {
                    return null;
                }
                t.place = HospitalPlaces.Bed(t.bed, out float yaw);
                t.agent = life.Town.LieInBed(t.place, yaw);
                where = t.name + " waits in " + BedName(t.bed) + ".";
            }
            nextPatient++;
            townPatients.Add(t);
            // Half of the people in the street have something that can wait for the hospital: they need a ride.
            Condition condition = ConditionBook.Draw(life.random, t.bed < 0 && life.random.NextDouble() < 0.5d);
            CareCase chart = CaseOf("t" + t.id);
            chart.problems.Add(new Problem { condition = condition });
            chart.strength = 100f - condition.danger * 12f;
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (AtWork(life.Players[i]))
                {
                    life.Tell(life.Players[i].client, "A new patient: " + where);
                }
            }
            TaskForDoctors();
            return t;
        }

        /// <summary>One thing of somebody of the town was treated. When it was the last one, they go home.</summary>
        private void TownTreated(string who, LifePlayer doctor)
        {
            TownPatient t = townPatients.Find(p => p.id == long.Parse(who.Substring(1)));
            if (t == null || t.goesAt > 0d || !CaseOf(who).Solved)
            {
                return;
            }
            t.goesAt = life.Clock() + GoneAfter;
            if (t.bed < 0 && t.car == null)
            {
                life.Town.StandUp(t.agent);
            }
            LifeChange change = new LifeChange();
            Earn(change, "town patients", Care.town_patient_cents);
            Note(change, "town", 0, doctor.owner, 0, t.name);
            life.Store(change);
            life.Tell(doctor.client, t.name + ": \"Thank you, doctor!\"");
            TaskForDoctors();
        }

        private void TaskForDoctors()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (IsStaffJob(life.Players[i].duty))
                {
                    life.Notify(life.Players[i].owner, LifeView.Task);
                }
            }
        }

        // ---------------------------------------------------------------- the corner of the screen

        /// <summary>Doctors see who needs them; who carries somebody sees the way to the hospital.</summary>
        public void FillTask(LifePlayer player, TaskView view)
        {
            LifePlayer carried = CarriedBy(player);
            if (carried != null && HospitalPlaces.Exists)
            {
                Point(view, "Bring them to the hospital.", HospitalPlaces.Hall(out _));
                return;
            }
            if (!IsStaffJob(player.duty))
            {
                return;
            }
            Vector3? here = life.Where(player.client);
            if (!here.HasValue)
            {
                return;
            }
            string text = null;
            Vector3 place = Vector3.zero;
            float nearest = float.MaxValue;
            int waiting = 0;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer other = life.Players[i];
                BodyState body = Of(other.owner).body;
                Vector3? at = other != player && (body.down || other.bed >= 0 && body.NeedsDoctor) ? life.Where(other.client) : null;
                if (!at.HasValue)
                {
                    continue;
                }
                waiting++;
                // A player on the ground goes before everybody else.
                float far = (at.Value - here.Value).sqrMagnitude * (body.down ? 0.0001f : 0.01f);
                if (far < nearest)
                {
                    nearest = far;
                    place = at.Value;
                    text = body.down ? "Emergency: somebody lies at " + LifeWorld.PlaceName(place) + "." : life.NameOf(other.owner) + " is in " + BedName(other.bed) + ".";
                }
            }
            for (int i = 0; i < townPatients.Count; i++)
            {
                TownPatient t = townPatients[i];
                if (t.goesAt > 0d)
                {
                    continue;
                }
                waiting++;
                float far = (t.At - here.Value).sqrMagnitude;
                if (far < nearest)
                {
                    nearest = far;
                    place = t.At;
                    text = t.bed >= 0 ? t.name + " is in " + BedName(t.bed) + "." : t.car != null ? t.name + " is in your ambulance. Drive to the hospital." : t.name + " fell at " + LifeWorld.PlaceName(place) + ". Press Q next to them.";
                }
            }
            if (text == null)
            {
                view.text += (view.text.Length > 0 ? "\n" : string.Empty) + "No patients now. You are ready for the next one.";
                return;
            }
            Point(view, text + (waiting > 1 ? " " + (waiting - 1) + " more waiting." : string.Empty), place);
        }

        private static void Point(TaskView view, string text, Vector3 at)
        {
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + text;
            if (!view.marker)
            {
                view.marker = true;
                view.x = at.x;
                view.y = at.y;
                view.z = at.z;
            }
        }

        /// <summary>Somebody of the town who lies in the street close to a doctor, for the menu with people.</summary>
        private TownPatient TownPatientNear(LifePlayer player)
        {
            Vector3? here = life.Where(player.client);
            return here.HasValue ? townPatients.Find(t => t.goesAt == 0d && (t.At - here.Value).sqrMagnitude < 3f * 3f) : null;
        }

        // ---------------------------------------------------------------- ambulances

        public static bool IsAmbulance(VehicleEntry car)
        {
            return car.saved.ownerAccountId == 0 && car.saved.model == AmbulanceModel;
        }

        /// <summary>Doctors at work have the key of every ambulance.</summary>
        public bool HasKey(long person, VehicleEntry car)
        {
            return IsAmbulance(car) && AtWork(life.Player(life.ClientOf(person)));
        }

        /// <summary>From the pavement into the ambulance that a player drives.</summary>
        private string IntoAmbulance(CareCase c, LifePlayer doctor)
        {
            TownPatient t = townPatients.Find(p => "t" + p.id == c.who);
            if (t == null || t.bed >= 0 || t.car != null || t.goesAt > 0d)
            {
                return null;
            }
            VehicleEntry near = VehicleService.Exists ? Fleet().Find(a => a.net != null && (a.net.transform.position - t.At).sqrMagnitude < 20f * 20f) : null;
            if (near == null)
            {
                return "There is no ambulance close by. Park it next to them.";
            }
            t.car = near;
            life.Town.TakeAway(t.agent);
            t.agent = null;
            life.GoTo(string.Empty);
            c.Note(life.Now(), "Into the ambulance");
            TaskForDoctors();
            return "They lie in the ambulance. Drive to the hospital, the nurses take over at the door.";
        }

        /// <summary>At the door of the hospital the nurses take over. When the ambulance is gone or stands still for too long, another one brings them.</summary>
        private void Riding(TownPatient t)
        {
            if (t.car == null)
            {
                t.rideSeconds = 0f;
                return;
            }
            t.rideSeconds += 1f;
            bool gone = t.car.net == null || t.rideSeconds > 600f;
            if (!gone && !HospitalPlaces.AtDoor(t.car.net.transform.position))
            {
                return;
            }
            int bed = FreeBed(true);
            bed = bed >= 0 ? bed : FreeBed(false);
            if (bed < 0)
            {
                return;
            }
            CareCase c = CaseOf("t" + t.id);
            PutInBed(c, bed);
            TellDoctors(c, t.name + " is in " + BedName(bed) + " now.");
        }

        private static List<VehicleEntry> Fleet()
        {
            List<VehicleEntry> cars = new List<VehicleEntry>();
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (IsAmbulance(car))
                {
                    cars.Add(car);
                }
            }
            return cars;
        }

        private static bool PutAtDoor()
        {
            for (int i = 0; i < HospitalPlaces.Bays; i++)
            {
                Vector3 bay = HospitalPlaces.Bay(i, out float yaw);
                if (!LifeWorld.Taken(bay))
                {
                    VehicleService.Current.Create(0, string.Empty, VehicleConfigStore.Current.ModelIndex(AmbulanceModel), 0, bay, yaw, true);
                    return true;
                }
            }
            return false;
        }

        /// <summary>Once per start, when the first person is in the world: the ambulances that are not there yet.</summary>
        private void CheckAmbulances()
        {
            if (ambulancesChecked || life.Players.Count == 0 || !VehicleService.Exists || VehicleConfigStore.Current.ModelIndex(AmbulanceModel) < 0)
            {
                return;
            }
            ambulancesChecked = true;
            for (int have = Fleet().Count; have < Rules.ambulances && PutAtDoor(); have++)
            {
            }
        }

        private string BringAmbulance()
        {
            if (!VehicleService.Exists || VehicleConfigStore.Current.ModelIndex(AmbulanceModel) < 0)
            {
                return "Not now.";
            }
            List<VehicleEntry> fleet = Fleet();
            for (int i = 0; i < HospitalPlaces.Bays; i++)
            {
                Vector3 bay = HospitalPlaces.Bay(i, out _);
                for (int c = 0; c < fleet.Count; c++)
                {
                    if (fleet[c].net != null && (fleet[c].net.transform.position - bay).sqrMagnitude < 4f)
                    {
                        return "There is an ambulance in front of the door: " + fleet[c].saved.plate + ".";
                    }
                }
            }
            // An empty one from somewhere in town comes back as good as new.
            VehicleEntry old = fleet.Find(c => c.net == null || c.net.Seats.Count == 0 && c.net.Authority.State.SpeedKmh < 2f);
            if (old == null && fleet.Count >= Rules.ambulances)
            {
                return "All ambulances are in use.";
            }
            if (old != null)
            {
                VehicleService.Current.Remove(old);
            }
            return PutAtDoor() ? "An ambulance is ready in front of the hospital." : "There is no free place in front of the hospital.";
        }

        // ---------------------------------------------------------------- hitting somebody who is not here

        /// <summary>The body of somebody who logged out can be knocked out, never more than that. True when one was hit.</summary>
        public bool HitAbsent(LifePlayer player, float range)
        {
            return Homes.LeftBehindNet.Instance != null && Homes.LeftBehindNet.Instance.KnockOut(player.client, range, Rules.absent_knockout_seconds);
        }

        // ---------------------------------------------------------------- admins

        public const string Help =
              "  hospital                             who is hurt, who works there, and which beds are taken\n"
            + "  injure <name> [part] [kind] [1-3]    an injury to try things out (part: head, chest, leftarm, rightarm, leftleg, rightleg; kind: bruise, cut, break, concussion)\n"
            + "  treat <name>                         takes all injuries and sickness away\n"
            + "  makedoctor|makechief <name>          gives the job without a course\n"
            + "  townpatient [street]                 somebody of the town needs a doctor now\n"
            + "  hospitalbudget [yes|no <number>]     the money of the hospital, and what the chief asks for\n";

        public static readonly string[] Commands = { BudgetCommand, "hospital", "injure", "treat", "makedoctor", "makechief", "townpatient" };

        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == BudgetCommand)
            {
                return AnswerBudget(by, args);
            }
            if (name == "hospital")
            {
                return Report();
            }
            if (name == "townpatient")
            {
                TownPatient made = NewTownPatient(args.Count > 0 && args[0] == "street");
                life.LogAdmin(by, "townpatient");
                return made != null ? made.name + " needs a doctor" + (made.bed >= 0 ? " in " + BedName(made.bed) : " in the street") + "." : "There is no free bed.";
            }
            LifePerson who = args.Count > 0 ? life.FindPerson(args[0]) : null;
            if (who == null)
            {
                return "Use:\nhospital\ninjure <player> [part] [bruise, cut, break or concussion] [1 to 3]\ntreat <player>\nmakedoctor <player>\nmakechief <player>\ntownpatient [street]";
            }
            life.LogAdmin(by, name + " " + string.Join(" ", args));
            MedPerson p = Of(who.id);
            LifePlayer player = life.Player(life.ClientOf(who.id));
            switch (name)
            {
                case "injure":
                    BodyPart part = args.Count > 1 && Enum.TryParse(args[1], true, out BodyPart typedPart) ? typedPart : (BodyPart)life.random.Next(BodyState.Parts);
                    InjuryKind kind = args.Count > 2 && Enum.TryParse(args[2], true, out InjuryKind typedKind) ? typedKind : InjuryKind.Cut;
                    int severity = args.Count > 3 && int.TryParse(args[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out int typed) ? Mathf.Clamp(typed, 1, 3) : 2;
                    if (!Enum.IsDefined(typeof(BodyPart), part) || !Enum.IsDefined(typeof(InjuryKind), kind))
                    {
                        return "Parts: Head, Chest, LeftArm, RightArm, LeftLeg, RightLeg. Kinds: Bruise, Cut, Break, Concussion.";
                    }
                    Injury made = p.body.Add(Rules, part, kind, severity);
                    Changed(p);
                    return who.username + ": " + BodyText.Of(made) + ".";
                case "treat":
                    p.body.injuries.Clear();
                    p.body.sickness = Sickness.None;
                    owed.Remove(p.owner);
                    if (player != null && p.body.down)
                    {
                        BringRound(player, p, 100f, "You feel better.");
                    }
                    else if (player != null)
                    {
                        Raise(player.client, 100f);
                    }
                    Changed(p);
                    return who.username + " is healthy again.";
                default:
                    bool chief = name == "makechief";
                    if (life.HasJob(who.id, chief ? Jobs.Chief : Jobs.Doctor))
                    {
                        return who.username + " already has that job.";
                    }
                    JobDef other = life.GovernmentJob(who.id);
                    if (other != null && !IsStaffJob(other.id))
                    {
                        return who.username + " has another government job: " + other.name + ".";
                    }
                    if (chief)
                    {
                        long before = Chief();
                        if (before != 0)
                        {
                            NoLongerChief(before);
                        }
                        MakeChief(who.id);
                        return who.username + " is the chief of the hospital now.";
                    }
                    if (life.HasJob(who.id, Jobs.Chief))
                    {
                        NoLongerChief(who.id);
                        return who.username + " is a doctor now.";
                    }
                    Hire(who.id);
                    return who.username + " is a doctor now.";
            }
        }

        private string Report()
        {
            List<string> rows = new List<string>();
            long chief = Chief();
            rows.Add("Chief\t" + (chief != 0 ? life.Person(chief).username + ", " + PaperOf(chief).chiefDays + " days" : "nobody"));
            rows.Add("Money\t" + Economy.Money.Format(HospitalCents) + (requests.Exists(q => q.state == "open") ? ", the chief asks for more: see hospitalbudget" : string.Empty));
            rows.Add("Doctors\t" + life.With(Jobs.Doctor).Count + ", at work now " + DoctorsAtWork());
            for (int i = 0; i < life.Players.Count; i++)
            {
                BodyState body = Of(life.Players[i].owner).body;
                if (!body.down && body.injuries.Count == 0 && body.sickness == Sickness.None && life.Players[i].bed < 0)
                {
                    continue;
                }
                string text = body.down ? "on the ground" : life.Players[i].bed >= 0 ? BedName(life.Players[i].bed) : "walks";
                for (int k = 0; k < body.injuries.Count; k++)
                {
                    text += "; " + BodyText.Of(body.injuries[k]);
                }
                rows.Add(life.Person(life.Players[i].owner).username + "\t" + text + (body.sickness != Sickness.None ? "; " + BodyText.Of(body.sickness) : string.Empty));
            }
            for (int i = 0; i < townPatients.Count; i++)
            {
                rows.Add(townPatients[i].name + " (town)\t" + (townPatients[i].bed >= 0 ? BedName(townPatients[i].bed) : "in the street") + (townPatients[i].goesAt > 0d ? ", treated" : string.Empty) + "; " + CaseOf("t" + townPatients[i].id).problems[0].condition.name);
            }
            return string.Join("\n", rows);
        }
    }
}
