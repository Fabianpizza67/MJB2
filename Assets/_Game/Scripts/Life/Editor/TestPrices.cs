namespace CityGame.Life.EditorTools
{
    /// <summary>
    /// The numbers that the tests of the rules count with. They are fixed here, so a change of the economy does not break a test about how buying, renting or
    /// paying works. What the game really asks and pays is checked in <see cref="SelfTestsEconomy"/>.
    /// </summary>
    public static class TestPrices
    {
        public static LifeConfig Make()
        {
            LifeConfig config = new LifeConfig();
            CarTradeRules cars = config.cars;
            Set(cars, "zeppa_uno", 150000);
            Set(cars, "orvik_e", 190000);
            Set(cars, "lindro_familia", 420000);
            Set(cars, "lindro_sedan", 450000);
            Set(cars, "astrel_terra", 900000);
            Set(cars, "corvane_halden", 1150000);
            Set(cars, "corvane_eq", 1400000);
            Set(cars, "velcore_fulmine", 4000000);
            cars.registration_cents = 5000;
            cars.transfer_cents = 2500;
            config.bikes.trade_in_percent = 50f;
            config.shops.supermarket_food_percent = 100f;
            CompanyRules company = config.company;
            company.wholesale_percent = 60f;
            company.wholesale_crate_items = 10;
            company.wholesale_crates_per_day = 6;
            company.shelf_place_amount = 20;
            company.crate_place_amount = 60;
            company.npc_city_cents_per_day = 150000;
            company.npc_shop_cents_per_day = 30000;
            company.npc_shop_known_cents_per_day = 30000;
            company.npc_owner_cents_per_day = 60000;
            company.vehicle_trade_percent = 70f;
            for (int i = 0; i < company.vehicles.Length; i++)
            {
                WorkVehiclePrice v = company.vehicles[i];
                v.buy_cents = v.model == "akkra_tractor" ? 240000 : v.model == "lindro_vrachter" ? 260000 : 560000;
            }
            HousingRules homes = config.housing;
            homes.flat.rent_cents = 500;
            homes.row_house.rent_cents = 1000;
            homes.detached.rent_cents = 2500;
            homes.loan_down_percent = 10f;
            homes.loan_days = 180;
            homes.loan_base_cents = 150000;
            homes.loan_income_days = 60;
            config.theft.alarm_cents = 35000;
            config.theft.immobiliser_cents = 30000;
            config.theft.tracker_cents = 20000;
            // Companies in tests get money from nowhere; that would count as profit.
            config.income_tax.percent = 0f;
            return config;
        }

        private static void Set(CarTradeRules cars, string model, int cents)
        {
            for (int i = 0; i < cars.models.Length; i++)
            {
                if (cars.models[i].model == model)
                {
                    cars.models[i].cents = cents;
                }
            }
        }
    }
}
