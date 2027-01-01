using System;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Furniture companies and the furniture of the harbour: the "furniture" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class FurnitureRules
    {
        public int workbench_cents = 18000;
        public int showroom_cents = 8000;

        /// <summary>How long the bars at the workbench take to the middle.</summary>
        public float saw_seconds = 3.5f;
        public float weld_seconds = 5f;
        public float assemble_seconds = 6f;

        /// <summary>The points for one step are 1 to 3. This many on average give two and three stars.</summary>
        public float star2_points = 2f;
        public float star3_points = 2.7f;

        /// <summary>How many of one design stand ready behind a place in the showroom, and how many boxes and sheets fit on one place of a storage crate.</summary>
        public int showroom_amount = 3;
        public int crate_pieces = 4;
        public int crate_material = 40;

        /// <summary>The most wood or metal in one crate that somebody carries.</summary>
        public int material_items = 20;

        /// <summary>Orders: how many a company and a customer can have at the same time, how long the company has, and how long a finished one waits.</summary>
        public int most_orders_company = 20;
        public int most_orders_customer = 5;
        public float order_hours = 72f;
        public float pickup_hours = 168f;

        /// <summary>Flat-pack boxes of one person that stand around, lie in cars and are carried.</summary>
        public int most_boxes = 12;

        /// <summary>The plain range of the harbour costs this much, in percent of what the same thing is worth in the town.</summary>
        [Rule(100d, 1000d, "Furniture: what the harbour asks, in percent of the worth")] public float harbour_percent = 160f;

        /// <summary>The furniture store of the town sells everything, but is dear.</summary>
        [Rule(100d, 1000d, "Furniture: what the store of the town asks, in percent of the worth")] public float store_percent = 200f;

        /// <summary>What a furniture company pays at the harbour for finished pieces, and how many come in one order.</summary>
        [Rule(10d, 100d, "Furniture: what companies pay at the harbour, in percent of the worth")] public float company_import_percent = 72f;
        public int import_pieces = 2;
        public int delivery_cents = 1500;
        public float delivery_minutes = 10f;

        /// <summary>Another colour or another material for one piece that somebody has.</summary>
        public int paint_cents = 1500;
        public int material_cents = 4000;

        /// <summary>The most pieces of furniture in the building of a company, besides its fittings.</summary>
        public int business_pieces = 60;

        /// <summary>The most cameras in one home or building.</summary>
        public int most_cameras = 4;

        public void Limit()
        {
            paint_cents = Mathf.Clamp(paint_cents, 0, 10000000);
            material_cents = Mathf.Clamp(material_cents, 0, 10000000);
            business_pieces = Mathf.Clamp(business_pieces, 1, 120);
            most_cameras = Mathf.Clamp(most_cameras, 0, 20);
            workbench_cents = Mathf.Clamp(workbench_cents, 0, 10000000);
            showroom_cents = Mathf.Clamp(showroom_cents, 0, 10000000);
            saw_seconds = Mathf.Clamp(saw_seconds, 1f, 60f);
            weld_seconds = Mathf.Clamp(weld_seconds, 1f, 60f);
            assemble_seconds = Mathf.Clamp(assemble_seconds, 1f, 60f);
            star2_points = Mathf.Clamp(star2_points, 1f, 3f);
            star3_points = Mathf.Clamp(star3_points, star2_points, 3f);
            showroom_amount = Mathf.Clamp(showroom_amount, 1, 50);
            crate_pieces = Mathf.Clamp(crate_pieces, 1, 100);
            crate_material = Mathf.Clamp(crate_material, 1, 1000);
            material_items = Mathf.Clamp(material_items, 1, 200);
            most_orders_company = Mathf.Clamp(most_orders_company, 0, 200);
            most_orders_customer = Mathf.Clamp(most_orders_customer, 0, 50);
            order_hours = Mathf.Clamp(order_hours, 0.05f, 720f);
            pickup_hours = Mathf.Clamp(pickup_hours, 0.05f, 2000f);
            most_boxes = Mathf.Clamp(most_boxes, 1, 200);
            // Never cheaper than what town people pay: nobody can live from carrying boxes from the harbour to a showroom.
            harbour_percent = Mathf.Clamp(harbour_percent, 110f, 1000f);
            store_percent = Mathf.Clamp(store_percent, 110f, 1000f);
            company_import_percent = Mathf.Clamp(company_import_percent, 10f, 100f);
            import_pieces = Mathf.Clamp(import_pieces, 1, 50);
            delivery_cents = Mathf.Clamp(delivery_cents, 0, 10000000);
            delivery_minutes = Mathf.Clamp(delivery_minutes, 0.1f, 1440f);
        }
    }

    /// <summary>The table of migration 033.</summary>
    public static class FurnitureTables
    {
        public static readonly LifeTable Orders = new LifeTable("furniture_orders", 1, false, 0,
            "id", "company_id", "account_id", "item", "price_cents", "fee_cents", "number", "state", "until_at");
    }
}
