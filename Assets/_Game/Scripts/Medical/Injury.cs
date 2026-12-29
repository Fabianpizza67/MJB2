using System;
using System.Collections.Generic;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    public enum BodyPart : byte
    {
        Head = 0,
        Chest = 1,
        LeftArm = 2,
        RightArm = 3,
        LeftLeg = 4,
        RightLeg = 5
    }

    public enum InjuryKind : byte
    {
        Bruise = 0,
        Cut = 1,
        Break = 2,

        /// <summary>A knock on the head.</summary>
        Concussion = 3
    }

    public enum Sickness : byte
    {
        None = 0,
        Stomach = 1,
        Cold = 2,

        /// <summary>From a long time in cold rain.</summary>
        Flu = 3,

        /// <summary>A cold or the flu that went on in the rain.</summary>
        Pneumonia = 4,

        /// <summary>A bad wound that no doctor looked at for a long time.</summary>
        WoundInfection = 5
    }

    /// <summary>One thing that is wrong with somebody. At most one of a kind on every part of the body: a second one makes it worse.</summary>
    public sealed class Injury
    {
        public BodyPart part;
        public InjuryKind kind;

        /// <summary>1 small, 2 serious, 3 very serious.</summary>
        public int severity = 1;

        /// <summary>0 none to 3.</summary>
        public int bleeding;

        /// <summary>Seconds until it bleeds one step more.</summary>
        public float worseIn;

        /// <summary>A bandage from a first aid kit: it does not bleed any more, but it still needs a doctor when it is serious.</summary>
        public bool bandaged;

        /// <summary>A doctor did what was needed: now it only takes time.</summary>
        public bool treated;

        /// <summary>Seconds of healing that are left, as long as it takes with treatment.</summary>
        public float left;

        public int Key => (int)part * 4 + (int)kind;

        public bool Serious => severity >= 2;

        /// <summary>It holds somebody back: not a small one, and not one that was treated and is halfway.</summary>
        public bool Hinders => Serious && !(treated && bandaged);
    }

    /// <summary>The body of one person, without anything of Unity's networking: what is wrong with it, how it gets worse and better.</summary>
    public sealed class BodyState
    {
        public const int Parts = 6;

        public readonly List<Injury> injuries = new List<Injury>();
        public Sickness sickness;
        public float sickLeft;

        /// <summary>Seconds that somebody has been cold and wet.</summary>
        public float cold;

        /// <summary>Lies on the ground and cannot get up without help.</summary>
        public bool down;
        public string cause = string.Empty;

        /// <summary>1 rested to 0 out of breath.</summary>
        public float breath = 1f;
        public bool winded;

        public Injury Find(BodyPart part, InjuryKind kind)
        {
            for (int i = 0; i < injuries.Count; i++)
            {
                if (injuries[i].part == part && injuries[i].kind == kind)
                {
                    return injuries[i];
                }
            }
            return null;
        }

        /// <summary>0 nothing, else the worst severity on this part that still holds somebody back.</summary>
        public int Worst(BodyPart part)
        {
            int worst = 0;
            for (int i = 0; i < injuries.Count; i++)
            {
                worst = injuries[i].part == part && injuries[i].Hinders ? Mathf.Max(worst, injuries[i].severity) : worst;
            }
            return worst;
        }

        public bool HurtLeg => Worst(BodyPart.LeftLeg) > 0 || Worst(BodyPart.RightLeg) > 0;
        public bool HurtArm => Worst(BodyPart.LeftArm) > 0 || Worst(BodyPart.RightArm) > 0;
        public bool HurtHead => Worst(BodyPart.Head) > 0;

        public int Bleeding
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < injuries.Count; i++)
                {
                    sum += injuries[i].bleeding;
                }
                return sum;
            }
        }

        /// <summary>Something that a doctor can still do something about.</summary>
        public bool NeedsDoctor => sickness != Sickness.None || Untreated(false) > 0;

        public int Untreated(bool onlySerious)
        {
            int n = 0;
            for (int i = 0; i < injuries.Count; i++)
            {
                n += !injuries[i].treated && (!onlySerious || injuries[i].Serious) ? 1 : 0;
            }
            return n;
        }

        /// <summary>Health does not come back by itself further than this.</summary>
        public float Cap(MedicalRules rules)
        {
            float cap = 1000f;
            for (int i = 0; i < injuries.Count; i++)
            {
                if (!injuries[i].treated)
                {
                    cap = Mathf.Min(cap, injuries[i].Serious ? rules.cap_serious : rules.cap_minor);
                }
            }
            return cap;
        }

        public static float HealSeconds(MedicalRules rules, int severity)
        {
            return 60f * (severity >= 3 ? rules.heal_grave_minutes : severity == 2 ? rules.heal_serious_minutes : rules.heal_minor_minutes);
        }

        public Injury Add(MedicalRules rules, BodyPart part, InjuryKind kind, int severity)
        {
            Injury injury = Find(part, kind);
            if (injury == null)
            {
                injury = new Injury { part = part, kind = kind, severity = severity };
                injuries.Add(injury);
            }
            else
            {
                // The same place again: at least as bad as before, and a small one on a small one becomes serious.
                injury.severity = Mathf.Min(3, Mathf.Max(injury.severity, severity) + (injury.treated || severity < injury.severity ? 0 : 1));
            }
            injury.treated = false;
            injury.bandaged = false;
            injury.left = HealSeconds(rules, injury.severity);
            if (kind == InjuryKind.Cut)
            {
                injury.bleeding = Mathf.Max(injury.bleeding, injury.severity >= 3 ? 2 : 1);
                injury.worseIn = rules.bleed_worse_minutes * 60f;
            }
            return injury;
        }

        /// <summary>Time passes. Gives the health that bleeding takes away; <paramref name="changed"/> is true when there is something new to show.</summary>
        public float Tick(MedicalRules rules, float seconds, out bool changed)
        {
            changed = false;
            float lost = 0f;
            for (int i = injuries.Count - 1; i >= 0; i--)
            {
                Injury injury = injuries[i];
                if (injury.bleeding > 0)
                {
                    lost += injury.bleeding * rules.bleed_per_minute * seconds / 60f;
                    injury.worseIn -= seconds;
                    if (injury.severity == 1 && injury.worseIn <= rules.bleed_worse_minutes * 30f)
                    {
                        // A scratch stops by itself.
                        injury.bleeding = 0;
                        changed = true;
                    }
                    else if (injury.worseIn <= 0f && injury.bleeding < 3)
                    {
                        injury.bleeding++;
                        injury.worseIn = rules.bleed_worse_minutes * 60f;
                        changed = true;
                    }
                    continue;
                }
                injury.left -= injury.treated || !injury.Serious ? seconds : seconds / rules.untreated_factor;
                if (injury.left <= 0f)
                {
                    injuries.RemoveAt(i);
                    changed = true;
                }
            }
            if (sickness != Sickness.None)
            {
                sickLeft -= seconds;
                if (sickLeft <= 0f)
                {
                    sickness = Sickness.None;
                    changed = true;
                }
            }
            return lost;
        }

        /// <summary>Running costs breath, everything else gives it back. True when somebody got out of breath, or has enough of it again.</summary>
        public bool Run(MedicalRules rules, float seconds, bool runs, float strength, bool endless)
        {
            bool before = winded;
            breath = runs && !endless ? breath - seconds / (rules.sprint_seconds * strength) : breath + seconds / rules.sprint_rest_seconds;
            breath = Mathf.Clamp(breath, 0f, 1f);
            winded = breath <= 0f || winded && breath < 0.35f && !endless;
            return winded != before;
        }

        /// <summary>First aid: nothing bleeds any more. It does not heal anything.</summary>
        public void Bandage()
        {
            for (int i = 0; i < injuries.Count; i++)
            {
                if (injuries[i].bleeding > 0 || !injuries[i].treated && injuries[i].kind != InjuryKind.Bruise)
                {
                    injuries[i].bleeding = 0;
                    injuries[i].bandaged = true;
                }
            }
        }

        /// <summary>A treatment by somebody who knows how. <paramref name="factor"/> times the normal healing time.</summary>
        public static void Treat(MedicalRules rules, Injury injury, float factor)
        {
            injury.bleeding = 0;
            injury.treated = true;
            injury.bandaged = true;
            injury.left = HealSeconds(rules, injury.severity) * factor;
        }

        /// <summary>Two bits for every part of the body, for everybody who looks: 0 nothing, 1 a bruise, 2 blood, 3 a bandage or plaster.</summary>
        public ushort Look
        {
            get
            {
                int look = 0;
                for (int i = 0; i < injuries.Count; i++)
                {
                    Injury injury = injuries[i];
                    int one = injury.bleeding > 0 ? 2 : injury.bandaged ? 3 : injury.kind == InjuryKind.Cut ? 2 : 1;
                    int shift = (int)injury.part * 2;
                    int now = look >> shift & 3;
                    // Blood is seen first, then a bandage, then a bruise.
                    if (now == 0 || one == 2 || one == 3 && now == 1)
                    {
                        look = look & ~(3 << shift) | one << shift;
                    }
                }
                return (ushort)look;
            }
        }
    }

    /// <summary>The words for all of it.</summary>
    public static class BodyText
    {
        public static readonly string[] Parts = { "head", "chest", "left arm", "right arm", "left leg", "right leg" };

        public static string Of(Injury injury)
        {
            string part = Parts[(int)injury.part];
            string how = injury.severity >= 3 ? "very bad " : injury.severity == 2 ? "bad " : "small ";
            string what;
            switch (injury.kind)
            {
                case InjuryKind.Cut: what = how + "cut"; break;
                case InjuryKind.Break: what = injury.severity >= 3 ? "badly broken bone" : "broken bone"; break;
                case InjuryKind.Concussion: what = injury.severity >= 3 ? "heavy concussion" : injury.severity == 2 ? "concussion" : "bump"; break;
                default: what = how + "bruise"; break;
            }
            string state = injury.bleeding >= 3 ? ", bleeding badly" : injury.bleeding > 0 ? ", bleeding" : injury.treated ? ", treated" : injury.bandaged ? ", bandaged" : string.Empty;
            return char.ToUpperInvariant(part[0]) + part.Substring(1) + ": " + what + state;
        }

        public static string Of(Sickness sickness)
        {
            switch (sickness)
            {
                case Sickness.Stomach: return "Stomach ache";
                case Sickness.Cold: return "A cold";
                case Sickness.Flu: return "Flu";
                case Sickness.Pneumonia: return "Pneumonia";
                case Sickness.WoundInfection: return "An infected wound";
                default: return string.Empty;
            }
        }

        public static string Minutes(float seconds)
        {
            int minutes = Math.Max(1, Mathf.CeilToInt(seconds / 60f));
            return minutes == 1 ? "1 minute" : minutes + " minutes";
        }
    }
}
