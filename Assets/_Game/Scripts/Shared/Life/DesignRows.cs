namespace CityGame.Life
{
    /// <summary>Migration 046: clothing designs of players. The cloth itself is a picture with the same number.</summary>
    public static class DesignTables
    {
        public static readonly LifeTable Designs = new LifeTable("clothing_designs", 1, false, 0,
            "id", "account_id", "item", "name", "right_cents", "made", "hidden", "made_at");

        /// <summary>Who bought the right to use the design of somebody else.</summary>
        public static readonly LifeTable Rights = new LifeTable("design_rights", 2, false, 0, "design_id", "account_id", "paid_cents", "bought_at");
    }
}
