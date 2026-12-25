using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Core;
using CityGame.Life;

namespace CityGame.Papers
{
    /// <summary>
    /// Server only: contracts that players write themselves and sign with a drawn signature. Everybody who signed gets a paper copy that can be lost or
    /// stolen like any other thing; a spare stays in the archive of the town hall. Nothing in a contract happens by itself: it is only proof. The other
    /// files have the paper copies, the screens, the pages and the admin commands.
    /// </summary>
    public sealed partial class PaperWorld
    {
        public const string Item = "contract";
        private const int LongestTitle = 60;
        private const float TidySeconds = 60f;
        private const float OfferSeconds = 3f;
        private const float RefusedSeconds = 60f;

        private readonly LifeWorld life;
        private readonly Dictionary<long, Contract> contracts = new Dictionary<long, Contract>();
        private readonly Dictionary<long, string> signatures = new Dictionary<long, string>();

        /// <summary>Which contract somebody has on their screen, as far as the server knows.</summary>
        private readonly Dictionary<ulong, long> reading = new Dictionary<ulong, long>();
        private readonly Dictionary<ulong, double> waitUntil = new Dictionary<ulong, double>();

        /// <summary>Who said no to whom, so nobody can keep pushing the same paper under a nose.</summary>
        private readonly Dictionary<(long author, long signer), double> refusedUntil = new Dictionary<(long author, long signer), double>();
        private long next = 1;
        private float tidyIn = TidySeconds;

        /// <summary>A contract for the screen of one player.</summary>
        public event Action<ulong, PaperView> Shown;

        /// <summary>The own signature for the computer of one player.</summary>
        public event Action<ulong, string> SignatureChanged;

        private PaperRules Rules => life.config.papers;

