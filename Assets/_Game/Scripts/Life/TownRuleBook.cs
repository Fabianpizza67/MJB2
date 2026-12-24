using System;
using System.Collections.Generic;
using System.Globalization;

namespace CityGame.Life
{
    /// <summary>
    /// The numbers that the town can change while the server runs: now the admins, later a council. What was changed is in the database and survives a
    /// restart; everything else follows life.config.json. The parts of the game add their rules here and ask for the number when they need it.
    /// </summary>
    public sealed class TownRuleBook
    {
        public const string SalesTax = "sales_tax_percent";

        private sealed class Rule
        {
            public string about;
            public double least;
            public double most;
            public Func<double> start;
        }

        private readonly LifeWorld life;
        private readonly Dictionary<string, Rule> rules = new Dictionary<string, Rule>();
        private readonly List<string> order = new List<string>();
        private readonly Dictionary<string, double> changed = new Dictionary<string, double>();

        public TownRuleBook(LifeWorld life, LifeData data)
        {
            this.life = life;
            foreach (LifeRow row in data.Rows(LifeTables.TownRules))
            {
                changed[row.Text(0)] = row.Double(1);
            }
        }

        /// <summary>A rule with its limits. <paramref name="start"/> gives the number of the config file.</summary>
        public void Add(string name, string about, double least, double most, Func<double> start)
        {
            if (!rules.ContainsKey(name))
            {
                order.Add(name);
            }
            rules[name] = new Rule { about = about, least = least, most = most, start = start };
        }

        public double Get(string name)
        {
            Rule rule = rules[name];
            double value = changed.TryGetValue(name, out double own) ? own : rule.start();
            return Math.Min(rule.most, Math.Max(rule.least, value));
        }

        public float Number(string name)
        {
            return (float)Get(name);
        }

        public bool On(string name)
        {
            return Get(name) > 0d;
        }

        /// <summary>Changes a rule and stores it. "file" goes back to the number of the config file. Returns what to say.</summary>
        public string Set(string by, string name, string typed)
        {
            name = (name ?? string.Empty).Trim().ToLowerInvariant();
            if (!rules.TryGetValue(name, out Rule rule))
            {
                return "There is no rule \"" + name + "\". townrules shows them.";
            }
            string text = (typed ?? string.Empty).Trim().Replace(',', '.').TrimEnd('%');
            LifeChange change = new LifeChange();
            if (text == "file")
            {
                changed.Remove(name);
                change.Delete(LifeTables.TownRules, name);
            }
            else
            {
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || double.IsNaN(value) || value < rule.least || value > rule.most)
                {
                    return "Give a number from " + Text(rule.least) + " to " + Text(rule.most) + ", or \"file\" for the number of the config file.";
                }
                changed[name] = value;
                change.Write(LifeTables.TownRules, name, value, by.Length > 64 ? by.Substring(0, 64) : by, life.Now());
            }
            life.Store(change);
            life.LogAdmin(by, "townrule " + name + " " + text);
            return name + " is " + Text(Get(name)) + " now.";
        }

        public string List()
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < order.Count; i++)
            {
                Rule rule = rules[order[i]];
                rows.Add(order[i] + "\t" + Text(Get(order[i])) + "\t" + (changed.ContainsKey(order[i]) ? "changed" : "from the file") + "\t" + rule.about);
            }
            return string.Join("\n", rows);
        }

        private static string Text(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
