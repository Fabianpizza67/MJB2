using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Crime.EditorTools
{
    /// <summary>Evidence, what officers take, long sentences and citizens who hold somebody.</summary>
    public static partial class SelfTestsCrime
    {
        static partial void RunLaw()
        {
            Evidence();
            Frisked();
            HeldByCitizen();
            Shot();
            Bodies();
        }

        private static LifeRig Sure()
        {
            LifeRig rig = WithKnife(out _);
            CrimeRules rules = rig.life.config.crime;
            rules.camera_percent = rules.witness_percent = rules.launder_notice_percent = 0f;
            rules.prints_percent = rules.dna_percent = 100f;
            return rig;
        }

        private static void Evidence()
        {
            LifeRig rig = Sure();
            CrimeWorld crime = rig.life.Crime;
            Vector3 at = rig.places[Ann];
            rig.life.WriteCrime("robbery", at, 1, 2, "test");
            Check(!crime.HasProof(1, "robbery"), "fingerprints say nothing until somebody finds them");
            LifePlayer bob = rig.life.Player(Bob);
            rig.places[Bob] = at;
            Check(!rig.Read(Bob, "person").Contains("Look for traces"), "only officers look for traces");
            bob.duty = Jobs.Police;
            rig.Choose(Bob, "person", "Look for traces");
            rig.Pass(7f);
            Check(crime.HasProof(1, "robbery"), "an officer finds them");
            Check(rig.Read(Bob, "file:1").Contains("fingerprints"), "and they are in the file");
            Check(!rig.Read(Bob, "person").Contains("Look for traces"), "once");
            rig.Give(Ann, Items.Gloves);
            rig.life.WriteCrime("burglary", at, 1, 2, "test");
            Check(!rig.Read(Bob, "person").Contains("Look for traces"), "gloves leave no fingerprints");
            rig.life.WriteCrime("murder", at, 1, 2, "test");
            Check(rig.Read(Bob, "person").Contains("Look for traces"), "but DNA is left");
            crime.Witnessed("murder", at, Ann);
            Check(!crime.HasProof(1, "murder"), "a witness who knows no face says nothing");
            rig.life.config.crime.witness_percent = 100f;
            crime.Witnessed("murder", at, Ann);
            Check(crime.HasProof(1, "murder"), "a witness who does is evidence");
            LifeDatabase.Same("evidence", rig);
            Check(crime.JailMinutes("murder") == rig.life.config.crime.murder_minutes && crime.JailMinutes("pickpocketing") == 0f, "killing somebody has the longest sentence");
            rig.life.Detain(1, "test", 5f, "test", false, true);
            Check(!crime.HasProof(1, "murder") && !crime.HasProof(1, "robbery"), "an arrest closes the case");
            LifeDatabase.Same("a closed case", rig);
            rig.life.Of(3).onlineSeconds = 60d;
            rig.life.WriteCrime("robbery", at, 3, 2, "test");
            Check(!rig.life.IsNewHere(3) && rig.Read(Bob, "person").Contains("Look for traces"), "a crime of somebody new counts like any other");
        }

        private static void Frisked()
        {
            LifeRig rig = Sure();
            rig.life.Player(Bob).handsUp = true;
            rig.Choose(Ann, "person", "Rob them");
            Check(rig.life.Crime.DirtyOf(1) == 50000 && Cash(Ann) == 100000, "stolen money to find");
            LifePlayer cor = rig.life.Player(Cor);
            rig.inFront = Ann;
            rig.places[Cor] = rig.places[Ann];
            cor.duty = Jobs.Police;
            Check(!rig.Read(Cor, "person").Contains("for weapons"), "nobody is searched just like that");
            rig.life.Player(Ann).handsUp = true;
            string said = rig.Choose(Cor, "person", "for weapons");
            Check(rig.Count(Ann, Items.Knife) == 0 && Cash(Ann) == 50000 && rig.life.Crime.DirtyOf(1) == 0, "the police take the weapon and only the stolen money (" + said + ")");
            Check(rig.life.OpenFines(1).Count == 2, "with a fine for both");
            rig.life.Player(Ann).handsUp = true;
            Check(rig.Choose(Cor, "person", "for weapons").Contains("no weapons"), "and find nothing the second time");
            LifeDatabase.Same("a search", rig);
        }

        private static void HeldByCitizen()
        {
            LifeRig rig = Sure();
            LifePlayer bob = rig.life.Player(Bob);
            bob.handsUp = true;
            Check(!rig.Read(Ann, "person").Contains("Hold them for the police"), "nobody holds somebody who did nothing");
            rig.life.WriteCrime("robbery", rig.places[Bob], 2, 3, "test");
            Check(rig.Read(Ann, "person").Contains("Hold them for the police"), "a robber may be held");
            rig.Choose(Ann, "person", "Hold them for the police");
            rig.Pass(5f);
            Check(bob.tied && rig.life.Crimes[rig.life.Crimes.Count - 1].kind != "captive", "that is no crime and needs no rope");
            rig.now = rig.now.AddMinutes(rig.life.config.crime.hold_minutes + 0.2f);
            rig.Pass(2f);
            Check(!bob.tied, "and ends by itself when the police does not come");
            LifeDatabase.Same("holding somebody", rig);
        }

        /// <summary>On a real server every player has a solid shape: it must not stop the line that looks for the player.</summary>
        private static void Bodies()
        {
            Vector3 far = new Vector3(0f, 500f, 0f);
            GameObject body = new GameObject("Body");
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.transform.position = far + Vector3.forward * 1.2f;
            CharacterController shape = body.AddComponent<CharacterController>();
            shape.center = Vector3.up * 0.9f;
            shape.height = 1.8f;
            wall.transform.position = far + new Vector3(0f, 1.6f, 4f);
            Physics.SyncTransforms();
            Vector3 eye = far + Vector3.up * 1.5f;
            Check(LifeAim.Solid(eye, Vector3.forward, 10f, out RaycastHit hit) && hit.collider.gameObject == wall, "a line to a body goes through the shape of a player and stops at the wall");
            Check(LifeAim.Along(eye, Vector3.forward, body.transform.position, 2f) > 0f && !LifeAim.Solid(eye, Vector3.forward, 2f, out _), "so a punch at arm's length lands");
            Object.DestroyImmediate(body);
            Object.DestroyImmediate(wall);
        }

        private static void Shot()
        {
            LifeRig rig = Sure();
            rig.hurt.Clear();
            LifePlayer ann = rig.life.Player(Ann);
            Vector3 from = rig.places[Ann] + Vector3.right * 10f;
            rig.life.Crime.ShotByPolice(ann, from, false, false);
            Check(rig.hurt.Count == 0, "a miss hurts nobody");
            for (int i = 0; i < rig.life.config.combat.gun_knock_hits; i++)
            {
                rig.life.Crime.ShotByPolice(ann, from, true, true);
            }
            Check(rig.hurt.Count > 0 && ann.downUntil > rig.life.Clock(), "a few hits of the police knock somebody down");
        }
    }
}
