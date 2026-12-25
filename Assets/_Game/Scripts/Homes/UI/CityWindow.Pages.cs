using CityGame.Characters;
using CityGame.Core;
using CityGame.Economy;
using CityGame.UI;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Homes.UI
{
    /// <summary>What is on each page of the window.</summary>
    public sealed partial class CityWindow
    {
        private const string AmountField = "city_amount";
        private static readonly long[] Amounts = { 1000, 2000, 5000, 10000, 50000 };

        private string amount = string.Empty;
        private bool typing;

        private void MakePage(long cash, long bank)
        {
            switch (page)
            {
                case CityPage.CashMachine:
                case CityPage.BankCounter:
                    title = page == CityPage.CashMachine ? "Cash machine" : "Bank";
                    Text("In your bank account: " + Money.Format(bank) + "\nCash in your pocket: " + Money.Format(cash));
                    for (int i = 0; i < Amounts.Length; i++)
                    {
                        long cents = Amounts[i];
                        if (bank >= cents)
                        {
                            Button("Take out " + Money.Format(cents), () => Move(false, cents));
                        }
                    }
                    for (int i = 1; i < Amounts.Length; i += 2)
                    {
                        long cents = Amounts[i];
                        if (cash >= cents)
                        {
                            Button("Put in " + Money.Format(cents), () => Move(true, cents));
                        }
                    }
                    if (cash > 0)
                    {
                        long all = System.Math.Min(cash, CashMachines.MostCents);
                        Button("Put in all your cash (" + Money.Format(all) + ")", () => Move(true, all));
                    }
                    Button("Company accounts", () => ServerPage("cobank"));
                    break;
                case CityPage.Locksmith:
                    title = "Locksmith and hardware";
                    Button("For your shop: shelves, registers, crates, a sign, keys", () => ServerPage("hardware"));
                    long fee = CharacterSettings.Current.fee_key_copy_cents;
                    Text("A copy of a key opens the same door. It costs " + Money.Format(fee) + ". Bring the key you want copied.");
                    AddKeys("Copy the key of ", HomeRequest.BuyCopy, true);
                    if (HomeClient.Keys.Length == 0)
                    {
                        Text("You have no keys with you.");
                    }
                    break;
                case CityPage.FlatDoor:
                    MakeDoor();
                    break;
                default:
                    title = "Your keys";
                    Text(HomeClient.OwnFlat != 0 ? "You live at " + HomeService.Address(HomeClient.OwnFlat) + "." : "You have no home.");
                    AddKeys("Give away a key of ", HomeRequest.Give, true);
                    AddKeys("Throw away a key of ", HomeRequest.Drop, true);
                    Text(HomeClient.Keys.Length == 0 ? "You carry no keys. The town hall can make a new one for your own home."
                        : "Stand in front of somebody to give them a key. Do this at a front door for the lock and the bell.");
                    break;
            }
        }

        /// <summary>Goes on in the window for pages of the server.</summary>
        private void ServerPage(string key)
        {
            Close();
            CityGame.Life.LifeNet.Instance?.OpenPage(key);
        }

        /// <summary>One button per door, also when there are more keys of it.</summary>
        private void AddKeys(string text, HomeRequest what, bool counts)
        {
            int[] keys = HomeClient.Keys;
            for (int i = 0; i < keys.Length; i++)
            {
                int door = keys[i];
                if (i > 0 && keys[i - 1] == door)
                {
                    continue;
                }
                int n = 0;
                for (int k = 0; k < keys.Length; k++)
                {
                    n += keys[k] == door ? 1 : 0;
                }
                Button(text + HomeService.Name(door) + (counts && n > 1 ? " (you have " + n + ")" : string.Empty), () => Ask(what, door));
            }
        }

        private void MakeDoor()
        {
            title = HomeService.Address(number);
            DoorSpec door = DoorPlan.Flat(number);
            bool locked = door != null && HomeClient.IsLocked(door);
            bool open = door != null && CityDoors.IsOpen(door);
            Text(number == HomeClient.OwnFlat ? "This is your home. The door is " + (locked ? "locked." : "not locked.") : "The door is " + (locked ? "locked." : "not locked."));
            if (HomeClient.HasKey(number))
            {
                Button(locked ? "Unlock (anybody can walk in)" : "Lock", () => Ask(HomeRequest.ToggleLock, number));
            }
            if (!open)
            {
                Button("Ring the bell", () => Ask(HomeRequest.Ring, number));
                Button("Knock", () => Ask(HomeRequest.Knock, number));
            }
            if (!HomeBook.IsStarter(number))
            {
                Button("About this home", () => ServerPage("home:" + number));
            }
        }

        /// <summary>Any amount, typed.</summary>
        private void DrawAmount()
        {
            typing = false;
            if (page != CityPage.CashMachine && page != CityPage.BankCounter)
            {
                return;
            }
            GUILayout.BeginHorizontal();
            GUILayout.Label("Other amount", textStyle, GUILayout.Width(120f));
            GUI.SetNextControlName(AmountField);
            amount = GUILayout.TextField(TextPaste.Field(AmountField, amount, 12), 12, GUILayout.Width(120f), GUILayout.Height(28f));
            typing = GUI.GetNameOfFocusedControl() == AmountField;
            bool takeOut = GUILayout.Button("Take out", GUILayout.Height(28f));
            bool putIn = GUILayout.Button("Put in", GUILayout.Height(28f));
            GUILayout.EndHorizontal();
            if (takeOut || putIn)
            {
                GUI.FocusControl(null);
                if (TryCents(amount, out long cents))
                {
                    Move(putIn, cents);
                }
                else
                {
                    answer = "Type an amount like 25 or 12.50.";
                }
            }
        }

        /// <summary>Reads "25", "12.50" or "12,5" as whole cents.</summary>
        public static bool TryCents(string text, out long cents)
        {
            cents = 0;
            string[] parts = (text ?? string.Empty).Trim().Replace(',', '.').Split('.');
            if (parts.Length > 2 || parts[0].Length == 0 || parts[0].Length > 9 || !long.TryParse(parts[0], System.Globalization.NumberStyles.None, null, out long euros))
            {
                return false;
            }
            int rest = 0;
            if (parts.Length == 2 && (parts[1].Length == 0 || parts[1].Length > 2 || !int.TryParse(parts[1].PadRight(2, '0'), System.Globalization.NumberStyles.None, null, out rest)))
            {
                return false;
            }
            cents = euros * 100 + rest;
            return cents > 0;
        }
    }
}
