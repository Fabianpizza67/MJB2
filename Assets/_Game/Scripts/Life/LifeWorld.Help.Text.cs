using System;
using CityGame.Characters;
using CityGame.Economy;
using CityGame.Vehicles;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The words of the Help app. Every amount comes from the settings that the server uses, so a page never says something old.</summary>
    public sealed partial class LifeWorld
    {
        private static string Euro(long cents)
        {
            return Money.Format(cents);
        }

        /// <summary>"Postlaan 25", from the building list of the city.</summary>
        private static string Street(string kind)
        {
            IslandBuilding b = IslandData.Current.Find(kind);
            return b != null ? b.street + " " + b.number : "see the map on your phone";
        }

        private static int Whole(float number)
        {
            return Mathf.RoundToInt(number);
        }

        private void HelpWork(MenuPage page)
        {
            JobRules jobs = config.jobs;
            page.Line("The job board hangs in the town hall, " + Street("hall") + ". Take a job there, then go to the place of the job and start work.");
            for (int i = 0; i < Jobs.All.Length; i++)
            {
                page.Line(Jobs.All[i].name + ": " + Jobs.All[i].about + " Start at " + Jobs.All[i].place + ".");
            }
            page.Line("Pay: " + Euro(jobs.pay_cents) + " for a day with " + jobs.minutes_needed + " minutes of work, growing to " + Euro(jobs.daily_cap_cents) + " at " + jobs.full_minutes
                + " minutes. That is the most for these jobs together on one day. It is on your bank account after midnight, Dutch time. When you stand still for "
                + Whole(jobs.idle_minutes) + " minutes the clock stops.");
            page.Line("You can have one job of the town at a time. An officer" + (config.cars.police_requires_licence ? " and a bus driver need" : " can start at once; a bus driver needs") + " a driving licence.");
            page.Line("After " + jobs.police_chief_after_days + " days of work an officer can become chief of police, and a doctor with " + Medical.Rules.chief_after_days
                + " days of work chief of the hospital. A chief earns more every day.");
            page.Line("What you earn above " + Euro(config.income_tax.free_cents_per_day) + " on one day is taxed.");
        }

        private void HelpCompany(MenuPage page)
        {
            Companies.HelpRules(page);
        }

        private void HelpFarm(MenuPage page)
        {
            FarmRules farm = config.farm;
            page.Line("1. Start a farm at the company desk in the town hall, and put money in its account with the Company app.");
            page.Line("2. Walk to the post of a free field in the polder, west of the canal, and press {Player/Interact}. A field costs " + Euro(farm.rent_per_day_cents)
                + " a day; one farm can have " + farm.most_fields + ".");
            page.Line("3. Choose there what grows: a crop, fruit trees, cows or chickens.");
            page.Line("4. Crops need a tractor. Rent or buy one for the farm at the car dealer. Choose its tool in the Fields app and drive slowly over the field, below "
                + Whole(farm.work_fastest_kmh) + " km/h: plough, sow, and harvest when it is ripe. Fruit is picked by hand, tree by tree.");
            page.Line("5. Animals only give something while they are fed. That is done at the post of the field, for " + Whole(farm.feed_hours) + " hours at a time.");
            page.Line("6. The harvest lies at the post. Take it with you or pack it in crates, and sell it to the harbour, to bakeries and restaurants, in your own shop or on the market. "
                + "The windmill makes flour of wheat, for " + Euro(farm.mill_fee_cents) + " each.");
            page.Line("Everything grows on when you are not here. Do not wait too long: a ripe crop rots after a while. When the rent is not paid for " + farm.rent_unpaid_days + " days the field is gone.");
        }

        private void HelpFreight(MenuPage page)
        {
            HaulRules haul = config.haul;
            RideRules rides = config.rides;
            page.Line("Trucks: the freight board is at the harbour office, " + Street("harbour") + ". You need a truck licence. The harbour hires out a truck for " + Euro(haul.rent_truck_cents)
                + " and a trailer for " + Euro(haul.rent_trailer_cents) + ". You pay a deposit of " + Whole(haul.deposit_percent) + "% of the pay, and get it back when the load arrives whole.");
            page.Line("Pay: " + Euro(haul.start_cents) + " and " + Euro(haul.per_km_cents) + " a kilometre, and more for a difficult load. At most " + Euro(haul.day_most_cents)
                + " a day for a person. Late or damaged is less.");
            page.Line("Deliveries: in the Freight app are orders between companies that look for a driver. A driving licence and a vehicle with room for crates are enough.");
            page.Line("Rides: with a driving licence and a car of your own you can drive people. Switch it on in the Rides app. A ride is " + Euro(rides.start_cents) + " and " + Euro(rides.per_km_cents)
                + " a kilometre, at least " + Euro(rides.least_cents) + ".");
        }

        private void HelpFood(MenuPage page)
        {
            NeedRules needs = config.needs;
            page.Line("The two small pictures in the corner show how full you are: food and water. From full to empty takes " + Whole(needs.hunger_minutes / 60f) + " hours of playing for food and "
                + Whole(needs.thirst_minutes / 60f) + " for water. You hear it when one gets low.");
            page.Line("With nothing left you slowly lose health. When you are well fed your health comes back faster.");
            page.Line("Eat or drink: take it in your hand with the number of its pocket ({Player/Pocket1} to {Player/Pocket6}) and press {Player/Interact}. Or choose it in your pockets ({Player/Inventory}).");
            page.Line("Buy it in Cafe De Linde, " + Street("cafe") + ", or cheaper or better at grocery shops, bakeries, restaurants and market stalls of players. The supermarket of the town always has food, but it is dear: "
                + Whole(config.shops.supermarket_food_percent) + "% of the normal price.");
            page.Line("Cook at home for the least money. With fresh ingredients of a farm (2 or 3 stars) a dish gets up to " + config.housing.home_fresh_stars + " stars, and more stars fill you more. Grocery shops sell those, and also special things like rice, spices and truffles.");
            page.Line("Little money? With less than " + Euro(config.shops.food_bank_below_cents) + " in all, the food bank, " + Street("foodbank") + ", gives you "
                + config.shops.food_bank_meals_per_day + " free meals a day.");
            page.Line("Food goes off after a while, and spoiled food can make you ill. Look in your pockets how long it is still good. In a fridge it keeps longer.");
        }

        private void HelpHealth(MenuPage page)
        {
            MedicalRules m = Medical.Rules;
            page.Line("Light damage heals by itself when nothing hurts you for a while. A wound, a broken bone or an illness keeps your health down until somebody treats it.");
            page.Line("Bleeding goes on until it is stopped: with a bandage (" + Euro(m.bandage_cents) + ") or a first aid kit (" + Euro(m.kit_cents)
                + "). Take it in your hand and press {Player/Interact}. Pills (" + Euro(m.pills_cents) + ") help against a cold, the flu and stomach ache. The pharmacy in the hospital sells them.");
            page.Line("The hospital is at " + Street("hospital") + ". Ask for a doctor at the reception. A player who works there helps you, or else the doctor of the town, which costs "
                + Whole(m.npc_extra_percent) + "% more.");
            page.Line("A bill is never more than " + Euro(m.bill_most_cents) + " and never takes your last " + Euro(m.bill_keep_cents) + ". In a hospital bed you can log out and heal while you are away.");
            page.Line("With no health left you lie on the ground. Somebody can help you with a first aid kit or bring you to the hospital. Otherwise an ambulance comes. After a few seconds you can hold {Player/Interact} to stop waiting.");
            page.Line("Is somebody else hurt? Call 112 with the 112 app, or press {Player/PersonMenu} next to them.");
            page.Line("Long in the rain outside gives you a cold or the flu.");
        }

        private void HelpCars(MenuPage page)
        {
            CarTradeRules cars = config.cars;
            HaulRules haul = config.haul;
            page.Line("Driving licence: the driving school gives a course (" + Euro(cars.course_cents) + "), then a theory test of " + cars.theory_questions + " questions, as often as you like, and a driving test ("
                + Euro(cars.test_cents) + "). " + cars.test_minor_faults + " small mistakes are fine. The licence is on your ID card.");
            page.Line("Truck licence: at the same desk, " + Euro(haul.course_cents) + " for the course and " + Euro(haul.test_cents) + " for each test. You need the driving licence first.");
            page.Line("You can drive without a licence, but when the police stop you it costs " + Euro(OffenceCents("no_licence")) + ".");
            page.Line("Buy a car at the car dealer, from another player in the Used cars app, or from a car dealer of a player. Papers and plates of a new one cost " + Euro(cars.registration_cents) + ". You can have "
                + cars.max_bought + " cars. A car loses " + cars.value_loss_percent_per_day.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "% of its value a day, and the dealer pays "
                + Whole(cars.trade_in_percent) + "% of what it is worth.");
            page.Line("Lock it with {Vehicle/Lock}. {Vehicle/EngineStart} starts the engine, {Vehicle/Seatbelt} is the seatbelt. The page with keys has all the others. Automatic or manual gears are in the settings, under the controls.");
            page.Line("Is your car stolen? Report it in the Police app.");
        }

        private void HelpFuel(MenuPage page)
        {
            VehicleEconomyConfig prices = VehicleConfigStore.Current.economy;
            page.Line("Park next to a pump, get out, walk to the pump and press {Player/Interact}. Petrol is " + Euro(prices.fuel_cents_per_litre) + " a litre. An electric car goes to a charger, "
                + Euro(prices.charge_cents_per_kwh) + " a kWh. You pay by card. Stay close: when you walk away it stops.");
            page.Line("Empty on the road? Push the car to a pump, or have it towed.");
            page.Line("Damage: garages of players repair cars, usually for less. The garage of the town only works when no player mechanic does. Park in front of it and go to the desk.");
            page.Line("A repair kit (" + Euro(prices.repair_kit_cents) + " at the garage) gets a car with a dead engine going again: {Vehicle/RepairKit}. A broken engine needs a garage.");
            page.Line("Towing is in the Tow service app. To the garage of the town it costs " + Euro(config.garage.town_tow_cents) + "; garages of players set their own price. A car out of the water costs "
                + Euro(config.water.tow_cents) + ".");
        }

        private void HelpPolice(MenuPage page)
        {
            LawRules law = config.law;
            page.Line("When the police want you to stop: pull over, stay there and wait for the officer. For something small you get a fine. Driving off makes it worse, and then more cars come.");
            page.Line("For serious crimes you are arrested. You get a cell for a while, and the time also runs when you are not playing. The police take weapons, drugs and stolen money.");
            page.Line("They can lose you when you stay out of sight long enough. They may still know your face or your car for about " + Whole(config.town.search_minutes) + " minutes.");
            page.Line("Speed cameras and cameras at red lights send the fine to the owner of the car. Up to " + law.camera_margin_kmh + " km/h too fast is let go.");
            page.Line("Fines are in the Fines app. Pay them at the desk in the town hall, " + Street("hall") + ", within " + Whole(law.fine_pay_minutes) + " minutes of playing. After that the police look for you.");
            page.Line("Show your ID card: take it in your hand, look at somebody close by and press {Player/Interact}. Only they see it. A lost card is replaced at the town hall for "
                + Euro(CharacterSettings.Current.fee_lost_id_cents) + ".");
            page.Line("Robbed or in danger? Call 112 with the 112 app. Calling for nothing costs " + Euro(OffenceCents("false_call")) + ".");
            page.Line("What it costs (speeding is more when you go faster):");
            for (int i = 0; i < law.offences.Length; i++)
            {
                if (law.offences[i].cents > 0)
                {
                    page.Line(law.offences[i].name + ": " + Euro(law.offences[i].cents) + (law.offences[i].serious ? ", and you can be arrested" : string.Empty));
                }
            }
        }
    }
}
