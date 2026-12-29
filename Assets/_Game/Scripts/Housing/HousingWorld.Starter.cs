using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Economy;
using CityGame.Homes;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Housing
{
    /// <summary>The free starter apartment: who has one, and when it goes back.</summary>
    public sealed partial class HousingWorld
    {
        // ---------------------------------------------------------------- the starter apartment

        /// <summary>After somebody got or lost a home: the starter apartment is taken back a day later, or handed out again.</summary>
        private void CheckStarter(long account, LifeChange change)
        {
            if (account == 0)
            {
                return;
            }
            HomePerson p = PersonOf(account);
            bool elsewhere = LivesElsewhere(account);
            bool has = locks?.OfOwner(account) != null;
            if (elsewhere && has && p.starterUntil == null)
            {
                p.starterUntil = life.Now().AddHours(Rules.starter_hours);
                Write(change, p);
                Say(change, account, 0, "starter", 0, "You have a new home. The town takes your starter apartment back in " + Hours(Rules.starter_hours) + "; what is in it goes to the storage.");
            }
            else if (!elsewhere && p.starterUntil != null)
            {
                p.starterUntil = null;
                Write(change, p);
            }
        }

        private static string Hours(float hours)
        {
            return hours >= 1.5f ? Math.Round(hours) + " hours" : Math.Max(1, Math.Round(hours * 60f)) + " minutes";
        }

        private void StartersBack()
        {
            List<HomePerson> late = null;
            DateTime now = life.Now();
            foreach (HomePerson p in persons.Values)
            {
                if (p.starterUntil.HasValue && p.starterUntil.Value <= now)
                {
                    (late = late ?? new List<HomePerson>()).Add(p);
                }
            }
            for (int i = 0; late != null && i < late.Count; i++)
            {
                HomePerson p = late[i];
                LifeChange change = new LifeChange();
                p.starterUntil = null;
                SavedApartment starter = LivesElsewhere(p.account) ? locks?.OfOwner(p.account) : null;
                if (starter != null)
                {
                    bool had = StarterToStorage(p, starter.number, change);
                    Say(change, p.account, 0, "starter", 0, "The town took your starter apartment back." + (had ? " What was in it is in the storage of the town." : string.Empty));
                }
                Write(change, p);
                life.Store(change);
                if (starter != null)
                {
                    PutOutside(starter.number);
                    locks.TakeBack(p.account);
                }
            }
        }

        /// <summary>Somebody without any home gets a starter apartment again, at once when they are here and else at the next login.</summary>
        private void BackToStarter(long account)
        {
            if (account != 0 && !LivesElsewhere(account) && life.Online(account))
            {
                SavedApartment home = locks?.OfOwner(account) == null ? locks?.Ensure(account, life.Person(account).username) : null;
                if (home != null)
                {
                    life.TellOwner(account, "The town gave you an apartment: " + HomeService.Address(home.number) + ".");
                }
            }
            locks?.Moved(account);
        }

        private void PutOutside(int number)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                UnityEngine.Vector3? at = life.Where(p.client);
                if (at.HasValue && HomeBook.At(at.Value) == number)
                {
                    StepOut(p.client, number);
                }
            }
        }
    }
}
