using System;
using CityGame.Medical;
using CityGame.Vehicles;

namespace CityGame.Life
{
    /// <summary>Who may drive too fast and through red: the police and the ambulance, at work, at the wheel of their own kind of car, with the siren on.</summary>
    public sealed partial class LifeWorld
    {
        /// <summary>Replaceable for the self-tests: somebody drives a car with its siren on now, and which kind of car that is.</summary>
        public Func<ulong, SirenCar> SirenOf = DrivesWithSiren;

        /// <summary>No fine, no stop and no chase for how this driver drives now. Hitting somebody is never part of it.</summary>
        public bool OnSirenRun(LifePlayer player)
        {
            if (player == null || player.cuffed)
            {
                return false;
            }
            switch (SirenOf(player.client))
            {
                case SirenCar.Police: return player.duty == Jobs.Police;
                case SirenCar.Ambulance: return MedicalWorld.IsStaffJob(player.duty);
                default: return false;
            }
        }

        private static SirenCar DrivesWithSiren(ulong client)
        {
            if (!VehicleService.Exists || VehicleService.Current.SeatOf(client, out VehicleEntry car) != 0 || car.net == null || (car.net.Lamps & VehicleLamps.AnySiren) == 0)
            {
                return SirenCar.None;
            }
            return car.net.Model.IsAmbulance ? SirenCar.Ambulance : car.net.Model.HasSiren ? SirenCar.Police : SirenCar.None;
        }
    }

    public enum SirenCar : byte
    {
        None = 0,
        Police = 1,
        Ambulance = 2
    }
}
