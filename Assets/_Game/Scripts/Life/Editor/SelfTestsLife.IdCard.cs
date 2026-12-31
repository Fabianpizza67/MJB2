using System.Collections.Generic;
using CityGame.Economy;

namespace CityGame.Life.EditorTools
{
    /// <summary>The ID card as a thing: everybody with a valid card gets it by itself, also with full pockets, and nobody else can get hold of it.</summary>
    public static partial class SelfTestsLife
    {
        private static void IdCard()
        {
            LifeRig.Money(1000, 1000);
            HashSet<ulong> valid = new HashSet<ulong> { Ann };
            Dictionary<ulong, bool> inHand = new Dictionary<ulong, bool>();
            LifeRig rig = new LifeRig();
            rig.life.HasCard = client => valid.Contains(client);
            rig.life.CardInHand = (client, on) => inHand[client] = on;
            rig.life.ShowCard = client => "shown by " + client;
            // Ann was here before the update, with every place full; the backpack too.
            Pack ann = rig.life.Items.PackOf(1);
            ann.Backpack = true;
            LifeChange change = new LifeChange();
            for (int i = 0; i < Pack.Most; i++)
            {
                ann.Put(Items.Find(Items.RepairKit), 5, change);
            }
            rig.Join(Ann, Bob, Cor);
            rig.Pass(2f);
            LifePlayer me = rig.life.Player(Ann);
            Check(ann.Count(Items.IdCard) == 0 && rig.life.CardInWallet(me) && rig.told.FindAll(line => line.Contains("in your wallet")).Count == 1, "with every place full the ID card is in the wallet, said once");
            rig.inFront = Bob;
            Check(rig.Choose(Ann, "person", "Show your ID card") == "shown by " + Ann, "and can be shown from there");
            Check(rig.Count(Bob, Items.IdCard) == 0 && !rig.life.CardInWallet(rig.life.Player(Bob)), "somebody without a card gets none");
            ann.TakeFrom(3, 5, change);
            rig.Pass(1.1f);
            Check(ann.ItemAt(3) == Items.IdCard && !rig.life.CardInWallet(me) && !rig.Read(Ann, "person").Contains("Show your ID card"), "it goes to the first place that comes free");
            rig.Pass(5f);
            Check(ann.Count(Items.IdCard) == 1, "once");
            Check(rig.life.Hold(Ann, 3) == null && inHand[Ann], "it can be held, also out of the backpack or a pocket");
            Check(rig.life.Items.Give(Ann, 3, 1).Contains("Keep your ID card") && rig.life.Items.Drop(Ann, 3, 1).Contains("Keep") && rig.life.Items.Destroy(Ann, 3, 1).Contains("Keep")
                && ann.Count(Items.IdCard) == 1 && rig.Count(Bob, Items.IdCard) == 0, "it is not given away, put down or destroyed like other things");
            rig.life.Hold(Ann, 3);
            Check(!inHand[Ann], "and put away");
            rig.life.Hold(Ann, 3);
            valid.Remove(Ann);
            rig.Pass(1.1f);
            Check(ann.Count(Items.IdCard) == 0 && !inHand[Ann], "a lost or withdrawn card is gone from the pocket and the hand");
            valid.Add(Bob);
            rig.Pass(1.1f);
            Check(rig.Count(Bob, Items.IdCard) == 1 && rig.life.Items.PackOf(2).ItemAt(0) == Items.IdCard, "a new one from the town hall is in the first pocket");
            LifeDatabase.Same("the ID card in a pocket", rig);
            int most = 0;
            for (int i = 0; i < Items.All.Length; i++)
            {
                most = Items.All[i].Holdable || Items.All[i].id == Items.IdCard ? i : most;
            }
            Check(most < 255, "everything that can be held fits in the byte that others get (" + most + ")");
        }
    }
}
