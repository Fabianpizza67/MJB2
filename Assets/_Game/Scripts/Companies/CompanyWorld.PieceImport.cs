using System;
using CityGame.Economy;
using CityGame.Furniture;
using CityGame.Life;

namespace CityGame.Companies
{
    /// <summary>Finished furniture from the harbour, only for companies that make and sell furniture: "importpieces:company.b", with "a" when it is taken along.</summary>
    public sealed partial class CompanyWorld
    {
        private MenuPage PieceImportPage(LifePlayer player, string arg)
        {
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            if (c == null || !c.May(player.owner, Rights.Order) || !c.Can(Ability.Builds))
            {
                return new MenuPage { title = "Furniture", text = "The harbour only brings finished furniture to furniture companies." }.Button("Back", "back");
            }
            bool bring = parts.Length > 1 && parts[1] == "b";
            MenuPage page = new MenuPage { title = "Furniture for " + c.name };
            page.text = "In the account: " + Money.Format(Funds(c)) + ". " + Furnish.import_pieces + " of the same at a time" + (bring ? ", brought to your shop." : ", to take along.")
                + " The store of the town asks a lot more, so you can sell for less than it does. Making things yourself is cheaper still.";
            life.Housing.GroupRows(player, page, FurnitureBook.Made, d =>
            {
                ItemDef def = Items.Find(d.id);
                page.Item(d.name + ": " + Money.Format(CrateCost(def, bring)) + " for " + Furnish.import_pieces + "   (town people pay up to " + Money.Format(MarketPrice(d.id)) + ", the store asks "
                    + Money.Format(life.Housing.StorePrice(d)) + ")", "buy " + d.id, def);
            });
            return page.Button("Back", "back");
        }

        private string PieceImportAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = arg.Split('.');
            Company c = FromArg(parts[0]);
            bool bring = parts.Length > 1 && parts[1] == "b";
            if (c == null || act == "back" || !c.May(player.owner, Rights.Order) || !c.Can(Ability.Builds))
            {
                life.GoTo(c == null ? "wholesale" : "wholesale:" + c.id + (bring ? ".b" : string.Empty));
                return null;
            }
            if (Housing.HousingWorld.PickGroup(player, act) || !act.StartsWith("buy ", StringComparison.Ordinal))
            {
                return null;
            }
            string item = act.Substring(4);
            return IsPiece(item) ? BuyCrate(player, c, item, bring) : null;
        }
    }
}
