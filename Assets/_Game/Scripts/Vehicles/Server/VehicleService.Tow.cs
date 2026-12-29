using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Hanging a car behind another one, and taking it off. Who may do that is decided by the garage.</summary>
    public sealed partial class VehicleService
    {
        /// <summary>Null when it hangs on the bar now, else why not.</summary>
        public string HangOn(VehicleEntry car, VehicleEntry truck)
        {
            if (car?.net == null || truck?.net == null || car == truck)
            {
                return "Not now.";
            }
            if (car.net.Model.IsBig || truck.net.Model.IsBig)
            {
                return car.net.Model.IsBig ? "That is far too heavy for a tow bar." : "A truck like this only pulls trailers.";
            }
            if (car.net.IsTowed || truck.net.IsTowed)
            {
                return car.net.IsTowed ? "It hangs on a truck already." : "That one is towed itself.";
            }
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                if (VehicleNet.All[i].IsTowed && VehicleNet.All[i].TowedBy == truck.net.NetworkObjectId)
                {
                    return "Your truck pulls a car already.";
                }
            }
            if (car.net.Seats.Count > 0)
            {
                return "Somebody sits in the car.";
            }
            if (SafeSpots.InWater(PlaceOf(car)))
            {
                return "It lies in the water. The tow service brings it out first.";
            }
            if (truck.net.Authority.State.SpeedKmh > 1f)
            {
                return "Stop the truck first.";
            }
            car.net.ServerTow(truck.net);
            Log(car.saved.plate + " hangs behind " + truck.saved.plate + ".");
            return null;
        }

        public void TakeOff(VehicleEntry car)
        {
            if (car?.net != null && car.net.IsTowed)
            {
                car.net.ServerUntow();
                Save(car);
                Log(car.saved.plate + " is off the tow bar.");
            }
        }
    }
}
