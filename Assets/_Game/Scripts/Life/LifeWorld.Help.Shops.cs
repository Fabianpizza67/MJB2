namespace CityGame.Life
{
    /// <summary>The pages of the Help app about clothes, clothing shops and grocery shops.</summary>
    public sealed partial class LifeWorld
    {
        private void HelpClothes(MenuPage page)
        {
            page.Line("You wear up to eight things: a hat, glasses, a top, a jacket, something for your legs, shoes, jewellery and a bag.");
            page.Line("Change at home: press {Player/Interact} at a closet, or at the box in your starter apartment. There you also save outfits, " + config.clothes.most_outfits
                + " at most, and put one on with one choice. You cannot change on the street.");
            page.Line("New clothes are only sold in clothing shops of players. Take something from a rack, try it on in the fitting room, and pay at the counter or the self-checkout. In the fitting room you can also put it on after you paid.");
            page.Line("Clothes wear out while you play: they get shabby, then torn, and in the end they fall apart. Dear ones last much longer than cheap ones. You get a message in time. With nothing left you walk around in your underwear.");
        }

        private void HelpClothesShop(MenuPage page)
        {
            ClothesRules clothes = config.clothes;
            page.Line("1. Start a company of the kind \"Clothing shop\" at the town hall and rent a building. The first clothes rack and the register come with it.");
            page.Line("2. Buy clothes at the wholesale desk in the harbour office: choose the kind and the colour. It comes in crates outside your front door. One has " + clothes.crate_pieces + " of the same, for about " + Whole(clothes.import_percent)
                + "% of what town people pay. Only clothing shops can buy them.");
            page.Line("3. Press {Player/Interact} at the rack to hang them up, and set a price for each colour, or for all colours of a kind at once.");
            page.Line("4. The locksmith sells more: a rack (" + Euro(clothes.rack_cents) + "), a mannequin (" + Euro(clothes.mannequin_cents) + "), a fitting room (" + Euro(clothes.fitting_room_cents)
                + ") and a self-checkout (" + Euro(config.company.self_checkout_cents) + "). Put them where you like.");
            page.Line("5. Dress the mannequins. One that wears three things or more brings " + Whole(clothes.mannequin_pull_percent) + "% more people from the town, up to three mannequins.");
            CounterRows(page);
            page.Line("Only new clothes can be sold. Town people save for something dear, so sell cheap and dear things.");
        }

        private void HelpGrocery(MenuPage page)
        {
            page.Line("1. Start a company of the kind \"Grocery shop\" at the town hall and rent a building. The first shelf and the register come with it.");
            page.Line("2. Buy goods by the crate at the wholesale desk in the harbour office. Only grocery shops get the special things: rice, pasta, olive oil, spices, chocolate, vanilla, saffron, truffles and snacks. "
                + "Restaurants need them for their best dishes, so offer them to other companies too.");
            page.Line("3. Order fresh fruit, vegetables, eggs and milk from farms of players in the Freight app. Things with 2 or 3 stars make better dishes, and people pay more for them.");
            page.Line("4. Press {Player/Interact} at a shelf to fill it from the crates in or outside the building, or from your pockets, and set the price. It is on the tag at once.");
            page.Line("5. The supermarket of the town asks " + Whole(config.shops.supermarket_food_percent) + "% of the normal price for food. You can easily be cheaper. Town people never pay more than the normal price.");
            CounterRows(page);
            page.Line("Fresh food goes off. A fridge from the locksmith keeps it good " + config.goods.fridge_factor.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " times longer.");
        }

        /// <summary>The rule that both kinds of shops have: somebody at the counter, or a machine.</summary>
        private void CounterRows(MenuPage page)
        {
            page.Line("Customers can only pay when somebody is at the counter: you, a player who is at work there, or town workers. Or buy a self-checkout: scanning takes "
                + config.company.scan_seconds.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " seconds for each thing, and it only takes bank cards.");
            page.Line("Going away? Hire town workers in the Company app. They fill the empty places from the crates in or outside the building and help customers. You only pay for the time they work. Fewer customers come while nobody of the company is online.");
        }
    }
}
