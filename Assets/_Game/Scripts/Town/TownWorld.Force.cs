using CityGame.Crime;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// What the police does about the worst crimes: an alarm that needs no witness, somebody they know by name, many cars at once, shooting at whoever keeps a gun
    /// in the hand, and in the end the army.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const string ArmyModel = "astrel_terra";
        private const byte ArmyGreen = 7;
        private const float OfficerRange = 28f;
        private const float SoldierRange = 45f;
        private const double Warning = 4d;

        /// <summary>An alarm or a citizen who calls: the police of the town comes to this place for this person.</summary>
        public void Alarm(string kind, Vector3 at, LifePlayer about)
        {
            if (ready)
            {
                CallPolice(new TownIncident { kind = kind, at = at, time = Clock(), actor = about.owner, client = about.client, witnesses = 1, reported = true });
            }
        }

        /// <summary>A camera, a witness or a trace gave them a name: every patrol that sees this person knows it.</summary>
        public void Knows(LifePlayer p, string kind, Vector3 at)
        {
            if (!ready || Rules.police_percent == 0 || Exempt(p) || Colleague(p, kind) || cases.ContainsKey(p.client))
            {
                return;
            }
            Eyed e = Of(p.owner);
            int level = PoliceForce.Level(kind);
            if (Clock() > e.searchedUntil || level > e.searchedLevel)
            {
                Search(p.owner, OffenceOf(kind), level, Clock());
            }
        }

        /// <summary>Too many people were killed: soldiers.</summary>
        public void Army(LifePlayer p)
        {
            if (!ready || Rules.police_percent == 0 || Exempt(p))
            {
                return;
            }
            double now = Clock();
            if (!cases.TryGetValue(p.client, out TownCase c))
            {
                c = Begin(p, "murder", life.OffenceCents("murder"), true, PoliceForce.ArmyLevel, now);
            }
            if (c.army == 0)
            {
                life.Tell(p.client, "The army is on its way. Put the weapon away and your hands up.");
                life.TownRadio("The army comes to help, " + LifeWorld.PlaceName(c.lastPlace) + ".");
                LifeWorld.Log("Town: the army comes for account " + p.owner + ".");
            }
            c.level = PoliceForce.ArmyLevel;
            c.serious = true;
            if (c.step != CaseStep.Chase)
            {
                Hunt(c, now);
            }
        }

        private int FirstOf(TownCase c)
        {
            return c.level < PoliceForce.WorstLevel ? PoliceForce.First(c.level) : Mathf.Clamp(Mathf.CeilToInt(life.config.crime.heist_police / (float)ChaseBrain.Crew), PoliceForce.First(4), Rules.chase_cars_most);
        }

        private int CarsOf(TownCase c)
        {
            return c.level < PoliceForce.WorstLevel ? PoliceForce.Cars(c.level, c.ran, Rules.chase_cars_most) : Mathf.Min(Rules.chase_cars_most, FirstOf(c) + Mathf.Clamp(Mathf.FloorToInt(c.ran / 40f), 0, 2)) + c.army;
        }

        private int OnFootOf(TownCase c)
        {
            return c.level < PoliceForce.WorstLevel ? PoliceForce.OnFoot(c.level) : Mathf.Max(PoliceForce.OnFoot(4), life.config.crime.heist_police) + c.army * ChaseBrain.Crew;
        }

        /// <summary>One army car after the other, besides the police.</summary>
        private void SendArmy(TownCase c, double now)
        {
            if (c.level < PoliceForce.ArmyLevel || now < c.armyAt || c.army * ChaseBrain.Crew >= life.config.crime.army_soldiers)
            {
                return;
            }
            c.armyAt = now + 1.5d;
            TownAgent car = Appear(TownKind.PoliceCar, c.lastPlace, Rules.police_appear_metres, 260f, VehicleConfigStore.Current.ModelIndex(ArmyModel));
            if (car != null)
            {
                car.look.paint = ArmyGreen;
                c.army++;
                AddUnit(c, car);
            }
        }

        /// <summary>A green car, or somebody out of one.</summary>
        public static bool IsArmy(in TownLook look)
        {
            return look.kind == TownKind.PoliceCar ? look.variant == VehicleConfigStore.Current.ModelIndex(ArmyModel) : look.kind == TownKind.Officer && look.variant == Characters.Body.CharacterMeshBuilder.Soldier;
        }

        /// <summary>An officer and somebody with a gun in the hand: first a warning, then shots, until the gun is gone or the hands are up.</summary>
        private void Shoots(TownCase c, LifePlayer p, TownAgent o, Vector3 at, float far, bool drives, double now)
        {
            if (c.level < 4 || drives || p.handsUp || p.tied || o.robbed || p.downUntil > life.Clock() || !Weapons.IsGun(life.Held(p)?.id))
            {
                return;
            }
            bool soldier = IsArmy(o.look);
            float range = soldier ? SoldierRange : OfficerRange;
            if (far > range * range || !LineOfSight(o.now.at, at))
            {
                return;
            }
            o.now.pose = TownPose.Aim;
            o.walk.goal = o.now.at;
            if (now - c.warnedAt > 45d)
            {
                c.warnedAt = now;
                life.Tell(p.client, (soldier ? "Soldiers" : "Police") + ": \"Drop the gun and put your hands up, or we shoot!\"");
                return;
            }
            if (now - c.warnedAt < Warning || now < o.shootAt)
            {
                return;
            }
            o.shootAt = now + (soldier ? 0.8d : 1.6d) + Rand(0f, 0.6f);
            life.Crime.ShotByPolice(p, o.now.at, Chance(Mathf.Lerp(0.7f, 0.2f, Mathf.Sqrt(far) / range)), soldier);
        }

        /// <summary>A gun in the hand on the street, and an officer sees it.</summary>
        private void WatchGuns(double now)
        {
            for (int i = 0; i < watchers.Count; i++)
            {
                TownWatcher w = watchers[i];
                LifePlayer p = w.rides ? null : life.Player(w.client);
                if (p == null || Exempt(p) || Colleague(p) || cases.ContainsKey(w.client) || !Weapons.IsGun(life.Held(p)?.id))
                {
                    continue;
                }
                TownAgent by = Witness(w.at);
                if (by != null)
                {
                    Notice(p, by, "weapon", 0L, true, now, PoliceForce.Level("weapon"));
                }
            }
        }
    }
}
