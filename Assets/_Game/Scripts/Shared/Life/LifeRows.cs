using System;
using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Life
{
    /// <summary>A table of the daily life part of the game. The first <see cref="keys"/> columns are its primary key. Names only come from here, never from a player.</summary>
    public sealed class LifeTable
    {
        public readonly string name;
        public readonly int keys;
        public readonly string[] columns;

        /// <summary>A row may be written only once: a second one with the same key makes the whole change fail (paying twice).</summary>
        public readonly bool once;

        /// <summary>Read at the start: only the newest rows (0 = all).</summary>
        public readonly int newest;

        public LifeTable(string name, int keys, bool once, int newest, params string[] columns)
        {
            this.name = name;
            this.keys = keys;
            this.once = once;
            this.newest = newest;
            this.columns = columns;
        }
    }

    public static class LifeTables
    {
        // Migration 012.
        public static readonly LifeTable Citizens = new LifeTable("citizen_life", 1, false, 0,
            "account_id", "hunger", "thirst", "online_seconds", "backpack", "kits_moved", "food_day", "food_taken", "unprotected");
        public static readonly LifeTable Slots = new LifeTable("item_slots", 2, false, 0, "account_id", "slot", "item", "amount", "mark");
        public static readonly LifeTable Drops = new LifeTable("dropped_items", 1, false, 0, "id", "item", "amount", "x", "y", "z", "dropped_at", "mark");

        // Migration 013.
        public static readonly LifeTable Jobs = new LifeTable("job_members", 2, false, 0, "account_id", "job", "since");
        public static readonly LifeTable Duty = new LifeTable("duty_days", 3, false, 0, "account_id", "job", "duty_day", "seconds", "paid");
        public static readonly LifeTable Pay = new LifeTable("pay_ledger", 3, true, 2000, "account_id", "job", "duty_day", "amount_cents", "paid_at", "forced_by");

        // Migration 014.
        public static readonly LifeTable Fines = new LifeTable("fines", 1, false, 0,
            "id", "account_id", "offence", "amount_cents", "place", "officer", "issued_at", "seconds_left", "status", "closed_at");
        public static readonly LifeTable Records = new LifeTable("criminal_records", 1, false, 0, "id", "account_id", "offence", "note", "officer", "at");
        public static readonly LifeTable Detentions = new LifeTable("detentions", 1, false, 0,
            "id", "account_id", "reason", "officer", "place", "cell", "started_at", "until_at", "released_at");
        public static readonly LifeTable Crimes = new LifeTable("crime_log", 1, false, 1000,
            "id", "at", "kind", "x", "z", "actor_id", "victim_id", "detail");
        public static readonly LifeTable Stolen = new LifeTable("stolen_vehicles", 1, false, 0, "vehicle_id", "since", "thief_id");
        public static readonly LifeTable Gear = new LifeTable("gear_out", 2, false, 0, "account_id", "item", "amount");

        // Migration 015.
        public static readonly LifeTable FirstHour = new LifeTable("first_hour", 1, false, 0, "account_id", "steps", "arrived", "started_at");

        // Migration 016.
        public static readonly LifeTable Companies = new LifeTable("companies", 1, false, 0,
            "id", "owner_id", "name", "icon", "colour", "colour_b", "founded_at", "frozen", "listed", "box_paid", "kind", "newcomer_role", "closed", "owed_from");
        public static readonly LifeTable CompanyStaff = new LifeTable("company_staff", 2, false, 0,
            "company_id", "account_id", "state", "pay_cents", "rights", "since", "role_id", "day_cents");
        public static readonly LifeTable CompanyKeys = new LifeTable("company_keys", 2, false, 0, "company_id", "account_id", "amount");
        public static readonly LifeTable Premises = new LifeTable("company_premises", 1, false, 0,
            "building", "company_id", "since", "rent_day", "unpaid_days", "is_open", "open_from", "open_until");
        public static readonly LifeTable Fittings = new LifeTable("company_fittings", 1, false, 0, "id", "company_id", "kind", "x", "z", "turn", "placed");
        public static readonly LifeTable Stock = new LifeTable("company_stock", 2, false, 0, "fitting_id", "place", "item", "amount", "price_cents", "mark");
        public static readonly LifeTable Boxes = new LifeTable("company_boxes", 3, false, 0, "company_id", "place", "item", "amount", "mark");
        public static readonly LifeTable Orders = new LifeTable("company_orders", 1, false, 0, "id", "company_id", "item", "amount", "paid_cents", "ordered_at", "due_at");
        public static readonly LifeTable Bought = new LifeTable("company_bought", 2, false, 0, "company_id", "item", "day", "crates");
        public static readonly LifeTable CompanyDays = new LifeTable("company_days", 2, false, 0,
            "company_id", "day", "npc_cents", "player_cents", "sales", "tax_cents", "wages_cents", "wholesale_cents", "rent_cents");
        public static readonly LifeTable Owed = new LifeTable("company_owed", 3, false, 0, "company_id", "account_id", "day", "amount_cents");
        public static readonly LifeTable CompanyLedger = new LifeTable("company_ledger", 1, true, 4000,
            "id", "company_id", "at", "kind", "amount_cents", "tax_cents", "account_id", "detail");
        public static readonly LifeTable TownLedger = new LifeTable("town_ledger", 1, true, 1000, "id", "at", "kind", "amount_cents", "company_id", "detail");

        // Migration 017.
        public static readonly LifeTable CarPapers = new LifeTable("car_papers", 1, false, 0, "vehicle_id", "new_cents", "bought_at");
        public static readonly LifeTable CarAdverts = new LifeTable("car_adverts", 1, false, 0, "vehicle_id", "seller_id", "price_cents", "since");
        public static readonly LifeTable CarSales = new LifeTable("car_sales", 1, true, 1000,
            "id", "at", "kind", "plate", "model", "seller_id", "buyer_id", "price_cents", "fee_cents");
        public static readonly LifeTable Licences = new LifeTable("driving_licences", 1, false, 0, "account_id", "course_at", "theory_at", "issued_at", "revoked_at");
        public static readonly LifeTable Stations = new LifeTable("filling_stations", 1, false, 0, "station_id", "owner_id", "litres", "kwh", "earned_cents");
        public static readonly LifeTable DrivingTests = new LifeTable("driving_tests", 1, false, 0, "vehicle_id", "account_id", "paid_cents", "started_at");

        // Migration 036.
        public static readonly LifeTable CarGuards = new LifeTable("car_guards", 1, false, 0,
            "vehicle_id", "alarm", "immobiliser", "tracker", "last_at", "last_by", "taken_by", "taken_at", "held", "fee_cents");
        public static readonly LifeTable CarThefts = new LifeTable("car_thefts", 1, true, 1000, "id", "at", "kind", "vehicle_id", "owner_id", "thief_id", "amount_cents");

        // Migration 019.
        public static readonly LifeTable Boats = new LifeTable("boats", 1, false, 0,
            "id", "owner_id", "model", "paint", "fuel", "x", "z", "yaw", "locked", "sunk", "price_cents", "bought_at");
        public static readonly LifeTable BoatKeys = new LifeTable("boat_keys", 2, false, 0, "boat_id", "account_id");
        public static readonly LifeTable BoatRentals = new LifeTable("boat_rentals", 1, false, 0, "account_id", "model", "minute_cents", "paid_until");
        public static readonly LifeTable RaceStakes = new LifeTable("race_stakes", 3, false, 0, "race_id", "account_id", "kind", "on_id", "amount_cents", "placed_at");
        public static readonly LifeTable RaceRecords = new LifeTable("race_records", 2, false, 0, "board", "account_id", "time_ms", "car", "set_at");
        public static readonly LifeTable RaceLog = new LifeTable("race_log", 1, true, 500, "id", "at", "race_id", "kind", "account_id", "amount_cents", "detail");

        // Migration 034.
        public static readonly LifeTable BoatBeds = new LifeTable("boat_beds", 1, false, 0, "account_id", "boat_id");

        // Migration 020.
        public static readonly LifeTable Bikes = new LifeTable("bikes", 1, false, 0,
            "id", "owner_id", "model", "paint", "x", "y", "z", "yaw", "locked", "place", "price_cents", "bought_at", "stolen_at");

        // Migration 022. It also gave companies and company_staff their last columns; owed_from came with 031.
        public static readonly LifeTable CompanyRoles = new LifeTable("company_roles", 2, false, 0, "company_id", "role_id", "name", "rights", "pay_cents");
        public static readonly LifeTable AuctionLots = new LifeTable("auction_lots", 1, false, 0,
            "id", "company_id", "item", "amount", "mark", "start_cents", "bid_cents", "bidder_id", "ends_at", "ended");
        public static readonly LifeTable TownRules = new LifeTable("town_rules", 1, false, 0, "name", "value", "changed_by", "changed_at");

        // Migration 023.
        public static readonly LifeTable Contracts = new LifeTable("contracts", 1, false, 0,
            "id", "kind", "title", "body", "author_id", "state", "version", "made_at", "changed_at");
        public static readonly LifeTable ContractSigners = new LifeTable("contract_signers", 2, false, 0,
            "contract_id", "account_id", "place", "company_id", "name", "strokes", "signed_at", "copied");
        public static readonly LifeTable Signatures = new LifeTable("signatures", 1, false, 0, "account_id", "strokes", "drawn_at");

        // Migration 026.
        public static readonly LifeTable FarmFields = new LifeTable("farm_fields", 1, false, 0,
            "field", "company_id", "rent_day", "unpaid_days", "crop", "seeds", "cells", "grown", "hours", "care", "counted_at", "ripe_at", "animals", "fed_until", "made");
        public static readonly LifeTable FarmStore = new LifeTable("farm_store", 2, false, 0, "field", "item", "amount", "mark");

        // Migration 029.
        public static readonly LifeTable Workers = new LifeTable("company_workers", 1, false, 0, "company_id", "hired", "work_day", "worked_seconds", "cost_cents", "made", "owed_cents");

        // Migration 025.
        public static readonly LifeTable CompanyVehicles = new LifeTable("company_vehicles", 1, false, 0, "vehicle_id", "company_id", "paid_cents", "rent_cents", "since", "rent_day", "unpaid_days");

        /// <summary>Migration 030.</summary>
        public static readonly LifeTable MarketStalls = new LifeTable("market_stalls", 1, false, 0, "stall", "company_id", "fitting_id", "rent_day");

        // Migration 027.
        public static readonly LifeTable Kitchens = new LifeTable("company_kitchens", 1, false, 0, "company_id", "dirt", "ways", "inspected_at");
        public static readonly LifeTable SharedRecipes = new LifeTable("company_recipes", 2, false, 0, "company_id", "recipe");
        public static readonly LifeTable PersonRecipes = new LifeTable("person_recipes", 2, false, 0, "account_id", "recipe", "found_at");

        public static readonly LifeTable[] All =
        {
            DesignTables.Designs, DesignTables.Rights,
            Citizens, Slots, Drops, Jobs, Duty, Pay, Fines, Records, Detentions, Crimes, Stolen, Gear, FirstHour,
            Companies, CompanyStaff, CompanyKeys, Premises, Fittings, Stock, Boxes, Orders, Bought, CompanyDays, Owed, CompanyLedger, TownLedger,
            CarPapers, CarAdverts, CarSales, Licences, Stations, DrivingTests, CarGuards, CarThefts,
            Boats, BoatKeys, BoatRentals, BoatBeds, RaceStakes, RaceRecords, RaceLog,
            Bikes, FarmFields, FarmStore,
            CompanyRoles, AuctionLots, TownRules,
            Contracts, ContractSigners, Signatures,
            Workers,
            CompanyVehicles,
            Kitchens, SharedRecipes, PersonRecipes,
            FreightTables.Crates, FreightTables.Offers, FreightTables.Deals, FreightTables.Freights, FreightTables.Carriers, FreightTables.Harbour,
            MarketStalls,
            HousingTables.Homes, HousingTables.Lets, HousingTables.Mates, HousingTables.Loans, HousingTables.People, HousingTables.Income, HousingTables.Pieces, HousingTables.Things,
            HousingTables.Deals, HousingTables.Log,
            FurnitureTables.Orders,
            PayTables.Officers, PayTables.IncomeDays, PayTables.CompanyOwn,
            CityGame.Medical.MedicalTables.Injuries, CityGame.Medical.MedicalTables.Bodies, CityGame.Medical.MedicalTables.Doctors, CityGame.Medical.MedicalTables.Log,
            CityGame.Medical.CareTables.Stock, CityGame.Medical.CareTables.Orders, CityGame.Medical.CareTables.State, CityGame.Medical.CareTables.Money, CityGame.Medical.CareTables.Staff,
            CityGame.Medical.CareTables.Requests, CityGame.Medical.CareTables.Files,
            CityGame.Drugs.DrugTables.Users, CityGame.Drugs.DrugTables.Pieces,
            RoadTables.Jobs, RoadTables.GaragePrices, RoadTables.Tows, RoadTables.DealerCars, RoadTables.DealerOrders, RoadTables.TestDrives, RoadTables.Rides, RoadTables.Boot,
            CityGame.Crime.CrimeTables.People, CityGame.Crime.CrimeTables.Broken, CityGame.Crime.CrimeTables.Evidence, CityGame.Crime.CrimeTables.Waits, CityGame.Crime.CrimeTables.Washed, CityGame.Crime.CrimeTables.Drawers,
            CityGame.Crime.CrimeTables.DockStock, CityGame.Crime.CrimeTables.DockRequests,
            HaulTables.Jobs, HaulTables.Rents, HaulTables.Days, HaulTables.Log, HaulTables.Beds, HaulTables.Licences, HaulTables.Tests,
            ClothesTables.Pieces, ClothesTables.People, ClothesTables.Outfits, PictureTables.Pictures, PictureTables.Reporters,
            TvTables.Channels, TvTables.Recordings, TvTables.Videos, TvTables.Reports, TvTables.People
        };
    }

    /// <summary>One row to write or take away. The values are in the order of the columns; for a delete only the keys count.</summary>
    public sealed class RowChange
    {
        public LifeTable table;
        public object[] values;
        public bool delete;
    }

    /// <summary>Rows and money that belong together: all of it is stored, or nothing.</summary>
    public sealed class LifeChange
    {
        public readonly DateTime at = DateTime.UtcNow;
        public readonly List<RowChange> rows = new List<RowChange>();
        public readonly List<MoneyMove> money = new List<MoneyMove>();

        public bool Empty => rows.Count == 0 && money.Count == 0;

        public LifeChange Write(LifeTable table, params object[] values)
        {
            if (values.Length != table.columns.Length)
            {
                throw new ArgumentException("The table " + table.name + " has " + table.columns.Length + " columns, not " + values.Length + ".");
            }
            rows.Add(new RowChange { table = table, values = values });
            return this;
        }

        public LifeChange Delete(LifeTable table, params object[] key)
        {
            if (key.Length != table.keys)
            {
                throw new ArgumentException("The key of " + table.name + " has " + table.keys + " columns, not " + key.Length + ".");
            }
            rows.Add(new RowChange { table = table, values = key, delete = true });
            return this;
        }
    }

    /// <summary>One row as it was read.</summary>
    public readonly struct LifeRow
    {
        private readonly object[] values;

        public LifeRow(object[] values)
        {
            this.values = values;
        }

        public long Long(int i) => values[i] == null || values[i] is DBNull ? 0 : Convert.ToInt64(values[i]);
        public int Int(int i) => (int)Long(i);
        public bool Bool(int i) => Long(i) != 0;
        public double Double(int i) => values[i] == null || values[i] is DBNull ? 0d : Convert.ToDouble(values[i]);
        public float Float(int i) => (float)Double(i);
        public string Text(int i) => values[i] == null || values[i] is DBNull ? string.Empty : Convert.ToString(values[i]);

        /// <summary>As it came from the store, for the self-tests.</summary>
        public object Raw(int i) => values[i];

        public DateTime? Time(int i)
        {
            return values[i] is DateTime time ? DateTime.SpecifyKind(time, DateTimeKind.Utc) : (DateTime?)null;
        }
    }

    /// <summary>Somebody with an account: for looking people up who are not playing now.</summary>
    public sealed class LifePerson
    {
        public long id;
        public string username = string.Empty;

        /// <summary>First and last name, empty before the character is made.</summary>
        public string name = string.Empty;
        public string citizen = string.Empty;
        public long cashCents;
        public long bankCents;
    }

    /// <summary>Everything read from the store when the server starts.</summary>
    public sealed class LifeData
    {
        public readonly List<LifePerson> people = new List<LifePerson>();
        private readonly Dictionary<LifeTable, List<object[]>> rows = new Dictionary<LifeTable, List<object[]>>();

        public void Add(LifeTable table, object[] values)
        {
            if (!rows.TryGetValue(table, out List<object[]> list))
            {
                list = new List<object[]>();
                rows.Add(table, list);
            }
            list.Add(values);
        }

        public IEnumerable<LifeRow> Rows(LifeTable table)
        {
            if (rows.TryGetValue(table, out List<object[]> list))
            {
                for (int i = 0; i < list.Count; i++)
                {
                    yield return new LifeRow(list[i]);
                }
            }
        }
    }

    /// <summary>Where the changes go. Null in host mode: nothing is kept.</summary>
    public interface ILifePersistence
    {
        void Store(LifeChange change);

        void LogAdmin(string by, string action);
    }
}
