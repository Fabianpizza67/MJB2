using System.Collections.Generic;
using CityGame.Characters.Animation;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>One player and the police of the town: stop, talk and fine, or chase until they are caught or out of sight for long enough.</summary>
    public sealed partial class TownWorld
    {
        private const float RunSpeed = 6.1f;
        private const float GrabMetres = 1.9f;
        private const double GuessSeconds = 3d;

        /// <summary>From how far they keep an eye on somebody they are after: a car with its lamps on is seen from further.</summary>
        private const float SeesDriver = 140f;
        private const float SeesWalker = 95f;
        private const string Name = "Town police";

        private TownCase Begin(LifePlayer p, string offence, long cents, bool serious, int level, double now)
        {
            Vector3 at = life.Where(p.client) ?? Vector3.zero;
            TownCase c = new TownCase { client = p.client, owner = p.owner, since = now, stepSince = now, seenAt = now, lastPlace = at, stoppedAt = at, serious = serious, level = level, backupAt = now, blockAgain = now, carSeen = CarOf(p.client), clothesSeen = ClothesOf(p.client) };
            c.offences.Add(offence);
            c.cents.Add(cents);
            cases[p.client] = c;
            open.Add(c);
            life.Notify(c.owner, LifeView.Task);
            return c;
        }

        private void ForgetCases()
        {
            TownCase[] had = open.ToArray();
            open.Clear();
            cases.Clear();
            foreach (TownCase c in had)
            {
                life.Notify(c.owner, LifeView.Task);
            }
            casualties.Clear();
            blocks.Clear();
            rolledUp.Clear();
            strays.Clear();
            leaving.Clear();
            returning.Clear();
            later.Clear();
            visits.Clear();
        }

        /// <summary>For the tests and the admin list.</summary>
        public TownCase CaseOf(ulong client)
        {
            return cases.TryGetValue(client, out TownCase c) ? c : null;
        }

        private void Hunt(TownCase c, double now)
        {
            c.step = CaseStep.Chase;
            c.stepSince = now;
            c.caught = 0f;
            life.Notify(c.owner, LifeView.Task);
            for (int i = 0; i < c.officers.Count; i++)
            {
                c.officers[i].now.pose = TownPose.Free;
                c.officers[i].walk.route = c.officers[i].walk.route ?? new FootRoute();
            }
        }

        // ---------------------------------------------------------------- step by step

        private void Step(TownCase c, float dt, double now)
        {
            LifePlayer p = life.Player(c.client);
            Vector3? where = p != null ? life.Where(c.client) : null;
            if (!where.HasValue || Exempt(p))
            {
                // Gone home, in a cell already or taken over by a player officer. Whoever leaves the game in the middle of a chase is still searched for later.
                if ((p == null || c.serious && life.Collapsed(p.client)) && c.step == CaseStep.Chase)
                {
                    Search(c.owner, c.offences[0], c.level, now, c);
                }
                Close(c);
                return;
            }
            Vector3 at = where.Value;
            Vector3 velocity = Vector3.zero;
            bool drives = false;
            for (int i = 0; i < movers.Count; i++)
            {
                if (movers[i].driver == c.client)
                {
                    velocity = movers[i].velocity;
                    drives = true;
                    at = movers[i].at;
                }
            }
            if (!drives)
            {
                Vector3 step = (at - c.before) / Mathf.Max(0.001f, dt);
                step.y = 0f;
                // The first frame, and whoever is put somewhere else, does not count.
                c.pace = c.before == Vector3.zero || step.sqrMagnitude > 20f * 20f ? Vector3.zero : Vector3.Lerp(c.pace, step, 0.25f);
                velocity = c.pace;
            }
            c.before = at;
            float speed = velocity.magnitude;
            c.units.RemoveAll(IsGone);
            c.officers.RemoveAll(IsOut);
            Disguise(c, now);
            if (SeesAnyone(c, at, drives, now) || SeenByOthers(c, at) || SeenFromAbove(c, at))
            {
                Known(c, p, now);
                c.seenAt = now;
                c.lastWay = velocity;
                c.lastPlace = at + velocity * 0.4f;
            }
            else if (now - c.seenAt < GuessSeconds && Flat(at, c.lastPlace) < 80f * 80f)
            {
                // They guess for a moment where somebody went round a corner. Somebody who is suddenly far away (a hospital, a cell) is not followed.
                c.lastPlace = at;
            }
            c.stands = speed < 1f ? c.stands + dt : 0f;
            c.ran += c.step == CaseStep.Chase && speed > 1f ? dt : 0f;
            Dispatch(c, now);
            switch (c.step)
            {
                case CaseStep.Signal: Signal(c, p, at, speed, now); break;
                case CaseStep.Talk: Talk(c, p, at, now); break;
                default: Chase(c, p, at, speed, drives, dt, now); break;
            }
        }

        private static readonly System.Predicate<TownAgent> IsGone = a => a.gone;

        /// <summary>Knocked down: a medic takes care of them, the others go on.</summary>
        private static readonly System.Predicate<TownAgent> IsOut = a => a.gone || a.walk != null && a.walk.state == WalkState.Down;

        private bool SeesAnyone(TownCase c, Vector3 at, bool drives, double now)
        {
            float metres = SightOf(c, drives, now);
            for (int i = 0; i < c.units.Count + c.officers.Count; i++)
            {
                TownAgent a = i < c.units.Count ? c.units[i] : c.officers[i - c.units.Count];
                if (Flat(a.now.at, at) < metres * metres && LineOfSight(a.now.at, at))
                {
                    return true;
                }
            }
            return false;
        }

        private void Signal(TownCase c, LifePlayer p, Vector3 at, float speed, double now)
        {
            Effort(c, 0.55f, 9f);
            if (c.stands > 1.5f)
            {
                c.step = CaseStep.Talk;
                c.stepSince = now;
                c.stoppedAt = at;
                return;
            }
            if (now - c.since > Rules.stop_seconds && speed > 2f)
            {
                Runs(c, p, now);
            }
            else if (now - c.seenAt > Rules.escape_seconds)
            {
                Close(c);
            }
        }

        private void Runs(TownCase c, LifePlayer p, double now)
        {
            if (!c.offences.Contains("disobeying"))
            {
                c.offences.Add("disobeying");
                c.cents.Add(life.OffenceCents("disobeying"));
            }
            Hunt(c, now);
            life.Tell(p.client, "You are running from the police! Stop, or get out of their sight.");
            life.TownRadio("Somebody runs from the police, " + LifeWorld.PlaceName(c.lastPlace) + Describe(c.client) + ".");
        }

        private void Talk(TownCase c, LifePlayer p, Vector3 at, double now)
        {
            Effort(c, 0.5f, 8f);
            if (Flat(at, c.stoppedAt) > 14f * 14f)
            {
                Runs(c, p, now);
                return;
            }
            if (c.officers.Count == 0)
            {
                TownAgent car = Arrived(c, at, 16f);
                TownAgent made = car != null && car.chase != null && car.chase.crew > 0 ? StepOut(car, TownKind.Officer) : null;
                if (made != null)
                {
                    made.home = car;
                    car.chase.crew--;
                    c.officers.Add(made);
                }
                else if (now - c.stepSince > 60d)
                {
                    // Nobody can come: the letter does.
                    Fines(c, p);
                    Close(c);
                }
                return;
            }
            TownAgent o = c.officers[0];
            Vector3 beside = Beside(at, o.now.at);
            o.walk.goal = beside;
            o.walk.hurry = Flat(o.now.at, at) > 100f ? 3.4f : 1.9f;
            o.walk.faceYaw = Yaw(at - o.now.at);
            o.boards = false;
            bool near = Flat(o.now.at, at) < 3.2f * 3.2f;
            if (near && c.talksSince == 0d)
            {
                c.talksSince = now;
                o.Emote(Emotes.Point);
                life.Tell(p.client, "Officer: \"Good day. Do you know why I stopped you?\"");
            }
            if (c.talksSince > 0d && now - c.talksSince > 4.5d || now - c.stepSince > 70d)
            {
                if (c.serious && !Priority(c, at, now))
                {
                    Arrest(c, p);
                    return;
                }
                o.Emote(Emotes.Nod);
                Fines(c, p);
                Close(c);
            }
        }

        /// <summary>Where an officer stands to talk to somebody in a car or on foot.</summary>
        private Vector3 Beside(Vector3 at, Vector3 from)
        {
            for (int i = 0; i < movers.Count; i++)
            {
                if (Flat(movers[i].at, at) < 0.5f && movers[i].car != null)
                {
                    return at + Quaternion.Euler(0f, movers[i].yaw, 0f) * new Vector3(-movers[i].halfWidth - 0.65f, 0f, 0.3f);
                }
            }
            Vector3 way = from - at;
            way.y = 0f;
            return at + (way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward) * 1.5f;
        }

        private static TownAgent Arrived(TownCase c, Vector3 at, float metres)
        {
            for (int i = 0; i < c.units.Count; i++)
            {
                if (c.units[i].drive != null && c.units[i].now.speed < 1.2f && Flat(c.units[i].now.at, at) < metres * metres)
                {
                    return c.units[i];
                }
            }
            return null;
        }

        private static void Effort(TownCase c, float effort, float keep)
        {
            for (int i = 0; i < c.units.Count; i++)
            {
                if (c.units[i].chase != null)
                {
                    c.units[i].chase.effort = effort;
                    c.units[i].chase.keep = keep;
                }
            }
        }
    }
}
