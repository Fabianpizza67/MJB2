using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>
    /// The charts of all patients: how they do from second to second, sudden emergencies, a heart that stops, and what a treatment does. People of the town
    /// can die. Players cannot: they heal slower and pay more.
    /// </summary>
    public sealed partial class MedicalWorld
    {
        private const float DoctorNear = 9f;

        private readonly Dictionary<string, CareCase> cases = new Dictionary<string, CareCase>();
        private readonly List<CareCase> walk = new List<CareCase>();

        public CareRules Care => life.config.care;

        /// <summary>The chart of a patient, made when it is not there yet.</summary>
        public CareCase CaseOf(string who)
        {
            if (!cases.TryGetValue(who, out CareCase c))
            {
                if (!FindPatient(who, out _, out string name, out _))
                {
                    return null;
                }
                c = CareCase.Make(who, name, long.Parse(who.Substring(1)));
                cases.Add(who, c);
            }
            if (c.IsPlayer)
            {
                Follow(c, Of(c.Id).body);
            }
            return c;
        }

        /// <summary>The chart of a player has what is on their body now: a second fall adds something, and what healed goes away.</summary>
        private static void Follow(CareCase c, BodyState body)
        {
            for (int i = c.problems.Count - 1; i >= 0; i--)
            {
                Problem p = c.problems[i];
                bool there = p.injury != null ? body.injuries.Contains(p.injury) && (p.solved || !p.injury.treated) : p.sickness == body.sickness;
                if (!there || !p.solved && p.injury != null && ConditionBook.Of(p.injury) != p.condition)
                {
                    c.problems.RemoveAt(i);
                }
            }
            for (int i = 0; i < body.injuries.Count; i++)
            {
                Injury injury = body.injuries[i];
                if (!injury.treated && !c.problems.Exists(p => p.injury == injury))
                {
                    c.problems.Add(new Problem { condition = ConditionBook.Of(injury), injury = injury });
                    c.closed = false;
                }
                else if (!injury.treated && c.problems.Exists(p => p.injury == injury && p.solved))
                {
                    // Hurt again at the same place.
                    c.problems.RemoveAll(p => p.injury == injury);
                    c.problems.Add(new Problem { condition = ConditionBook.Of(injury), injury = injury });
                    c.closed = false;
                }
            }
            Condition sick = ConditionBook.Of(body.sickness);
            if (sick != null && !c.problems.Exists(p => p.injury == null && p.sickness == body.sickness))
            {
                c.problems.Add(new Problem { condition = sick, sickness = body.sickness });
                c.closed = false;
            }
        }

        // ---------------------------------------------------------------- every second

        private void CareSecond()
        {
            if (cases.Count == 0)
            {
                return;
            }
            walk.Clear();
            walk.AddRange(cases.Values);
            double now = life.Clock();
            bool anybody = DoctorsAtWork() > 0;
            for (int i = 0; i < walk.Count; i++)
            {
                CareCase c = walk[i];
                if (!FindPatient(c.who, out _, out _, out Vector3 at))
                {
                    cases.Remove(c.who);
                    continue;
                }
                if (c.IsPlayer)
                {
                    MedPerson p = Of(c.Id);
                    Follow(c, p.body);
                    int bed = BedOf(c);
                    bool stays = c.movingTo >= 0 || c.Arrest || c.run != null || bed >= 0 && Special(HospitalPlaces.KindOf(bed));
                    if (!stays && (c.closed || !p.body.NeedsDoctor && !p.body.down))
                    {
                        // Healed, or treated by the doctor of the town.
                        cases.Remove(c.who);
                        continue;
                    }
                }
                Moving(c, now);
                BackFromSpecial(c, now);
                Worse(c, at, now, anybody);
            }
        }

        private bool DoctorClose(Vector3 at)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer player = life.Players[i];
                Vector3? there = AtWork(player) ? life.Where(player.client) : null;
                if (there.HasValue && (there.Value - at).sqrMagnitude < DoctorNear * DoctorNear)
                {
                    return true;
                }
            }
            return false;
        }

        private void Worse(CareCase c, Vector3 at, double now, bool anybody)
        {
            if (c.closed || !c.seen)
            {
                return;
            }
            LifePlayer player = c.IsPlayer ? life.Player(life.ClientOf(c.Id)) : null;
            if (c.Arrest)
            {
                if (now >= c.arrestUntil)
                {
                    HeartLost(c, player);
                }
                return;
            }
            if (c.Solved || !anybody || c.IsPlayer && (player == null || player.bed < 0 || Of(c.Id).townDoctorUntil > 0d))
            {
                c.emergency = null;
                return;
            }
            bool close = DoctorClose(at);
            float worse = Care.worse_per_minute * c.Danger / 60f * (close ? 1f : Care.worse_alone) * (c.oxygen ? Care.worse_helped : 1f) * (c.drip ? Care.worse_helped : 1f);
            c.strength -= c.run != null ? worse * 0.4f : worse;
            if (c.emergency != null)
            {
                if (now >= c.emergency.until)
                {
                    c.emergency = null;
                    c.strength -= Care.emergency_points;
                    c.Note(life.Now(), "The emergency was not solved in time");
                    Refresh(c);
                }
            }
            else if (close && c.run == null && c.Danger > 0 && life.random.NextDouble() * 100d < Care.emergency_percent * c.Danger / 60f)
            {
                Sudden(c, Emergency.Kinds[life.random.Next(Emergency.Kinds.Length)]);
            }
            if (c.strength <= 0f)
            {
                HeartStops(c);
            }
        }

        private void Sudden(CareCase c, Emergency kind)
        {
            c.emergency = kind.Copy(life.Clock() + Care.emergency_seconds);
            c.monitor = true;
            c.Note(life.Now(), "Emergency: " + kind.see);
            TellDoctors(c, "Alarm! " + c.name + ": " + kind.see);
            Refresh(c);
        }

        private void HeartStops(CareCase c)
        {
            c.strength = 0f;
            c.emergency = null;
            c.arrestUntil = life.Clock() + Care.arrest_seconds;
            c.shockable = life.random.NextDouble() < 0.6d;
            c.revived = 0f;
            c.monitor = true;
            c.Note(life.Now(), "The heart stopped");
            TellDoctors(c, "The heart of " + c.name + " stopped! Push on the chest, now!");
            foreach (Treatment t in treatments.Values)
            {
                if (t.who == c.who)
                {
                    t.tab = string.Empty;
                    t.game = null;
                    t.hands = null;
                }
            }
            Refresh(c);
        }

        private void HeartBeats(CareCase c)
        {
            c.arrestUntil = 0d;
            c.strength = 40f;
            c.Note(life.Now(), "The heart beats again");
            Refresh(c);
        }

        /// <summary>Nobody got the heart going in time.</summary>
        private void HeartLost(CareCase c, LifePlayer player)
        {
            c.arrestUntil = 0d;
            c.run = null;
            if (c.IsPlayer)
            {
                // Nobody who plays dies here: a whole team comes running, but it takes long to get over it, and it costs money.
                c.strength = 55f;
                c.heal = Mathf.Min(Care.mistake_heal_most, c.heal * Care.saved_heal_factor);
                c.mistakes.Add("The heart stood still too long");
                Bill(c, Care.bill_saved_cents);
                c.Note(life.Now(), "The team brought them back at the last moment");
                TellDoctors(c, "The whole team ran in and brought " + c.name + " back at the last moment. They will need much longer to heal.");
                if (player != null)
                {
                    life.Tell(player.client, "Your heart stood still. The team brought you back, but you will need longer to heal.");
                }
                Refresh(c);
                return;
            }
            TownPatient t = townPatients.Find(p => "t" + p.id == c.who);
            c.Note(life.Now(), "Died");
            TellDoctors(c, c.name + " died. Read in the file what happened, it can help the next one.");
            CloseCase(c, "died");
            if (t != null)
            {
                Gone(t);
            }
            cases.Remove(c.who);
        }

        /// <summary>Doctors who are with this patient, and otherwise all of them.</summary>
        private void TellDoctors(CareCase c, string text)
        {
            bool told = false;
            foreach (Treatment t in treatments.Values)
            {
                if (t.who == c.who && AtWork(life.Player(t.doctor)))
                {
                    life.Tell(t.doctor, text);
                    told = true;
                }
            }
            for (int i = 0; !told && i < life.Players.Count; i++)
            {
                if (AtWork(life.Players[i]))
                {
                    life.Tell(life.Players[i].client, text);
                }
            }
        }

        /// <summary>Something changed that the doctors have to see at once; their window also asks by itself every few seconds.</summary>
        private void Refresh(CareCase c)
        {
            if (c.IsPlayer)
            {
                ShowPatient(c.who);
            }
        }

        // ---------------------------------------------------------------- what a treatment does

        /// <summary>A mistake: they get weaker, a player heals slower, and it is in the file.</summary>
        private void Mistake(CareCase c, LifePlayer doctor, string what, float times = 1f)
        {
            c.strength = Mathf.Max(0f, c.strength - Care.mistake_points * times);
            c.heal = Mathf.Min(Care.mistake_heal_most, c.heal * (1f + Care.mistake_heal_percent * 0.01f * times));
            c.mistakes.Add(what);
            c.Note(life.Now(), "Mistake: " + what);
            CountMistake(doctor);
            if (c.strength <= 0f && !c.Arrest)
            {
                HeartStops(c);
            }
        }

        private static bool Fits(string planned, string act)
        {
            if (planned == act)
            {
                return true;
            }
            Medicine m = act.StartsWith("med:", StringComparison.Ordinal) ? MedicineBook.Find(act.Substring(4)) : null;
            return m != null && planned.StartsWith("med:", StringComparison.Ordinal) && Array.IndexOf(m.insteadOf, planned.Substring(4)) >= 0;
        }

        private static bool Wanted(CareCase c, string act)
        {
            return c.problems.Exists(p => !p.solved && Array.Exists(p.condition.plan, a => !p.done.Contains(a) && Fits(a, act)));
        }

        /// <summary>One thing was done, with this quality (0 to 1). Says what it changed, or null when nobody needed it.</summary>
        private string Apply(CareCase c, LifePlayer doctor, string act, float quality)
        {
            string said = null;
            if (c.emergency != null && Array.IndexOf(c.emergency.right, act) >= 0)
            {
                c.emergency = null;
                c.strength = Mathf.Min(100f, c.strength + 10f);
                c.Note(life.Now(), "Emergency solved");
                said = "That was it! The numbers come back.";
            }
            for (int i = 0; i < c.problems.Count; i++)
            {
                Problem p = c.problems[i];
                int step = p.solved ? -1 : Array.FindIndex(p.condition.plan, a => !p.done.Contains(a) && Fits(a, act));
                if (step < 0)
                {
                    continue;
                }
                bool skipped = false;
                for (int k = 0; k < step; k++)
                {
                    skipped |= !p.done.Contains(p.condition.plan[k]);
                }
                p.done.Add(p.condition.plan[step]);
                p.quality += skipped ? quality * 0.75f : quality;
                c.strength = Mathf.Min(100f, c.strength + 8f);
                said = (said != null ? said + " " : string.Empty) + (skipped ? "It helps, but something else should have come first." : "It helps.");
                if (p.done.Count == p.condition.plan.Length)
                {
                    said += " " + SolvedNow(c, p, doctor);
                }
                break;
            }
            return said;
        }

        /// <summary>Everything against one problem is done.</summary>
        private string SolvedNow(CareCase c, Problem p, LifePlayer doctor)
        {
            p.solved = true;
            bool knew = c.Diagnosed(p.condition);
            float skill = Mathf.Clamp01(p.quality / p.condition.plan.Length * (knew ? 1f : 0.8f));
            c.Note(life.Now(), "Treated: " + p.condition.name + " (" + Mathf.RoundToInt(skill * 100f) + " of 100)");
            c.doctor = doctor.owner;
            string text;
            int cents = 0;
            if (c.IsPlayer)
            {
                BodyState body = Of(c.Id).body;
                bool serious = p.injury != null && p.injury.Serious;
                cents = Priced(serious ? Rules.bill_serious_cents : Rules.bill_minor_cents);
                if (p.injury != null)
                {
                    float factor = Mathf.Lerp(Rules.skill_worst_factor, Rules.skill_best_factor, Mathf.InverseLerp(Rules.skill_needed, 1f, skill));
                    BodyState.Treat(Rules, p.injury, Mathf.Min(Care.mistake_heal_most, factor * c.heal));
                    text = p.condition.name + ": done. Healed in " + BodyText.Minutes(p.injury.left) + ".";
                }
                else
                {
                    body.sickness = Sickness.None;
                    text = p.condition.name + ": cured.";
                }
            }
            else
            {
                text = p.condition.name + ": treated.";
            }
            text = (skill >= 0.9f ? "Perfect work. " : skill >= 0.65f ? "Good work. " : "It holds, but it could have been better. ") + text + (knew ? string.Empty : " You never wrote down the right diagnosis.");
            bool all = c.Solved;
            if (all)
            {
                CloseCase(c, "treated");
            }
            Treated(doctor, c.who, p.condition.name.ToLowerInvariant(), skill, cents);
            return text;
        }

        /// <summary>The bill of a player grows; for somebody of the town the town pays at the end.</summary>
        private void Bill(CareCase c, int cents)
        {
            if (c.IsPlayer && cents > 0)
            {
                c.cents += Priced(cents);
                Owe(Of(c.Id), Priced(cents));
            }
        }

        private void CloseCase(CareCase c, string outcome)
        {
            if (c.closed)
            {
                return;
            }
            c.closed = true;
            c.emergency = null;
            KeepFile(c, outcome);
        }

        // ---------------------------------------------------------------- from room to room

        private int BedOf(CareCase c)
        {
            if (c.IsPlayer)
            {
                LifePlayer player = life.Player(life.ClientOf(c.Id));
                return player != null ? player.bed : -1;
            }
            TownPatient t = townPatients.Find(p => "t" + p.id == c.who);
            return t != null ? t.bed : -1;
        }

        /// <summary>Somebody of the hospital comes and pushes the bed.</summary>
        private string Push(CareCase c, BedKind kind)
        {
            int bed = FreeBed(kind, 0);
            if (bed < 0)
            {
                return "That room is taken. Wait a moment, or help the patient there first.";
            }
            c.movingTo = bed;
            c.movingUntil = life.Clock() + Care.porter_seconds;
            c.Note(life.Now(), "To " + BedName(bed));
            if (c.IsPlayer)
            {
                MedPerson p = Of(c.Id);
                p.note = "Your bed is pushed to " + BedName(bed) + ".";
                life.Notify(p.owner, LifeView.Body);
            }
            return "A nurse pushes the bed to " + BedName(bed) + ". Walk along, they are there in " + Mathf.RoundToInt(Care.porter_seconds) + " seconds.";
        }

        private void Moving(CareCase c, double now)
        {
            if (c.movingTo < 0 || now < c.movingUntil)
            {
                return;
            }
            int bed = c.movingTo;
            c.movingTo = -1;
            if (!IsFree(bed))
            {
                bed = FreeBed(HospitalPlaces.KindOf(bed), 0);
            }
            if (bed >= 0)
            {
                PutInBed(c, bed);
            }
        }

        private void PutInBed(CareCase c, int bed)
        {
            c.specialSince = life.Clock();
            if (c.IsPlayer)
            {
                LifePlayer player = life.Player(life.ClientOf(c.Id));
                if (player == null || player.bed < 0)
                {
                    return;
                }
                MedPerson p = Of(c.Id);
                player.bed = bed;
                p.note = string.Empty;
                life.Place(player.client, HospitalPlaces.BesideBed(bed, out float turn), turn);
                Changed(p);
                return;
            }
            TownPatient t = townPatients.Find(p => "t" + p.id == c.who);
            if (t == null)
            {
                return;
            }
            life.Town.LetGo(t.agent);
            t.car = null;
            t.bed = bed;
            t.place = HospitalPlaces.Bed(bed, out float yaw);
            t.agent = life.Town.LieInBed(t.place, yaw);
            TaskForDoctors();
        }

        private static bool Special(BedKind kind)
        {
            return kind == BedKind.Surgery || kind == BedKind.Plaster || kind == BedKind.XRay || kind == BedKind.Scanner;
        }

        /// <summary>A patient who is done, or who is left alone, does not keep the only X-ray table.</summary>
        private void BackFromSpecial(CareCase c, double now)
        {
            int bed = BedOf(c);
            if (bed < 0 || c.movingTo >= 0 || !Special(HospitalPlaces.KindOf(bed)))
            {
                c.specialSince = now;
                return;
            }
            if (c.run != null || !c.closed && DoctorClose(HospitalPlaces.Bed(bed, out _)))
            {
                c.specialSince = now;
                return;
            }
            if (now < c.specialSince + (c.closed ? 20d : Care.special_minutes * 60d))
            {
                return;
            }
            bool operated = HospitalPlaces.KindOf(bed) == BedKind.Surgery;
            int free = FreeBed(operated ? BedKind.Recovery : BedKind.Ward, 0);
            free = free >= 0 ? free : FreeBed(false);
            if (free >= 0)
            {
                PutInBed(c, free);
            }
        }
    }
}
