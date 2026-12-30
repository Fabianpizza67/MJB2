using CityGame.Companies.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Crime.EditorTools
{
    /// <summary>The server stops in the middle of it, or somebody pulls the plug: nothing is lost, nothing is there twice and nobody stays stuck.</summary>
    public static partial class SelfTestsCrime
    {
        static partial void RunRestart()
        {
            Restarted();
            Unplugged();
        }

        private static void Restarted()
        {
            LifeRig rig = Sure();
            rig.life.config.crime.witness_percent = 100f;
            rig.Give(Bob, "water", 1);
            rig.life.Player(Bob).handsUp = true;
            rig.Choose(Ann, "person", "Rob them");
            rig.life.Crime.Witnessed("robbery", rig.places[Ann], Ann);
            int water = rig.Count(Ann, "water") + rig.Count(Bob, "water");
            rig.now = rig.now.AddMinutes(rig.life.config.crime.safe_minutes + 1f);
            Bind(rig);
            LifeRig next = new LifeRig(null, new StoreReplay(rig).data) { now = rig.now.AddMinutes(1d) };
            next.Join(Ann, Bob, Cor);
            Check(next.life.Player(Bob).tied, "after a restart the rope is still on");
            Check(next.life.Crime.DirtyOf(1) == 50000, "stolen money is still stolen (" + next.life.Crime.DirtyOf(1) + ")");
            Check(next.life.Crime.HasProof(1, "robbery"), "the evidence is still there");
            Check(next.Count(Ann, "water") + next.Count(Bob, "water") == water && next.Count(Ann, Items.Rope) == 0, "every thing is there once");
            next.now = next.now.AddMinutes(next.life.config.crime.tie_minutes);
            next.Pass(2f);
            Check(!next.life.Player(Bob).tied && next.life.Blocked(Bob) == null, "and the rope falls off in time");
            Vaulted();
        }

        private static void Vaulted()
        {
            LifeRig rig = Open(out _);
            Vector3 vault = CrimeWorld.VaultPlace().Value;
            rig.places[Ann] = vault;
            rig.places[Bob] = vault + Vector3.right;
            rig.Give(Ann, Items.Drill);
            rig.Choose(Ann, "person", "Put the drill");
            LifeRig next = Open(out TestWalletService wallet, new StoreReplay(rig).data);
            next.now = rig.now.AddMinutes(1d);
            next.places[Ann] = vault;
            next.places[Bob] = vault + Vector3.right;
            long all = All(wallet);
            Check(!next.Read(Ann, "person").Contains("Fill your bag"), "a restart ends the drilling");
            next.Give(Ann, Items.Drill);
            next.Choose(Ann, "person", "Put the drill");
            next.Pass(5f);
            Check(All(wallet) == all && next.life.Blocked(Ann) == null, "nobody is paid for it and nobody stays stuck");
        }

        private static void Unplugged()
        {
            LifeRig rig = Sure();
            rig.Give(Ann, Items.Rope, 1);
            rig.life.Player(Bob).handsUp = true;
            rig.Choose(Ann, "person", "Tie their hands");
            rig.Pass(1f);
            rig.life.Leave(Ann);
            rig.Pass(8f);
            Check(!rig.life.Player(Bob).tied && rig.life.Blocked(Bob) == null, "who leaves while tying somebody leaves them free");
            rig.life.Join(Ann);
            Check(rig.Count(Ann, Items.Rope) == 1 && rig.life.Blocked(Ann) == null, "and has the rope back");
            rig.life.Player(Bob).handsUp = true;
            Hold(rig, Ann, Items.Knife);
            rig.Pass(1f);
            rig.life.Leave(Bob);
            long all = Cash(Ann) + Cash(Bob);
            Check(rig.Choose(Ann, "person", "Rob them").Length > 0 && Cash(Ann) + Cash(Bob) == all && rig.life.Crime.DirtyOf(1) == 0, "nobody is robbed who is not there");
            LifeDatabase.Same("pulling the plug", rig);
        }
    }
}
