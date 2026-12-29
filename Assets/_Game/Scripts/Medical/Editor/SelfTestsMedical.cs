using System;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Life;
using CityGame.Life.EditorTools;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Medical.EditorTools
{
    /// <summary>Injuries, lying on the ground, the hospital, its people and what the work of a doctor is worth.</summary>
    public static partial class SelfTestsMedical
    {
        private const ulong Ann = LifeRig.Ann;
        private const ulong Bob = LifeRig.Bob;
        private const ulong Cor = LifeRig.Cor;

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, "medical: " + what);
        }

        /// <summary>A world with people who are past their first hour, and health that the test can read.</summary>
        internal sealed class Ward
        {
            public readonly LifeRig rig;
            public readonly float[] health = { 100f, 100f, 100f, 100f };
            public readonly TestWalletService wallet;

            public Ward(params ulong[] who)
            {
                wallet = LifeRig.Money(100000, 100000);
                rig = new LifeRig();
                Medical.HealthOf = id => health[rig.owners[id]];
                Medical.Raise = (id, to) => health[rig.owners[id]] = Mathf.Max(health[rig.owners[id]], to);
                Medical.OnFoot = id => true;
                Medical.InRain = id => false;
                Medical.Chill = () => 1f;
                Medical.InCar = id => false;
                rig.Join(who);
                for (int i = 0; i < who.Length; i++)
                {
                    rig.life.Of(rig.owners[who[i]]).onlineSeconds = 100000;
                    rig.places[who[i]] = new Vector3(20f * i, 0f, 0f);
                }
            }

            public MedicalWorld Medical => rig.life.Medical;

            public BodyState Body(ulong who) => Medical.BodyOf(who);

            public int SlotOf(long owner, string item)
            {
                Pack pack = rig.life.Items.PackOf(owner);
                for (int i = 0; i < Pack.Most; i++)
                {
                    if (pack.ItemAt(i) == item)
                    {
                        return i;
                    }
                }
                return -1;
            }

            /// <summary>Hired and clocked in, without the course.</summary>
            public void MakeDoctor(ulong who)
            {
                rig.life.PutInJob(rig.owners[who], Jobs.Find(Jobs.Doctor));
                rig.life.Player(who).duty = Jobs.Doctor;
            }

            /// <summary>Plays the bars that are open on a page, each this many seconds beside the middle.</summary>
            public string Play(ulong who, string key, float beside)
            {
                string last = null;
                for (int i = 0; i < 14; i++)
                {
                    MenuPage page = rig.life.Open(who, key, out string no);
                    if (page == null)
                    {
                        return no ?? last;
                    }
                    MenuRow row = page.rows.Find(r => r.act == "bar" || r.act.StartsWith("stop ", StringComparison.Ordinal));
                    if (row == null)
                    {
                        return last;
                    }
                    if (row.act != "bar")
                    {
                        rig.clock += page.bar * page.barAt + beside;
                    }
                    rig.life.Choose(who, page.key, page.serial, row.act, string.Empty, out string answer);
                    last = answer ?? last;
                }
                return last;
            }
        }

        public static void Run()
        {
            Hits();
            Healing();
            FirstAid();
            Running();
            Sickness();
            NewPeople();
            if (HospitalPlaces.Exists)
            {
                Places();
                OnTheGround();
                Carried();
                InTheHospital();
                Work();
                Staff();
                Stored();
                CareTests();
            }
            Check(HospitalPlaces.Exists, "there is a hospital on the map");
            Wallets.SetService(null);
        }

        private static void Hits()
        {
            MedicalRules rules = new MedicalRules();
            System.Random random = new System.Random(5);
            int legs = 0, heads = 0, breaks = 0, cuts = 0;
            for (int i = 0; i < 400; i++)
            {
                BodyState fall = new BodyState();
                HurtRules.Hurt(rules, fall, 30f, "a fall", random);
                legs += fall.injuries[0].part == BodyPart.LeftLeg || fall.injuries[0].part == BodyPart.RightLeg ? 1 : 0;
                BodyState crash = new BodyState();
                HurtRules.Hurt(rules, crash, 60f, "a car crash", random);
                heads += crash.HurtHead ? 1 : 0;
                for (int k = 0; k < crash.injuries.Count; k++)
                {
                    breaks += crash.injuries[k].kind == InjuryKind.Break ? 1 : 0;
                    cuts += crash.injuries[k].bleeding > 0 ? 1 : 0;
                }
            }
            Check(legs == 400, "a fall hurts the legs");
            Check(heads > 60 && breaks > 60 && cuts > 60, "crashes hurt heads (" + heads + "), break bones (" + breaks + ") and make people bleed (" + cuts + ")");
            BodyState small = new BodyState();
            Check(!HurtRules.Hurt(rules, small, 2f, "a fall", random) && !HurtRules.Hurt(rules, small, 40f, "hunger", random) && small.injuries.Count == 0, "small bumps and hunger leave no injury");
            BodyState twice = new BodyState();
            twice.Add(rules, BodyPart.LeftArm, InjuryKind.Bruise, 1);
            twice.Add(rules, BodyPart.LeftArm, InjuryKind.Bruise, 1);
            Check(twice.injuries.Count == 1 && twice.injuries[0].severity == 2 && twice.HurtArm, "the same place twice gets worse");

            Ward w = new Ward(Ann, Bob);
            w.Body(Ann).Add(rules, BodyPart.LeftLeg, InjuryKind.Break, 2);
            LifeStatus status = w.rig.life.StatusOf(w.rig.life.Player(Ann));
            Check(status.Pace < 0.7f && (status.marks & LifeStatus.LimpLeftMark) != 0, "a broken leg limps, at " + status.Pace.ToString("0.00") + " of the pace");
            w.Body(Bob).Add(rules, BodyPart.RightArm, InjuryKind.Break, 2);
            Check(w.Medical.Shake(2) > 2f && w.Medical.WhyNoCarry(2) != null && w.Medical.WhyNoCarry(1) == null, "a broken arm shakes and carries no crates");
            w.Body(Ann).Add(rules, BodyPart.Head, InjuryKind.Concussion, 2);
            Check(w.Medical.ViewOf(1).blur > 20 && w.Medical.ViewOf(2).blur == 0, "a concussion blurs the sight");
            Check(w.Medical.WhyNoDriving(1) == null, "with serious injuries somebody can still drive");
            w.Body(Ann).Add(rules, BodyPart.Chest, InjuryKind.Cut, 3);
            Check(w.Medical.WhyNoDriving(1) != null, "but not with very serious ones");
            Check(w.rig.life.StatusOf(w.rig.life.Player(Ann)).wounds != 0, "others see it on the body");
        }

        private static void Healing()
        {
            MedicalRules rules = new MedicalRules();
            BodyState body = new BodyState();
            Injury cut = body.Add(rules, BodyPart.LeftArm, InjuryKind.Cut, 2);
            float lost = 0f;
            for (int i = 0; i < 600; i++)
            {
                lost += body.Tick(rules, 1f, out _);
            }
            Check(cut.bleeding == 3 && lost > 50f, "a bleeding cut gets worse until somebody does something (" + lost.ToString("0") + " health in ten minutes)");
            body.Bandage();
            float after = 0f;
            for (int i = 0; i < 600; i++)
            {
                after += body.Tick(rules, 1f, out _);
            }
            Check(after == 0f && body.injuries.Count == 1 && !cut.treated, "a bandage stops the blood but heals nothing");
            BodyState.Treat(rules, cut, 1f);
            int seconds = 0;
            while (body.injuries.Count > 0 && seconds < 5000)
            {
                body.Tick(rules, 1f, out _);
                seconds++;
            }
            Check(Mathf.Abs(seconds - rules.heal_serious_minutes * 60f) < 3f, "after treatment a serious injury heals in " + seconds / 60 + " minutes");
            BodyState scratch = new BodyState();
            scratch.Add(rules, BodyPart.LeftArm, InjuryKind.Cut, 1);
            for (int i = 0; i < 1000; i++)
            {
                scratch.Tick(rules, 1f, out _);
            }
            Check(scratch.injuries.Count == 0, "a scratch goes away by itself");
            Check(BodyState.HealSeconds(rules, 3) <= 15f * 60f, "the worst injury takes at most fifteen minutes");
        }

        private static void FirstAid()
        {
            Ward w = new Ward(Ann, Bob);
            LifePlayer ann = w.rig.life.Player(Ann);
            w.Body(Ann).Add(w.Medical.Rules, BodyPart.LeftArm, InjuryKind.Cut, 2);
            w.health[1] = 20f;
            w.rig.Give(Ann, Items.FirstAidKit);
            w.rig.Give(Ann, Items.Bandage, 2);
            w.rig.Give(Ann, Items.Pills);
            int kit = w.SlotOf(1, Items.FirstAidKit);
            string said = w.Medical.UseCare(ann, kit, Items.Find(Items.FirstAidKit), null);
            Check(w.Body(Ann).Bleeding == 0 && w.Body(Ann).NeedsDoctor && w.rig.Count(Ann, Items.FirstAidKit) == 0 && w.health[1] > 40f && w.health[1] < 70f,
                "a first aid kit stops the blood, helps a little and heals nothing (" + said + ")");
            int bandage = w.SlotOf(1, Items.Bandage);
            Check(w.Medical.UseCare(ann, bandage, Items.Find(Items.Bandage), null) == "You do not need that now." && w.rig.Count(Ann, Items.Bandage) == 2, "nothing is used up when it is not needed");
            w.Body(Bob).Add(w.Medical.Rules, BodyPart.Chest, InjuryKind.Cut, 2);
            w.Medical.UseCare(ann, bandage, Items.Find(Items.Bandage), w.rig.life.Player(Bob));
            Check(w.Body(Bob).Bleeding == 0 && w.rig.Count(Ann, Items.Bandage) == 1, "somebody else can be bandaged");
            w.Body(Ann).sickness = Medical.Sickness.Cold;
            w.Body(Ann).sickLeft = 100f;
            w.Medical.UseCare(ann, w.SlotOf(1, Items.Pills), Items.Find(Items.Pills), null);
            Check(w.Body(Ann).sickness == Medical.Sickness.None, "pills cure a cold");
        }

        private static void Running()
        {
            Ward w = new Ward(Ann);
            int seconds = 0;
            while (!w.Body(Ann).winded && seconds < 200)
            {
                w.rig.places[Ann] += Vector3.forward * 7f;
                w.rig.Pass(1f);
                seconds++;
            }
            Check(seconds > 30 && seconds < 60, "somebody can run for " + seconds + " seconds");
            Check(w.rig.life.StatusOf(w.rig.life.Player(Ann)).Pace < 1f, "then they walk");
            w.rig.Pass(25f);
            Check(!w.Body(Ann).winded, "and after some rest they can run again");
        }

        private static void Sickness()
        {
            Ward w = new Ward(Ann);
            w.Medical.InRain = id => true;
            w.Medical.Rules.flu_percent = 0f;
            w.rig.Pass(60f * 5f);
            Check(w.Body(Ann).sickness == Medical.Sickness.None, "a shower does nothing");
            w.rig.Pass(60f * 9f);
            Check(w.Body(Ann).sickness == Medical.Sickness.Cold, "a long time in the rain gives a cold");
            w.Medical.InRain = id => false;
            w.rig.Pass(60f * 9f);
            Check(w.Body(Ann).sickness == Medical.Sickness.None, "it goes away by itself");
            for (int i = 0; i < 30 && w.Body(Ann).sickness == Medical.Sickness.None; i++)
            {
                w.Medical.AteSpoiled(1);
            }
            Check(w.Body(Ann).sickness == Medical.Sickness.Stomach, "spoiled food gives stomach ache");
        }

        private static void NewPeople()
        {
            Ward w = new Ward(Ann);
            w.rig.life.Of(1).onlineSeconds = 60;
            Check(w.Medical.Soften(Ann, 80f, "hit by a car", 100f) == 0f && w.Medical.Soften(Ann, 80f, "a gunshot", 100f) == 0f, "nobody can hurt somebody in their first hour");
            Check(w.Medical.Soften(Ann, 200f, "a fall", 100f) <= 100f - w.Medical.Rules.new_player_least_health + 0.01f, "and they always survive a fall");
            w.Medical.Hurt(Ann, 60f, "a fall");
            Check(w.Body(Ann).injuries.Count == 0, "without injuries");
            Check(!w.Medical.Falls(Ann, "drowning", out bool safe) && safe, "they are never carried to the hospital");
            w.rig.life.Of(1).onlineSeconds = 3700;
            Check(w.Medical.Soften(Ann, 80f, "hit by a car", 100f) == 80f, "after the first hour it is over");
        }
    }
}
