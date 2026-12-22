using CityGame.Characters.UI;

namespace CityGame.Characters.World
{
    /// <summary>The ID desk inside the town hall: ID cards, name, look and gender changes, and a new key for a lost one.</summary>
    public sealed class TownHallCounter : CivicInteractable
    {
        protected override CivicStation Station => CivicStation.TownHallCounter;

        public override string Prompt => "E: ID desk (ID card, name, look, gender, lost key, fines)";

        public override void Interact(bool repeat)
        {
            if (TownHallWindow.Local != null)
            {
                TownHallWindow.Local.Open();
            }
        }
    }
}
