using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Companies.EditorTools;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Papers.EditorTools
{
    /// <summary>Contracts: writing, putting before somebody, signing, the paper copies, the archive, and a restart.</summary>
    public static class SelfTestsPapers
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;
        private const string Text = "Bob bakes ten breads for Ann.\nAnn pays five euros.";

        private static readonly Dictionary<ulong, PaperView> Seen = new Dictionary<ulong, PaperView>();

        private static void Check(bool ok, string what)
        {
            SelfTests.Check(ok, "papers: " + what);
        }

        public static void Run()
        {
            Drawing();
            Writing();
            Signing();
            Refusing();
            ForCompany();
            Copies();
            FullPockets();
            Late();
            Thieves();
            Admins();
            Restart();
        }

        // ---------------------------------------------------------------- help

        private static LifeRig Rig(long money = 50000)
        {
            LifeRig.Money(money, money);
            LifeRig rig = new LifeRig().Join(Ann, Bob, Cor);
            Watch(rig);
            return rig;
        }

        private static void Watch(LifeRig rig)
        {
            Seen.Clear();
            rig.life.Papers.Shown += (client, view) => Seen[client] = JsonUtility.FromJson<PaperView>(JsonUtility.ToJson(view));
        }

        /// <summary>Something that looks like a name, another one for every seed.</summary>
        internal static string Scribble(int seed)
        {
            List<Vector2> line = new List<Vector2>();
            for (int i = 0; i <= 120; i++)
            {
                float t = i / 120f;
                line.Add(new Vector2(0.1f + 0.75f * t + 0.02f * Mathf.Sin(t * 60f), 0.5f + 0.3f * Mathf.Sin(t * (20f + seed)) * (1f - 0.5f * t)));
            }
            return Strokes.Pack(new List<List<Vector2>> { line, new List<Vector2> { new Vector2(0.1f, 0.2f), new Vector2(0.9f, 0.15f) } });
        }

        private static string Ask(LifeRig rig, ulong who, PaperAsk what, Contract c, string title = "", string text = "", string strokes = "", long company = 0, int version = -1)
        {
            // Two papers under a nose need a moment between them.
            rig.clock += 5d;
            return rig.life.Papers.Do(who, what, new PaperRequest { id = c != null ? c.id : 0, version = version < 0 && c != null ? c.version : version, title = title, text = text, strokes = strokes, company = company });
        }

        private static Contract Draft(LifeRig rig, ulong who = Ann)
        {
            Seen.Remove(who);
            string answer = rig.Choose(who, "papers", "New: blank page");
            Check(Seen.ContainsKey(who), "a new draft on the screen: " + answer);
            return rig.life.Papers.Find(Seen[who].id);
        }

        /// <summary>Ann wrote it and put it before Bob.</summary>
        private static Contract Offered(LifeRig rig)
        {
            Contract c = Draft(rig);
            rig.inFront = Bob;
            Ask(rig, Ann, PaperAsk.Offer, c, "Ten breads", Text);
            Check(c.state == ContractState.Open && c.signers.Count == 2, "it lies before Bob");
            return c;
        }

        private static Contract Signed(LifeRig rig)
        {
            Contract c = Offered(rig);
            Ask(rig, Ann, PaperAsk.Sign, c, strokes: Scribble(1));
            Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2));
            Check(c.state == ContractState.Signed, "both signed");
            return c;
        }

        private static int PaperSlot(LifeRig rig, ulong who, long id)
        {
            Pack pack = rig.life.Items.PackOf(rig.owners[who]);
            for (int i = 0; i < pack.Size; i++)
            {
                if (pack.ItemAt(i) == PaperWorld.Item && pack.MarkAt(i) == id)
                {
                    return i;
                }
            }
            return -1;
        }

        // ---------------------------------------------------------------- the tests

        private static void Drawing()
        {
            List<Vector2> wave = new List<Vector2>();
            for (int i = 0; i <= 3000; i++)
            {
                wave.Add(new Vector2(i / 3000f, 0.5f + 0.45f * Mathf.Sin(i * 0.02f)));
            }
            string text = Strokes.Pack(new List<List<Vector2>> { wave });
            Check(text.Length <= Strokes.LongestText && Strokes.TryRead(text, out List<Vector2[]> back) && back.Count == 1 && Strokes.Problem(text) == null, "a long signature fits: " + text.Length + " characters");
            Strokes.TryRead(text, out back);
            float worst = 0f;
            for (int i = 0; i < wave.Count; i += 7)
            {
                float best = 9f;
                for (int j = 1; j < back[0].Length; j++)
                {
                    Vector2 a = back[0][j - 1];
                    Vector2 along = back[0][j] - a;
                    float t = Mathf.Clamp01(Vector2.Dot(wave[i] - a, along) / Mathf.Max(1e-6f, along.sqrMagnitude));
                    best = Mathf.Min(best, (wave[i] - a - along * t).magnitude);
                }
                worst = Mathf.Max(worst, best);
            }
            Check(worst < 0.03f, "it still looks the same: at most " + worst + " beside the line");
            List<List<Vector2>> many = new List<List<Vector2>>();
            for (int i = 0; i < 80; i++)
            {
                many.Add(new List<Vector2> { new Vector2(0.01f * i, 0.2f), new Vector2(0.01f * i + 0.05f, 0.8f) });
            }
            Check(Strokes.Problem(Strokes.Pack(many)) == null, "eighty short lines become a signature too");
            Check(Strokes.Pack(new List<List<Vector2>>()) == null && Strokes.Pack(new List<List<Vector2>> { new List<Vector2> { Vector2.one } }) == null, "nothing drawn is nothing");
            foreach (string bad in new[] { null, string.Empty, "abc", "not base64!!", Convert.ToBase64String(new byte[] { 2, 2, 0, 0, 0, 255, 255, 255 }), Convert.ToBase64String(new byte[] { 1, 9, 0, 0, 0, 255, 255, 255 }),
                Convert.ToBase64String(new byte[] { 1, 1, 0, 0, 0, 1, 255, 255, 255 }), Convert.ToBase64String(new byte[] { 1, 2, 10, 0, 10, 12, 0, 12 }), Convert.ToBase64String(new byte[] { 1, 2, 0, 0, 0, 255, 255, 255, 7 }), Convert.ToBase64String(new byte[600]), new string('A', 5000) })
            {
                Check(Strokes.Problem(bad) != null, "no signature: " + (bad == null ? "null" : bad.Substring(0, Math.Min(12, bad.Length))));
            }
            Check(Marks.Join(1, 100, 3, 200) == 175 && Marks.Join(0, 5, 2, 7) == 7 && Marks.Join(2, 7, 0, 5) == 7 && Marks.Join(1, 100, 1, 101) == 100, "piles share their mark, never in favour of the player");
        }

        private static void Writing()
        {
            LifeRig rig = Rig();
            Check(PaperTemplates.All.Length == 5 && PaperTemplates.Find("job") != null && PaperTemplates.Find("delivery") != null && PaperTemplates.Find("rent") != null && PaperTemplates.Find("supply") != null
                && PaperTemplates.Find("blank").text.Length == 0, "a blank page and four templates");
            rig.Choose(Ann, "papers", "New: job contract");
            PaperView view = Seen[Ann];
            Check(view.open == PaperView.Asked && view.Can(PaperCan.Edit) && !view.Can(PaperCan.Sign) && view.text.Contains("Employer: Ann Bakker") && view.text.Contains("22-12-2026") && view.text.Contains(PaperTemplates.Dots),
                "a template with the name and the date filled in");
            Contract c = rig.life.Papers.Find(view.id);
            Check(Ask(rig, Bob, PaperAsk.Save, c, "Mine now", "All for Bob") == "That is not your contract." && c.text == view.text, "nobody else writes in a draft");
            Check(!rig.Read(Bob, "papers").Contains("Draft:"), "nobody else sees a draft");
            Ask(rig, Ann, PaperAsk.Save, c, "  Work <b>now</b>\u200B ", "One\r\nTwo\tthree\u0007" + new string('x', 5000));
            Check(c.title == "Work bnow/b" && c.text.StartsWith("One\nTwo three" + "xxx") && c.text.Length == rig.life.config.papers.most_letters, "what is typed is cleaned and cut: " + c.title);
            int before = rig.stored.Count;
            Ask(rig, Ann, PaperAsk.Save, c, c.title, c.text);
            Check(rig.stored.Count == before, "saving without a change stores nothing");
            for (int i = 0; i < 20; i++)
            {
                rig.life.Papers.Start(rig.life.Player(Ann), "blank", out _);
            }
            int mine = 0;
            foreach (Contract each in rig.life.Papers.All)
            {
                mine += each.author == 1 ? 1 : 0;
            }
            Check(mine == rig.life.config.papers.most_drafts, "at most ten drafts: " + mine);
            Ask(rig, Bob, PaperAsk.Discard, c);
            Check(rig.life.Papers.Find(c.id) != null, "nobody else throws it away");
            Ask(rig, Ann, PaperAsk.Discard, c);
            Check(rig.life.Papers.Find(c.id) == null && Seen[Ann].close, "a draft goes in the bin");
            LifeDatabase.Same("drafts", rig);
        }

        private static void Signing()
        {
            LifeRig rig = Rig();
            Contract c = Draft(rig);
            Check(Ask(rig, Ann, PaperAsk.Offer, c, "Ten breads", Text) == "Stand in front of the person who has to sign." && c.state == ContractState.Draft && c.text == Text, "nobody there: only saved");
            rig.inFront = Ann;
            Ask(rig, Ann, PaperAsk.Offer, c, "Ten breads", Text);
            Check(c.state == ContractState.Draft, "not with yourself");
            rig.inFront = Bob;
            Ask(rig, Ann, PaperAsk.Offer, c, "x", "y");
            Check(c.state == ContractState.Draft, "an empty page is not a contract");
            Ask(rig, Ann, PaperAsk.Offer, c, "Ten breads", Text);
            PaperView view = Seen[Bob];
            Check(c.state == ContractState.Open && view.open == PaperView.FromSomebody && view.text == Text && view.Can(PaperCan.Sign) && view.Can(PaperCan.Refuse) && !view.Can(PaperCan.Edit) && !view.Can(PaperCan.Withdraw),
                "Bob gets it before him");
            Ask(rig, Ann, PaperAsk.Save, c, "Ten breads", Text + " Bob pays a million.");
            Ask(rig, Bob, PaperAsk.Save, c, "Ten breads", "Nothing.");
            Check(c.text == Text, "the text does not change any more");
            Check(Ask(rig, Cor, PaperAsk.Sign, c, strokes: Scribble(3)) == "This contract does not wait for your signature.", "Cor has nothing to sign");
            Check(Ask(rig, Bob, PaperAsk.Sign, c) == "Draw your signature first." && Ask(rig, Bob, PaperAsk.Sign, c, strokes: "rubbish") != null && !c.SignerOf(2).at.HasValue, "without a signature nothing is signed");
            Check(Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2), version: c.version - 1).StartsWith("This contract was changed") && !c.SignerOf(2).at.HasValue, "an older text cannot be signed");
            rig.inFront = Cor;
            Ask(rig, Bob, PaperAsk.Offer, c);
            Check(c.signers.Count == 2, "only the writer adds people");
            Check(Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2)) == "You signed. The others still have to." && c.state == ContractState.Open && rig.Count(Bob, PaperWorld.Item) == 0, "one of two signed");
            Ask(rig, Ann, PaperAsk.Offer, c);
            Check(c.signers.Count == 2, "nobody comes in after the first signature");
            Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(9));
            Check(c.SignerOf(2).strokes == Scribble(2), "a signature stays as it is");
            Ask(rig, Ann, PaperAsk.Sign, c, strokes: Scribble(1));
            Check(c.state == ContractState.Signed && rig.Count(Ann, PaperWorld.Item) == 1 && rig.Count(Bob, PaperWorld.Item) == 1 && PaperSlot(rig, Bob, c.id) >= 0, "both have a paper copy");
            int before = rig.stored.Count;
            Ask(rig, Ann, PaperAsk.Save, c, "Changed", "Changed text");
            Ask(rig, Ann, PaperAsk.Withdraw, c);
            Ask(rig, Bob, PaperAsk.Refuse, c);
            Ask(rig, Ann, PaperAsk.Discard, c);
            Ask(rig, Ann, PaperAsk.Offer, c, "Changed", "Changed text");
            Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(5));
            Check(c.state == ContractState.Signed && c.text == Text && c.signers.Count == 2 && rig.stored.Count == before && rig.Count(Ann, PaperWorld.Item) == 1, "a signed contract never changes");
            Check(rig.life.Papers.SignatureOf(2) == Scribble(2) && rig.life.Papers.SignatureOf(3).Length == 0, "the signature is kept for the ID card");
            view = null;
            rig.life.Items.Use(Bob, PaperSlot(rig, Bob, c.id));
            view = Seen[Bob];
            Check(view.open == PaperView.Asked && view.Can(PaperCan.Show) && !view.Can(PaperCan.Sign) && view.names.Length == 2 && view.names[0] == "Ann Bakker" && view.strokes[1] == Scribble(2), "Bob reads his copy");
            LifeDatabase.Same("a signed contract", rig);
        }

        private static void Refusing()
        {
            LifeRig rig = Rig();
            Contract c = Offered(rig);
            Ask(rig, Ann, PaperAsk.Sign, c, strokes: Scribble(1));
            int version = c.version;
            Ask(rig, Bob, PaperAsk.Refuse, c);
            Check(c.state == ContractState.Draft && c.signers.Count == 0 && Seen[Bob].close && Seen[Ann].Can(PaperCan.Edit), "Bob says no: a draft again, and Ann's signature is gone");
            Check(Ask(rig, Ann, PaperAsk.Offer, c, "Ten breads", Text + " Six euros.").Contains("just said no") && c.text.EndsWith("Six euros."), "not again at once, but the new text is kept");
            rig.clock += 61d;
            Ask(rig, Ann, PaperAsk.Offer, c, "Ten breads", c.text);
            Check(c.state == ContractState.Open && c.version == version + 1, "a minute later it can lie before him again");
            Check(Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2), version: version).StartsWith("This contract was changed"), "with the old text on his screen he cannot sign");
            Ask(rig, Bob, PaperAsk.Withdraw, c);
            Check(c.state == ContractState.Open, "only the writer takes it back");
            Ask(rig, Ann, PaperAsk.Withdraw, c);
            Check(c.state == ContractState.Draft && c.signers.Count == 0, "the writer takes it back");
            Check(Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2)) == "This contract does not wait for your signature.", "and then nothing can be signed");
            // Two in the same second: the second one waits.
            rig.life.Papers.Do(Ann, PaperAsk.Offer, new PaperRequest { id = c.id, title = "Ten breads", text = Text });
            Contract other = Draft(rig);
            string answer = rig.life.Papers.Do(Ann, PaperAsk.Offer, new PaperRequest { id = other.id, title = "Another one", text = Text });
            Check(other.state == ContractState.Draft && other.title == "Another one" && answer.Contains("Wait a moment"), "papers do not rain, and the text is kept: " + answer);
            LifeDatabase.Same("a refused contract", rig);
        }

        private static void ForCompany()
        {
            LifeRig rig = Rig();
            rig.life.Companies.Found(rig.life.Player(Ann), "Bakkerij De Molen", out Company firm);
            Contract c = Offered(rig);
            Check(Seen[Ann].companies.Length == 1 && Seen[Ann].companyNames[0] == "Bakkerij De Molen" && Seen[Bob].companies.Length == 0, "Ann can sign for her company");
            Check(Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2), company: firm.id) == "You cannot sign for that company." && !c.SignerOf(2).at.HasValue, "Bob cannot");
            Ask(rig, Ann, PaperAsk.Sign, c, strokes: Scribble(1), company: firm.id);
            Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2));
            Check(c.SignerOf(1).company == firm.id && c.SignerOf(1).name == "Ann Bakker, for Bakkerij De Molen" && c.SignerOf(2).company == 0, "signed for the company: " + c.SignerOf(1).name);
        }

        private static void Copies()
        {
            LifeRig rig = Rig();
            TestWalletService wallet = (TestWalletService)Wallets.Service;
            Contract c = Signed(rig);
            rig.life.Items.Destroy(Ann, PaperSlot(rig, Ann, c.id), 1);
            Check(PaperSlot(rig, Ann, c.id) < 0 && Ask(rig, Ann, PaperAsk.Show, c) == "You do not have that paper.", "a lost paper cannot be shown");
            Check(rig.Read(Ann, "archive").StartsWith("(closed)"), "the archive is a desk in the town hall");
            rig.desk = DeskKind.Archive;
            Check(rig.Read(Cor, "archive").Contains("nothing with your signature") && rig.life.Papers.Copy(rig.life.Player(Cor), c).StartsWith("The archive only"), "Cor gets nothing there");
            long before = wallet.GetCash(Wallets.PlayerAccount(Ann)) + wallet.GetBank(Wallets.PlayerAccount(Ann));
            long town = wallet.GetBank(WalletAccounts.Government);
            string answer = rig.Choose(Ann, "archive", "No. " + c.id);
            Check(PaperSlot(rig, Ann, c.id) >= 0 && wallet.GetCash(Wallets.PlayerAccount(Ann)) + wallet.GetBank(Wallets.PlayerAccount(Ann)) == before - 1500 && wallet.GetBank(WalletAccounts.Government) == town + 1500,
                "a copy costs fifteen euros for the town: " + answer);
            LifeRig poor = Rig(0);
            Contract d = Signed(poor);
            poor.life.Items.Destroy(Bob, PaperSlot(poor, Bob, d.id), 1);
            poor.desk = DeskKind.Archive;
            poor.Choose(Bob, "archive", "No. " + d.id);
            Check(PaperSlot(poor, Bob, d.id) < 0, "without money there is no copy");
            LifeDatabase.Same("copies from the archive", rig);
        }

        private static void FullPockets()
        {
            LifeRig rig = Rig();
            rig.Give(Bob, "soda", 6 * Items.Find("soda").stack);
            Contract c = Signed(rig);
            Check(rig.Count(Bob, PaperWorld.Item) == 0 && !c.SignerOf(2).copied && c.SignerOf(1).copied, "full pockets: the paper waits");
            rig.desk = DeskKind.Archive;
            Check(rig.Choose(Bob, "archive", "No. " + c.id) == "Your pockets are full." && !c.SignerOf(2).copied, "still full");
            rig.life.Items.Destroy(Bob, 0, Items.Find("soda").stack);
            long before = Wallets.Service.GetCash(Wallets.PlayerAccount(Bob)) + Wallets.Service.GetBank(Wallets.PlayerAccount(Bob));
            rig.Choose(Bob, "archive", "No. " + c.id);
            Check(PaperSlot(rig, Bob, c.id) >= 0 && Wallets.Service.GetCash(Wallets.PlayerAccount(Bob)) + Wallets.Service.GetBank(Wallets.PlayerAccount(Bob)) == before, "the first copy is free");
            rig.life.Items.Destroy(Bob, 1, Items.Find("soda").stack);
            rig.Choose(Bob, "archive", "No. " + c.id);
            Check(rig.Count(Bob, PaperWorld.Item) == 2 && Wallets.Service.GetCash(Wallets.PlayerAccount(Bob)) + Wallets.Service.GetBank(Wallets.PlayerAccount(Bob)) == before - 1500, "the second one is not");
        }

        private static void Late()
        {
            LifeRig rig = Rig();
            Contract c = Offered(rig);
            Ask(rig, Bob, PaperAsk.Sign, c, strokes: Scribble(2));
            rig.now = rig.now.AddDays(6.9d);
            for (int i = 0; i < 61; i++)
            {
                rig.life.Papers.Second();
            }
            Check(c.state == ContractState.Open, "it waits a week");
            rig.now = rig.now.AddDays(0.2d);
            for (int i = 0; i < 61; i++)
            {
                rig.life.Papers.Second();
            }
            Check(c.state == ContractState.Draft && c.signers.Count == 0, "and then it is a draft again");
        }

        /// <summary>The paper is a thing: it can be dropped, given, found and stolen, and keeps its number.</summary>
        private static void Thieves()
        {
            LifeRig rig = Rig();
            Contract c = Signed(rig);
            Contract d = Signed(rig);
            Check(rig.Count(Ann, PaperWorld.Item) == 2 && PaperSlot(rig, Ann, c.id) != PaperSlot(rig, Ann, d.id), "two contracts are two papers");
            rig.life.Items.Drop(Ann, PaperSlot(rig, Ann, c.id), 1);
            long lost = 0;
            foreach (DroppedItem drop in rig.life.Items.Drops)
            {
                lost = drop.item == PaperWorld.Item ? drop.id : lost;
            }
            rig.life.Items.Take(Cor, lost);
            Check(PaperSlot(rig, Cor, c.id) >= 0 && PaperSlot(rig, Ann, c.id) < 0, "Cor finds the paper of Ann");
            rig.life.Items.Use(Cor, PaperSlot(rig, Cor, c.id));
            Check(Seen.ContainsKey(Cor) && Seen[Cor].text == Text && Seen[Cor].Can(PaperCan.Show) && !Seen[Cor].Can(PaperCan.Sign), "whoever has the paper can read it");
            rig.inFront = Bob;
            Seen.Remove(Bob);
            Ask(rig, Cor, PaperAsk.Show, c);
            Check(Seen[Bob].open == PaperView.FromSomebody && Seen[Bob].id == c.id && !Seen[Bob].Can(PaperCan.Show), "and show it to somebody");
            rig.life.Items.Give(Cor, PaperSlot(rig, Cor, c.id), 1);
            Check(PaperSlot(rig, Bob, c.id) >= 0 && PaperSlot(rig, Cor, c.id) < 0 && rig.Count(Bob, PaperWorld.Item) == 3, "and give it away");
            Pack pack = rig.life.Items.PackOf(2);
            int from = PaperSlot(rig, Bob, d.id);
            rig.life.Items.Move(Bob, from, 5, 1);
            Check(pack.MarkAt(5) == d.id && PaperSlot(rig, Bob, c.id) >= 0, "moving it in the pockets keeps the number");
            LifeDatabase.Same("papers that change hands", rig);
        }

        private static void Admins()
        {
            LifeRig rig = Rig();
            Contract c = Signed(rig);
            string list = rig.life.Admin("Tester", "contracts", new List<string>());
            Check(list.StartsWith(c.id + "\t") && list.Contains("signed") && rig.life.Admin("Tester", "contracts", new List<string> { "Cor" }) == "There are no contracts.", "contracts: " + list);
            Check(rig.life.Admin("Tester", "contract", new List<string> { c.id.ToString() }).Contains("ten breads for Ann"), "contract <number> has the text");
            rig.life.Admin("Tester", "deletecontract", new List<string> { c.id.ToString() });
            Check(rig.life.Papers.Find(c.id) == null && rig.life.Items.Use(Ann, PaperSlot(rig, Ann, c.id)) == "Nobody can read this paper any more.", "a deleted contract leaves an unreadable paper");
            Check(LifeWorld.IsAdminCommand("contracts") && LifeWorld.IsAdminCommand("deletecontract"), "the console knows the commands");
            LifeDatabase.Same("a deleted contract", rig);
        }

        private static void Restart()
        {
            LifeRig rig = Rig();
            Contract signed = Signed(rig);
            Contract waits = Offered(rig);
            Ask(rig, Bob, PaperAsk.Sign, waits, strokes: Scribble(2));
            Contract draft = Draft(rig, Bob);
            StoreReplay saved = new StoreReplay(rig);
            LifeRig next = new LifeRig(null, LifeDatabase.Same("contracts before a restart", rig) ?? saved.data);
            next.Join(Ann, Bob);
            Watch(next);
            PaperWorld papers = next.life.Papers;
            Check(papers.Find(signed.id).state == ContractState.Signed && papers.Find(signed.id).text == Text && papers.Find(signed.id).signers[1].name == "Bob Smit" && papers.Find(draft.id).author == 2, "the contracts are still there");
            Check(next.told.Exists(t => t.StartsWith(Ann + ": A contract waits")) && !next.told.Exists(t => t.StartsWith(Bob + ": A contract waits")), "only Ann hears that one waits for her");
            Check(PaperSlot(next, Ann, signed.id) >= 0 && next.life.Items.Use(Ann, PaperSlot(next, Ann, signed.id)) == null && Seen[Ann].strokes[0] == Scribble(1), "the paper in her pocket still says the same");
            Ask(next, Ann, PaperAsk.Sign, papers.Find(waits.id), strokes: Scribble(1));
            Check(papers.Find(waits.id).state == ContractState.Signed && PaperSlot(next, Ann, waits.id) >= 0 && PaperSlot(next, Bob, waits.id) >= 0, "and the other one can still be signed");
            Contract fresh = papers.Start(next.life.Player(Ann), "blank", out _);
            Check(fresh.id > draft.id, "numbers are never used twice");
            LifeDatabase.Same("contracts on two servers", rig, next);
        }
    }
}
