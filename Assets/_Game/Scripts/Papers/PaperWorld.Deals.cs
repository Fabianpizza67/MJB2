using System;
using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Papers
{
    /// <summary>What happens by itself when a contract with a fixed text is signed by everybody. The homes use it.</summary>
    public interface IPaperDeals
    {
        /// <summary>Null when this can still happen, else why not. Asked at every signature.</summary>
        string WhyNot(Contract c, LifePlayer signer);

        /// <summary>The last signature: money, ownership and the signed paper become one change. Null when it is done; else nothing happened.</summary>
        string Execute(Contract c, LifeChange change);

        /// <summary>After it is stored: keys, messages and everything that is not in the change.</summary>
        void Executed(Contract c);

        /// <summary>The paper is thrown away without all signatures.</summary>
        void Gone(Contract c, LifeChange change);
    }

    /// <summary>Contracts that the town writes for people: their text is fixed, and the last signature makes what is in it happen.</summary>
    public sealed partial class PaperWorld
    {
        public const string HomeKind = "home";

        /// <summary>Set by the homes.</summary>
        public IPaperDeals Deals { get; set; }

        private static bool IsDeal(Contract c)
        {
            return c.kind == HomeKind;
        }

        /// <summary>Makes a contract that waits at once for the signature of all these people. The caller adds its own rows to the change and stores it.</summary>
        public Contract Fixed(string title, string text, long author, List<long> signers, LifeChange change)
        {
            DateTime now = life.Now();
            Contract c = new Contract { id = next++, kind = HomeKind, title = title, text = text, author = author, state = ContractState.Open, made = now, changed = now };
            contracts.Add(c.id, c);
            Write(change, c);
            for (int i = 0; i < signers.Count; i++)
            {
                AddSigner(change, c, signers[i]);
            }
            return c;
        }

        public void ShowTo(ulong client, Contract c)
        {
            Show(client, c, PaperView.Asked);
        }

        /// <summary>A contract about something that cannot happen any more. Signed ones stay for ever.</summary>
        public void Cancel(Contract c)
        {
            if (c == null || c.state == ContractState.Signed || !contracts.Remove(c.id))
            {
                return;
            }
            LifeChange change = new LifeChange();
            for (int i = 0; i < c.signers.Count; i++)
            {
                change.Delete(LifeTables.ContractSigners, c.id, c.signers[i].account);
            }
            change.Delete(LifeTables.Contracts, c.id);
            Deals?.Gone(c, change);
            life.Store(change);
            for (int i = 0; i < c.signers.Count; i++)
            {
                life.Notify(c.signers[i].account, LifeView.Phone);
            }
            CloseWindows(c.id);
        }
    }
}
