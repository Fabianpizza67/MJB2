using CityGame.Characters.UI;
using CityGame.Economy;

namespace CityGame.Characters.World
{
    /// <summary>The barber's chair: the creator limited to body, face and hair, for the look fee.</summary>
    public sealed class BarberChair : CivicInteractable
    {
        private string prompt;

        protected override CivicStation Station => CivicStation.BarberChair;

        public override string Prompt => prompt ?? (prompt = "E: Barber - new look (" + Money.Format(CharacterSettings.Current.fee_look_change_cents) + ")");

        public override void Interact(bool repeat)
        {
            if (CharacterCreatorScreen.Local != null && PlayerCharacter.Local != null && PlayerCharacter.Local.Own.inWorld)
            {
                CharacterCreatorScreen.Local.Open(CreatorMode.Barber);
            }
        }
    }
}
