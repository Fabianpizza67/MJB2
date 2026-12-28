using System;
using System.Collections.Generic;
using System.Reflection;

namespace CityGame.Life
{
    /// <summary>A number of a settings block that admins can also change in the game: its limits and what it does.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class RuleAttribute : Attribute
    {
        public readonly double least;
        public readonly double most;
        public readonly string about;

        public RuleAttribute(double least, double most, string about)
        {
            this.least = least;
            this.most = most;
            this.about = about;
        }
    }

    /// <summary>Works with every field of a settings block that has a <see cref="RuleAttribute"/> (float, int or long). Only used at the start and when an admin changes something.</summary>
    public static class RuleFields
    {
        public sealed class Entry
        {
            public string name;
            public RuleAttribute rule;
            public Func<double> get;
            public Action<double> set;
        }

        public static List<Entry> Of(object rules)
        {
            List<Entry> all = new List<Entry>();
            foreach (FieldInfo field in rules.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                RuleAttribute rule = field.GetCustomAttribute<RuleAttribute>();
                if (rule == null)
                {
                    continue;
                }
                FieldInfo f = field;
                all.Add(new Entry { name = f.Name, rule = rule, get = () => Convert.ToDouble(f.GetValue(rules)), set = value => f.SetValue(rules, As(value, f.FieldType)) });
            }
            return all;
        }

        private static object As(double value, Type type)
        {
            if (type == typeof(int))
            {
                return (int)Math.Round(value);
            }
            return type == typeof(long) ? (object)(long)Math.Round(value) : (float)value;
        }

        /// <summary>Puts every number back within its limits.</summary>
        public static void Limit(object rules)
        {
            foreach (Entry entry in Of(rules))
            {
                double value = entry.get();
                entry.set(double.IsNaN(value) ? entry.rule.least : Math.Min(entry.rule.most, Math.Max(entry.rule.least, value)));
            }
        }
    }
}
