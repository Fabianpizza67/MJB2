using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>Something in the store of the hospital. Every treatment uses some of it.</summary>
    public sealed class Supply
    {
        public string id;
        public string name;

        /// <summary>What the hospital pays for one, before the change of prices in the rules.</summary>
        public int cents;

        /// <summary>A full store has this many.</summary>
        public int full;
        public bool medicine;
    }

    /// <summary>What can be in the store: the materials here, and every medicine.</summary>
    public static class SupplyBook
    {
        public const string Kits = "kits";
        public const string Bandages = "bandages";
        public const string Pills = "pills";

        public static readonly List<Supply> All = Make();
        private static Dictionary<string, Supply> byId;

        private static List<Supply> Make()
        {
            List<Supply> all = new List<Supply>
            {
                New("gauze", "Gauze and bandages", 80, 60),
                New("stitches", "Needles and thread", 150, 30),
                New("plaster", "Plaster rolls", 400, 20),
                New("drip", "Bags of salt water", 200, 40),
                New("oxygen", "Bottles of oxygen", 250, 40),
                New("blood", "Blood, all groups", 1200, 16),
                New("blood_o", "Blood, O negative", 2500, 6),
                New("tubes", "Tubes for blood tests", 100, 50),
                New("film", "X-ray plates", 200, 40),
                New("contrast", "Fluid for scans", 500, 24),
                New("pads", "Pads for the shock machine", 600, 10),
                New("opset", "Sterile sets for operations", 2500, 14),
                New("plates", "Plates, screws and stents", 3000, 10),
                New(Kits, "First aid kits for the pharmacy", 1200, 20),
                New(Bandages, "Bandages for the pharmacy", 250, 30),
                New(Pills, "Pills for the pharmacy", 350, 30)
            };
            int[] cents = { 50, 60, 400, 300, 900, 500, 700, 900, 80, 250, 200, 400, 300, 3500, 300, 150, 600, 700, 120, 900, 1100 };
            for (int i = 0; i < MedicineBook.All.Length; i++)
            {
                Medicine m = MedicineBook.All[i];
                all.Add(new Supply { id = m.id, name = m.name, cents = cents[i], full = m.strong ? 16 : 24, medicine = true });
            }
            return all;
        }

        private static Supply New(string id, string name, int cents, int full)
        {
            return new Supply { id = id, name = name, cents = cents, full = full };
        }

        public static Supply Find(string id)
        {
            if (byId == null)
            {
                Dictionary<string, Supply> made = new Dictionary<string, Supply>();
                for (int i = 0; i < All.Count; i++)
                {
                    made.Add(All[i].id, All[i]);
                }
                byId = made;
            }
            return id != null && byId.TryGetValue(id, out Supply s) ? s : null;
        }
    }
}
