using CityGame.Crime;

namespace CityGame.Life
{
    /// <summary>
    /// Somebody who has just begun is left alone: nobody robs or attacks them. That is over after half an hour of playing, or as soon as they draw
    /// a weapon or commit a crime themselves, whichever comes first, and it does not come back. Nobody is told when it ends.
    /// </summary>
    public sealed partial class LifeWorld
    {
        private bool IsNew(long owner)
        {
            Citizen c = Of(owner);
            return !c.unprotected && c.onlineSeconds < config.law.protected_minutes * 60f;
        }

        /// <summary>Other people leave this account alone, and the police only warn about small things.</summary>
        public bool IsNewHere(long owner)
        {
            return IsNew(owner);
        }

        /// <summary>This account did something for which it is no longer left alone.</summary>
        public void EndProtection(long owner)
        {
            if (owner == 0 || !IsNew(owner))
            {
                return;
            }
            Of(owner).unprotected = true;
            LifeChange change = new LifeChange();
            WriteCitizen(owner, change);
            Store(change);
        }

        /// <summary>Taking one of these in the hand is drawing a weapon. A hammer and a crowbar are tools until somebody is hit with them.</summary>
        private static bool IsDrawn(string item)
        {
            return Weapons.Threatens(item) || item == Life.Items.Bat;
        }
    }
}
