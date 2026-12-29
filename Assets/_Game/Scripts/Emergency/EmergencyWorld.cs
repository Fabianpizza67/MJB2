using System;
using System.Collections.Generic;
using CityGame.Life;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Emergency
{
    /// <summary>Somebody called 112 or 911.</summary>
    public sealed class EmergencyCall
    {
        public long id;
        public long caller;
        public Vector3 at;
        public DateTime since;

        /// <summary>Who has to come. Nothing yet while a dispatcher still asks what is going on.</summary>
        public bool police;
        public bool ambulance;

        /// <summary>The dispatcher who took it, 0 for none.</summary>
        public long dispatcher;
        public readonly HashSet<long> going = new HashSet<long>();
        public readonly HashSet<long> arrived = new HashSet<long>();
    }

    /// <summary>
    /// 112 and 911. An officer or a doctor at work can take the calls: then the caller talks to them, and they send somebody. Without one, the caller chooses
    /// police or ambulance. Whoever has to come sees the place on their map; when no player is at work, the town sends a car.
    /// </summary>
    public sealed class EmergencyWorld
    {
        private const float ThereMetres = 18f;
        private const double HelpYourselfSeconds = 25d;

        private readonly LifeWorld life;
        private readonly List<EmergencyCall> calls = new List<EmergencyCall>();
        private readonly HashSet<long> dispatchers = new HashSet<long>();
        private readonly Dictionary<long, DateTime> lastAsked = new Dictionary<long, DateTime>();
        private long nextCall = 1;

        /// <summary>Sends a car of the town: police (true) or an ambulance. Replaceable for the self-tests.</summary>
        public Func<bool, Vector3, bool> SendTown;

        public EmergencyWorld(LifeWorld life)
        {
            this.life = life;
            SendTown = (police, at) => life.Town != null && life.Town.SendUnit(police, at);
            life.AddMenu("emergency", null, EmergencyPage, EmergencyAct);
        }

        private EmergencyRules Rules => life.config.emergency;

        public IReadOnlyList<EmergencyCall> Calls => calls;

        // ---------------------------------------------------------------- who is at work

        private static bool IsPolice(LifePlayer p) => p.duty == Jobs.Police && !p.cuffed;

        private bool IsDoctor(LifePlayer p) => life.Medical.AtWork(p);

        private bool Helps(LifePlayer p) => IsPolice(p) || IsDoctor(p);

        private bool Takes(LifePlayer p) => dispatchers.Contains(p.owner) && Helps(p);

        private LifePlayer Dispatcher(long notThis)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].owner != notThis && Takes(life.Players[i]))
                {
                    return life.Players[i];
                }
            }
            return null;
        }

        private int AtWork(bool police)
        {
            int n = 0;
            for (int i = 0; i < life.Players.Count; i++)
            {
                n += police ? IsPolice(life.Players[i]) ? 1 : 0 : IsDoctor(life.Players[i]) ? 1 : 0;
            }
            return n;
        }

        private EmergencyCall Of(long caller) => calls.Find(c => c.caller == caller);

        private static bool Concerns(EmergencyCall c, bool police, bool doctor) => c.police && police || c.ambulance && doctor;

        // ---------------------------------------------------------------- calling

        /// <summary>
        /// Somebody dials 112 or 911. Gives the client of the dispatcher who answers, or no one: then the caller chooses on the page. The dispatcher sees at
        /// once where the caller is.
        /// </summary>
        public ulong? Dial(ulong client)
        {
            LifePlayer player = life.Player(client);
            Vector3? at = player != null ? life.Where(client) : null;
            LifePlayer by = at.HasValue ? Dispatcher(player.owner) : null;
            if (by == null)
            {
                return null;
            }
            EmergencyCall c = Of(player.owner);
            if (c == null)
            {
                c = new EmergencyCall { id = nextCall++, caller = player.owner, since = life.Now() };
                calls.Add(c);
            }
            c.at = at.Value;
            c.dispatcher = by.owner;
            life.Tell(by.client, "112: " + life.NameOf(player.owner) + " calls from " + LifeWorld.PlaceName(c.at) + ". Open the 112 app to send somebody.");
            life.Notify(by.owner, LifeView.Phone);
            life.Notify(by.owner, LifeView.Task);
            return by.client;
        }

        /// <summary>The caller chooses, when no dispatcher helps them.</summary>
        public string Ask(LifePlayer player, bool police)
        {
            Vector3? at = life.Where(player.client);
            EmergencyCall c = Of(player.owner);
            string no = !at.HasValue || player.cuffed ? "Not now." : c != null && (police ? c.police : c.ambulance) ? "They are on their way already."
                : lastAsked.TryGetValue(player.owner, out DateTime last) && life.Now() < last.AddSeconds(Rules.again_seconds) ? "You just called. Help is on its way; wait a moment." : c != null && c.dispatcher != 0 && !Alone(c) ? "Tell the dispatcher what is going on." : null;
            if (no != null)
            {
                return no;
            }
            if (c == null)
            {
                c = new EmergencyCall { id = nextCall++, caller = player.owner, since = life.Now() };
                calls.Add(c);
            }
            c.at = at.Value;
            lastAsked[player.owner] = life.Now();
            return Send(c, police) + " Stay where you are if you can.";
        }

        /// <summary>The dispatcher is away, or did nothing for a while: nobody has to wait for that.</summary>
        private bool Alone(EmergencyCall c)
        {
            LifePlayer by = Dispatcher(c.caller);
            return by == null || !c.police && !c.ambulance && life.Now() > c.since.AddSeconds(HelpYourselfSeconds);
        }

        /// <summary>Police or an ambulance goes to a call: players who are at work, or a car of the town.</summary>
        private string Send(EmergencyCall c, bool police)
        {
            c.police |= police;
            c.ambulance |= !police;
            string place = LifeWorld.PlaceName(c.at);
            int told = 0;
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if (p.owner != c.caller && (police ? IsPolice(p) : IsDoctor(p)))
                {
                    told++;
                    life.Tell(p.client, "112: " + (police ? "police" : "a doctor") + " needed at " + place + ", " + life.NameOf(c.caller) + " called. It is on your map.");
                    life.Notify(p.owner, LifeView.Task);
                    life.Notify(p.owner, LifeView.Phone);
                }
            }
            LifeWorld.Log("112: " + life.Person(c.caller).username + " asked for " + (police ? "police" : "an ambulance") + " at " + place + ", " + told + " player(s) told.");
            if (told > 0)
            {
                return police ? "The police know where you are." : "The doctors know where you are.";
            }
            return SendTown(police, c.at) ? (police ? "A police car is on its way." : "An ambulance is on its way.") : "Everybody is busy now. Help comes as soon as it can.";
        }

        // ---------------------------------------------------------------- the page

        private MenuPage EmergencyPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "112" };
            EmergencyCall mine = Of(player.owner);
            page.text = mine == null ? "Police or ambulance? Whoever comes sees where you are. Calling for nothing can cost you a fine."
                : mine.police || mine.ambulance ? "Called at " + LifeWorld.PlaceName(mine.at) + ": " + (mine.police && mine.ambulance ? "police and ambulance" : mine.police ? "police" : "ambulance") + "."
                : "The dispatcher " + life.NameOf(mine.dispatcher) + " talks to you. Say what is going on.";
            if (mine == null && Dispatcher(player.owner) != null)
            {
                page.Line("A dispatcher is at work: call 112 or 911 with the Phone app to talk to them.");
            }
            bool alone = mine == null ? Dispatcher(player.owner) == null : mine.dispatcher == 0 || Alone(mine);
            if (alone && (mine == null || !mine.police))
            {
                page.Button("Police", "ask police", true);
            }
            if (alone && (mine == null || !mine.ambulance))
            {
                page.Button("Ambulance", "ask ambulance", true);
            }
            if (mine != null)
            {
                page.Button("It is solved, nobody has to come", "solved", true);
            }
            if (Helps(player))
            {
                HelperRows(page, player);
            }
            return page;
        }

        private void HelperRows(MenuPage page, LifePlayer player)
        {
            bool takes = Takes(player);
            page.Line("Police at work: " + AtWork(true) + ". Doctors at work: " + AtWork(false) + ".");
            page.Button(takes ? "You take the 112 calls. Stop" : "Take the 112 calls (dispatcher)", "duty");
            int shown = 0;
            foreach (EmergencyCall c in calls)
            {
                if (!takes && !Concerns(c, IsPolice(player), IsDoctor(player)))
                {
                    continue;
                }
                shown++;
                Vector3? here = life.Where(player.client);
                page.Line(life.NameOf(c.caller) + " at " + LifeWorld.PlaceName(c.at) + ", " + Math.Max(0, (int)(life.Now() - c.since).TotalMinutes) + " min ago" + (here.HasValue ? ", " + Mathf.RoundToInt((here.Value - c.at).magnitude) + " m away" : string.Empty)
                    + (c.police ? ", police" : string.Empty) + (c.ambulance ? ", ambulance" : string.Empty) + (c.going.Count > 0 ? ", " + c.going.Count + " on their way" : string.Empty));
                if (takes && !c.police)
                {
                    page.Button("Send the police there", "send police " + c.id);
                }
                if (takes && !c.ambulance)
                {
                    page.Button("Send an ambulance there", "send ambulance " + c.id);
                }
                page.Button(c.going.Contains(player.owner) ? "I do not go there" : "I go there", "go " + c.id);
                page.Button("Close this call", "close " + c.id, true);
            }
            if (shown == 0)
            {
                page.Line("No open calls.");
            }
        }

        private string EmergencyAct(LifePlayer player, string arg, string act, string typed)
        {
            string[] parts = act.Split(' ');
            if (parts[0] == "ask" && parts.Length == 2)
            {
                return Ask(player, parts[1] == "police");
            }
            if (act == "solved")
            {
                EmergencyCall mine = Of(player.owner);
                return mine != null ? Close(mine, life.NameOf(player.owner) + " says it is solved") : null;
            }
            if (!Helps(player))
            {
                return null;
            }
            if (act == "duty")
            {
                bool on = !Takes(player);
                if (on)
                {
                    dispatchers.Add(player.owner);
                }
                else
                {
                    dispatchers.Remove(player.owner);
                }
                return on ? "112 and 911 ring on your phone now." : "You do not take the 112 calls now.";
            }
            EmergencyCall c = long.TryParse(parts[parts.Length - 1], out long id) ? calls.Find(x => x.id == id) : null;
            if (c == null || !Takes(player) && !Concerns(c, IsPolice(player), IsDoctor(player)))
            {
                return "That call is closed.";
            }
            switch (parts[0])
            {
                case "send" when parts.Length == 3 && Takes(player):
                    bool police = parts[1] == "police";
                    if (police ? c.police : c.ambulance)
                    {
                        return "They were sent already.";
                    }
                    string sent = Send(c, police);
                    life.TellOwner(c.caller, sent);
                    return sent;
                case "go":
                    if (!c.going.Remove(player.owner))
                    {
                        c.going.Add(player.owner);
                        c.arrived.Remove(player.owner);
                        life.TellOwner(c.caller, life.NameOf(player.owner) + " comes to you.");
                    }
                    Remind(c);
                    return null;
                case "close": return Close(c, "closed by " + life.NameOf(player.owner));
                default: return null;
            }
        }

        private string Close(EmergencyCall c, string why)
        {
            calls.Remove(c);
            foreach (LifePlayer p in life.Players)
            {
                if (c.going.Contains(p.owner))
                {
                    life.Tell(p.client, "112: the call at " + LifeWorld.PlaceName(c.at) + " is over: " + why + ".");
                }
            }
            Remind(c);
            return "The call is closed.";
        }

        private void Remind(EmergencyCall c)
        {
            foreach (LifePlayer p in life.Players)
            {
                if (Helps(p) || p.owner == c.caller)
                {
                    life.Notify(p.owner, LifeView.Task);
                }
            }
        }

        // ---------------------------------------------------------------- every second

        public void Second()
        {
            for (int i = calls.Count - 1; i >= 0; i--)
            {
                EmergencyCall c = calls[i];
                if (life.Now() >= c.since.AddMinutes(Rules.open_minutes))
                {
                    calls.RemoveAt(i);
                    Remind(c);
                    continue;
                }
                foreach (LifePlayer p in life.Players)
                {
                    Vector3? at = Concerns(c, IsPolice(p), IsDoctor(p)) && p.owner != c.caller && !c.arrived.Contains(p.owner) ? life.Where(p.client) : null;
                    if (at.HasValue && (at.Value - c.at).sqrMagnitude < ThereMetres * ThereMetres)
                    {
                        c.arrived.Add(p.owner);
                        life.Notify(p.owner, LifeView.Task);
                    }
                }
            }
        }

        public void Leave(LifePlayer player)
        {
            dispatchers.Remove(player.owner);
            foreach (EmergencyCall c in calls)
            {
                c.going.Remove(player.owner);
            }
        }

        /// <summary>The nearest call that somebody at work has to go to, on their map. Whoever said that they go keeps theirs.</summary>
        public void FillTask(LifePlayer player, TaskView view)
        {
            if (calls.Count == 0 || !Helps(player))
            {
                return;
            }
            Vector3? here = life.Where(player.client);
            EmergencyCall best = null;
            float nearest = float.MaxValue;
            for (int i = 0; here.HasValue && i < calls.Count; i++)
            {
                EmergencyCall c = calls[i];
                bool mine = c.going.Contains(player.owner);
                if (c.caller == player.owner || c.arrived.Contains(player.owner) || !mine && (!Concerns(c, IsPolice(player), IsDoctor(player)) || c.going.Count > 0))
                {
                    continue;
                }
                float far = (here.Value - c.at).sqrMagnitude * (mine ? 0.0001f : 1f);
                if (far < nearest)
                {
                    nearest = far;
                    best = c;
                }
            }
            if (best == null)
            {
                return;
            }
            view.text += (view.text.Length > 0 ? "\n" : string.Empty) + "112: " + life.NameOf(best.caller) + " at " + LifeWorld.PlaceName(best.at) + ".";
            view.marker = true;
            view.spot = 0;
            view.prompt = string.Empty;
            view.x = best.at.x;
            view.y = best.at.y;
            view.z = best.at.z;
        }
    }
}
