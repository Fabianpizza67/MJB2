using System;
using System.Collections.Generic;
using CityGame.Life;

namespace CityGame.Medical
{
    /// <summary>Which injuries a hit leaves: depends on what happened and how hard it was.</summary>
    public static class HurtRules
    {
        private enum Way
        {
            None,
            Fall,
            Jump,
            Crash,
            CarHit,
            Shot,
            Stroke,
            Stab
        }

        /// <summary>The words that the parts of the game use for what happened (see PlayerHealth.Hurt).</summary>
        private static Way Of(string cause)
        {
            if (cause.StartsWith("a fall", StringComparison.Ordinal))
            {
                return Way.Fall;
            }
            if (cause.StartsWith("jumping", StringComparison.Ordinal))
            {
                return Way.Jump;
            }
            if (cause.StartsWith("hit by a car", StringComparison.Ordinal))
            {
                return Way.CarHit;
            }
            if (cause.Contains("crash") || cause.Contains("rolled over") || cause.Contains("back of"))
            {
                return Way.Crash;
            }
            return cause == "a gunshot" ? Way.Shot : cause == "a knife" || cause == "broken glass" ? Way.Stab : cause == "baton" || cause == "a punch" || cause == "a stroke" || cause == "something that was thrown" ? Way.Stroke : Way.None;
        }

        /// <summary>True for damage that somebody else does. New players do not feel that at all.</summary>
        public static bool ByOthers(string cause)
        {
            Way way = Of(cause);
            return way == Way.CarHit || way == Way.Shot || way == Way.Stroke || cause == "a knife" || cause == "taser";
        }

        private static readonly BodyPart[] Legs = { BodyPart.LeftLeg, BodyPart.RightLeg };
        private static readonly BodyPart[] Rolling = { BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg, BodyPart.Head };
        private static readonly BodyPart[] InCar = { BodyPart.Head, BodyPart.Chest, BodyPart.Chest, BodyPart.LeftArm, BodyPart.RightArm };
        private static readonly BodyPart[] Knocked = { BodyPart.LeftLeg, BodyPart.RightLeg, BodyPart.LeftLeg, BodyPart.RightLeg, BodyPart.Chest, BodyPart.Head };
        private static readonly BodyPart[] Anywhere = { BodyPart.Chest, BodyPart.LeftArm, BodyPart.RightArm, BodyPart.LeftLeg, BodyPart.RightLeg };
        private static readonly BodyPart[] Struck = { BodyPart.LeftArm, BodyPart.RightArm, BodyPart.Chest, BodyPart.Head };

        private static BodyPart[] PartsFor(Way way)
        {
            switch (way)
            {
                case Way.Fall: return Legs;
                case Way.Jump: return Rolling;
                case Way.Crash: return InCar;
                case Way.CarHit: return Knocked;
                case Way.Stroke: return Struck;
                default: return Anywhere;
            }
        }

        /// <summary>Adds what a hit of <paramref name="damage"/> leaves behind. True when there was anything.</summary>
        public static bool Hurt(MedicalRules rules, BodyState body, float damage, string cause, Random random)
        {
            Way way = Of(cause);
            if (way == Way.None || damage < rules.injury_from_damage)
            {
                return false;
            }
            int severity = damage >= rules.grave_from_damage ? 3 : damage >= rules.serious_from_damage ? 2 : 1;
            BodyPart[] parts = PartsFor(way);
            BodyPart first = parts[random.Next(parts.Length)];
            body.Add(rules, first, KindFor(rules, way, first, severity, random), severity);
            // A heavy hit leaves more than one thing.
            for (int more = severity - 1; more > 0; more--)
            {
                BodyPart next = parts[random.Next(parts.Length)];
                InjuryKind kind = KindFor(rules, way, next, severity - 1, random);
                if (body.Find(next, kind) == null)
                {
                    body.Add(rules, next, kind, severity - 1);
                }
            }
            return true;
        }

        private static InjuryKind KindFor(MedicalRules rules, Way way, BodyPart part, int severity, Random random)
        {
            if (way == Way.Shot || way == Way.Stab)
            {
                return InjuryKind.Cut;
            }
            if (part == BodyPart.Head && (severity >= 2 || random.NextDouble() < 0.5d))
            {
                return InjuryKind.Concussion;
            }
            if (severity >= 2 && part != BodyPart.Head && random.NextDouble() * 100d < rules.break_percent)
            {
                return InjuryKind.Break;
            }
            // Asphalt and glass cut, a landing on both feet mostly bruises.
            double cuts = way == Way.Fall || way == Way.Stroke ? 0.25d : 0.6d;
            return random.NextDouble() < cuts ? InjuryKind.Cut : InjuryKind.Bruise;
        }

        /// <summary>One or two injuries for somebody of the town.</summary>
        public static BodyState Patient(MedicalRules rules, Random random)
        {
            BodyState body = new BodyState();
            string[] causes = { "a fall", "jumping", "hit by a car", "a car crash", "baton" };
            float damage = rules.injury_from_damage + (float)random.NextDouble() * (rules.grave_from_damage - rules.injury_from_damage) * 1.1f;
            Hurt(rules, body, damage, causes[random.Next(causes.Length)], random);
            return body;
        }
    }
}
