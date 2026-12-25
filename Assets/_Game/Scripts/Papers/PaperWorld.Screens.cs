using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;

namespace CityGame.Papers
{
    /// <summary>What everybody has on the screen: a contract is sent again when something of it changes.</summary>
    public sealed partial class PaperWorld
    {
        // ---------------------------------------------------------------- the screens

        private void TellOthers(Contract c, long except, string text)
        {
            for (int i = 0; i < c.signers.Count; i++)
            {
                if (c.signers[i].account != except)
                {
                    life.TellOwner(c.signers[i].account, text);
                }
            }
        }

        private void Show(ulong client, Contract c, int open, bool paper = false)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return;
            }
            reading[client] = c.id;
            PaperView view = ViewOf(c, player.owner, paper);
            view.open = open;
            Shown?.Invoke(client, view);
        }

        /// <summary>Everybody who has it on the screen sees what changed. Who may not see it any more loses it.</summary>
        private void Refresh(Contract c, ulong except)
        {
            List<ulong> all = new List<ulong>(reading.Keys);
            for (int i = 0; i < all.Count; i++)
            {
                LifePlayer player = life.Player(all[i]);
                if (player == null || reading[all[i]] != c.id || all[i] == except)
                {
                    continue;
                }
                if (c.author == player.owner || c.SignerOf(player.owner) != null)
                {
                    Show(all[i], c, PaperView.No, c.state == ContractState.Signed && HasPaper(player.owner, c.id));
                }
                else
                {
                    reading.Remove(all[i]);
                    Shown?.Invoke(all[i], new PaperView { id = c.id, close = true });
                }
            }
            for (int i = 0; i < c.signers.Count; i++)
            {
                life.Notify(c.signers[i].account, LifeView.Phone);
            }
        }

        private void CloseWindows(long id)
        {
            List<ulong> all = new List<ulong>(reading.Keys);
            for (int i = 0; i < all.Count; i++)
            {
                if (reading[all[i]] == id)
                {
                    reading.Remove(all[i]);
                    Shown?.Invoke(all[i], new PaperView { id = id, close = true });
                }
            }
        }

        private PaperView ViewOf(Contract c, long account, bool paper)
        {
            PaperView v = new PaperView { id = c.id, version = c.version, title = c.title, text = c.text, letters = Rules.most_letters, status = StatusOf(c) };
            bool author = c.author == account;
            PaperCan can = paper ? PaperCan.Show : PaperCan.Read;
            if (c.state == ContractState.Draft && author)
            {
                can |= PaperCan.Edit | PaperCan.Offer | PaperCan.Discard;
            }
            else if (c.state == ContractState.Open)
            {
                can |= WaitsFor(c, account) ? author ? PaperCan.Sign : PaperCan.Sign | PaperCan.Refuse : PaperCan.Read;
                can |= author ? PaperCan.Withdraw | (!IsDeal(c) && c.NobodySigned && c.signers.Count < Rules.most_signers ? PaperCan.Offer : PaperCan.Read) : PaperCan.Read;
            }
            v.can = (int)can;
            v.names = new string[c.signers.Count];
            v.dates = new string[c.signers.Count];
            v.strokes = new string[c.signers.Count];
            for (int i = 0; i < c.signers.Count; i++)
            {
                ContractSigner s = c.signers[i];
                v.names[i] = s.at.HasValue ? s.name : life.NameOf(s.account);
                v.dates[i] = s.at.HasValue ? DutchTime.FromUtc(s.at.Value).ToString("d-M-yyyy H:mm") : "not signed yet";
                v.strokes[i] = s.strokes;
            }
            if (v.Can(PaperCan.Sign))
            {
                List<Company> firms = life.Companies.With(account, Rights.Manage);
                v.companies = new long[firms.Count];
                v.companyNames = new string[firms.Count];
                for (int i = 0; i < firms.Count; i++)
                {
                    v.companies[i] = firms[i].id;
                    v.companyNames[i] = firms[i].name;
                }
            }
            return v;
        }

        private string StatusOf(Contract c)
        {
            if (c.state == ContractState.Draft)
            {
                return "A draft: only you can read it." + (c.text.Contains(PaperTemplates.Dots) ? " Fill in the dots." : string.Empty);
            }
            if (c.state == ContractState.Signed)
            {
                return "Contract no. " + c.id + ", signed by everybody on " + DutchTime.FromUtc(c.changed).ToString("d-M-yyyy") + ". A spare is in the archive of the town hall.";
            }
            string waits = string.Empty;
            for (int i = 0; i < c.signers.Count; i++)
            {
                if (!c.signers[i].at.HasValue)
                {
                    waits += (waits.Length > 0 ? ", " : string.Empty) + life.NameOf(c.signers[i].account);
                }
            }
            return "Waits for: " + waits + "." + (c.text.Contains(PaperTemplates.Dots) ? " Careful: there are still dots in the text." : string.Empty);
        }
    }
}
