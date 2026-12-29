using System;
using System.Collections.Generic;
using System.Globalization;
using CityGame.Economy;

namespace CityGame.Life
{
    /// <summary>fines, refundfine, records, clearrecord, detentions, sentence, release and crimes.</summary>
    public sealed partial class LifeWorld
    {
        public const string LawHelp =
              "  fines [name]                         unpaid fines, or all fines of one player\n"
            + "  refundfine <number>                  takes a fine back; a paid one is paid back\n"
            + "  records <name>                       criminal record\n"
            + "  clearrecord <name>                   wipes the criminal record\n"
            + "  detentions                           who is in a cell\n"
            + "  sentence <name> <minutes> <reason>   puts somebody in prison\n"
            + "  release <name>                       lets somebody out\n"
            + "  crimes [name]                        the last crimes\n";

        private string LawAdmin(string by, string name, List<string> args)
        {
            LifePerson who = args.Count > 0 && name != "refundfine" ? FindPerson(args[0]) : null;
            if (args.Count > 0 && name != "refundfine" && who == null && name != "detentions")
            {
                return Array.IndexOf(new[] { "fines", "records", "clearrecord", "sentence", "release", "crimes" }, name) < 0 ? null : Nobody(args[0]);
            }
            switch (name)
            {
                case "fines": return FineList(who);
                case "refundfine": return args.Count == 1 && long.TryParse(args[0], out long id) ? RefundFine(by, id) : "Use:\n" + LawHelp;
                case "detentions": return DetentionList();
                case "crimes": return CrimeList(who);
            }
            if (name != "records" && name != "clearrecord" && name != "sentence" && name != "release")
            {
                return null;
            }
            if (who == null)
            {
                return "Use:\n" + LawHelp;
            }
            switch (name)
            {
                case "records": return RecordList(who);
                case "clearrecord":
                    LifeChange change = new LifeChange();
                    int gone = 0;
                    for (int i = records.Count - 1; i >= 0; i--)
                    {
                        if (records[i].owner == who.id)
                        {
                            change.Delete(LifeTables.Records, records[i].id);
                            records.RemoveAt(i);
                            gone++;
                        }
                    }
                    Store(change);
                    LogAdmin(by, "clearrecord " + who.username + " (" + gone + ")");
                    return who.username + ": " + gone + " record(s) wiped.";
                case "sentence":
                    if (args.Count < 3 || !float.TryParse(args[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float minutes) || minutes <= 0f || minutes > config.law.sentence_max_minutes)
                    {
                        return "Use: sentence <name> <minutes, at most " + config.law.sentence_max_minutes.ToString("0", CultureInfo.InvariantCulture) + "> <reason>";
                    }
                    string reason = string.Join(" ", args.GetRange(2, args.Count - 2));
                    AddRecord(who.id, "sentence", minutes.ToString("0.#", CultureInfo.InvariantCulture) + " minutes: " + reason, by);
                    Detain(who.id, reason, minutes, by, true, true);
                    LogAdmin(by, "sentence " + who.username + " " + minutes.ToString("0.#", CultureInfo.InvariantCulture) + " min: " + reason);
                    return who.username + " is in prison for " + minutes.ToString("0.#", CultureInfo.InvariantCulture) + " minutes.";
                default:
                    if (!Release(who.id, "You are free to go."))
                    {
                        return who.username + " is not in a cell.";
                    }
                    LogAdmin(by, "release " + who.username);
                    return who.username + " is free.";
            }
        }

        private static string When(DateTime at)
        {
            return DutchTime.FromUtc(at).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        }

        private string FineList(LifePerson who)
        {
            List<string> rows = new List<string>();
            for (int i = fines.Count - 1; i >= 0 && rows.Count < 60; i--)
            {
                Fine f = fines[i];
                if (who != null ? f.owner == who.id : f.status == 0)
                {
                    rows.Add(f.id + "\t" + When(f.at) + "\t" + Person(f.owner).username + "\t" + f.offence + "\t" + Money.Format(f.cents) + "\t"
                        + (f.status == 0 ? f.secondsLeft > 0f ? "open" : "too late" : f.status == 1 ? "paid" : "taken back") + "\t" + f.officer);
                }
            }
            return rows.Count == 0 ? "No fines." : string.Join("\n", rows);
        }

        private string RefundFine(string by, long id)
        {
            Fine fine = fines.Find(f => f.id == id);
            if (fine == null || fine.status == 2)
            {
                return fine == null ? "There is no fine " + id + "." : "That fine was already taken back.";
            }
            LifeChange change = new LifeChange();
            bool paid = fine.status == 1;
            if (paid && !Wallets.Service.TryTransferBundled(WalletAccounts.External, MoneyKind.Bank, OpenAccount(fine.owner), MoneyKind.Bank, fine.cents, "Fine paid back", change.money.Add))
            {
                return "The money could not be paid back.";
            }
            fine.status = 2;
            fine.closed = Now();
            Write(change, fine);
            Store(change);
            TellOwner(fine.owner, "A fine was taken back: " + OffenceName(fine.offence) + ", " + Money.Format(fine.cents) + (paid ? ". The money is on your bank account." : "."));
            Notify(fine.owner, LifeView.Phone);
            Notify(fine.owner, LifeView.Task);
            LogAdmin(by, "refundfine " + id + " " + Person(fine.owner).username + (paid ? " (paid back)" : string.Empty));
            return "Fine " + id + " of " + Person(fine.owner).username + " is taken back" + (paid ? " and paid back." : ".");
        }

        private string RecordList(LifePerson who)
        {
            List<string> rows = new List<string>();
            foreach (CrimeRecord r in records.FindAll(r => r.owner == who.id))
            {
                rows.Add(When(r.at) + "\t" + r.offence + "\t" + r.note + "\t" + r.officer);
            }
            return rows.Count == 0 ? who.username + " has no criminal record." : string.Join("\n", rows);
        }

        private string DetentionList()
        {
            List<string> rows = new List<string>();
            foreach (Detention d in detentions.FindAll(d => !d.released.HasValue))
            {
                rows.Add(Person(d.owner).username + "\t" + d.place + " cell " + d.cell + "\tuntil " + When(d.until) + "\t" + d.reason + "\t" + d.officer);
            }
            return rows.Count == 0 ? "Nobody is in a cell." : string.Join("\n", rows);
        }

        private string CrimeList(LifePerson who)
        {
            List<string> rows = new List<string>();
            for (int i = crimes.Count - 1; i >= 0 && rows.Count < 60; i--)
            {
                Crime c = crimes[i];
                if (who == null || c.actor == who.id || c.victim == who.id)
                {
                    rows.Add(When(c.at) + "\t" + c.kind + "\t" + Person(c.actor).username + "\t" + (c.victim != 0 ? Person(c.victim).username : "-") + "\t"
                        + PlaceName(new UnityEngine.Vector3(c.x, 0f, c.z)) + "\t" + c.detail);
                }
            }
            return rows.Count == 0 ? "No crimes." : string.Join("\n", rows);
        }
    }
}
