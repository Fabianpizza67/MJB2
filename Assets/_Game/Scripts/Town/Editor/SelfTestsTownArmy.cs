using CityGame.Core.EditorTools;
using CityGame.Life;
using CityGame.Life.EditorTools;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>The worst crimes: an alarm, many officers, shots at whoever keeps a gun, soldiers, and a long time in prison.</summary>
    public static class SelfTestsTownArmy
    {
        private static readonly Vector3 Here = new Vector3(231f, 0.15f, 24f);

        public static void Run()
        {
            using (TownRig t = TownRig.Make())
            {
                if (t == null)
                {
                    return;
                }
                t.rig.Join(LifeRig.Ann);
                t.Town.Prepare();
                t.rig.life.config.law.new_player_minutes = 0;
                t.Town.Rules.people_percent = 0;
                t.Town.Rules.traffic_percent = 0;
                t.Town.LookForPlayers = list => list.Add(TownRig.Eye(LifeRig.Ann, t.rig.places[LifeRig.Ann], 0f, 16f / 9f));
                Levels();
                Soldiers(t);
            }
        }

        private static void Levels()
        {
            SelfTests.Check(PoliceForce.Level("murder") == PoliceForce.WorstLevel && PoliceForce.Level("bank_robbery") == PoliceForce.WorstLevel && PoliceForce.Level("captive") == 4 && PoliceForce.Level("hijacking") == 4 && PoliceForce.Level("pickpocket") < 4,
                "army: the worst crimes have the biggest answer");
        }

        private static void Pass(TownRig t, float seconds, System.Func<bool> until)
        {
            for (float s = 0f; s < seconds && !until(); s += TownRig.Step)
            {
                t.clock += TownRig.Step;
                t.Town.Frame(TownRig.Step);
            }
        }

        private static void Soldiers(TownRig t)
        {
            TownWorld town = t.Town;
            LifePlayer ann = t.rig.life.Player(LifeRig.Ann);
            t.rig.Give(LifeRig.Ann, Items.DockPistol);
            Pack pack = t.rig.life.Items.PackOf(1);
            for (int i = 0; i < Pack.Most; i++)
            {
                ann.heldSlot = pack.ItemAt(i) == Items.DockPistol ? i : ann.heldSlot;
            }
            t.rig.places[LifeRig.Ann] = Here;
            town.Alarm("bank_robbery", Here, ann);
            Pass(t, 60f, () => town.CaseOf(LifeRig.Ann) != null);
            TownCase c = town.CaseOf(LifeRig.Ann);
            SelfTests.Check(c != null && c.level == PoliceForce.WorstLevel, "army: an alarm brings the police without a witness");
            if (c == null)
            {
                return;
            }
            int most = 0;
            t.rig.hurt.Clear();
            Pass(t, 90f, () => { most = Mathf.Max(most, c.units.Count); return t.rig.hurt.Count > 0; });
            SelfTests.Check(t.rig.told.Exists(s => s.Contains("or we shoot")), "army: first a warning");
            SelfTests.Check(t.rig.hurt.Count > 0, "army: then the police shoot at somebody with a gun in the hand (" + most + " cars)");
            for (int i = 0; i < t.rig.life.config.crime.army_kills; i++)
            {
                t.rig.life.Crime.Killed(ann, Here, 0, "test");
            }
            c = town.CaseOf(LifeRig.Ann);
            SelfTests.Check(c != null && c.level == PoliceForce.ArmyLevel, "army: many people killed in a short time brings the army");
            bool green = false;
            bool soldier = false;
            ann.heldSlot = -1;
            Pass(t, 120f, () =>
            {
                for (int i = 0; i < town.Agents.Count; i++)
                {
                    bool army = TownWorld.IsArmy(town.Agents[i].look);
                    green |= army && town.Agents[i].look.IsCar;
                    soldier |= army && town.Agents[i].look.IsPerson;
                }
                return t.rig.life.IsDetained(1);
            });
            SelfTests.Check(green, "army: cars of the army came");
            Detention d = t.rig.life.DetentionOf(1);
            float minutes = d != null ? (float)(d.until - t.rig.life.Now()).TotalMinutes : 0f;
            SelfTests.Check(d != null && minutes > t.rig.life.config.crime.murder_minutes - 5f, "army: without a gun it ends with an arrest and a long time in prison (" + minutes + " minutes, soldiers on foot: " + soldier + ")");
            town.Clear();
        }
    }
}
