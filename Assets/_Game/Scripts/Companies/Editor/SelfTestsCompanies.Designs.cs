using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Clothing;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.Pictures;
using CityGame.Pictures.EditorTools;
using CityGame.World.Interiors;

namespace CityGame.Companies.EditorTools
{
    /// <summary>Designs of players in clothing shops: making pieces, selling them, the right to use one, and one piece for a customer.</summary>
    public static partial class SelfTestsCompanies
    {
        private static PictureWorld.Made Cloth(int number)
        {
            return PictureWorld.Make(PngWriter.Write(SelfTestsPictures.Draw(PictureWorld.DesignWidth, PictureWorld.DesignHeight, number)), PictureKind.Design, 512);
        }

        private static Design Drawn(LifeRig rig, ulong who, string item, string name, int number)
        {
            Design d = rig.life.Designs.Add(rig.life.Player(who).owner, DesignWorld.Title(item, name), Cloth(number), out string no);
            Check(d != null, name + " is drawn: " + no);
            return d;
        }

        private static void Designs()
        {
            LifeRig rig = OpenKind(CompanyTypes.Clothing, out TestWalletService wallet, out Company c, FittingKind.MannequinMan);
            CompanyWorld all = rig.life.Companies;
            LifePlayer ann = rig.life.Player(Ann);
            LifePlayer bob = rig.life.Player(Bob);
            string shirt = Wear(ClothesSlot.Top, 1);
            string other = Wear(ClothesSlot.Top, 1, 1);
            DesignWorld designs = rig.life.Designs;

            // Drawing.
            Check(designs.WhyNotAdd(ann.owner, "apple|x") != null && designs.WhyNotAdd(ann.owner, shirt + "#5|x") != null && designs.WhyNotAdd(ann.owner, "x") != null, "only real clothes can be drawn on");
            long money = wallet.GetBank(Wallets.PlayerAccount(Ann));
            Design sun = Drawn(rig, Ann, shirt, "Sun \"1\"", 1);
            Check(wallet.GetBank(Wallets.PlayerAccount(Ann)) == money && !sun.name.Contains("\"") && designs.Of(ann.owner).Count == 1, "drawing is free");
            Check(designs.Add(bob.owner, DesignWorld.Title(shirt, "Mine"), Cloth(1), out string copied) == null && copied.Contains("somebody else"), "Bob cannot send the same cloth: " + copied);
            Check(PictureWorld.Make(PngWriter.Write(new RawPicture(PictureWorld.DesignWidth, PictureWorld.DesignHeight)), PictureKind.Design, 512).problem != null, "an empty one is refused");

            // Making pieces.
            string key = sun.Piece(shirt);
            long before = wallet.GetBank(c.Account);
            int pieces = rig.life.config.clothes.crate_pieces;
            string made = rig.Choose(Ann, "design:" + sun.id + "." + c.id, "as you drew it");
            Check(before - wallet.GetBank(c.Account) == all.WholesalePrice(key) * pieces && all.WholesalePrice(key) > all.WholesalePrice(shirt) && all.MarketPrice(key) > all.MarketPrice(shirt), "the shop pays for the pieces: " + made);
            rig.Pass(rig.life.config.company.delivery_minutes * 60f + 5f);
            Check(all.InCrates(c, key) == pieces && all.InCrates(c, shirt) == 0 && sun.made == pieces, "they come in the storage, apart from plain ones");
            string cheat = all.BuyCrate(ann, c, key, false);
            Check(cheat.Contains("not sold here") && all.InCrates(c, key) == pieces, "the harbour does not sell them");
            string otherColour = all.MakePieces(ann, c, sun, other);
            Check(otherColour.StartsWith("Ordered") && all.MakePieces(ann, c, sun, Wear(ClothesSlot.Shoes, 1)).Contains("colour"), "another colour of the same kind can be made: " + otherColour);

            // On the rack and on a mannequin.
            Fitting rack = Of(c, FittingKind.ClothesRack);
            Enter(rig, c, FittingKind.ClothesRack, Ann, Bob, Cor);
            string hung = rig.Choose(Ann, "place:" + c.id + "." + rack.id + ".0", ItemService.Amount(key, pieces));
            Check(rack.places[0]?.item == key && hung.Contains(sun.name), "on the rack with its name: " + hung);
            all.SetPrice(ann, c, key, "20");
            Check(rack.places[0].price == 2000, "with a price of its own");
            FloorView view = Kitchen.EditorTools.SelfTestsKitchen.Sent(FloorView.Of(c, true));
            Check(view.Fittings().Find(f => f.id == rack.id).places[0].item == key, "everybody near sees which design it is");

            // Bob buys one, and wears it.
            string took = all.TakeGoods(bob, c, rack, 0, 1);
            Enter(rig, c, FittingKind.Register, Ann, Bob);
            string paid = rig.Choose(Bob, Use(c, FittingKind.Register), "bank card");
            Pack pack = rig.life.Items.PackOf(bob.owner);
            int slot = -1;
            for (int i = 0; i < pack.Size; i++)
            {
                slot = pack.ItemAt(i) == shirt ? i : slot;
            }
            Check(slot >= 0 && ClothesMark.Design(pack.MarkAt(slot)) == sun.id && ClothesMark.Wear(pack.MarkAt(slot)) == 0, "Bob has it with the design on it: " + took + " / " + paid);

            // Back to a shop: never with plain shirts.
            Enter(rig, c, FittingKind.ClothesRack, Ann, Bob);
            LifeChange change = new LifeChange();
            rig.life.Items.PackOf(ann.owner).Put(Items.Find(shirt), 1, change, DesignItem.Mark(key, 0));
            rig.life.Items.PackOf(ann.owner).Put(Items.Find(shirt), 1, change, 0);
            rig.life.Items.Done(ann.owner, change);
            int had = rack.places[0].amount;
            all.PutGoods(ann, c, rack, 0, key, 10);
            Check(rack.places[0].amount == had + 1 && rig.Count(Ann, shirt) == 1, "only the one with the design goes back to its place");
            all.PutGoods(ann, c, rack, 1, shirt, 10);
            Check(rack.places[1]?.item == shirt && rack.places[1].amount == 1 && rig.Count(Ann, shirt) == 0, "the plain one hangs apart");
            all.TakeBack(ann, c, rack, 0, 1);
            Check(ClothesMark.Design(rig.life.Items.PackOf(ann.owner).MarkAt(0)) == sun.id, "taken back in the pockets it keeps the design");

            // Nobody else can use it, until the right is for sale.
            string no = all.Found(bob, "Groene Hoek", out Company second, CompanyTypes.Clothing) ?? all.Rent(bob, second, Shop + 1);
            Check(second != null, "Bob has a clothing shop too: " + no);
            if (second == null)
            {
                return;
            }
            all.PutIn(bob, second, 1000000);
            Check(no == null && rig.Read(Bob, "design:" + sun.id).StartsWith("(closed)") && all.MakePieces(bob, second, sun, shirt).Contains("may not use"), "Bob cannot have it made: " + no);
            Check(designs.Offer(bob.owner, sun, "1") != null && designs.Offer(ann.owner, sun, "150").Contains("150"), "Ann sells the right");
            Check(rig.Read(Bob, "designs:market").Contains(sun.name) && !rig.Read(Ann, "designs:market").Contains(sun.name) && designs.BuyRight(rig.life.Player(Cor), sun, c.id, 15000) != null, "shop owners see it, and Cor has no shop");
            string changedPrice = designs.BuyRight(bob, sun, second.id, 14000);
            long annHad = wallet.GetBank(Wallets.PlayerAccount(Ann));
            long bobHad = wallet.GetBank(second.Account);
            string bought = rig.Choose(Bob, "design:" + sun.id, "Buy the right");
            Check(changedPrice.Contains("price changed") && bobHad - wallet.GetBank(second.Account) == 15000 && wallet.GetBank(Wallets.PlayerAccount(Ann)) - annHad == 15000, "Bobs shop pays Ann: " + bought);
            Check(all.MakePieces(bob, second, sun, shirt).StartsWith("Ordered") && designs.BuyRight(bob, sun, second.id, 15000).Contains("already"), "and may have it made, and pays only once");
            designs.Offer(ann.owner, sun, null);
            Check(designs.MayUse(bob.owner, sun) && designs.ForSale(3).Count == 0, "Bob keeps the right when Ann stops selling it");
            Check(designs.Delete(ann.owner, sun) != null && designs.Delete(bob.owner, sun) != null && designs.Find(sun.id) != null, "a design with pieces is never thrown away");

            // One piece for a customer without a shop.
            LifePlayer cor = rig.life.Player(Cor);
            Design moon = Drawn(rig, Cor, other, "Moon", 2);
            Enter(rig, c, FittingKind.Register, Ann, Cor);
            string till = "ownmade:" + c.id + "." + Of(c, FittingKind.Register).id;
            string step = rig.Choose(Cor, Use(c, FittingKind.Register), "your own design");
            Check(string.IsNullOrEmpty(step) && rig.Read(Cor, till).Contains("Moon") && !rig.Read(Cor, till).Contains(sun.name), "Cor can only order an own design: " + step + " / " + rig.Read(Cor, till).Replace("\n", " | "));
            long corHad = wallet.GetBank(Wallets.PlayerAccount(Cor)) + wallet.GetCash(Wallets.PlayerAccount(Cor));
            long shopHad = wallet.GetBank(c.Account);
            string done = rig.Choose(Cor, till, "Moon");
            long fee = all.OwnMadeCents(moon);
            long earned = wallet.GetBank(c.Account) - shopHad;
            Check(corHad - wallet.GetBank(Wallets.PlayerAccount(Cor)) - wallet.GetCash(Wallets.PlayerAccount(Cor)) == fee && earned > 0 && earned < fee - all.WholesalePrice(moon.Piece(other)) + 1, "Cor pays " + fee + ", the shop keeps " + earned + ": " + done);
            Check(rig.Count(Cor, other) == 1 && moon.made == 1, "and Cor has the piece");

            // A report hides it, also for making.
            PictureWorld pictures = rig.life.Pictures;
            string reported = pictures.Report(cor.owner, sun.id);
            Check(!designs.Shown(sun) && all.MakePieces(bob, second, sun, shirt).Contains("reported"), "a reported design cannot be made: " + reported);
            Check(rig.Read(Ann, "picture:" + sun.id + ":world").Contains("Go to this design") && rig.Choose(Ann, "picture:" + sun.id, "Throw").Contains("no row"), "the page of its picture cannot throw it away");

            LifeWorld again = new LifeRig(null, new StoreReplay(rig).data).life;
            Design kept = again.Designs.Find(sun.id);
            Check(kept != null && kept.made == sun.made && kept.item == shirt && again.Designs.MayUse(bob.owner, kept) && !again.Designs.MayUse(cor.owner, kept) && again.Designs.Find(moon.id)?.owner == cor.owner, "all of it is there after a restart");
            Check(Items.NameOf(key).Contains(sun.name), "the name is part of the name of the piece");
            List<string> names = new List<string> { Items.NameOf(shirt, ClothesMark.Make(0, (int)moon.id)), Items.NameOf(shirt) };
            Check(names[0].Contains("Moon") && !names[1].Contains("\""), "also in pockets");
        }
    }
}
