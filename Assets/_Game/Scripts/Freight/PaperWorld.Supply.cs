namespace CityGame.Papers
{
    /// <summary>What a supply contract means for ordering by phone.</summary>
    public sealed partial class PaperWorld
    {
        /// <summary>Somebody signed a supply contract for each of these two companies, and everybody signed it.</summary>
        public bool Supplies(long company, long other)
        {
            foreach (Contract c in contracts.Values)
            {
                if (c.state == ContractState.Signed && c.kind == "supply" && c.signers.Exists(s => s.company == company) && c.signers.Exists(s => s.company == other))
                {
                    return true;
                }
            }
            return false;
        }
    }
}
