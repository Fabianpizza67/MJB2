using System.Collections.Generic;
using System.Globalization;
using System.Text;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>For admins: who the police of the town are after, with what, and a chase to try things out.</summary>
    public sealed partial class TownWorld
    {
        private static readonly string[] Starts = { "speeding", "car_theft", "hit_person", "robbery" };

        private string Chases()
        {
            if (open.Count == 0)
            {
                return "The police of the town are after nobody.";
            }
            StringBuilder text = new StringBuilder();
            double now = Clock();
            for (int i = 0; i < open.Count; i++)
            {
                TownCase c = open[i];
                Vector3 at = life.Where(c.client) ?? c.lastPlace;
                float near = float.MaxValue;
                float nearOfficer = float.MaxValue;
                for (int k = 0; k < c.units.Count; k++)
                {
                    near = Mathf.Min(near, Vector3.Distance(c.units[k].now.at, at));
                }
                for (int k = 0; k < c.officers.Count; k++)
                {
                    nearOfficer = Mathf.Min(nearOfficer, Vector3.Distance(c.officers[k].now.at, at));
                }
                string ahead = string.Empty;
                for (int k = 0; k < blocks.Count; k++)
                {
                    Vector3 stands = blocks[k].strip != null ? blocks[k].strip.now.at : blocks[k].at;
                    ahead += blocks[k].work == c ? string.Format(CultureInfo.InvariantCulture, ", {0} at {1:F0}, {2:F0}", blocks[k].strip != null ? "spike strip" : "road block", stands.x, stands.z) : string.Empty;
                }
                text.Append(i > 0 ? "\n" : string.Empty).Append(life.NameOf(c.owner)).Append('\t').Append(string.Join(", ", c.offences)).AppendFormat(CultureInfo.InvariantCulture,
                    ", level {0}, {1}, ran {2:F0} s, not seen for {3:F0} s of {4:F0}, {5} cars (nearest {6:F0} m), {7} officers on foot (nearest {8:F0} m){9}{10}{11}{12}", c.level,
                    c.step == CaseStep.Chase ? c.searching ? "search" : "chase" : "stop", c.ran, now - c.seenAt, EscapeSeconds(c), c.units.Count, c.units.Count > 0 ? near : 0f, c.officers.Count,
                    c.officers.Count > 0 ? nearOfficer : 0f, c.dog != null ? ", dog" : string.Empty, c.helicopter != null ? ", helicopter" : string.Empty, ahead,
                    c.disguised ? ", looks different now" : string.Empty);
            }
            return text.ToString();
        }

        private string StartOne(string by, List<string> args)
        {
            LifePerson who = args.Count == 2 || args.Count == 3 ? life.FindPerson(args[0]) : null;
            int seconds = 0;
            LifePlayer p = who != null ? life.Player(life.ClientOf(who.id)) : null;
            Vector3? at = p != null ? life.Where(p.client) : null;
            if (!at.HasValue || System.Array.IndexOf(Starts, args[1]) < 0 || args.Count == 3 && (!int.TryParse(args[2], out seconds) || seconds < 0 || seconds > 600))
            {
                return "Use: townchase <player in the world> <" + string.Join(", ", Starts) + "> [seconds they are running already].";
            }
            if (Exempt(p) || cases.ContainsKey(p.client))
            {
                return who.username + " cannot be chased now.";
            }
            double now = Clock();
            TownCase c = Begin(p, args[1], life.OffenceCents(args[1]), true, PoliceForce.Level(args[1]), now);
            c.lastPlace = at.Value;
            c.seenAt = now;
            c.ran = seconds;
            // In a chase that lasts this long there has been a road block; a spike strip is next.
            c.blocks = PoliceForce.Spikes(c.level, seconds) ? 1 : 0;
            Hunt(c, now);
            life.LogAdmin(by, "townchase " + who.username + " " + args[1]);
            return "The police are after " + who.username + ".";
        }
    }
}
