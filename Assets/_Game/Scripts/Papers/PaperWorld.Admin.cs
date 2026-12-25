using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Papers
{
    /// <summary>Admin commands about contracts, for the console and the F10 panel.</summary>
    public sealed partial class PaperWorld
    {
        public const string Help =
              "  contracts [name]                     the last contracts, of everybody or of one player\n"
            + "  contract <number>                    who signed it, and the whole text\n"
            + "  deletecontract <number>              takes it away for good; paper copies cannot be read any more\n";

        public static readonly string[] Commands = { "contracts", "contract", "deletecontract" };

        /// <summary>Null when it is not one of these commands.</summary>
        public string Admin(string by, string name, List<string> args)
        {
            switch (name)
            {
                case "contracts": return List(args);
                case "contract":
                case "deletecontract":
                    Contract c = args.Count == 1 && long.TryParse(args[0], out long id) ? Find(id) : null;
                    return c == null ? "Give the number of a contract. contracts shows them." : name == "contract" ? Text(by, c) : Delete(by, c);
                default: return null;
            }
        }

        private string List(List<string> args)
        {
            LifePerson who = args.Count > 0 ? life.FindPerson(string.Join(" ", args)) : null;
            if (args.Count > 0 && who == null)
            {
                return "Nobody is called that.";
            }
            List<Contract> all = new List<Contract>();
            foreach (Contract c in contracts.Values)
            {
                if (who == null || c.author == who.id || c.SignerOf(who.id) != null)
                {
                    all.Add(c);
                }
            }
            all.Sort((a, b) => b.changed.CompareTo(a.changed));
            List<string> rows = new List<string>();
            for (int i = 0; i < all.Count && i < 50; i++)
            {
                rows.Add(all[i].id + "\t" + TitleOf(all[i]) + "\t" + all[i].state.ToString().ToLowerInvariant() + "\tby " + life.Person(all[i].author).username + "\t" + With(all[i], all[i].author)
                    + "\t" + DutchTime.FromUtc(all[i].changed).ToString("d-M-yyyy H:mm"));
            }
            return rows.Count > 0 ? string.Join("\n", rows) : "There are no contracts.";
        }

        /// <summary>What players agree is their own business, so it is written down who looked.</summary>
        private string Text(string by, Contract c)
        {
            life.LogAdmin(by, "contract " + c.id);
            List<string> rows = new List<string> { "Contract " + c.id + ": " + TitleOf(c) + " (" + c.state.ToString().ToLowerInvariant() + "), by " + life.Person(c.author).username };
            for (int i = 0; i < c.signers.Count; i++)
            {
                ContractSigner s = c.signers[i];
                rows.Add("Signer: " + life.Person(s.account).username + (s.at.HasValue ? ", signed as " + s.name + " on " + DutchTime.FromUtc(s.at.Value).ToString("d-M-yyyy H:mm") : ", not signed"));
            }
            // What players wrote gets a line in front, so it can never look like a signature.
            foreach (string line in c.text.Split('\n'))
            {
                rows.Add("| " + line);
            }
            return string.Join("\n", rows);
        }

        private string Delete(string by, Contract c)
        {
            contracts.Remove(c.id);
            LifeChange change = new LifeChange();
            for (int i = 0; i < c.signers.Count; i++)
            {
                change.Delete(LifeTables.ContractSigners, c.id, c.signers[i].account);
            }
            change.Delete(LifeTables.Contracts, c.id);
            if (IsDeal(c) && c.state != ContractState.Signed)
            {
                Deals?.Gone(c, change);
            }
            life.Store(change);
            CloseWindows(c.id);
            life.LogAdmin(by, "deletecontract " + c.id + " " + TitleOf(c));
            return "Contract " + c.id + " is gone.";
        }
    }
}
