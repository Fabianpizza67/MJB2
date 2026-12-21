using CityGame.Phones.UI;
using CityGame.Radio;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// Keeps this computer's centre screen the same as the car's shared state (<see cref="CarScreenShare"/>): what somebody else does with the
    /// screen happens here too, and what the player in front does here goes to the server and from there to everybody. It only looks at the
    /// parts that are shared; a link the player typed in stays personal and is never sent.
    /// </summary>
    public sealed class CarScreenSync
    {
        private const float SendGap = 0.15f;

        private VehicleNet car;
        private CarScreenShare seen;
        private CarScreenShare localBase;
        private bool hasBase;
        private float nextSend;

        /// <summary>A new car (or none): everybody in the car after the first takes over what the car shows.</summary>
        public void Begin(VehicleNet now, CarScreen screen)
        {
            car = now;
            hasBase = false;
            seen = default;
            if (now == null)
            {
                return;
            }
            seen = now.ScreenShare;
            // The first one in has nothing to take over: what they have is what the car shows from now on.
            if (now.Seats.Count > 1 || !seen.Equals(default(CarScreenShare)))
            {
                Apply(seen, screen);
            }
            localBase = Capture(screen, out _);
            hasBase = true;
        }

        /// <summary>Every frame while in a car.</summary>
        public void Tick(CarScreen screen, bool canUse)
        {
            if (car == null || !car.IsSpawned || !hasBase)
            {
                return;
            }
            CarScreenShare shared = car.ScreenShare;
            if (!shared.Equals(seen))
            {
                seen = shared;
                Apply(shared, screen);
                localBase = Capture(screen, out _);
                return;
            }
            if (!canUse || Time.unscaledTime < nextSend)
            {
                return;
            }
            CarScreenShare mine = Capture(screen, out int station);
            if (mine.Equals(localBase))
            {
                return;
            }
            nextSend = Time.unscaledTime + SendGap;
            localBase = mine;
            car.RequestScreen(mine.Page, station, mine.volume, mine.hasGoal, new Vector2(mine.goalX, mine.goalZ), mine.GoalName);
        }

        /// <summary>The shared parts of what this screen shows now. <paramref name="station"/> is -2 when a personal link plays.</summary>
        private static CarScreenShare Capture(CarScreen screen, out int station)
        {
            CarScreenShare s = default;
            s.pagePlusOne = (byte)((screen.Open.HasValue ? (int)screen.Open.Value : -1) + 1);
            bool playing = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            int index = playing ? RadioStations.IndexOf(PhoneRadio.Link) : -1;
            station = playing && index < 0 ? -2 : index;
            s.stationPlusOne = (short)(index + 1);
            s.volume = (byte)(Mathf.RoundToInt(PhoneRadio.Volume * 20f) * 5);
            RouteNavigator navigator = screen.Navigator;
            s.hasGoal = navigator.Active;
            s.goalX = navigator.Active ? navigator.Goal.x : 0f;
            s.goalZ = navigator.Active ? navigator.Goal.y : 0f;
            s.goalName = new Unity.Collections.FixedString64Bytes(navigator.Active ? navigator.GoalName : string.Empty);
            return s;
        }

        private void Apply(in CarScreenShare shared, CarScreen screen)
        {
            int page = shared.Page;
            if ((screen.Open.HasValue ? (int)screen.Open.Value : -1) != page)
            {
                if (page < 0)
                {
                    screen.Home();
                }
                else
                {
                    screen.Show((CarTile)page);
                }
            }
            bool playing = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            int now = playing ? RadioStations.IndexOf(PhoneRadio.Link) : -1;
            if (shared.Station != now)
            {
                if (shared.Station >= 0 && shared.Station < RadioStations.All.Count)
                {
                    PhoneRadio.Play(RadioStations.All[shared.Station].link);
                }
                else if (shared.Station < 0 && playing)
                {
                    PhoneRadio.Stop();
                }
            }
            PhoneRadio.Volume = shared.volume / 100f;
            RouteNavigator navigator = screen.Navigator;
            Vector2 goal = new Vector2(shared.goalX, shared.goalZ);
            if (shared.hasGoal && (!navigator.Active || navigator.Goal != goal))
            {
                if (car != null && CarNavigationPage.OnCityMap(car.Shown.position))
                {
                    Vector3 at = car.Shown.position;
                    navigator.Start(new Vector2(at.x, at.z), goal, shared.GoalName);
                }
            }
            else if (!shared.hasGoal && navigator.Active)
            {
                navigator.Stop();
            }
        }
    }
}
