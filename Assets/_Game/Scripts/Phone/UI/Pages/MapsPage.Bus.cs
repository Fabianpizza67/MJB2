using CityGame.Transit;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>The bus line on the map, the next departures of a stop, and going somewhere by bus.</summary>
    public sealed partial class MapsPage
    {
        private static readonly Color LineColour = new Color(0.16f, 0.56f, 0.6f, 0.85f);
        private static readonly Color BusColour = new Color(1f, 0.72f, 0.16f);

        private int chosenStop = -1;
        private float nextTimes;
        private string times = string.Empty;
        private string busText = string.Empty;

        private void ChooseBus(Vector2 at)
        {
            chosenStop = -1;
            for (int i = 0; chosen != null && i < BusLine.City.stops.Length; i++)
            {
                Vector3 p = BusLine.City.stops[i].shelter;
                chosenStop = chosen.kind == MapPlace.Kind.Place && (new Vector2(p.x, p.z) - chosen.at).sqrMagnitude < 1f ? i : chosenStop;
            }
            nextTimes = 0f;
            BusTrip trip = chosen != null ? BusTrip.Plan(at, chosen.at, BusTrip.Every) : null;
            busText = trip == null ? string.Empty : "Bus  about " + Mathf.Max(1, Mathf.RoundToInt(trip.seconds / 60f)) + " min, from " + BusLine.City.stops[trip.board].name;
        }

        private void DrawBusLine()
        {
            map.Ring(BusTrip.Corners, LineColour, 3f);
            for (int i = 0; i < BusNet.All.Count; i++)
            {
                BusNet bus = BusNet.All[i];
                if (bus != null && bus.IsSpawned)
                {
                    map.Bus(new Vector2(bus.Shown.x, bus.Shown.z), BusColour);
                }
            }
        }

        /// <summary>The line under the name of what was chosen: for a stop when the next buses leave.</summary>
        private string Under()
        {
            if (chosenStop < 0)
            {
                return chosen.under;
            }
            if (Time.unscaledTime >= nextTimes)
            {
                nextTimes = Time.unscaledTime + 5f;
                times = BusTrip.NextText(chosenStop);
            }
            return times;
        }

        private bool GoByBus()
        {
            Me(out Vector2 at, out _);
            if (!PhoneNavigation.StartBus(at, chosen.at, chosen.name))
            {
                Phone.Toast("It is close enough to walk.");
                return false;
            }
            chosen = null;
            map.Recentre();
            return true;
        }

        private void SwitchToBus()
        {
            Me(out Vector2 at, out _);
            if (PhoneNavigation.Bus == PhoneNavigation.BusPart.None && !PhoneNavigation.StartBus(at, PhoneNavigation.Goal, PhoneNavigation.GoalName))
            {
                Phone.Toast("It is close enough to walk.");
            }
        }
    }
}
