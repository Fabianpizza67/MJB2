using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;

namespace CityGame.Life
{
    /// <summary>This number is already in the plain list of town rules under its own name, so <see cref="MoneyNumbers"/> skips it.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class InTownRulesAttribute : Attribute
    {
    }

    /// <summary>
    /// Finds every amount of money in life.config.json, and the percentages with a <see cref="RuleAttribute"/>, so admins can change all of them in the game.
    /// Something new in the file is found by itself: an amount is a whole number with "cents" in its name. Names are made from the block, the thing and the
    /// field, like "cars_models_zeppa_uno" or "housing_flat_rent"; amounts are in euros. Only used at the start and when an admin changes something.
    /// </summary>
    public static class MoneyNumbers
    {
        /// <summary>The longest name that fits in the table town_rules.</summary>
        public const int LongestName = 40;
        public const double MostEuros = 1000000d;

        public sealed class Entry
        {
            public string name;
            public string about;
            public double least;
            public double most;
            public Func<double> get;
            public Action<double> set;
        }

        public static List<Entry> Of(LifeConfig config)
        {
            List<Entry> all = new List<Entry>();
            foreach (FieldInfo field in typeof(LifeConfig).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object block = field.GetValue(config);
                // The hospital and the drugs have their own lists; services belong to other files.
                if (block != null && !(block is MedicalRules) && !(block is CareRules) && !(block is TransportRules) && !(block is DrugRules) && !(block is ServiceRules))
                {
                    Walk(block, field.Name + "_", all);
                }
            }
            return all;
        }

        private static void Walk(object block, string front, List<Entry> all)
        {
            foreach (FieldInfo field in block.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.IsDefined(typeof(InTownRulesAttribute), false))
                {
                    continue;
                }
                RuleAttribute rule = field.GetCustomAttribute<RuleAttribute>();
                Type type = field.FieldType;
                if (rule != null)
                {
                    all.Add(new Entry
                    {
                        name = front + field.Name, about = rule.about, least = rule.least, most = rule.most, get = () => Convert.ToDouble(field.GetValue(block), CultureInfo.InvariantCulture),
                        set = value => field.SetValue(block, RuleFields.As(value, type))
                    });
                }
                else if (IsAmount(field))
                {
                    all.Add(Amount(front + Plain(field.Name), field, block));
                }
                else if (type.IsArray && IsBlock(type.GetElementType()))
                {
                    Array list = (Array)field.GetValue(block);
                    for (int i = 0; list != null && i < list.Length; i++)
                    {
                        object one = list.GetValue(i);
                        string key = one != null ? KeyOf(one) : null;
                        if (!string.IsNullOrEmpty(key))
                        {
                            Walk(one, front + (field.Name == "list" ? string.Empty : field.Name + "_") + key + "_", all);
                        }
                    }
                }
                else if (IsBlock(type) && field.GetValue(block) != null)
                {
                    Walk(field.GetValue(block), front + field.Name + "_", all);
                }
            }
        }

        public static bool IsAmount(FieldInfo field)
        {
            return (field.FieldType == typeof(int) || field.FieldType == typeof(long)) && Array.IndexOf(field.Name.Split('_'), "cents") >= 0;
        }

        /// <summary>An amount in cents, shown and typed in euros.</summary>
        public static Entry Amount(string name, FieldInfo field, object block)
        {
            name = name.TrimEnd('_');
            return new Entry
            {
                name = name, about = Words(name) + ", in euros", least = 0d, most = MostEuros, get = () => Convert.ToInt64(field.GetValue(block), CultureInfo.InvariantCulture) / 100d,
                set = value => field.SetValue(block, RuleFields.As(value * 100d, field.FieldType))
            };
        }

        /// <summary>"rent_cents_per_minute" is "rent_per_minute", and "cents" is nothing.</summary>
        public static string Plain(string field)
        {
            List<string> words = new List<string>(field.Split('_'));
            words.Remove("cents");
            return string.Join("_", words);
        }

        private static string Words(string name)
        {
            string text = name.Replace('_', ' ');
            return char.ToUpperInvariant(text[0]) + text.Substring(1);
        }

        private static bool IsBlock(Type type)
        {
            return type.IsClass && type != typeof(string) && !type.IsArray && type.Namespace == typeof(LifeConfig).Namespace;
        }

        /// <summary>The first text of an entry says what it is about.</summary>
        private static string KeyOf(object one)
        {
            foreach (FieldInfo field in one.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                if (field.FieldType == typeof(string))
                {
                    return (string)field.GetValue(one);
                }
            }
            return null;
        }
    }
}
