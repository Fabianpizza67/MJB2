namespace CityGame.Economy
{
    /// <summary>Where money is held: cash in the pocket or the bank account (card payments).</summary>
    public enum MoneyKind : byte
    {
        Cash = 0,
        Bank = 1
    }
}
