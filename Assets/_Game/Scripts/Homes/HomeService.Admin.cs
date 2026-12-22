using System;
using System.Collections.Generic;

namespace CityGame.Homes
{
    /// <summary>What an admin can do with apartments (console and F10). Who may ask is checked by the caller.</summary>
    public sealed partial class HomeService
    {
        /// <summary>One line per apartment that has an owner, and how many are free.</summary>
        public List<string> Rows()
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < numbers.Count; i++)
            {
                SavedApartment home = At(numbers[i]);
                if (home != null && home.ownerAccountId != 0)
                {
                    rows.Add(home.number + "\t" + home.ownerName + "\t" + (home.locked ? "locked" : "open for all") + "\t" + CountKeys(home) + " key(s)\tsince "
                        + home.assignedAt.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
                }
            }
            rows.Add(Used + " of " + Count + " apartments taken.");
            return rows;
        }

        /// <summary>Gives an account an apartment: the first free one, or this number. An account that has one moves.</summary>
        public string AdminGive(string by, long owner, string name, int number)
        {
            SavedApartment now = OfOwner(owner);
            if (number == 0)
            {
                if (now != null)
                {
                    return name + " already has apartment " + now.number + ". Give a number to move them.";
                }
                SavedApartment got = Ensure(owner, name);
                return got == null ? "All apartments are taken." : Done(by, "apartment give " + name + " " + got.number, name + " got apartment " + got.number + ".");
            }
            if (!numbers.Contains(number))
            {
                return "There is no apartment " + number + ".";
            }
            SavedApartment there = At(number);
            if (there != null && there.ownerAccountId != 0)
            {
                return there.ownerAccountId == owner ? name + " already lives there." : "Apartment " + number + " belongs to " + there.ownerName + ".";
            }
            if (now != null)
            {
                Empty(now);
            }
            HandOut(number, owner, name);
            return Done(by, "apartment give " + name + " " + number, name + " got apartment " + number + (now != null ? " instead of " + now.number : string.Empty) + ".");
        }

        /// <summary>Takes the apartment away. The account gets a free one again at its next login.</summary>
        public string AdminTake(string by, SavedApartment home)
        {
            string name = home.ownerName;
            Empty(home);
            return Done(by, "apartment take " + name + " " + home.number, "Apartment " + home.number + " is empty now. " + name + " gets the first free one at the next login.");
        }

        /// <summary>A new lock and one new key for the owner, for free.</summary>
        public string AdminReset(string by, SavedApartment old)
        {
            SavedApartment home = old.Copy();
            home.serial++;
            home.locked = true;
            Replace(home);
            NewLock(home, new HomeChange());
            return Done(by, "apartment reset " + home.ownerName + " " + home.number, "Apartment " + home.number + " has a new lock. " + home.ownerName + " has the only key.");
        }

        private void Empty(SavedApartment old)
        {
            SavedApartment home = old.Copy();
            byOwner.Remove(old.ownerAccountId);
            home.ownerAccountId = 0;
            home.ownerName = string.Empty;
            home.locked = true;
            home.serial++;
            NewLock(home, new HomeChange());
            KeysChanged?.Invoke(old.ownerAccountId);
        }

        private string Done(string by, string action, string answer)
        {
            persistence?.LogAdmin(by, action);
            Log("Admin action by " + by + ": " + action);
            return answer;
        }
    }
}
