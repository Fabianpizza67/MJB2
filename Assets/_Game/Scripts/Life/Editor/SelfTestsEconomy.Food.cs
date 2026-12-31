using System;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.World.Interiors;

namespace CityGame.Life.EditorTools
{
    /// <summary>The supermarket of the town is dear, and still nobody goes hungry: not somebody new, and not somebody without any money.</summary>
    public static partial class SelfTestsEconomy
    {
        private static void DearSupermarket()
        {
            LifeRig rig = Real(out TestWalletService wallet, CharacterSettings.Current.starting_money_cents);
            rig.Join(Ann, Bob);
            LifeWorld life = rig.life;
            string wrong = string.Empty;
            foreach (PriceEntry p in life.config.shops.supermarket)
            {
                bool eaten = Items.Find(p.item).Eatable;
                wrong += life.ShopPrice(Jobs.Market, p) == p.cents * (eaten ? 3L : 1L) && life.Companies.MarketPrice(p.item) == p.cents ? string.Empty : " " + p.item;
            }
            foreach (PriceEntry p in life.config.shops.cafe)
            {
                wrong += life.ShopPrice(Jobs.Cafe, p) == p.cents ? string.Empty : " cafe " + p.item;
            }
            Check(wrong.Length == 0, "food in the supermarket costs three times as much; tools, the cafe and what the town pays shops of players stay:" + wrong);
            rig.desk = DeskKind.MarketTill;
            string ann = Wallets.PlayerAccount(Ann);
            long bank = wallet.GetBank(ann);
            string answer = rig.Choose(Ann, "market", "Apple");
            Check(rig.Count(Ann, "apple") == 1 && bank - wallet.GetBank(ann) == 135, "an apple costs 1.35: " + answer);
            life.TownRules.Set("test", "shops_supermarket_food_percent", "150");
            Check(life.ShopPrice(Jobs.Market, new PriceEntry { item = "apple", cents = 100 }) == 150, "the town can change it while the server runs");
            life.TownRules.Set("test", "shops_supermarket_food_percent", "300");

            // Somebody new has the food bank from the first minute.
            Check(CharacterSettings.Current.starting_money_cents < life.config.shops.food_bank_below_cents, "who is new may go to the food bank");
            string bob = Wallets.PlayerAccount(Bob);
            wallet.TryTransfer(bob, MoneyKind.Bank, ann, MoneyKind.Bank, wallet.GetBank(bob), "the test makes Bob broke");
            rig.desk = DeskKind.FoodBank;
            int meals = 0;
            while (meals < 10 && rig.Choose(Bob, "foodbank", "Take a meal") == "Enjoy your meal.")
            {
                meals++;
            }
            ItemDef food = Items.Find(life.config.shops.food_bank_food);
            ItemDef drink = Items.Find(life.config.shops.food_bank_drink);
            float eats = meals * food.hunger / 100f * life.config.needs.hunger_minutes;
            float drinks = meals * drink.thirst / 100f * life.config.needs.thirst_minutes;
            Check(meals == 3 && wallet.GetBank(bob) == 0 && wallet.GetCash(bob) == 0, "three free meals a day for somebody without a cent: " + meals);
            Check(eats >= 210f && drinks >= 210f, "that is enough for hours of playing: food for " + eats + " and water for " + drinks + " minutes, next to what somebody starts the day with");

            // Somebody with a little too much money for the food bank, who only knows the supermarket and plays four hours.
            double hunger = 24000d / life.config.needs.hunger_minutes;
            double thirst = 24000d / life.config.needs.thirst_minutes;
            long day = Cheapest(life, hunger, d => d.hunger) + Cheapest(life, thirst, d => d.thirst);
            Check(day > 0 && day <= life.config.jobs.pay_cents / 4, "four hours of playing cost at most a quarter of one day of work in the dearest shop: " + day + " of " + life.config.jobs.pay_cents);
            Check(day * 5 < life.config.shops.food_bank_below_cents, "so nobody falls through between the food bank and the shop");
        }

        /// <summary>What it costs in the supermarket to fill this much, with whatever is cheapest there.</summary>
        private static long Cheapest(LifeWorld life, double need, Func<ItemDef, float> gives)
        {
            long best = 0;
            foreach (PriceEntry p in life.config.shops.supermarket)
            {
                float fills = gives(Items.Find(p.item));
                long cost = fills > 0f ? (long)Math.Ceiling(need / fills) * life.ShopPrice(Jobs.Market, p) : 0;
                best = cost > 0 && (best == 0 || cost < best) ? cost : best;
            }
            return best;
        }
    }
}
