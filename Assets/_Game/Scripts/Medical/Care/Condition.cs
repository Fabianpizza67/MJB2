using System;
using System.Collections.Generic;

namespace CityGame.Medical
{
    /// <summary>What a doctor can ask.</summary>
    public enum Question
    {
        Main,
        Start,
        Pain,
        More
    }

    /// <summary>What a doctor can look at with their own hands, ears and a light.</summary>
    public enum Exam
    {
        Skin,
        Limbs,
        Belly,
        Chest,
        Head
    }

    public enum MedTest
    {
        XRay,
        Scan,
        Blood,
        Ecg,
        Echo
    }

    public enum CareGroup
    {
        Bones,
        Wounds,
        Lungs,
        Heart,
        Belly,
        Head,
        General
    }

    /// <summary>
    /// Something that can be wrong with somebody: what they say, what a doctor finds, what the tests show and what helps. Simplified for a game, and not
    /// advice for real life.
    /// </summary>
    public sealed class Condition
    {
        public string id;
        public string name;
        public CareGroup group;

        /// <summary>One or two sentences for the handbook.</summary>
        public string about;

        /// <summary>What sets it apart from what looks the same.</summary>
        public string tell;

        /// <summary>0 can wait, 3 is a matter of minutes.</summary>
        public int danger;

        public string main;
        public string start;
        public string pain = "\"It does not really hurt.\"";
        public string more = "\"No, nothing else.\"";

        /// <summary>Findings by hand and by machine. Null is normal.</summary>
        public string skin;
        public string limbs;
        public string belly;
        public string chest;
        public string head;
        public string xray;
        public string scan;
        public string blood;
        public string ecg;
        public string echo;

        /// <summary>What has to be done, in this order in the handbook: "med:x", "do:x" or "op:x".</summary>
        public string[] plan;

        /// <summary>How far the body is from normal.</summary>
        public int pulse;
        public int pressure;
        public int oxygen;
        public float fever;
        public bool irregular;

        /// <summary>Somebody can have it in the street, and it can be treated there.</summary>
        public bool street;

        /// <summary>0: only players get this, by what happened to them.</summary>
        public int often = 2;

        /// <summary>For the picture of the body. Null for an illness.</summary>
        public BodyPart? part;
        public InjuryKind kind;

        public bool Needs(string act) => Array.IndexOf(plan, act) >= 0;

        public string Says(Question q)
        {
            return q == Question.Main ? main : q == Question.Start ? start : q == Question.Pain ? pain : more;
        }

        public string Finds(Exam e)
        {
            return e == Exam.Skin ? skin : e == Exam.Limbs ? limbs : e == Exam.Belly ? belly : e == Exam.Chest ? chest : head;
        }

        public string Shows(MedTest t)
        {
            return t == MedTest.XRay ? xray : t == MedTest.Scan ? scan : t == MedTest.Blood ? blood : t == MedTest.Ecg ? ecg : echo;
        }
    }

    /// <summary>All conditions, and which one belongs to an injury of a player.</summary>
    public static partial class ConditionBook
    {
        private static readonly Dictionary<string, Condition> ById = new Dictionary<string, Condition>();
        public static readonly List<Condition> All = Make();

        private static List<Condition> Make()
        {
            List<Condition> all = new List<Condition>();
            AddBody(all);
            AddInside(all);
            AddIllness(all);
            for (int i = 0; i < all.Count; i++)
            {
                ById.Add(all[i].id, all[i]);
            }
            return all;
        }

        public static Condition Find(string id)
        {
            return id != null && ById.TryGetValue(id, out Condition c) ? c : null;
        }

        public static string GroupName(CareGroup group)
        {
            switch (group)
            {
                case CareGroup.Bones: return "Bones and joints";
                case CareGroup.Wounds: return "Wounds and burns";
                case CareGroup.Lungs: return "Lungs";
                case CareGroup.Heart: return "Heart";
                case CareGroup.Belly: return "Belly";
                case CareGroup.Head: return "Head and nerves";
                default: return "The whole body";
            }
        }

        public static Condition Of(Injury injury)
        {
            bool chest = injury.part == BodyPart.Chest;
            switch (injury.kind)
            {
                case InjuryKind.Cut: return Find(injury.severity >= 3 ? "deep_wound" : "cut");
                case InjuryKind.Break:
                    return Find(chest ? injury.severity >= 3 ? "collapsed_lung" : "ribs" : injury.severity >= 3 ? "open_break" : injury.severity == 2 ? "moved_break" : "break");
                case InjuryKind.Concussion: return Find(injury.severity >= 3 ? "skull_bleed" : "concussion");
                default: return Find(chest && injury.severity >= 3 ? "inner_bleed" : "bruise");
            }
        }

        public static Condition Of(Sickness sickness)
        {
            switch (sickness)
            {
                case Sickness.Stomach: return Find("food_poisoning");
                case Sickness.Cold: return Find("cold");
                case Sickness.Flu: return Find("flu");
                case Sickness.Pneumonia: return Find("pneumonia");
                case Sickness.WoundInfection: return Find("infected_wound");
                default: return null;
            }
        }

        /// <summary>Somebody of the town gets one of these; some more often than others.</summary>
        public static Condition Draw(Random random, bool street)
        {
            int all = 0;
            for (int i = 0; i < All.Count; i++)
            {
                all += !street || All[i].street ? All[i].often : 0;
            }
            int at = random.Next(all);
            for (int i = 0; i < All.Count; i++)
            {
                at -= !street || All[i].street ? All[i].often : 0;
                if (at < 0)
                {
                    return All[i];
                }
            }
            return All[0];
        }
    }
}
