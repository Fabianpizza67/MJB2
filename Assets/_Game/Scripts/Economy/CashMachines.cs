using System;
using System.Collections.Generic;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Economy
{
    /// <summary>
    /// Server: the cash machines and the counter of the bank. Money only moves between the cash and the bank account of the same player, in one step
    /// of the wallet, so nothing can be made or lost, whatever happens to the connection. A repeated request (a double click, or a message that came
    /// twice) is answered with the first answer and does nothing.
    /// </summary>
    public static class CashMachines
    {
        public const long MostCents = 10000000;
        public const float SecondsBetween = 0.4f;

        private sealed class Last
        {
            public uint request;
            public float at = float.MinValue;
            public string answer;
            public bool ok;
        }

        private static readonly Dictionary<ulong, Last> LastOf = new Dictionary<ulong, Last>();

        /// <summary>Whether a player stands at a machine or at the bank counter. Replaceable for the self-tests.</summary>
        public static Func<ulong, bool> CanReach = AtMachine;

        /// <summary>Why this much cash of this player cannot be put in the bank, or null.</summary>
        public static Func<ulong, long, string> Refuse { get; set; }

        /// <summary>The clock. Replaceable for the self-tests.</summary>
        public static Func<float> Now = Clock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void Reset()
        {
            LastOf.Clear();
            CanReach = AtMachine;
            Now = Clock;
        }

        private static bool AtMachine(ulong clientId)
        {
            return RoomDesks.CanReach(clientId, DeskKind.Atm) || RoomDesks.CanReach(clientId, DeskKind.BankCounter);
        }

        private static float Clock()
        {
            return Time.unscaledTime;
        }

        public static void Forget(ulong clientId)
        {
            LastOf.Remove(clientId);
        }

        /// <summary>Puts cash in the bank (deposit) or takes it out. The text says what happened.</summary>
        public static bool Move(ulong clientId, bool deposit, long cents, uint request, out string answer)
        {
            if (!LastOf.TryGetValue(clientId, out Last last))
            {
                last = new Last();
                LastOf.Add(clientId, last);
            }
            if (request != 0 && request == last.request)
            {
                answer = last.answer;
                return last.ok;
            }
            if (!CanReach(clientId))
            {
                answer = "Walk up to the machine first.";
                return false;
            }
            if (cents <= 0 || cents > MostCents)
            {
                answer = cents <= 0 ? "Pick an amount first." : "At most " + Money.Format(MostCents) + " at a time.";
                return false;
            }
            if (Now() - last.at < SecondsBetween)
            {
                answer = "One moment, the machine is busy.";
                return false;
            }
            string no = deposit ? Refuse?.Invoke(clientId, cents) : null;
            if (no != null)
            {
                answer = no;
                return false;
            }
            string account = Wallets.PlayerAccount(clientId);
            MoneyKind from = deposit ? MoneyKind.Cash : MoneyKind.Bank;
            MoneyKind to = deposit ? MoneyKind.Bank : MoneyKind.Cash;
            bool ok = Wallets.Service.TryTransfer(account, from, account, to, cents, deposit ? "cash deposit" : "cash withdrawal");
            answer = ok ? Money.Format(cents) + (deposit ? " is now in your bank account." : " in cash. Take your money.")
                : deposit ? "You do not have that much cash." : "There is not enough in your bank account.";
            last.request = request;
            last.at = Now();
            last.answer = answer;
            last.ok = ok;
            return ok;
        }
    }
}
