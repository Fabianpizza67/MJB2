using CityGame.Life;

namespace CityGame.Crime
{
    /// <summary>The rows of this part of the game in the menu for people close by.</summary>
    public sealed partial class CrimeWorld
    {
        partial void TieRows(LifePlayer player, LifePlayer near, MenuPage page);
        partial void RobRows(LifePlayer player, LifePlayer near, MenuPage page);
        partial void TownRows(LifePlayer player, MenuPage page);
        partial void MoreActs(LifePlayer player, string act, string rest, ref string answer);

        public void PersonRows(LifePlayer player, LifePlayer near, MenuPage page)
        {
            for (int i = 0; i < life.Players.Count && near == null; i++)
            {
                near = life.Players[i].tied && life.Players[i].escortedBy == player.client ? life.Players[i] : null;
            }
            if (near != null)
            {
                RobRows(player, near, page);
                TieRows(player, near, page);
            }
            TownRows(player, page);
            RepairRows(player, page);
        }

        public string PersonAct(LifePlayer player, string act)
        {
            string[] parts = act.Split(new[] { ' ' }, 2);
            string rest = parts.Length > 1 ? parts[1] : string.Empty;
            if (parts[0] == "repair")
            {
                return Repair(player, rest);
            }
            if (parts[0] == "officergun")
            {
                return TakeOfficerGun(player);
            }
            string answer = null;
            MoreActs(player, parts[0], rest, ref answer);
            return answer;
        }
    }
}
