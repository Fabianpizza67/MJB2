using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>Reported cars: patrols read the plates of parked ones as well, and a tracker brings a patrol close.</summary>
    public sealed partial class TownWorld
    {
        private const float PlateMetres = 28f;
        private double platesAt;

        public bool IsChased(ulong client)
        {
            return cases.ContainsKey(client);
        }

        /// <summary>A few times a minute: a reported car that stands empty in front of a patrol is found.</summary>
        private void WatchParked(double now)
        {
            if (now < platesAt || !VehicleService.Exists)
            {
                return;
            }
            platesAt = now + 2d;
            VehicleEntry found = null;
            foreach (VehicleEntry car in VehicleService.Current.Entries)
            {
                if (car.net == null || !life.IsStolen(car.saved.id) || car.net.Seats.Count > 0)
                {
                    continue;
                }
                TownAgent by = Witness(car.net.transform.position);
                if (by != null && Flat(by.now.at, car.net.transform.position) < PlateMetres * PlateMetres)
                {
                    found = car;
                    break;
                }
            }
            if (found != null)
            {
                life.TownRadio("Stolen car found: " + found.saved.plate + ", " + LifeWorld.PlaceName(found.net.transform.position) + ".");
                life.Cars.Theft.Found(found);
            }
        }

        /// <summary>The tracker of a stolen car gave this place: a patrol has a look there. Finding the thief is up to them.</summary>
        public void LookFor(Vector3 at, long thief)
        {
            LifePlayer player = life.Player(life.ClientOf(thief));
            if (ready && (player == null || !cases.ContainsKey(player.client)))
            {
                CallPolice(new TownIncident { kind = "car_theft", at = at, time = Clock(), actor = thief, client = ulong.MaxValue, reported = true });
            }
        }
    }
}
