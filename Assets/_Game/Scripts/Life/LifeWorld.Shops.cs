using System;
using CityGame.Economy;
using CityGame.World.Interiors;

namespace CityGame.Life
{
    /// <summary>The cafe, the supermarket and the food bank. Several people can buy at the same time: every page belongs to one player.</summary>
    public sealed partial class LifeWorld
    {
        private static readonly int[] Numbers = { 1, 2, 5 };

        private void AddShops()
        {
            AddMenu("cafe", (p, a) => CanReach(p.client, DeskKind.CafeCounter) ? Blocked(p.client) : "Walk up to the counter first.", (p, a) => ShopPage(p, Jobs.Cafe), (p, a, act, t) => ShopAct(p, Jobs.Cafe, act));
            AddMenu("market", (p, a) => CanReach(p.client, DeskKind.MarketTill) || CanReach(p.client, DeskKind.MarketShelf) ? Blocked(p.client) : "Walk up to the shelves or the till first.",
                (p, a) => ShopPage(p, Jobs.Market), (p, a, act, t) => ShopAct(p, Jobs.Market, act));
            AddMenu("foodbank", (p, a) => CanReach(p.client, DeskKind.FoodBank) ? Blocked(p.client) : "Walk up to the counter first.", (p, a) => FoodBankPage(p), (p, a, act, t) => FoodBankAct(p));
        }

        private PriceEntry[] PricesOf(string shop)
        {
            return shop == Jobs.Cafe ? config.shops.cafe : config.shops.supermarket;
        }

        /// <summary>What a player pays for one: food in the supermarket of the town is dear, so that shops of players are worth a walk.</summary>
        public long ShopPrice(string shop, PriceEntry price)
        {
            ItemDef def = Life.Items.Find(price.item);
            bool food = def != null && (def.Eatable || Kitchen.Recipes.IsIngredient(def.plain));
            return shop == Jobs.Market && food ? CompanyRules.Part(price.cents, config.shops.supermarket_food_percent) : price.cents;
        }

        private MenuPage ShopPage(LifePlayer player, string shop)
        {
            bool cafe = shop == Jobs.Cafe;
            MenuPage page = new MenuPage { title = cafe ? "Cafe De Linde" : "Supermarket" };
            bool till = cafe || CanReach(player.client, DeskKind.MarketTill);
            if (till)
            {
                WorkRows(player, shop, page);
            }
            if (player.duty == shop)
            {
                return page;
            }
            if (till)
            {
                RobRow(player, page);
            }
            page.text = cafe ? "What can I get you?" : "Take what you need and pay here." + (config.shops.supermarket_food_percent > 100f ? " Food is dear here: grocery shops of players are often cheaper." : string.Empty);
            PriceEntry[] prices = PricesOf(shop);
            for (int i = 0; i < prices.Length; i++)
            {
                ItemDef def = Life.Items.Find(prices[i].item);
                if (def == null)
                {
                    continue;
                }
                int number = def.stack == 1 ? 1 : player.buyCount;
                page.Item((number > 1 ? number + " x " : string.Empty) + def.name + "   " + Money.Format(ShopPrice(shop, prices[i]) * number), "buy " + def.id, def);
            }
            page.Button("How many at a time: " + player.buyCount, "number");
            page.Button("Pay with: " + (player.payCash ? "cash" : "bank card"), "pay");
            return page;
        }

        private string ShopAct(LifePlayer player, string shop, string act)
        {
            if (act == "number")
            {
                player.buyCount = Numbers[(Array.IndexOf(Numbers, player.buyCount) + 1) % Numbers.Length];
                return null;
            }
            if (act == "pay")
            {
                player.payCash = !player.payCash;
                return null;
            }
            if (act.StartsWith("buy ", StringComparison.Ordinal))
            {
                return Buy(player, shop, act.Substring(4), player.buyCount);
            }
            bool till = shop == Jobs.Cafe || CanReach(player.client, DeskKind.MarketTill);
            if (till && act == "rob")
            {
                return StartRobbery(player, shop);
            }
            return till ? WorkAct(player, shop, act) : "That is done at the till.";
        }

