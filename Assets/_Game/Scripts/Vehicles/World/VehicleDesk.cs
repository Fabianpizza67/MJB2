using CityGame.Core;

namespace CityGame.Vehicles
{
    /// <summary>A place with a car service: the test car kiosk, a petrol pump, the charger or the garage counter.</summary>
    public sealed class VehicleDesk : Interactable
    {
        public enum Kind : byte
        {
            CarLot = 0,
            Petrol = 1,
            Charger = 2,
            Garage = 3
        }

        public Kind kind;

        public override bool Forgiving => true;

        public override string Prompt
        {
            get
            {
                switch (kind)
                {
                    case Kind.CarLot: return "E  Choose a test car";
                    case Kind.Petrol: return "E  Fill up the nearest car";
                    case Kind.Charger: return "E  Charge the nearest car";
                    default: return "E  Garage: repairs and repair kits";
                }
            }
        }

        public override void Interact(bool repeat)
        {
            if (repeat)
            {
                return;
            }
            if (kind == Kind.CarLot || kind == Kind.Garage)
            {
                VehicleDeskWindow.Open(kind);
                return;
            }
            VehicleWorldNet.Instance?.RequestRefill(kind == Kind.Charger);
        }
    }

    /// <summary>A sign that takes a walking player between the city and the car test area.</summary>
    public sealed class VehicleTravelPoint : Interactable
    {
        public enum Kind : byte
        {
            ToTestArea = 0,
            ToCity = 1
        }

        public Kind kind;

        public override bool Forgiving => true;

        public override string Prompt => kind == Kind.ToTestArea ? "E  Go to the car test area" : "E  Back to the city";

        public override void Interact(bool repeat)
        {
            if (!repeat)
            {
                VehicleWorldNet.Instance?.RequestTravel(kind);
            }
        }
    }
}
