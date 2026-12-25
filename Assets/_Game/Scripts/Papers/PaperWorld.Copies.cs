using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Interiors;

namespace CityGame.Papers
{
    /// <summary>The paper copies in people's pockets, the archive in the town hall, and the pages on the phone and at the desk.</summary>
    public sealed partial class PaperWorld
    {
        private const int MostListed = 30;

        // ---------------------------------------------------------------- paper copies

        /// <summary>Somebody looks at a paper in their pocket. Whoever has it can read it.</summary>
        public string Read(ulong client, int number)
        {
            Contract c = Find(number);
            if (c == null || c.state != ContractState.Signed)
            {
                return "Nobody can read this paper any more.";
            }
            Show(client, c, PaperView.Asked, true);
            return null;
        }

        private bool HasPaper(long account, long id)
        {
            Pack pack = life.Items.PackOf(account);
            for (int i = 0; i < pack.Size; i++)
            {
                if (pack.ItemAt(i) == Item && pack.MarkAt(i) == id)
                {
                    return true;
                }
            }
            return false;
        }

        private string ShowOther(LifePlayer player, Contract c)
        {
            if (c == null || c.state != ContractState.Signed || !HasPaper(player.owner, c.id))
            {
                return "You do not have that paper.";
            }
            LifePlayer other = life.Player(life.InFrontOf(player.client));
            if (other == null || other == player)
            {
                return "Nobody is standing in front of you.";
            }
            life.Tell(other.client, life.NameOf(player.owner) + " shows you contract no. " + c.id + ".");
            Show(other.client, c, PaperView.FromSomebody);
            return "You show it to " + life.NameOf(other.owner) + ".";
        }

        /// <summary>Another paper copy from the archive. The first one is free when it never reached the pocket.</summary>
        public string Copy(LifePlayer player, Contract c)
        {
            ContractSigner s = c?.SignerOf(player.owner);
            if (s == null || c.state != ContractState.Signed)
            {
                return "The archive only gives a copy to people who signed.";
            }
            ItemDef paper = Items.Find(Item);
            Pack pack = life.Items.PackOf(player.owner);
            if (pack.Room(paper) < 1)
            {
                return "Your pockets are full.";
            }
            LifeChange change = new LifeChange();
            long fee = s.copied ? Rules.archive_fee_cents : 0;
            if (fee > 0)
            {
                string no = life.Companies.PlayerPays(player, fee, player.payCash, WalletAccounts.Government, "Copy of contract " + c.id, change, out _);
                if (no != null)
                {
                    return no;
                }
                life.Companies.BookTown(change, "archive", fee, 0, "Copy of contract " + c.id);
            }
            pack.Put(paper, 1, change, (int)c.id);
            s.copied = true;
            Write(change, c, s);
            life.Items.Done(player.owner, change);
            return "Here is your copy of contract no. " + c.id + "." + (fee > 0 ? " That was " + Money.Format(fee) + "." : string.Empty);
        }

        private bool AtArchive(LifePlayer player)
        {
            return life.CanReach(player.client, DeskKind.Archive);
        }

        // ---------------------------------------------------------------- pages

        private void AddMenus()
        {
            life.AddMenu("papers", null, (p, a) => ListPage(p), (p, a, act, t) => ListAct(p, act));
            life.AddMenu("archive", (p, a) => AtArchive(p) ? null : "Walk up to the archive in the town hall first.", (p, a) => ArchivePage(p), (p, a, act, t) => ArchiveAct(p, act));
        }

        /// <summary>The newest first.</summary>
        private List<Contract> Of(long account, ContractState state)
        {
            List<Contract> found = new List<Contract>();
            foreach (Contract c in contracts.Values)
            {
                if (c.state == state && (state == ContractState.Signed ? c.SignerOf(account) != null : c.author == account || c.SignerOf(account) != null))
                {
                    found.Add(c);
                }
            }
            found.Sort((a, b) => b.changed.CompareTo(a.changed));
            return found;
        }

        private static string TitleOf(Contract c)
        {
            return c.title.Length > 0 ? c.title : "(no title)";
        }

