using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Kitchen
{
    [Serializable]
    public sealed class Need
    {
        public string item;
        public int amount = 1;
    }

    /// <summary>What a set of ingredients becomes, and the steps between them.</summary>
    [Serializable]
    public sealed class Recipe
    {
        /// <summary>The dish it makes, without stars.</summary>
        public string id;
        public int makes = 1;

        /// <summary>Everybody knows it. The others are found by combining, or bought.</summary>
        public bool known;

        /// <summary>"cut" and "mix" at the worktop (a mixer can mix), "bake" in the oven, "cook" on the stove.</summary>
        public string[] steps;
        public Need[] needs;
    }

    /// <summary>All recipes, from Resources/Kitchen/Recipes.json.</summary>
    public static class Recipes
    {
        [Serializable]
        private sealed class File
        {
            public Recipe[] recipes;
        }

        private static Recipe[] all;

        public static Recipe[] All => all ?? (all = JsonUtility.FromJson<File>(Resources.Load<TextAsset>("Kitchen/Recipes").text).recipes);

        public static Recipe Find(string id)
        {
            return Array.Find(All, r => r.id == id);
        }

        /// <summary>The recipe that needs exactly these kinds of ingredients, or null.</summary>
        public static Recipe Of(ICollection<string> kinds)
        {
            for (int i = 0; i < All.Length; i++)
            {
                bool same = all[i].needs.Length == kinds.Count;
                for (int n = 0; same && n < all[i].needs.Length; n++)
                {
                    same = kinds.Contains(all[i].needs[n].item);
                }
                if (same)
                {
                    return all[i];
                }
            }
            return null;
        }

        /// <summary>Everything that is an ingredient of something.</summary>
        public static List<string> Ingredients()
        {
            List<string> list = new List<string>();
            for (int i = 0; i < All.Length; i++)
            {
                for (int n = 0; n < all[i].needs.Length; n++)
                {
                    if (!list.Contains(all[i].needs[n].item))
                    {
                        list.Add(all[i].needs[n].item);
                    }
                }
            }
            return list;
        }

        public static bool IsIngredient(string plain)
        {
            for (int i = 0; i < All.Length; i++)
            {
                for (int n = 0; n < all[i].needs.Length; n++)
                {
                    if (all[i].needs[n].item == plain)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        /// <summary>1 to 3 for how close to the middle of the bar somebody was.</summary>
        public static int Points(double late, float perfect, float good)
        {
            late = Math.Abs(late);
            return late <= perfect ? 3 : late <= good ? 2 : 1;
        }

        /// <summary>The stars of a dish: skill counts for two thirds, the ingredients for one third. So three stars need better than basic ingredients.</summary>
        public static int Stars(float skill, float ingredients)
        {
            return Mathf.Clamp(Mathf.FloorToInt((skill * 2f + ingredients) / 3f + 0.5f - 0.001f), 1, 3);
        }
    }
}
