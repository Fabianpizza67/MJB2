using CityGame.Phones.UI;
using CityGame.Radio;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// Keeps this computer's centre screen the same as the car's shared state (<see cref="CarScreenShare"/>): what somebody else does with the
    /// screen happens here too, and what the player in front does here goes to the server and from there to everybody. Every part (app, radio, volume,
    /// goal) is looked at by itself, so a change of one never undoes another. A link the player typed in stays personal and is never sent.
    /// The route is the driver's: see <see cref="CarRouteShare"/>. It also goes along to the next car, until it is stopped or has arrived.
    /// </summary>
    public sealed class CarScreenSync
    {
        private const float SendGap = 0.15f;
        private const float PageHold = 1.2f;

        private readonly CarRouteShare goals = new CarRouteShare();
        private VehicleNet car;
        private CarScreen screen;
        private CarScreenShare seen;
        private CarScreenShare localBase;
        private bool hasBase;
        private bool pageUnsent;
        private bool goalUnsent;
        private float pageHeldUntil;
        private float nextSend;

        /// <summary>The route this player drives, also between two cars.</summary>
        private CarGoal own;

        private static int LocalSeat(VehicleNet car)
        {
            return car != null && car.IsSpawned ? car.Seats.SeatOf(car.NetworkManager.LocalClientId) : -1;
        }

        /// <summary>The route of this car is this player's: the driver, or the front passenger as long as nobody drives.</summary>
        public static bool InCharge(VehicleNet car)
        {
            int seat = LocalSeat(car);
            return seat == 0 || seat == 1 && car.Driver == VehicleSeats.Empty;
        }

        private static CarGoal GoalOf(RouteNavigator navigator)
        {
            return navigator.Active ? new CarGoal(navigator.Goal, navigator.GoalName) : default;
        }

        private static CarGoal GoalOf(in CarScreenShare s)
        {
            return s.hasGoal ? new CarGoal(new Vector2(s.goalX, s.goalZ), s.GoalName) : default;
        }

        /// <summary>A new car (or none): everybody in the car after the first takes over what the car shows.</summary>
        public void Begin(VehicleNet now, CarScreen on)
        {
            car = now;
            screen = on;
            hasBase = false;
            seen = default;
            pageUnsent = goalUnsent = false;
            pageHeldUntil = 0f;
            goals.Reset();
            // The own route is kept (see own) and goes on below; one of a car where somebody else drove is not for the next car.
            on.Navigator.Stop();
            if (now == null)
            {
                return;
            }
            seen = now.ScreenShare;
            // The first one in has nothing to take over: what they have is what the car shows from now on.
            if (now.Seats.Count > 1 || !seen.Equals(default(CarScreenShare)))
            {
                ShowPage(seen.Page);
                TakeStation(seen);
                PhoneRadio.Volume = seen.volume / 100f;
            }
            if (on.HasNavigation && own.has && LocalSeat(now) == 0)
            {
                Follow(own);
                goals.Chose(GoalOf(seen), Time.unscaledTimeAsDouble);
            }
            localBase = Capture(out _);
            hasBase = true;
        }

        /// <summary>The player here starts a route or stops it.</summary>
        public void Choose(in CarGoal goal)
        {
            if (car == null || screen == null || !screen.HasNavigation)
            {
                return;
            }
            goals.Chose(GoalOf(screen.Navigator), Time.unscaledTimeAsDouble);
            if (goal.has)
            {
                Follow(goal);
            }
            else
            {
                screen.Navigator.Stop();
            }
            if (LocalSeat(car) == 0)
            {
                own = GoalOf(screen.Navigator);
            }
        }

        private void Follow(in CarGoal goal)
        {
            Vector3 at = car.Shown.position;
            screen.Navigator.Start(new Vector2(at.x, at.z), goal.at, goal.name);
        }

        /// <summary>Every frame while in a car. <paramref name="canUse"/>: in front, and the screen has power.</summary>
        public void Tick(bool canUse)
        {
            if (car == null || !car.IsSpawned || !hasBase)
            {
                return;
            }
            CarScreenShare shared = car.ScreenShare;
            float now = Time.unscaledTime;
            if (screen.HasNavigation)
            {
                TickGoal(shared);
            }
            CarScreenShare mine = Capture(out int station);
            if (mine.pagePlusOne != localBase.pagePlusOne)
            {
                localBase.pagePlusOne = mine.pagePlusOne;
                pageUnsent = canUse;
                pageHeldUntil = now + PageHold;
            }
            if (!shared.Equals(seen))
            {
                if (shared.stationPlusOne != seen.stationPlusOne)
                {
                    TakeStation(shared);
                }
                if (shared.volume != seen.volume)
                {
                    PhoneRadio.Volume = shared.volume / 100f;
                }
                seen = shared;
                mine = Capture(out station);
                localBase.stationPlusOne = mine.stationPlusOne;
                localBase.volume = mine.volume;
            }
            if (shared.pagePlusOne != mine.pagePlusOne && !pageUnsent && now >= pageHeldUntil)
            {
                // Somebody else opened another app. For a moment after a tap here it can also be an echo of an older tap.
                ShowPage(shared.Page);
                mine = Capture(out station);
                localBase.pagePlusOne = mine.pagePlusOne;
            }
            bool sound = canUse && (mine.stationPlusOne != localBase.stationPlusOne || mine.volume != localBase.volume);
            if (!(pageUnsent && canUse || sound || goalUnsent) || now < nextSend)
            {
                return;
            }
            nextSend = now + SendGap;
            goalUnsent = false;
            // A message is always about the whole screen. Unless the goal is what was chosen here, it says what the car already has.
            CarGoal goal = goals.Pending ? GoalOf(screen.Navigator) : GoalOf(shared);
            if (!canUse)
            {
                // Only the goal: the screen is dark, so the rest stays as it is.
                car.RequestScreen(shared.Page, -2, shared.volume, goal.has, goal.at, goal.name);
                return;
            }
            localBase = mine;
            pageUnsent = false;
            car.RequestScreen(mine.Page, station, mine.volume, goal.has, goal.at, goal.name);
        }

        private void TickGoal(in CarScreenShare shared)
        {
            CarGoal here = GoalOf(screen.Navigator);
            CarGoal there = GoalOf(shared);
            bool inCharge = InCharge(car);
            switch (goals.Step(inCharge, here, there, Time.unscaledTimeAsDouble))
            {
                case CarGoalStep.Send:
                    goalUnsent = LocalSeat(car) == 0 || LocalSeat(car) == 1;
                    break;
                case CarGoalStep.Take:
                    Follow(there);
                    break;
                case CarGoalStep.Drop:
                    screen.Navigator.Stop();
                    break;
            }
            if (LocalSeat(car) == 0)
            {
                own = GoalOf(screen.Navigator);
            }
        }

        /// <summary>The shared parts of what this screen shows now, without the goal. <paramref name="station"/> is -2 when a personal link plays.</summary>
        private CarScreenShare Capture(out int station)
        {
            CarScreenShare s = default;
            s.pagePlusOne = (byte)((screen.Open.HasValue ? (int)screen.Open.Value : -1) + 1);
            bool playing = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            int index = playing ? RadioStations.IndexOf(PhoneRadio.Link) : -1;
            station = playing && index < 0 ? -2 : index;
            s.stationPlusOne = (short)(index + 1);
            s.volume = (byte)(Mathf.RoundToInt(PhoneRadio.Volume * 20f) * 5);
            return s;
        }

        private void ShowPage(int page)
        {
            if ((screen.Open.HasValue ? (int)screen.Open.Value : -1) == page)
            {
                return;
            }
            if (page < 0)
            {
                screen.Home();
            }
            else
            {
                screen.Show((CarTile)page);
            }
        }

        private static void TakeStation(in CarScreenShare shared)
        {
            bool playing = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            int now = playing ? RadioStations.IndexOf(PhoneRadio.Link) : -1;
            if (shared.Station == now)
            {
                return;
            }
            if (shared.Station >= 0 && shared.Station < RadioStations.All.Count)
            {
                PhoneRadio.Play(RadioStations.All[shared.Station].link);
            }
            else if (shared.Station < 0 && playing)
            {
                PhoneRadio.Stop();
            }
        }
    }
}