        private string With(Contract c, long account)
        {
            string others = string.Empty;
            for (int i = 0; i < c.signers.Count; i++)
            {
                if (c.signers[i].account != account)
                {
                    others += (others.Length > 0 ? ", " : string.Empty) + (c.signers[i].name.Length > 0 ? c.signers[i].name : life.NameOf(c.signers[i].account));
                }
            }
            return others.Length > 0 ? "with " + others : string.Empty;
        }

        private MenuPage ListPage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Contracts", text = "Write a contract, stand in front of the other person and put it before them. Everybody who signs gets a paper copy. Only agreements about homes are carried out by the town; for the rest nothing is paid by itself." };
            List<Contract> open = Of(player.owner, ContractState.Open);
            for (int i = 0; i < open.Count; i++)
            {
                page.Button((WaitsFor(open[i], player.owner) ? "Read and sign: " : "Waits for others: ") + TitleOf(open[i]) + " " + With(open[i], player.owner), "open " + open[i].id);
            }
            List<Contract> drafts = Of(player.owner, ContractState.Draft);
            for (int i = 0; i < drafts.Count; i++)
            {
                page.Button("Draft: " + TitleOf(drafts[i]), "open " + drafts[i].id);
            }
            for (int i = 0; i < PaperTemplates.All.Length; i++)
            {
                page.Button("New: " + PaperTemplates.All[i].name.ToLowerInvariant(), "new " + PaperTemplates.All[i].id);
            }
            page.Button(SignatureOf(player.owner).Length > 0 ? "Draw a new signature" : "Draw my signature", "signature");
            List<Contract> signed = Of(player.owner, ContractState.Signed);
            for (int i = 0; i < signed.Count && i < MostListed; i++)
            {
                page.Line("No. " + signed[i].id + "  " + signed[i].title + " " + With(signed[i], player.owner) + ", " + DutchTime.FromUtc(signed[i].changed).ToString("d-M-yyyy"));
            }
            return signed.Count > 0 ? page.Line("Read them from the paper in your pocket. Lost it? The archive in the town hall has a spare.") : page;
        }

        private string ListAct(LifePlayer player, string act)
        {
            if (act == "signature")
            {
                Shown?.Invoke(player.client, new PaperView { title = "My signature", status = "It goes on your ID card, and you can use it for contracts.", can = (int)PaperCan.Draw, open = PaperView.Asked });
                return null;
            }
            if (act.StartsWith("new ", StringComparison.Ordinal))
            {
                Contract made = Start(player, act.Substring(4), out string no);
                if (made != null)
                {
                    Show(player.client, made, PaperView.Asked);
                }
                return no;
            }
            Contract c = act.StartsWith("open ", StringComparison.Ordinal) && long.TryParse(act.Substring(5), out long id) ? Find(id) : null;
            if (c == null || c.state == ContractState.Signed || c.author != player.owner && (c.state == ContractState.Draft || c.SignerOf(player.owner) == null))
            {
                return "That contract is not here any more.";
            }
            Show(player.client, c, PaperView.Asked);
            return null;
        }

        private MenuPage ArchivePage(LifePlayer player)
        {
            MenuPage page = new MenuPage { title = "Archive of the town hall", text = "The spare of every contract you signed. Another paper copy costs " + Money.Format(Rules.archive_fee_cents) + "." };
            List<Contract> signed = Of(player.owner, ContractState.Signed);
            for (int i = 0; i < signed.Count && i < MostListed * 2; i++)
            {
                Contract c = signed[i];
                page.Button("No. " + c.id + "  " + c.title + " " + With(c, player.owner) + ", " + DutchTime.FromUtc(c.changed).ToString("d-M-yyyy") + (c.SignerOf(player.owner).copied ? string.Empty : "   (first copy, free)"),
                    "copy " + c.id, c.SignerOf(player.owner).copied);
            }
            return signed.Count > 0 ? page : page.Line("There is nothing with your signature yet. Write a contract with the Contracts app on your phone.");
        }

        private string ArchiveAct(LifePlayer player, string act)
        {
            return act.StartsWith("copy ", StringComparison.Ordinal) && long.TryParse(act.Substring(5), out long id) ? Copy(player, Find(id)) : null;
        }
    }
}
