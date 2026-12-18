namespace CityGame.Health
{
    /// <summary>The single place that decides whether a player is fed. There is no hunger in the game yet, so everybody is.</summary>
    public static class Nutrition
    {
        public static bool IsFed(ulong clientId)
        {
            return true;
        }
    }
}
