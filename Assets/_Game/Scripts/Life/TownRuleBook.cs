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

            /// <summary>Told about every new number; null for a rule that is only asked for.</summary>
            public Action<double> apply;

            /// <summary>What it really is now, when something else can put it back within its limits; null for the others.</summary>
            public Func<double> now;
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

        /// <summary>Every number of a settings block, with a word in front of its name. A change goes straight into the block, so nobody has to ask for it here.</summary>
        public void AddAll(string front, object block)
        {
            foreach (RuleFields.Entry entry in RuleFields.Of(block))
            {
                double file = entry.get();
                string name = front + entry.name;
                Add(name, entry.rule.about, entry.rule.least, entry.rule.most, () => file);
                rules[name].apply = entry.set;
                entry.set(Get(name));
            }
        }

        /// <summary>Every amount of money of life.config.json, and the prices of other files that it can set.</summary>
        public void AddMoney(LifeConfig config, ServicePrices services)
        {
            List<MoneyNumbers.Entry> all = MoneyNumbers.Of(config);
            all.AddRange(services.Numbers());
            for (int i = 0; i < all.Count; i++)
            {
                MoneyNumbers.Entry entry = all[i];
                double file = entry.get();
                Add(entry.name, entry.about, entry.least, entry.most, () => file);
                Rule rule = rules[entry.name];
                rule.now = entry.get;
                rule.apply = value =>
                {
                    entry.set(value);
                    config.Limit();
                    services.Apply();
                };
                if (changed.ContainsKey(entry.name))
                {
                    rule.apply(Wanted(entry.name));
                }
            }
        }

        public double Get(string name)
        {
            Rule rule = rules[name];
            return rule.now != null ? rule.now() : Wanted(name);
        }

        /// <summary>The number that was chosen, or else that of the file.</summary>
        private double Wanted(string name)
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
            rule.apply?.Invoke(Wanted(name));
            life.Store(change);
            life.LogAdmin(by, "townrule " + name + " " + text);
            return name + " is " + Text(Get(name)) + " now.";
        }

        /// <summary>True the first time that this is asked in the life of the town. It is written down in the same change as what is done then.</summary>
        internal bool Once(string name, LifeChange change)
        {
            if (changed.ContainsKey(name))
            {
                return false;
            }
            changed[name] = 1d;
            change.Write(LifeTables.TownRules, name, 1d, "update", life.Now());
            return true;
        }

        /// <summary>All rules, or only those whose name starts like this. The long lists of money, the hospital and the drugs only come when they are asked for.</summary>
        public string List(string front = "")
        {
            List<string> rows = new List<string>();
            for (int i = 0; i < order.Count; i++)
            {
                if (front.Length > 0 ? !order[i].StartsWith(front, StringComparison.Ordinal) : rules[order[i]].apply != null)
                {
                    continue;
                }
                Rule rule = rules[order[i]];
                rows.Add(order[i] + "\t" + Text(Get(order[i])) + "\t" + (changed.ContainsKey(order[i]) ? "changed" : "from the file") + "\t" + rule.about);
            }
            return rows.Count > 0 ? string.Join("\n", rows) : "No rule starts with \"" + front + "\".";
        }

        private static string Text(double value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }
    }
}
