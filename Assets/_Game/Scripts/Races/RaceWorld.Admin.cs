using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Economy;
using CityGame.Life;

namespace CityGame.Races
{
    /// <summary>Admin commands about races, the same for the console and the F10 panel. The caller has checked that it is an admin.</summary>
    public sealed partial class RaceWorld
    {
        public const string Help =
              "  races                                the race of now, the money in the pot and the records\n"
            + "  cancelrace                           stops the race; everybody gets fees and bets back\n"
            + "  clearlap <username> [lap|drag]       takes the records of somebody off the boards\n";

        public static readonly string[] Commands = { "races", "cancelrace", "clearlap" };

        /// <summary>Null when it is not one of these commands.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            switch (name)
            {
                case "races": return Overview();
                case "cancelrace":
                    if (Current == null)
                    {
                        return "There is no race.";
                    }
                    life.LogAdmin(by, "cancelrace " + Current.id);
                    Cancel("an admin stopped it.");
                    return "Cancelled. Everybody got the money back.";
                case "clearlap": return ClearLap(by, args);
                default: return null;
            }
        }

        private string ClearLap(string by, List<string> args)
        {
            LifePerson who = args.Count > 0 ? life.FindPerson(args[0]) : null;
            if (who == null)
            {
                return args.Count == 0 ? "Use:\n" + Help : "There is no player \"" + args[0] + "\".";
            }
            LifeChange change = new LifeChange();
            int count = 0;
            for (int i = records.Count - 1; i >= 0; i--)
            {
                if (records[i].owner == who.id && (args.Count < 2 || records[i].board == args[1]))
                {
                    change.Delete(LifeTables.RaceRecords, records[i].board, who.id);
                    records.RemoveAt(i);
                    count++;
                }
            }
            if (count > 0)
            {
                life.Store(change);
                life.LogAdmin(by, "clearlap " + who.username + (args.Count > 1 ? " " + args[1] : string.Empty));
                MakeBoard();
            }
            return count + " record(s) taken away.";
        }

        private string Overview()
        {
            StringBuilder text = new StringBuilder("Races:");
            text.Append("\nPot: ").Append(Money.Format(Wallets.Service.GetBank(Pot))).Append(", of which belongs to stakes: ").Append(Money.Format(StakesTotal()));
            if (Current == null)
            {
                text.Append("\nNo race now.");
            }
            else
            {
                text.Append("\nRace ").Append(Current.id).Append('\t').Append(Current.stage).Append('\t').Append(Current.laps).Append(" laps\tfee ").Append(Money.Format(Current.fee));
                for (int i = 0; i < Current.drivers.Count; i++)
                {
                    text.Append("\n  ").Append(life.Person(Current.drivers[i].owner).username).Append("\tlap ").Append(Current.drivers[i].laps);
                }
            }
            return text.Append('\n').Append(Board).ToString();
        }

        private long StakesTotal()
        {
            long sum = 0;
            for (int i = 0; i < stakes.Count; i++)
            {
                sum += stakes[i].cents;
            }
            return sum;
        }
    }
}
