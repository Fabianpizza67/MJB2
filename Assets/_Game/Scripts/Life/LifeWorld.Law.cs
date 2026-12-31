using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Fines, criminal records and the crime log. Arrests are in LifeWorld.Arrest, what officers do in LifeWorld.Police, crimes in LifeWorld.Crime.</summary>
    public sealed partial class LifeWorld
    {
        private readonly List<Fine> fines = new List<Fine>();
        private readonly List<CrimeRecord> records = new List<CrimeRecord>();
        private readonly List<Detention> detentions = new List<Detention>();
        private readonly List<Crime> crimes = new List<Crime>();
        private readonly Dictionary<long, long> stolen = new Dictionary<long, long>();
        private readonly Dictionary<long, DateTime> stolenSince = new Dictionary<long, DateTime>();
        private readonly Dictionary<long, double> cameraAgain = new Dictionary<long, double>();
        private long nextLawId = 1;
        private float saveFinesIn = 60f;

        public IReadOnlyList<Crime> Crimes => crimes;
        public IReadOnlyList<Detention> Detentions => detentions;

        private void LoadLaw(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.Fines))
            {
                fines.Add(new Fine
                {
                    id = Seen(r.Long(0)), owner = r.Long(1), offence = r.Text(2), cents = r.Long(3), place = r.Text(4), officer = r.Text(5), at = r.Time(6) ?? DateTime.UtcNow,
                    secondsLeft = r.Float(7), status = r.Int(8), closed = r.Time(9), remindIn = 30f
                });
            }
            foreach (LifeRow r in data.Rows(LifeTables.Records))
            {
                records.Add(new CrimeRecord { id = Seen(r.Long(0)), owner = r.Long(1), offence = r.Text(2), note = r.Text(3), officer = r.Text(4), at = r.Time(5) ?? DateTime.UtcNow });
            }
            foreach (LifeRow r in data.Rows(LifeTables.Detentions))
            {
                detentions.Add(new Detention
                {
                    id = Seen(r.Long(0)), owner = r.Long(1), reason = r.Text(2), officer = r.Text(3), place = r.Text(4), cell = r.Int(5), from = r.Time(6) ?? DateTime.UtcNow,
                    until = r.Time(7) ?? DateTime.UtcNow, released = r.Time(8)
                });
            }
            foreach (LifeRow r in data.Rows(LifeTables.Crimes))
            {
                crimes.Add(new Crime
                {
                    id = Seen(r.Long(0)), at = r.Time(1) ?? DateTime.UtcNow, kind = r.Text(2), x = r.Float(3), z = r.Float(4), actor = r.Long(5), victim = r.Long(6), detail = r.Text(7)
                });
            }
            crimes.Sort((a, b) => a.id.CompareTo(b.id));
            foreach (LifeRow r in data.Rows(LifeTables.Stolen))
            {
                stolen[r.Long(0)] = r.Long(2);
                stolenSince[r.Long(0)] = r.Time(1) ?? DateTime.UtcNow;
            }
        }

        private long Seen(long id)
        {
            nextLawId = Math.Max(nextLawId, id + 1);
            return id;
        }

        private static string Cut(string text, int most)
        {
            text = text ?? string.Empty;
            return text.Length > most ? text.Substring(0, most) : text;
        }

        public static string PlaceName(Vector3? where)
        {
            if (!where.HasValue)
            {
                return string.Empty;
            }
            StreetLine street = IslandData.Current.StreetAt(where.Value.x, where.Value.z, 60f);
            string district = IslandData.Current.DistrictAt(where.Value.x, where.Value.z);
            return street != null ? street.name : district.Length > 0 ? district : "the city";
        }

        private string OffenceName(string id)
        {
            OffenceEntry offence = config.Offence(id);
            return offence != null ? offence.name : id.Replace('_', ' ');
        }

        // ---------------------------------------------------------------- fines

        public List<Fine> OpenFines(long owner)
        {
            return fines.FindAll(f => f.owner == owner && f.status == 0);
        }

        /// <summary>A fine that was not paid in time: officers may arrest this person.</summary>
        public bool IsWanted(long owner)
        {
            for (int i = 0; i < fines.Count; i++)
            {
                if (fines[i].owner == owner && fines[i].status == 0 && fines[i].secondsLeft <= 0f)
                {
                    return true;
                }
            }
            return false;
        }

        private static void Write(LifeChange change, Fine f)
        {
            change.Write(LifeTables.Fines, f.id, f.owner, f.offence, f.cents, f.place, f.officer, f.at, (int)Math.Max(0f, f.secondsLeft), f.status, f.closed);
        }

        public Fine GiveFine(long owner, string offence, long cents, string place, string officer, float minutes = -1f)
        {
            Fine fine = new Fine
            {
                id = nextLawId++, owner = owner, offence = offence, cents = cents, place = Cut(place, 80), officer = Cut(officer, 90), at = Now(),
                secondsLeft = (minutes < 0f ? config.law.fine_pay_minutes : minutes) * 60f, remindIn = config.law.fine_remind_minutes * 60f
            };
            fines.Add(fine);
            LifeChange change = new LifeChange();
            Write(change, fine);
            Store(change);
            TellOwner(owner, "You got a fine: " + OffenceName(offence) + ", " + Money.Format(cents) + ". Pay it at the town hall. It is in the Fines app.");
            Notify(owner, LifeView.Phone);
            Notify(owner, LifeView.Task);
            Log("Fine " + fine.id + " for " + Person(owner).username + ": " + offence + ", " + cents + " cents, by " + officer + ".");
            return fine;
        }

        public void AddRecord(long owner, string offence, string note, string officer)
        {
            CrimeRecord record = new CrimeRecord { id = nextLawId++, owner = owner, offence = offence, note = Cut(note, 120), officer = Cut(officer, 90), at = Now() };
            records.Add(record);
            Store(new LifeChange().Write(LifeTables.Records, record.id, owner, offence, record.note, record.officer, record.at));
        }

        public string PayFine(LifePlayer player, long id)
        {
            Fine fine = fines.Find(f => f.id == id && f.owner == player.owner && f.status == 0);
            if (fine == null)
            {
                return "That fine is already closed.";
            }
            if (!CanReach(player.client, DeskKind.IdDesk))
            {
                return "Fines are paid at the desk in the town hall.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player.client, fine.cents, player.payCash, "Fine: " + OffenceName(fine.offence), change);
            if (no != null)
            {
                return no;
            }
            fine.status = 1;
            fine.closed = Now();
            Write(change, fine);
            Store(change);
            Notify(player.owner, LifeView.Phone);
            Notify(player.owner, LifeView.Task);
            return "Paid. Thank you.";
        }

        private void FinesSecond()
        {
            saveFinesIn -= 1f;
            bool save = saveFinesIn <= 0f;
            saveFinesIn = save ? 60f : saveFinesIn;
            LifeChange change = save ? new LifeChange() : null;
            for (int i = 0; i < fines.Count; i++)
            {
                Fine fine = fines[i];
                if (fine.status != 0 || !IsHere(fine.owner))
                {
                    continue;
                }
                bool running = fine.secondsLeft > 0f;
                fine.secondsLeft -= 1f;
                fine.remindIn -= 1f;
                if (running && fine.secondsLeft <= 0f)
                {
                    TellOwner(fine.owner, "You did not pay a fine in time. The police are looking for you now. Pay at the town hall.");
                    AlertPolice("Wanted for an unpaid fine: " + NameOf(fine.owner) + ".");
                    Write(change = change ?? new LifeChange(), fine);
                }
                else if (fine.remindIn <= 0f)
                {
                    List<Fine> open = OpenFines(fine.owner);
                    TellOwner(fine.owner, open.Count == 1 ? "Reminder: you have a fine of " + Money.Format(fine.cents) + " to pay at the town hall." : "Reminder: you have " + open.Count + " fines to pay at the town hall.");
                    for (int k = 0; k < open.Count; k++)
                    {
                        open[k].remindIn = config.law.fine_remind_minutes * 60f;
                    }
                }
                if (save)
                {
                    Write(change, fine);
                }
            }
            if (change != null)
            {
                Store(change);
            }
        }

        private bool IsHere(long owner)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].owner == owner)
                {
                    return true;
                }
            }
            return false;
        }

        private void AddFineMenus()
        {
            AddMenu("fines", null, (p, a) => FinesPage(p, false), (p, a, act, t) => FinesAct(p, act));
            AddMenu("payfines", (p, a) => CanReach(p.client, DeskKind.IdDesk) ? null : "Walk up to the desk first.", (p, a) => FinesPage(p, true), (p, a, act, t) => FinesAct(p, act));
        }

        private MenuPage FinesPage(LifePlayer player, bool desk)
        {
            MenuPage page = new MenuPage { title = desk ? "Town hall: fines" : "Fines" };
            List<Fine> open = OpenFines(player.owner);
            if (open.Count == 0)
            {
                page.text = "You have no fines to pay.";
                return page;
            }
            bool pays = CanReach(player.client, DeskKind.IdDesk);
            page.text = pays ? "Which fine do you want to pay?" : "Pay these at the desk in the town hall, with cash or your bank card.";
            for (int i = 0; i < open.Count; i++)
            {
                Fine f = open[i];
                page.Line(OffenceName(f.offence) + ": " + Money.Format(f.cents) + "\n" + f.place + ", " + DutchTime.FromUtc(f.at).ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                    + (f.secondsLeft > 0f ? ". Pay within " + Mathf.CeilToInt(f.secondsLeft / 60f) + " minutes of playing." : ". TOO LATE: the police are looking for you."));
                if (pays)
                {
                    page.Button("Pay " + Money.Format(f.cents), "pay " + f.id);
                }
            }
            if (pays)
            {
                page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "with");
            }
            return page;
        }

        private string FinesAct(LifePlayer player, string act)
        {
            if (act == "with")
            {
                player.payCash = !player.payCash;
                return null;
            }
            return act.StartsWith("pay ", StringComparison.Ordinal) && long.TryParse(act.Substring(4), out long id) ? PayFine(player, id) : null;
        }

        // ---------------------------------------------------------------- the crime log and the police

        internal void WriteCrime(string kind, Vector3? where, long actor, long victim, string detail)
        {
            if (kind != "gear_lost")
            {
                EndProtection(actor);
            }
            Vector3 at = where ?? Vector3.zero;
            Crime crime = new Crime { id = nextLawId++, at = Now(), kind = kind, x = at.x, z = at.z, actor = actor, victim = victim, detail = Cut(detail, 160) };
            crimes.Add(crime);
            if (crimes.Count > 1000)
            {
                crimes.RemoveRange(0, 100);
            }
            Store(new LifeChange().Write(LifeTables.Crimes, crime.id, crime.at, kind, crime.x, crime.z, actor, victim, crime.detail));
            Log("Crime " + kind + " by " + Person(actor).username + (victim != 0 ? ", victim " + Person(victim).username : string.Empty) + ": " + detail);
            if (where.HasValue && Town != null && detail != "by an officer at work")
            {
                Town.Crime(kind, at, actor);
                Crime?.Noted(kind, at, actor);
            }
        }

        /// <summary>A message on the radio of every officer at work.</summary>
        internal void AlertPolice(string text)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].duty == Jobs.Police)
                {
                    Tell(list[i].client, "Police radio: " + text);
                    Notify(list[i].owner, LifeView.Phone);
                }
            }
        }

        // ---------------------------------------------------------------- cameras

        /// <summary>A camera saw a car: the owner of the plate gets the fine. Not for the police and the ambulance on a run with the siren on, and not for a stolen car.</summary>
        public Fine CameraFine(long car, long owner, ulong driver, string offence, long cents, string place, string officer)
        {
            LifePlayer who = Player(driver);
            if (owner == 0 || cents <= 0 || stolen.ContainsKey(car) || OnSirenRun(who))
            {
                return null;
            }
            double now = Clock();
            if (cameraAgain.TryGetValue(car, out double again) && now < again)
            {
                return null;
            }
            cameraAgain[car] = now + config.law.camera_wait_seconds;
            return GiveFine(owner, offence, cents, place, officer);
        }

        public long SpeedingCents(float kmh, int limit)
        {
            OffenceEntry speeding = config.Offence("speeding");
            float over = kmh - limit - config.law.camera_margin_kmh;
            return over <= 0f || speeding == null ? 0 : Math.Min(config.law.camera_most_cents, speeding.cents + (long)over * config.law.camera_cents_per_kmh);
        }
    }
}
