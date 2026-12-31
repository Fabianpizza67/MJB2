namespace CityGame.Characters
{
    /// <summary>
    /// What the people of the town wear: chosen by a number, so that somebody looks the same on every computer without anything being sent. Most people
    /// dress plainly; hats, sunglasses and the like are the exception, as on a real street.
    /// </summary>
    public static class TownWardrobe
    {
        // The kinds of a slot, with the plain ones more than once: how often a number is in the list is how often it is worn.
        private static readonly byte[] TopsWorn = { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4, 5, 6, 6, 7, 7, 8, 9, 9, 9, 10, 10 };
        private static readonly byte[] JacketsWorn = { 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 5, 6, 7, 7, 8, 9, 9, 10 };
        private static readonly byte[] BottomsWorn = { 1, 1, 1, 1, 2, 2, 2, 2, 2, 3, 4, 4, 5, 6, 10 };
        private static readonly byte[] WomenBottoms = { 1, 1, 1, 2, 2, 2, 2, 3, 4, 5, 7, 7, 7, 8, 8, 9, 9, 10, 10 };
        private static readonly byte[] ShoesWorn = { 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 4, 4, 7, 7, 8, 8, 9, 6, 5 };

        private static byte One(System.Random random, byte[] list)
        {
            return list[random.Next(list.Length)];
        }

        private static void Put(ref WornClothes worn, System.Random random, ClothesSlot slot, int number)
        {
            ClothesKind kind = ClothesCatalog.At(slot, number);
            // The first colours of a kind are its plain ones.
            int most = random.Next(4) == 0 ? kind.colours.Length : System.Math.Min(kind.colours.Length, 18);
            int state = random.Next(10);
            worn.Set(slot, number, kind.colours[random.Next(most)], state == 0 ? 2 : state < 4 ? 1 : 0);
        }

        public static WornClothes Of(System.Random random, byte gender)
        {
            WornClothes worn = new WornClothes { Dressed = true };
            bool woman = gender == 0;
            Put(ref worn, random, ClothesSlot.Top, One(random, TopsWorn));
            Put(ref worn, random, ClothesSlot.Bottom, One(random, woman ? WomenBottoms : BottomsWorn));
            Put(ref worn, random, ClothesSlot.Shoes, One(random, ShoesWorn));
            if (random.Next(100) < 45)
            {
                Put(ref worn, random, ClothesSlot.Jacket, One(random, JacketsWorn));
            }
            if (random.Next(100) < 16)
            {
                Put(ref worn, random, ClothesSlot.Hat, 1 + random.Next(10));
            }
            if (random.Next(100) < 22)
            {
                Put(ref worn, random, ClothesSlot.Glasses, random.Next(3) != 0 ? 1 + random.Next(4) : 5 + random.Next(4));
            }
            if (random.Next(100) < (woman ? 45 : 18))
            {
                Put(ref worn, random, ClothesSlot.Jewellery, woman ? 1 + random.Next(10) : random.Next(3) == 0 ? 4 : 7);
            }
            if (random.Next(100) < (woman ? 40 : 22))
            {
                Put(ref worn, random, ClothesSlot.Bag, woman ? 1 + random.Next(10) : random.Next(3) == 0 ? 10 : 2 + random.Next(2));
            }
            return worn;
        }
    }
}
