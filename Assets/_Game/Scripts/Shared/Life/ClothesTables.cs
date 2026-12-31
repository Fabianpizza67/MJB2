namespace CityGame.Life
{
    /// <summary>Migration 045: the clothes of people.</summary>
    public static class ClothesTables
    {
        /// <summary>Every piece in somebody's wardrobe or on their body. "outfits" has a bit for every saved outfit that it belongs to.</summary>
        public static readonly LifeTable Pieces = new LifeTable("clothes", 1, false, 0, "id", "account_id", "item", "mark", "worn", "outfits");

        /// <summary>Who has got the clothes of the start: they are given once.</summary>
        public static readonly LifeTable People = new LifeTable("clothes_people", 1, false, 0, "account_id", "since");
        public static readonly LifeTable Outfits = new LifeTable("clothes_outfits", 2, false, 0, "account_id", "number", "name");
    }
}
