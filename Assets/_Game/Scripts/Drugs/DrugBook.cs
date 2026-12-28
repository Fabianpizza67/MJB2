using CityGame.Life;

namespace CityGame.Drugs
{
    /// <summary>What somebody can do better for a few seconds.</summary>
    public enum DrugEffect : byte
    {
        Fast = 0,
        Numb = 1,
        Endless = 2,

        /// <summary>Punches harder. The effect works, but nobody can punch in this game yet, so there is no drug with it: see <see cref="DrugBook.All"/>.</summary>
        Punch = 3
    }

    public sealed class Drug
    {
        public string id;
        public string name;
        public DrugEffect effect;
        public string plant;

        /// <summary>1 and up, for what is sent to the player.</summary>
        public int number;

        public string Seeds => id + "_seeds";
        public string Leaves => id + "_leaves";
    }

    /// <summary>
    /// The drugs of the city. All of it is invented: the names, the plants, what they do and how they are made. When punching comes into the game, a fourth one
    /// ("Bonk", DrugEffect.Punch) only needs a line here and its items.
    /// </summary>
    public static class DrugBook
    {
        public const string Tent = "grow_tent";
        public const string Table = "lab_table";

        public static readonly Drug[] All =
        {
            new Drug { id = "zwirl", name = "Zwirl", effect = DrugEffect.Fast, plant = "Curlwort", number = 1 },
            new Drug { id = "grumm", name = "Grumm", effect = DrugEffect.Numb, plant = "Stonemoss", number = 2 },
            new Drug { id = "lumo", name = "Lumo", effect = DrugEffect.Endless, plant = "Glowbell", number = 3 }
        };

        public static Drug Find(string id)
        {
            for (int i = 0; i < All.Length; i++)
            {
                if (All[i].id == id)
                {
                    return All[i];
                }
            }
            return null;
        }

        public static Drug Of(int number)
        {
            return number > 0 && number <= All.Length ? All[number - 1] : null;
        }

        /// <summary>The drug that an item is, ready to use; null for everything else, also for seeds and leaves.</summary>
        public static Drug Portion(ItemDef def)
        {
            return def != null ? Find(def.plain) : null;
        }

        /// <summary>A portion or leaves: what the police takes away. Seeds, a tent and a table are nobody's business.</summary>
        public static bool Illegal(ItemDef def)
        {
            return def != null && def.illegal;
        }
    }
}
