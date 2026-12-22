namespace CityGame.Health
{
    /// <summary>Whether a player is well fed: then health comes back faster. Without the daily life service everybody counts as fed.</summary>
    public static class Nutrition
    {
        public static bool IsFed(ulong clientId)
        {
            return !Life.LifeWorld.Exists || Life.LifeWorld.Current.IsFed(clientId);
        }
    }
}