        /// <summary>One purchase: the money and the goods are one stored change, all of it or nothing.</summary>
        public string Buy(LifePlayer player, string shop, string item, int number)
        {
            PriceEntry price = Array.Find(PricesOf(shop), p => p.item == item);
            ItemDef def = Life.Items.Find(item);
            if (price == null || def == null)
            {
                return "That is not for sale here.";
            }
            number = Math.Max(1, Math.Min(def.stack == 1 ? 1 : number, config.shops.max_per_purchase));
            Pack pack = Items.PackOf(player.owner);
            bool wear = def.use == "wear" && !pack.Backpack;
            if (!wear && pack.Room(def) < number)
            {
                return "You cannot carry that: your pockets are full.";
            }
            LifeChange change = new LifeChange();
            string no = Pay(player.client, ShopPrice(shop, price) * number, player.payCash, (shop == Jobs.Cafe ? "Cafe: " : "Supermarket: ") + def.name.ToLowerInvariant(), change);
            if (no != null)
            {
                return no;
            }
            Items.Give(player.owner, item, number, change);
            Items.Done(player.owner, change);
            Bought(player, def);
            ServedAt(shop);
            return "Here you are: " + ItemService.Amount(item, number) + ".";
        }

        /// <summary>Somebody was helped: the person at the counter nods.</summary>
        public event Action<string> Served;

        private void ServedAt(string shop)
        {
            Served?.Invoke(shop);
        }

        partial void Bought(LifePlayer player, ItemDef item);

        // ---------------------------------------------------------------- the food bank

        internal long WealthOf(LifePlayer player)
        {
            string account = WalletOf(player.client);
            return Wallets.Service.GetCash(account) + Wallets.Service.GetBank(account) + Companies.MoneyOf(player.owner);
        }

        private int MealsLeft(LifePlayer player)
        {
            Citizen c = Of(player.owner);
            int taken = c.foodDay == DutchTime.Day(Now()) ? c.foodTaken : 0;
            return Math.Max(0, config.shops.food_bank_meals_per_day - taken);
        }

        private MenuPage FoodBankPage(LifePlayer player)
        {
            MenuPage page = new MenuPage
            {
                title = "Food bank", text = "For everybody who has less than " + Money.Format(config.shops.food_bank_below_cents) + " in all. A simple meal and something to drink, "
                    + config.shops.food_bank_meals_per_day + " times a day."
            };
            if (WealthOf(player) >= config.shops.food_bank_below_cents)
            {
                return page.Line("You have enough money to buy food yourself. The cafe and the supermarket are glad to see you.");
            }
            int left = MealsLeft(player);
            return left > 0 ? page.Button("Take a meal (" + left + " left today)", "meal") : page.Line("That was all for today. Come back tomorrow.");
        }

        private string FoodBankAct(LifePlayer player)
        {
            if (WealthOf(player) >= config.shops.food_bank_below_cents)
            {
                return "You have enough money to buy food yourself.";
            }
            int left = MealsLeft(player);
            if (left <= 0)
            {
                return "That was all for today.";
            }
            Pack pack = Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            ItemDef food = Life.Items.Find(config.shops.food_bank_food);
            ItemDef drink = Life.Items.Find(config.shops.food_bank_drink);
            if (food == null || drink == null || !pack.Put(food, 1, change))
            {
                return "Your pockets are full.";
            }
            if (!pack.Put(drink, 1, change))
            {
                pack.Take(food.id, 1, change);
                Items.Done(player.owner, change);
                return "Your pockets are full.";
            }
            Citizen c = Of(player.owner);
            c.foodTaken = config.shops.food_bank_meals_per_day - left + 1;
            c.foodDay = DutchTime.Day(Now());
            WriteCitizen(player.owner, change);
            Items.Done(player.owner, change);
            Bought(player, food);
            ServedAt("foodbank");
            return "Enjoy your meal.";
        }
    }
}
