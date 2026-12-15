using CityGame.Characters.UI;
using CityGame.Core;

namespace CityGame.Characters.World
{
    /// <summary>The welcome desk in the arrival area: a free redo of the whole character until the player leaves the area.</summary>
    public sealed class WelcomeDesk : CivicInteractable
    {
        protected override CivicStation Station => CivicStation.WelcomeDesk;

        public override string Prompt
        {
            get
            {
                PlayerCharacter character = PlayerCharacter.Local;
                if (character == null)
                {
                    return null;
                }
                return character.Own.freeRedo ? "E: Change your character (free)" : "Welcome desk (free changes only for new arrivals)";
            }
        }

        public override void Interact(bool repeat)
        {
            PlayerCharacter character = PlayerCharacter.Local;
            if (character == null || CharacterCreatorScreen.Local == null)
            {
                return;
            }
            if (!character.Own.freeRedo)
            {
                GameMessages.Show("Free changes are only for new arrivals. Visit the town hall or the barber.");
                return;
            }
            CharacterCreatorScreen.Local.Open(CreatorMode.Redo);
        }
    }
}
