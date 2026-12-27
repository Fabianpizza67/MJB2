using System;
using System.Collections.Generic;
using System.Text;
using CityGame.Life;

namespace CityGame.Freight
{
    /// <summary>What an admin can see and do with orders and crates.</summary>
    public sealed partial class FreightWorld
    {
        public static readonly string[] Commands = { "freights", "endfreight", "crates" };
        public const string Help =
              "  freights                             orders between companies that are not finished\n"
            + "  endfreight <number>                  ends an order: all money goes back to where it belongs\n"
            + "  crates                               crates with goods, and where they are\n";

        public string Admin(string by, string name, List<string> args)
        {
            StringBuilder text = new StringBuilder();
            switch (name)
            {
                case "freights":
                    foreach (FreightOrder f in orders.Values)
                    {
                        text.Append(text.Length > 0 ? "\n" : string.Empty).Append(f.id).Append('\t').Append(NameOf(f.seller)).Append(" to ").Append(NameOf(f.buyer)).Append('\t').Append(Goods(f.item, f.amount)).Append(", ").Append(CityGame.Economy.Money.Format(f.Waiting)).Append(" waits. ").Append(Next(f));
                    }
                    return text.Length > 0 ? text.ToString() : "No orders.";
                case "crates":
                    foreach (Crate c in crates.Values)
                    {
                        text.Append(text.Length > 0 ? "\n" : string.Empty).Append(c.id).Append('\t').Append(Whose(c)).Append('\t').Append(ItemService.Amount(c.item, c.amount)).Append('\t')
                            .Append(c.place == CratePlace.Vehicle ? "in vehicle " + c.holder : c.place == CratePlace.Carried ? "carried by " + life.NameOf(c.holder) : "at " + Math.Round(c.at.x) + ", " + Math.Round(c.at.z));
                    }
                    return text.Length > 0 ? text.ToString() : "No crates.";
                case "endfreight":
                    FreightOrder end = args.Count > 0 ? Order(Number(args[0], 0)) : null;
                    if (end == null)
                    {
                        return "Usage: endfreight <number>. See freights.";
                    }
                    life.LogAdmin(by, "ended freight " + end.id);
                    return Close(end, "ended by an admin");
                default: return null;
            }
        }
    }
}
