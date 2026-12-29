using System;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Homes;
using CityGame.World;
using CityGame.World.Interiors;
using CityGame.World.Island;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The first hour of a new player: arriving by ferry, and a short list of things to see that ticks itself.</summary>
    public sealed partial class LifeWorld
    {
        private const int AwayBit = 30;

        private sealed class FirstHour
        {
            public int steps;
            public bool arrived;
            public DateTime started;
        }

        private struct Step
        {
            public string text;
            public string how;
            public string place;
        }

        private static readonly Step[] Steps =
        {
            new Step { text = "Go to the town hall and look at your ID card", how = "At the ID desk you can collect it for free.", place = "hall" },
            new Step { text = "Find a bank machine or the bank", how = "Your money is safer there than in your pocket.", place = "bank" },
            new Step { text = "Buy something to eat", how = "Cafe De Linde and the supermarket sell food. The food bank helps when you have little money.", place = "cafe" },
            new Step { text = "Look at the job board", how = "It hangs in the town hall.", place = "hall" },
            new Step { text = "Find your apartment", how = "The key is in your pocket. The address is in the Home app.", place = "flats" }
        };

        private readonly Dictionary<long, FirstHour> firstHours = new Dictionary<long, FirstHour>();

        /// <summary>Somebody who just made a character. Replaceable for the self-tests.</summary>
        public Func<ulong, bool> IsNewcomer = DefaultNewcomer;
        public Func<ulong, bool> InOwnFlat = DefaultInOwnFlat;

        /// <summary>A new player has to see the ferry ride.</summary>
        public event Action<ulong> RideWanted;

        private static bool DefaultNewcomer(ulong clientId)
        {
            CharacterEntry entry = CharacterService.Current.Find(clientId);
            return entry != null && entry.record.finished && !entry.record.arrivalDone;
        }

        private static bool DefaultInOwnFlat(ulong clientId)
        {
            HomeService homes = HomeService.Current;
            int inside = homes.InsideOf(clientId);
            return inside != 0 && homes.OfOwner(homes.OwnerOf(clientId))?.number == inside;
        }

        private void LoadWelcome(LifeData data)
        {
            foreach (LifeRow r in data.Rows(LifeTables.FirstHour))
            {
                firstHours[r.Long(0)] = new FirstHour { steps = r.Int(1), arrived = r.Bool(2), started = r.Time(3) ?? DateTime.UtcNow };
            }
            AddMenu("welcome", null, WelcomePage, WelcomeAct);
        }

        private void WelcomeJoin(LifePlayer player)
        {
            if (!firstHours.TryGetValue(player.owner, out FirstHour hour))
            {
                if (!IsNewcomer(player.client))
                {
                    return;
                }
                hour = new FirstHour { started = Now() };
                firstHours[player.owner] = hour;
                SaveFirstHour(player.owner, hour);
            }
            if (!hour.arrived)
            {
                RideWanted?.Invoke(player.client);
            }
        }

        private void SaveFirstHour(long owner, FirstHour hour)
        {
            Store(new LifeChange().Write(LifeTables.FirstHour, owner, hour.steps, hour.arrived, hour.started));
        }

        /// <summary>The ride is over or skipped.</summary>
        public string Arrived(ulong clientId)
        {
            LifePlayer player = Player(clientId);
            if (player != null && firstHours.TryGetValue(player.owner, out FirstHour hour) && !hour.arrived)
            {
                hour.arrived = true;
                SaveFirstHour(player.owner, hour);
                Tell(clientId, "Welcome! The Welcome app on your phone has a few things to do first.");
                string bike = Bikes.GiveOld(player.owner, Where(clientId) ?? UnityEngine.Vector3.zero);
                if (bike != null)
                {
                    Tell(clientId, bike);
                }
                Notify(player.owner, LifeView.Task);
            }
            return null;
        }

        /// <summary>The first thing that is still to do, or -1. Nothing for somebody who put the list away.</summary>
        public int NextStep(long owner)
        {
            if (!firstHours.TryGetValue(owner, out FirstHour hour) || (hour.steps & 1 << AwayBit) != 0)
            {
                return -1;
            }
            for (int i = 0; i < Steps.Length; i++)
            {
                if ((hour.steps & 1 << i) == 0)
                {
                    return i;
                }
            }
            return -1;
        }

        public void Tick(LifePlayer player, int step)
        {
            if (!firstHours.TryGetValue(player.owner, out FirstHour hour) || (hour.steps & 1 << step) != 0)
            {
                return;
            }
            hour.steps |= 1 << step;
            SaveFirstHour(player.owner, hour);
            if ((hour.steps & 1 << AwayBit) == 0)
            {
                Tell(player.client, NextStep(player.owner) < 0 ? "Done: " + Steps[step].text + ". That was everything. Enjoy the city!" : "Done: " + Steps[step].text + ".");
            }
            Notify(player.owner, LifeView.Phone);
            Notify(player.owner, LifeView.Task);
        }

        partial void Bought(LifePlayer player, ItemDef item)
        {
            if (item.Eatable)
            {
                Tick(player, 2);
            }
        }

        private void WelcomeSecond()
        {
            for (int i = 0; i < list.Count; i++)
            {
                LifePlayer player = list[i];
                if (!firstHours.TryGetValue(player.owner, out FirstHour hour) || (hour.steps & 31) == 31)
                {
                    continue;
                }
                if ((hour.steps & 1) == 0 && CanReach(player.client, DeskKind.IdDesk))
                {
                    Tick(player, 0);
                }
                if ((hour.steps & 2) == 0 && (CanReach(player.client, DeskKind.Atm) || CanReach(player.client, DeskKind.BankCounter)))
                {
                    Tick(player, 1);
                }
                if ((hour.steps & 8) == 0 && CanReach(player.client, DeskKind.JobBoard))
                {
                    Tick(player, 3);
                }
                if ((hour.steps & 16) == 0 && InOwnFlat(player.client))
                {
                    Tick(player, 4);
                }
            }
        }

        private void WelcomeTask(LifePlayer player, TaskView view)
        {
            int step = NextStep(player.owner);
            if (step < 0 || view.marker || view.text.Length > 0)
            {
                return;
            }
            view.text = "First hour: " + Steps[step].text;
            IslandBuilding place = IslandData.Current.Find(Steps[step].place);
            if (place != null)
            {
                Mark(view, DoorOf(place), 0, string.Empty);
            }
        }

        private MenuPage WelcomePage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Welcome" };
            if (!firstHours.TryGetValue(player.owner, out FirstHour hour))
            {
                page.text = "You know your way around here. In the menu (Esc) you can watch the arrival by ferry again.";
                return page;
            }
            page.text = "Good to have you here! These things help you on your way. They tick themselves.";
            for (int i = 0; i < Steps.Length; i++)
            {
                page.Line(((hour.steps & 1 << i) != 0 ? "[x]  " : "[  ]  ") + Steps[i].text + ((hour.steps & 1 << i) != 0 ? string.Empty : "\n" + Steps[i].how));
            }
            bool away = (hour.steps & 1 << AwayBit) != 0;
            return NextStep(player.owner) >= 0 || away ? page.Button(away ? "Show the way again" : "Do not show the way", "away") : page;
        }

        private string WelcomeAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "away" && firstHours.TryGetValue(player.owner, out FirstHour hour))
            {
                hour.steps ^= 1 << AwayBit;
                SaveFirstHour(player.owner, hour);
                Notify(player.owner, LifeView.Task);
            }
            return null;
        }
    }
}
