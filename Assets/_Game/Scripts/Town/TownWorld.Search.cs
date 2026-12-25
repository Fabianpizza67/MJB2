using CityGame.Life;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// The police of the town lost sight of somebody. For a while they search: every car drives to places around where they last saw them, further away the
    /// longer it takes, and first of all the way they went. They only know what one of them saw, so whoever hides well or takes a clever turn gets away.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float SearchFrom = 35f;
        private const float SearchMost = 210f;
        private const float SearchMetresPerSecond = 3.5f;
        private const double SpotSeconds = 15d;

        /// <summary>How long nobody may see them before they have escaped.</summary>
        private double EscapeSeconds(TownCase c)
        {
            return (Rules.escape_seconds + Rules.hunt_seconds * PoliceForce.Patience(c.level)) * (c.disguised ? DisguiseHelps : 1f);
        }

        /// <summary>Another patrol that happens to see somebody who is searched for joins in.</summary>
        private bool SeenByOthers(TownCase c, Vector3 at)
        {
            if (!c.searching)
            {
                return false;
            }
            TownAgent by = Witness(at);
            float metres = by != null ? SightOf(c, Drives(c.client), Clock()) : 0f;
            if (by == null || Flat(by.now.at, at) > metres * metres)
            {
                return false;
            }
            if (by.look.kind == TownKind.PoliceCar && !by.busy && c.units.Count < Rules.chase_cars_most)
            {
                AddUnit(c, by);
            }
            return true;
        }

        /// <summary>Begins or ends the search, and sends every car on to its next place.</summary>
        private void SearchStep(TownCase c, LifePlayer p, double now)
        {
            bool searching = c.step == CaseStep.Chase && now - c.seenAt >= GuessSeconds;
            if (searching != c.searching)
            {
                c.searching = searching;
                life.Tell(p.client, searching ? "The police do not see you any more, but they search the area. Stay out of sight." : "The police see you again!");
                if (searching)
                {
                    life.TownRadio("Lost sight of somebody at " + LifeWorld.PlaceName(c.lastPlace) + Describe(c.client) + ". Search the area.");
                }
                life.Notify(c.owner, LifeView.Task);
            }
            for (int i = 0; i < c.units.Count; i++)
            {
                ChaseBrain b = c.units[i].chase;
                if (b == null)
                {
                    continue;
                }
                if (!searching)
                {
                    b.look = null;
                }
                else if (!b.look.HasValue || now > b.lookUntil || Flat(c.units[i].now.at, b.look.Value) < 14f * 14f)
                {
                    // First to where they were seen, from there on around it.
                    bool first = !b.look.HasValue && Flat(c.units[i].now.at, c.lastPlace) > SearchFrom * SearchFrom;
                    b.look = first ? c.lastPlace : SearchSpot(c, now, i);
                    b.lookUntil = now + (first ? SpotSeconds * 1.6d : SpotSeconds);
                    b.thinkIn = 0f;
                }
            }
        }

        /// <summary>A place on a street around the last one where they were seen: half of the time the way they went.</summary>
        private Vector3 SearchSpot(TownCase c, double now, int unit)
        {
            float far = Mathf.Min(SearchMost, SearchFrom + (float)(now - c.seenAt) * SearchMetresPerSecond);
            float angle = Rand(0f, 360f);
            if (c.lastWay.sqrMagnitude > 4f && (unit == 0 || Rand(0f, 1f) < 0.4f))
            {
                angle = Yaw(c.lastWay) + Rand(-40f, 40f);
            }
            Vector3 wish = c.lastPlace + Quaternion.Euler(0f, angle, 0f) * Vector3.forward * Rand(far * 0.4f, far);
            int lane = roads.Nearest(new Vector2(wish.x, wish.z), out float s, out _);
            Vector2 at = roads.lanes[lane].At(s);
            return new Vector3(at.x, c.lastPlace.y, at.y);
        }

        /// <summary>For the corner of the screen of a player.</summary>
        public string CaseText(ulong client)
        {
            TownCase c = CaseOf(client);
            if (c == null || c.step != CaseStep.Chase)
            {
                return c == null ? string.Empty : "The police want to talk to you: stop and wait.";
            }
            return c.searching ? "The police search for you. Stay out of sight; another car or other clothes help." : "The police are after you. Get out of their sight, or stop.";
        }
    }
}
