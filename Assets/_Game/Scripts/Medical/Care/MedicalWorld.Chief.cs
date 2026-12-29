using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>What a doctor may do. The chief decides and may do everything.</summary>
    [Flags]
    public enum StaffRight
    {
        Operate = 1,
        Scans = 2,
        StrongMedicine = 4,
        Order = 8,

        /// <summary>What a new doctor starts with.</summary>
        Usual = Operate | Scans | StrongMedicine
    }

    /// <summary>The desk of the chief: people, the duty roster, the pager, the money, the files of patients, and asking the town for more.</summary>
    public sealed partial class MedicalWorld
    {
        private const int LongestText = 150;
        private static readonly string[] Days = { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" };
        private static readonly string[] Shifts = { "free", "morning (8 to 16)", "evening (16 to 24)", "night (0 to 8)" };
        private static readonly int[] ShiftStart = { -1, 8, 16, 0 };

        private sealed class StaffCard
        {
            public long owner;
            public StaffRight rights = StaffRight.Usual;
            public string roster = "0000000";
            public int treated;
            public int mistakes;

            /// <summary>A page that came while they were away.</summary>
            public string page = string.Empty;
            public double pagedAt = -100000d;
            public string remindedAt = string.Empty;
        }

        private sealed class BudgetRequest
        {
            public long id;
            public DateTime at;
            public long owner;
            public long cents;
            public string reason;
            public string state;
            public string by;
        }

        private sealed class PatientFile
        {
            public long id;
            public DateTime at;
            public long owner;
            public string name;
            public long doctor;
            public string about;
            public string notes;
            public string mistakes;
            public string outcome;
            public long cents;
        }

        private readonly Dictionary<long, StaffCard> cards = new Dictionary<long, StaffCard>();
        private readonly List<BudgetRequest> requests = new List<BudgetRequest>();
        private readonly List<PatientFile> files = new List<PatientFile>();
        private long nextRequest = 1;
        private long nextFile = 1;
        private float rosterIn = 10f;

        private void LoadChief(LifeData data)
        {
            foreach (LifeRow r in data.Rows(CareTables.Staff))
            {
                string roster = r.Text(2) ?? string.Empty;
                cards[r.Long(0)] = new StaffCard { owner = r.Long(0), rights = (StaffRight)r.Int(1), roster = roster.Length == 7 ? roster : "0000000", treated = r.Int(3), mistakes = r.Int(4), page = r.Text(5) ?? string.Empty };
            }
            foreach (LifeRow r in data.Rows(CareTables.Requests))
            {
                requests.Add(new BudgetRequest { id = r.Long(0), at = r.Time(1) ?? life.Now(), owner = r.Long(2), cents = r.Long(3), reason = r.Text(4), state = r.Text(5), by = r.Text(6) });
                nextRequest = Math.Max(nextRequest, r.Long(0) + 1);
            }
            foreach (LifeRow r in data.Rows(CareTables.Files))
            {
                files.Add(new PatientFile { id = r.Long(0), at = r.Time(1) ?? life.Now(), owner = r.Long(2), name = r.Text(3), doctor = r.Long(4), about = r.Text(5), notes = r.Text(6), mistakes = r.Text(7), outcome = r.Text(8), cents = r.Long(9) });
                nextFile = Math.Max(nextFile, r.Long(0) + 1);
            }
            files.Sort((a, b) => a.id.CompareTo(b.id));
        }

        // ---------------------------------------------------------------- cards of the staff

        private StaffCard CardOf(long owner)
        {
            if (!cards.TryGetValue(owner, out StaffCard card))
            {
                card = new StaffCard { owner = owner };
                cards.Add(owner, card);
            }
            return card;
        }

        private void Keep(StaffCard c)
        {
            life.Store(new LifeChange().Write(CareTables.Staff, c.owner, (int)c.rights, c.roster, c.treated, c.mistakes, c.page));
        }

        public bool May(LifePlayer player, StaffRight right)
        {
            return player != null && (life.HasJob(player.owner, Jobs.Chief) || life.HasJob(player.owner, Jobs.Doctor) && (CardOf(player.owner).rights & right) != 0);
        }

        private void CountMistake(LifePlayer doctor)
        {
            StaffCard c = CardOf(doctor.owner);
            c.mistakes++;
            Keep(c);
        }

        private void CountPatient(LifePlayer doctor)
        {
            StaffCard c = CardOf(doctor.owner);
            c.treated++;
            Keep(c);
        }

        // ---------------------------------------------------------------- files of patients

        private static string Cut(string text, int longest)
        {
            return text.Length > longest ? text.Substring(0, longest) : text;
        }

        private void KeepFile(CareCase c, string outcome)
        {
            List<string> about = new List<string>();
            for (int i = 0; i < c.problems.Count; i++)
            {
                about.Add(c.problems[i].condition.name);
            }
            PatientFile f = new PatientFile
            {
                id = nextFile++, at = life.Now(), owner = c.IsPlayer ? c.Id : 0, name = Cut(c.name, 60), doctor = c.doctor, about = Cut(string.Join(", ", about), 200), notes = Cut(string.Join("\n", c.log), 4000),
                mistakes = Cut(string.Join("; ", c.mistakes), 600), outcome = outcome, cents = c.cents
            };
            files.Add(f);
            if (files.Count > CareTables.Files.newest)
            {
                files.RemoveAt(0);
            }
            life.Store(new LifeChange().Write(CareTables.Files, f.id, f.at, f.owner, f.name, f.doctor, f.about, f.notes, f.mistakes, f.outcome, f.cents));
        }

        // ---------------------------------------------------------------- the office

        private MenuPage OfficePage(LifePlayer player, string arg)
        {
            long chief = Chief();
            MenuPage page = new MenuPage { title = "Chief of the hospital" };
            if (chief != player.owner)
            {
                page.text = chief == 0 ? "The hospital has no chief now. The town keeps the store full." : life.NameOf(chief) + " is the chief of the hospital and decides who works here.";
                return page;
            }
            string[] parts = arg.Split('.');
            long.TryParse(parts.Length > 1 ? parts[1] : string.Empty, out long id);
            switch (parts[0])
            {
                case "doctor" when life.HasJob(id, Jobs.Doctor): DoctorPage(id, page); break;
                case "money": MoneyPage(page); break;
                case "files": FilesPage(page); break;
                case "file":
                    OneFile(files.Find(f => f.id == id), page);
                    return page.Button("Back", "to files");
                case "ask": AskPage(page); break;
                default: return FirstOffice(chief, page);
            }
            return page.Button("Back", "to ");
        }

        private MenuPage FirstOffice(long chief, MenuPage page)
        {
            DoctorPaper mine = PaperOf(chief);
            page.text = "Your pay: " + Money.Format(PayFor(chief, Jobs.Chief, string.Empty)) + " a day. It grows with every day you work, up to " + Money.Format(Rules.chief_most_cents)
                + ". Days as chief: " + mine.chiefDays + ". The hospital has " + Money.Format(HospitalCents) + ".";
            foreach (DoctorPaper p in papers.Values)
            {
                if (p.askedAt.HasValue)
                {
                    page.Line(life.NameOf(p.owner) + " wants to work here.");
                    page.Button("Hire " + life.NameOf(p.owner), "hire " + p.owner);
                    page.Button("Say no to " + life.NameOf(p.owner), "refuse " + p.owner, true);
                }
            }
            FillCents(false, out int low);
            page.Button("Store: supplies and medicine" + (low > 0 ? " (" + low + " things are low)" : string.Empty), "store");
            page.Button("The money of the hospital", "to money");
            page.Button("Ask the town for more money", "to ask");
            page.Button("Files of patients", "to files");
            page.Button("Page every doctor who is not at work", "pageall", true);
            List<long> doctors = life.With(Jobs.Doctor);
            page.Line(doctors.Count == 0 ? "No doctors work here yet." : "Doctors (duty roster, rights, pager):");
            for (int i = 0; i < doctors.Count; i++)
            {
                LifePlayer here = life.Player(life.ClientOf(doctors[i]));
                page.Button(life.NameOf(doctors[i]) + (here == null ? ", not in town" : AtWork(here) ? ", at work" : ", in town, not at work"), "to doctor." + doctors[i]);
            }
            return page.Button("Stop as chief and become a doctor again", "resign", true);
        }

        private void DoctorPage(long owner, MenuPage page)
        {
            DoctorPaper p = PaperOf(owner);
            StaffCard c = CardOf(owner);
            page.title = life.NameOf(owner);
            page.text = p.days + " days of work, the last on " + (p.lastDay.Length > 0 ? p.lastDay : "no day yet") + ". " + c.treated + " patients treated, " + c.mistakes + " mistakes.";
            page.Button("Page them: come to work", "page " + owner);
            Right(page, c, StaffRight.Operate, "operate");
            Right(page, c, StaffRight.Scans, "use the X-ray and the scan");
            Right(page, c, StaffRight.StrongMedicine, "give strong medicine");
            Right(page, c, StaffRight.Order, "order supplies");
            for (int d = 0; d < 7; d++)
            {
                page.Button(Days[d] + ": " + Shifts[Shift(c, d)], "shift " + d);
            }
            page.Button("Let go: " + life.NameOf(owner), "fire " + owner, true);
        }

        private static void Right(MenuPage page, StaffCard c, StaffRight right, string words)
        {
            page.Button(((c.rights & right) != 0 ? "May " : "May NOT ") + words, "right " + (int)right);
        }

        private static int Shift(StaffCard c, int day) => Mathf.Clamp(c.roster[day] - '0', 0, Shifts.Length - 1);

        private void MoneyPage(MenuPage page)
        {
            page.title = "The money of the hospital";
            page.text = "In the books: " + Money.Format(HospitalCents) + ". The town gives " + Money.Format(Care.budget_day_cents) + " a day"
                + (Lack > 0.01f ? ". That is less than normal, so bills and the pharmacy are " + Mathf.RoundToInt(Care.poor_price_percent * Lack) + " percent more expensive and deliveries are smaller." : ".");
            for (int back = 0; back < 7; back++)
            {
                string day = DutchTime.Day(life.Now().AddDays(-back));
                string line = string.Empty;
                foreach (KeyValuePair<string, long> pair in money)
                {
                    if (pair.Key.StartsWith(day + "|", StringComparison.Ordinal))
                    {
                        line += (line.Length > 0 ? ", " : string.Empty) + pair.Key.Substring(day.Length + 1) + " " + (pair.Value < 0 ? "-" + Money.Format(-pair.Value) : Money.Format(pair.Value));
                    }
                }
                if (line.Length > 0)
                {
                    page.Line(day + ": " + line);
                }
            }
        }

        private void FilesPage(MenuPage page)
        {
            page.title = "Files of patients";
            page.text = files.Count == 0 ? "No patient was treated by a doctor yet." : "The newest first. A mistake is marked with an exclamation mark.";
            for (int i = files.Count - 1; i >= 0 && i >= files.Count - 25; i--)
            {
                PatientFile f = files[i];
                page.Button((f.mistakes.Length > 0 ? "! " : string.Empty) + DutchTime.FromUtc(f.at).ToString("dd-MM HH:mm", CultureInfo.InvariantCulture) + " " + f.name + ": " + f.about.ToLowerInvariant() + ", " + f.outcome, "to file." + f.id);
            }
        }

        private void OneFile(PatientFile f, MenuPage page)
        {
            if (f == null)
            {
                page.text = "This file is gone.";
                return;
            }
            page.title = f.name;
            page.text = f.about + ". " + char.ToUpperInvariant(f.outcome[0]) + f.outcome.Substring(1) + " by " + (f.doctor != 0 ? life.NameOf(f.doctor) : "nobody") + "." + (f.cents > 0 ? " Bill: " + Money.Format(f.cents) + "." : string.Empty);
            page.Line(f.mistakes.Length > 0 ? "Mistakes: " + f.mistakes + "." : "No mistakes.");
            foreach (string line in f.notes.Split('\n'))
            {
                page.Line(line);
            }
        }

        private void AskPage(MenuPage page)
        {
            page.title = "Ask the town for money";
            page.text = "Type an amount in euros and why, for example: 500 for new plates. Until there is a council, the people who run the town answer.";
            page.input = "Amount and reason";
            page.Button("Send it", "typed ask");
            for (int i = requests.Count - 1; i >= 0 && i >= requests.Count - 8; i--)
            {
                BudgetRequest q = requests[i];
                page.Line(DutchTime.Day(q.at) + ": " + Money.Format(q.cents) + ", " + q.reason + " - " + (q.state == "open" ? "no answer yet" : q.state));
            }
        }

        private string OfficeAct(LifePlayer player, string arg, string act, string typed)
        {
            if (Chief() != player.owner)
            {
                return null;
            }
            if (act == "resign")
            {
                NoLongerChief(player.owner);
                return "You are a doctor again.";
            }
            if (act == "store")
            {
                life.GoTo("hospitalstore");
                return null;
            }
            if (act == "pageall")
            {
                return PageAll(player);
            }
            if (act == "typed ask")
            {
                return AskTown(player, typed);
            }
            string[] parts = act.Split(' ');
            if (parts[0] == "to" && parts.Length == 2)
            {
                life.GoTo(parts[1].Length > 0 ? "hospitalchief:" + parts[1] : "hospitalchief");
                return null;
            }
            if (parts.Length != 2 || !long.TryParse(parts[1], out long owner))
            {
                return null;
            }
            if (parts[0] == "right" || parts[0] == "shift")
            {
                return arg.StartsWith("doctor.", StringComparison.Ordinal) && long.TryParse(arg.Substring(7), out long who) && life.HasJob(who, Jobs.Doctor) ? ChangeCard(CardOf(who), parts[0] == "right", (int)owner) : null;
            }
            DoctorPaper p = PaperOf(owner);
            if (parts[0] == "page")
            {
                return life.HasJob(owner, Jobs.Doctor) ? PageDoctor(player, owner) ?? life.NameOf(owner) + " is paged." : null;
            }
            if (parts[0] == "fire" && life.HasJob(owner, Jobs.Doctor))
            {
                StopJob(owner, Jobs.Doctor);
                life.TellOwner(owner, "You do not work in the hospital any more.");
                life.GoTo("hospitalchief");
                return life.NameOf(owner) + " does not work here any more.";
            }
            if (!p.askedAt.HasValue)
            {
                return null;
            }
            if (parts[0] == "refuse")
            {
                p.askedAt = null;
                Keep(p);
                life.TellOwner(owner, "The chief of the hospital said no this time.");
                return "You said no.";
            }
            if (parts[0] != "hire")
            {
                return null;
            }
            if (life.GovernmentJob(owner) != null)
            {
                return "They have another government job now.";
            }
            Hire(owner);
            life.TellOwner(owner, "You are hired as a doctor! Your work clothes are in the lockers of the hospital.");
            return "Hired.";
        }

        private string ChangeCard(StaffCard c, bool right, int what)
        {
            if (right)
            {
                if (what != 1 && what != 2 && what != 4 && what != 8)
                {
                    return null;
                }
                c.rights ^= (StaffRight)what;
                life.TellOwner(c.owner, "The chief changed what you may do in the hospital.");
            }
            else
            {
                if (what < 0 || what > 6)
                {
                    return null;
                }
                char[] roster = c.roster.ToCharArray();
                roster[what] = (char)('0' + (Shift(c, what) + 1) % Shifts.Length);
                c.roster = new string(roster);
                c.remindedAt = string.Empty;
            }
            Keep(c);
            return null;
        }

        // ---------------------------------------------------------------- the pager and the roster

        /// <summary>Null when the page went out. Somebody who is not in the game reads it when they come back.</summary>
        private string PageDoctor(LifePlayer by, long owner)
        {
            StaffCard c = CardOf(owner);
            LifePlayer there = life.Player(life.ClientOf(owner));
            if (AtWork(there))
            {
                return life.NameOf(owner) + " is at work already.";
            }
            if (life.Clock() < c.pagedAt + Care.pager_seconds)
            {
                return life.NameOf(owner) + " was paged a moment ago.";
            }
            c.pagedAt = life.Clock();
            string text = "Pager: " + life.NameOf(by.owner) + " asks you to come to the hospital" + (Waiting() > 0 ? ". Patients waiting: " + Waiting() : string.Empty) + ".";
            if (there != null)
            {
                life.Tell(there.client, text);
                return null;
            }
            c.page = Cut(text, LongestText);
            Keep(c);
            return null;
        }

        private string PageAll(LifePlayer by)
        {
            int n = 0;
            List<long> doctors = life.With(Jobs.Doctor);
            for (int i = 0; i < doctors.Count; i++)
            {
                n += PageDoctor(by, doctors[i]) == null ? 1 : 0;
            }
            return n == 0 ? "Everybody is at work, or was paged a moment ago." : n == 1 ? "1 doctor is paged." : n + " doctors are paged.";
        }

        private int Waiting()
        {
            int n = 0;
            for (int i = 0; i < townPatients.Count; i++)
            {
                n += townPatients[i].goesAt == 0d ? 1 : 0;
            }
            for (int i = 0; i < life.Players.Count; i++)
            {
                n += life.Players[i].bed >= 0 && Of(life.Players[i].owner).body.NeedsDoctor ? 1 : 0;
            }
            return n;
        }

        /// <summary>For somebody who comes into the game: a page that waited for them.</summary>
        private void ReadPager(LifePlayer player)
        {
            if (!cards.TryGetValue(player.owner, out StaffCard c) || c.page.Length == 0)
            {
                return;
            }
            if (life.HasJob(player.owner, Jobs.Doctor))
            {
                life.Tell(player.client, "While you were away. " + c.page);
            }
            c.page = string.Empty;
            Keep(c);
        }

        private static int Today(DateTime dutch) => ((int)dutch.DayOfWeek + 6) % 7;

        private void RosterSecond()
        {
            if ((rosterIn -= 1f) > 0f)
            {
                return;
            }
            rosterIn = 30f;
            DateTime dutch = DutchTime.FromUtc(life.Now());
            string day = DutchTime.Day(life.Now());
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer player = life.Players[i];
                if (!cards.TryGetValue(player.owner, out StaffCard c) || c.remindedAt == day || !life.HasJob(player.owner, Jobs.Doctor) || IsStaffJob(player.duty))
                {
                    continue;
                }
                int shift = Shift(c, Today(dutch));
                if (shift > 0 && dutch.Hour >= ShiftStart[shift] && dutch.Hour < ShiftStart[shift] + 8)
                {
                    c.remindedAt = day;
                    life.Tell(player.client, "Duty roster of the hospital: you have the " + Shifts[shift] + " shift today.");
                }
            }
        }

        /// <summary>What a doctor sees of their own at the lockers.</summary>
        private void CardRows(LifePlayer player, MenuPage page)
        {
            StaffCard c = CardOf(player.owner);
            string roster = string.Empty;
            for (int d = 0; d < 7; d++)
            {
                roster += Shift(c, d) > 0 ? (roster.Length > 0 ? ", " : string.Empty) + Days[d].ToLowerInvariant() + " " + Shifts[Shift(c, d)] : string.Empty;
            }
            page.Line(roster.Length > 0 ? "Your duty roster: " + roster + "." : "You have no fixed days on the duty roster.");
            page.Line("You treated " + c.treated + " patients and made " + c.mistakes + " mistakes.");
            page.Button("Store: supplies and medicine", "store");
            page.Button("Medical handbook", "book");
        }

        // ---------------------------------------------------------------- asking the town for money

        private string AskTown(LifePlayer player, string typed)
        {
            string text = (typed ?? string.Empty).Trim();
            int space = text.IndexOf(' ');
            if (space < 0 || !Money.TryParseEuros(text.Substring(0, space), out long cents) || cents < 100)
            {
                return "Type an amount, a space, and why. For example: 500 for new plates";
            }
            if (cents > Care.request_most_cents)
            {
                return "You can ask for " + Money.Format(Care.request_most_cents) + " at once at most.";
            }
            if (requests.Exists(q => q.state == "open"))
            {
                return "The town still has to answer the last one.";
            }
            BudgetRequest made = new BudgetRequest { id = nextRequest++, at = life.Now(), owner = player.owner, cents = cents, reason = Cut(text.Substring(space + 1).Trim(), LongestText), state = "open", by = string.Empty };
            requests.Add(made);
            Write(made);
            LifeWorld.Log("The chief of the hospital asks for " + Money.Format(cents) + ". Answer: hospitalbudget yes " + made.id + " or hospitalbudget no " + made.id);
            return "Your request is sent.";
        }

        private void Write(BudgetRequest q, LifeChange change = null)
        {
            LifeChange own = change ?? new LifeChange();
            own.Write(CareTables.Requests, q.id, q.at, q.owner, q.cents, q.reason, q.state, q.by);
            if (change == null)
            {
                life.Store(own);
            }
        }

        public const string BudgetCommand = "hospitalbudget";

        /// <summary>For admins, as long as there is no council: "hospitalbudget", "hospitalbudget yes 3", "hospitalbudget no 3".</summary>
        private string AnswerBudget(string by, List<string> args)
        {
            if (args.Count == 0)
            {
                List<string> rows = new List<string> { "Money of the hospital\t" + Money.Format(HospitalCents), "Budget for a day\t" + Money.Format(Care.budget_day_cents) + " (rule medical_budget_day_cents)" };
                for (int i = requests.Count - 1; i >= 0 && rows.Count < 14; i--)
                {
                    rows.Add("Request " + requests[i].id + "\t" + Money.Format(requests[i].cents) + ", " + requests[i].reason + ": " + requests[i].state);
                }
                return string.Join("\n", rows);
            }
            BudgetRequest q = args.Count == 2 && long.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? requests.Find(r => r.id == id) : null;
            bool yes = args[0] == "yes";
            if (q == null || !yes && args[0] != "no")
            {
                return "Use: " + BudgetCommand + ", " + BudgetCommand + " yes <number> or " + BudgetCommand + " no <number>";
            }
            if (q.state != "open")
            {
                return "That request was answered already: " + q.state + ".";
            }
            q.state = yes ? "yes" : "no";
            q.by = Cut(by ?? string.Empty, 60);
            LifeChange change = new LifeChange();
            Write(q, change);
            if (yes)
            {
                Earn(change, "extra", q.cents);
            }
            life.Store(change);
            life.LogAdmin(by, BudgetCommand + " " + q.state + " " + q.id);
            life.TellOwner(q.owner, yes ? "The town said yes: the hospital gets " + Money.Format(q.cents) + "." : "The town said no to " + Money.Format(q.cents) + " for the hospital.");
            return yes ? "The hospital got " + Money.Format(q.cents) + "." : "You said no.";
        }
    }
}