        public PaperWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow r in data.Rows(LifeTables.Contracts))
            {
                Contract c = new Contract
                {
                    id = r.Long(0), kind = r.Text(1), title = r.Text(2), text = r.Text(3), author = r.Long(4), state = (ContractState)r.Int(5), version = r.Int(6),
                    made = r.Time(7) ?? DateTime.UtcNow, changed = r.Time(8) ?? DateTime.UtcNow
                };
                contracts.Add(c.id, c);
                next = Math.Max(next, c.id + 1);
            }
            foreach (LifeRow r in data.Rows(LifeTables.ContractSigners))
            {
                Find(r.Long(0))?.signers.Add(new ContractSigner
                {
                    account = r.Long(1), place = r.Int(2), company = r.Long(3), name = r.Text(4), strokes = r.Text(5), at = r.Time(6), copied = r.Bool(7)
                });
            }
            foreach (Contract c in contracts.Values)
            {
                c.signers.Sort((a, b) => a.place.CompareTo(b.place));
            }
            foreach (LifeRow r in data.Rows(LifeTables.Signatures))
            {
                signatures[r.Long(0)] = r.Text(1);
            }
            AddMenus();
        }

        public Contract Find(long id)
        {
            return contracts.TryGetValue(id, out Contract c) ? c : null;
        }

        public IEnumerable<Contract> All => contracts.Values;

        /// <summary>The drawn signature of somebody, or "" when they never drew one.</summary>
        public string SignatureOf(long account)
        {
            return signatures.TryGetValue(account, out string strokes) ? strokes : string.Empty;
        }

        private static void Write(LifeChange change, Contract c)
        {
            change.Write(LifeTables.Contracts, c.id, c.kind, c.title, c.text, c.author, (int)c.state, c.version, c.made, c.changed);
        }

        private static void Write(LifeChange change, Contract c, ContractSigner s)
        {
            change.Write(LifeTables.ContractSigners, c.id, s.account, s.place, s.company, s.name, s.strokes, s.at, s.copied);
        }

        // ---------------------------------------------------------------- coming, going, waiting

        public void Join(LifePlayer player)
        {
            SignatureChanged?.Invoke(player.client, SignatureOf(player.owner));
            int waiting = 0;
            foreach (Contract c in contracts.Values)
            {
                waiting += c.state == ContractState.Open && WaitsFor(c, player.owner) ? 1 : 0;
            }
            if (waiting > 0)
            {
                life.Tell(player.client, (waiting == 1 ? "A contract waits" : waiting + " contracts wait") + " for your signature. See the Contracts app on your phone.");
            }
        }

        public void Leave(LifePlayer player)
        {
            reading.Remove(player.client);
            waitUntil.Remove(player.client);
        }

        /// <summary>A contract that not everybody signed in time goes back to its author.</summary>
        public void Second()
        {
            tidyIn -= 1f;
            if (tidyIn > 0f)
            {
                return;
            }
            tidyIn = TidySeconds;
            DateTime old = life.Now().AddDays(-Rules.open_days);
            List<Contract> late = null;
            foreach (Contract c in contracts.Values)
            {
                if (c.state == ContractState.Open && c.changed < old)
                {
                    (late = late ?? new List<Contract>()).Add(c);
                }
            }
            for (int i = 0; late != null && i < late.Count; i++)
            {
                if (IsDeal(late[i]))
                {
                    life.TellOwner(late[i].author, "Not everybody signed \"" + late[i].title + "\" in time. It is thrown away.");
                    Cancel(late[i]);
                    continue;
                }
                life.TellOwner(late[i].author, "Not everybody signed \"" + late[i].title + "\" in time. It is a draft again.");
                BackToDraft(late[i], null);
            }
        }

        private static bool WaitsFor(Contract c, long account)
        {
            ContractSigner s = c.SignerOf(account);
            return s != null && !s.at.HasValue;
        }

        // ---------------------------------------------------------------- what a player asks

        /// <summary>One request. The caller has checked the lengths. Returns what to say.</summary>
        public string Do(ulong client, PaperAsk what, PaperRequest r)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return null;
            }
            if (what == PaperAsk.Signature)
            {
                return Draw(player, r.strokes);
            }
            Contract c = Find(r.id);
            if (what == PaperAsk.Offer || what == PaperAsk.Show)
            {
                // Holding papers under noses goes slowly. What was typed is kept in any case.
                if (waitUntil.TryGetValue(client, out double until) && life.Clock() < until)
                {
                    return what == PaperAsk.Offer && c != null && c.state == ContractState.Draft ? Save(player, c, r.title, r.text) + " Wait a moment before you try again." : "One moment.";
                }
                waitUntil[client] = life.Clock() + OfferSeconds;
            }
            switch (what)
            {
                case PaperAsk.Save: return Save(player, c, r.title, r.text);
                case PaperAsk.Offer: return Offer(player, c, r.title, r.text);
                case PaperAsk.Sign: return Sign(player, c, r.version, r.strokes, r.company);
                case PaperAsk.Refuse: return Refuse(player, c);
                case PaperAsk.Withdraw: return Withdraw(player, c);
                case PaperAsk.Show: return ShowOther(player, c);
                case PaperAsk.Discard: return Discard(player, c);
                default: return null;
            }
        }

        /// <summary>A new draft from a template. Null with the reason when there are too many already.</summary>
        public Contract Start(LifePlayer player, string template, out string no)
        {
            PaperTemplate t = PaperTemplates.Find(template);
            int mine = 0;
            foreach (Contract other in contracts.Values)
            {
                mine += other.author == player.owner && other.state != ContractState.Signed ? 1 : 0;
            }
            no = t == null ? "There is no such page." : mine >= Rules.most_drafts ? "You are already writing " + mine + " contracts. Throw one away first." : null;
            if (no != null)
            {
                return null;
            }
            DateTime now = life.Now();
            string text = t.text.Replace("{me}", life.NameOf(player.owner)).Replace("{date}", DutchTime.FromUtc(now).ToString("d-M-yyyy"));
            Contract c = new Contract { id = next++, kind = t.id, title = t.title, text = text, author = player.owner, made = now, changed = now };
            contracts.Add(c.id, c);
            LifeChange change = new LifeChange();
            Write(change, c);
            life.Store(change);
            return c;
        }

        private static string NotYours(LifePlayer player, Contract c)
        {
            return c == null || c.author != player.owner ? "That is not your contract." : null;
        }

        /// <summary>Takes over what was typed. Without a change nothing is stored.</summary>
        private bool Take(Contract c, string title, string text)
        {
            title = TextPaste.Clean((title ?? string.Empty).Replace("<", string.Empty).Replace(">", string.Empty), LongestTitle, false);
            text = TextPaste.Clean(text, Rules.most_letters, true);
            if (title == c.title && text == c.text)
            {
                return false;
            }
            c.title = title;
            c.text = text;
            c.changed = life.Now();
            return true;
        }

        private string Save(LifePlayer player, Contract c, string title, string text)
        {
            string no = NotYours(player, c) ?? (c.state != ContractState.Draft ? "This text cannot be changed any more." : null);
            if (no != null)
            {
                return no;
            }
            if (Take(c, title, text))
            {
                LifeChange change = new LifeChange();
                Write(change, c);
                life.Store(change);
            }
            return "Saved.";
        }

        private string Offer(LifePlayer player, Contract c, string title, string text)
        {
            string no = NotYours(player, c) ?? (c.state == ContractState.Signed ? "This contract is signed already." : IsDeal(c) ? "Nobody can be added to this paper." : null);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            if (c.state == ContractState.Draft && Take(c, title, text))
            {
                Write(change, c);
                life.Store(change);
                change = new LifeChange();
            }
            if (c.title.Length < 3 || c.text.Length < 10)
            {
                return "Give it a title and write something first.";
            }
            LifePlayer other = life.Player(life.InFrontOf(player.client));
            if (other == null || other == player)
            {
                return "Stand in front of the person who has to sign.";
            }
            if (refusedUntil.TryGetValue((player.owner, other.owner), out double refused) && life.Clock() < refused)
            {
                return life.NameOf(other.owner) + " just said no. Talk first, and try again in a minute.";
            }
            if (c.state == ContractState.Open)
            {
                no = c.SignerOf(other.owner) != null ? "They have this contract already." : !c.NobodySigned ? "Somebody signed already, so nobody can be added."
                    : c.signers.Count >= Rules.most_signers ? "At most " + Rules.most_signers + " people sign one contract." : null;
                if (no != null)
                {
                    return no;
                }
            }
            else
            {
                c.state = ContractState.Open;
                c.version++;
                AddSigner(change, c, player.owner);
            }
            AddSigner(change, c, other.owner);
            c.changed = life.Now();
            Write(change, c);
            life.Store(change);
            life.Tell(other.client, life.NameOf(player.owner) + " puts a contract before you: \"" + c.title + "\". Read it well. It is also in the Contracts app on your phone.");
            Show(other.client, c, PaperView.FromSomebody);
            Refresh(c, other.client);
            return life.NameOf(other.owner) + " has it. Now both of you sign.";
        }

        private static void AddSigner(LifeChange change, Contract c, long account)
        {
            ContractSigner s = new ContractSigner { account = account, place = c.signers.Count };
            c.signers.Add(s);
            Write(change, c, s);
        }

        private string Sign(LifePlayer player, Contract c, int version, string strokes, long company)
        {
            ContractSigner s = c?.SignerOf(player.owner);
            if (s == null || c.state != ContractState.Open)
            {
                return "This contract does not wait for your signature.";
            }
            if (s.at.HasValue)
            {
                return "You signed already.";
            }
            if (version != c.version)
            {
                Show(player.client, c, PaperView.Asked);
                return "This contract was changed. Read it again.";
            }
            Company firm = company > 0 ? life.Companies.Find(company) : null;
            if (company != 0 && (firm == null || !firm.May(player.owner, Rights.Manage)))
            {
                return "You cannot sign for that company.";
            }
            string no = Strokes.Problem(strokes) ?? (IsDeal(c) ? firm != null ? "A home is for a person. Sign for yourself." : Deals == null ? "Not now." : Deals.WhyNot(c, player) : null);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            bool last = !c.signers.Exists(o => o != s && !o.at.HasValue);
            no = last && IsDeal(c) ? Deals.Execute(c, change) : null;
            if (no != null)
            {
                return no;
            }
            s.company = firm != null ? firm.id : 0;
            s.name = life.NameOf(player.owner) + (firm != null ? ", for " + firm.name : string.Empty);
            s.strokes = strokes;
            s.at = life.Now();
            Remember(change, player, strokes);
            bool all = !c.signers.Exists(o => !o.at.HasValue);
            if (all)
            {
                Close(c, change);
            }
            Write(change, c, s);
            life.Store(change);
            if (all)
            {
                for (int i = 0; i < c.signers.Count; i++)
                {
                    life.Items.Changed(c.signers[i].account);
                    life.TellOwner(c.signers[i].account, "\"" + c.title + "\" is signed by everybody: contract no. " + c.id + ". " + (c.signers[i].copied ? "Your paper copy is in your pocket."
                        : "Your pockets are full: your paper copy waits at the archive in the town hall, for free."));
                }
                LifeWorld.Log("Contract " + c.id + " is signed by " + c.signers.Count + " people.");
                if (IsDeal(c))
                {
                    Deals.Executed(c);
                }
            }
            else
            {
                TellOthers(c, player.owner, life.NameOf(player.owner) + " signed \"" + c.title + "\".");
            }
            Refresh(c, ulong.MaxValue);
            return all ? null : "You signed. The others still have to.";
        }

        /// <summary>The last signature: everybody gets a paper copy, or can fetch it when their pockets are full.</summary>
        private void Close(Contract c, LifeChange change)
        {
            c.state = ContractState.Signed;
            c.changed = life.Now();
            Write(change, c);
            ItemDef paper = Items.Find(Item);
            for (int i = 0; i < c.signers.Count; i++)
            {
                c.signers[i].copied = life.Items.PackOf(c.signers[i].account).Put(paper, 1, change, (int)c.id);
                Write(change, c, c.signers[i]);
            }
        }

        private void Remember(LifeChange change, LifePlayer player, string strokes)
        {
            signatures[player.owner] = strokes;
            change.Write(LifeTables.Signatures, player.owner, strokes, life.Now());
            SignatureChanged?.Invoke(player.client, strokes);
        }

        private string Draw(LifePlayer player, string strokes)
        {
            string no = Strokes.Problem(strokes);
            if (no != null)
            {
                return no;
            }
            LifeChange change = new LifeChange();
            Remember(change, player, strokes);
            life.Store(change);
            return "This is your signature now. It is on your ID card too.";
        }

        private string Refuse(LifePlayer player, Contract c)
        {
            if (c == null || c.state != ContractState.Open || c.author == player.owner || c.SignerOf(player.owner) == null)
            {
                return "This contract does not wait for your signature.";
            }
            string name = life.NameOf(player.owner);
            refusedUntil[(c.author, player.owner)] = life.Clock() + RefusedSeconds;
            if (IsDeal(c))
            {
                life.TellOwner(c.author, name + " does not sign \"" + c.title + "\".");
                Cancel(c);
                return "You did not sign.";
            }
            life.TellOwner(c.author, name + " does not sign \"" + c.title + "\". It is a draft again, so you can change it.");
            BackToDraft(c, player);
            return "You did not sign.";
        }

        private string Withdraw(LifePlayer player, Contract c)
        {
            string no = NotYours(player, c) ?? (c.state != ContractState.Open ? "That does nothing now." : null);
            if (no != null)
            {
                return no;
            }
            TellOthers(c, player.owner, life.NameOf(player.owner) + " took back \"" + c.title + "\".");
            if (IsDeal(c))
            {
                Cancel(c);
                return "The paper is thrown away.";
            }
            BackToDraft(c, player);
            return "It is a draft again. All signatures are gone.";
        }

        /// <summary>Everybody who had it on the screen loses it, except the author, who can write again.</summary>
        private void BackToDraft(Contract c, LifePlayer by)
        {
            LifeChange change = new LifeChange();
            for (int i = 0; i < c.signers.Count; i++)
            {
                change.Delete(LifeTables.ContractSigners, c.id, c.signers[i].account);
            }
            List<ContractSigner> had = new List<ContractSigner>(c.signers);
            c.signers.Clear();
            c.state = ContractState.Draft;
            c.changed = life.Now();
            Write(change, c);
            life.Store(change);
            for (int i = 0; i < had.Count; i++)
            {
                life.Notify(had[i].account, LifeView.Phone);
            }
            Refresh(c, ulong.MaxValue);
        }

        private string Discard(LifePlayer player, Contract c)
        {
            string no = NotYours(player, c) ?? (c.state != ContractState.Draft ? "Take it back first." : null);
            if (no != null)
            {
                return no;
            }
            contracts.Remove(c.id);
            LifeChange change = new LifeChange();
            change.Delete(LifeTables.Contracts, c.id);
            life.Store(change);
            CloseWindows(c.id);
            return "The draft is thrown away.";
        }
    }
}
