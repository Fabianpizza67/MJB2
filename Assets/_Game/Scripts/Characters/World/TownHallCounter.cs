using CityGame.Characters.UI;

namespace CityGame.Characters.World
{
    /// <summary>The service counter in front of the town hall: ID cards, name and gender changes.</summary>
    public sealed class TownHallCounter : CivicInteractable
    {
        protected override CivicStation Station => CivicStation.TownHallCounter;

        public override string Prompt => "E: Town hall services (ID card, name, gender)";

        public override void Interact(bool repeat)
        {
            if (TownHallWindow.Local != null)
            {
                TownHallWindow.Local.Open();
            }
        }
    }
}
