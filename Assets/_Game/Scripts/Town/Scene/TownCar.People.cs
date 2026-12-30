using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using CityGame.Settings;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.Scene
{
    /// <summary>Who sits in a car of the town: the driver behind a real steering wheel, an officer in a police car, and in an ambulance also the one who sits with the patient.</summary>
    public sealed partial class TownCar
    {
        /// <summary>Up to here a simple driver is drawn behind the glass: Low, Medium, High.</summary>
        private static readonly float[] DriverMetres = { 28f, 60f, 75f };

        private const float OutInTheOpen = 1.7f;

        private SeatedFigure atWheel;
        private SeatedFigure medic;
        private MeshRenderer wheelInside;
        private Quaternion wheelRest;

        /// <summary>The driver, for tests and pictures.</summary>
        public SeatedFigure Driver => atWheel;

        private void BuildPeople()
        {
            atWheel = new SeatedFigure(hull, "Driver");
            wheelInside = Part("SteeringWheel", hull, false);
            wheelInside.sharedMaterial = materials.interior;
        }

        private void Man()
        {
            medic?.Leave();
            InteriorMeshes inside = InteriorMeshes.Get(van ? AmbulanceMesh.CabModel : Look.variant, default, InteriorMeshes.DetailFor(false));
            CabinLayout cabin = inside.cabin;
            Vector3 moved = van ? AmbulanceMesh.CabOffset : Vector3.zero;
            wheelRest = cabin.wheelRotation;
            wheelInside.GetComponent<MeshFilter>().sharedMesh = inside.steeringWheel;
            wheelInside.transform.localPosition = cabin.wheelCentre + moved;
            wheelInside.transform.localRotation = wheelRest;
            atWheel.Sit(DriverLooks(Look), cabin.seats.SeatFeet(0) + moved, 0f, (byte body, Vector3 build, SeatPose into) =>
            {
                SeatFit.Solve(cabin, 0, body, build, into);
                return true;
            });
        }

        /// <summary>The same person every time on every computer: chosen by the number of the car.</summary>
        public static CharacterLooks DriverLooks(in TownLook car)
        {
            TownLook person = car;
            person.variant = car.kind == TownKind.PoliceCar ? TownWorld.IsArmy(car) ? CharacterMeshBuilder.Soldier : CharacterMeshBuilder.Police : car.kind == TownKind.Ambulance ? CharacterMeshBuilder.Medic : (byte)(TownWorld.FirstClothes + car.seed % 200);
            return TownFigure.LooksOf(person);
        }

        private void ShowPeople()
        {
            int quality = (int)QualityTier.Current;
            byte bits = Now.extra;
            int turns = (bits & TownLamps.Hazard) != 0 ? 0 : (bits & TownLamps.Left) != 0 ? -1 : (bits & TownLamps.Right) != 0 ? 1 : 0;
            // On a tractor nothing is in front of the driver: a real body and a wheel from further away.
            float near = InsideMetres[quality] * (open ? OutInTheOpen : 1f);
            bool insideSeen = Distance < near;
            atWheel.Show(Distance, near, DriverMetres[quality] * (open ? OutInTheOpen : 1f), turns);
            if (wheelInside.enabled != insideSeen)
            {
                wheelInside.enabled = insideSeen;
            }
            if (insideSeen)
            {
                wheelInside.transform.localRotation = wheelRest * Quaternion.Euler(0f, 0f, -steer * 3f);
            }
            bool rides = van && Life.RideMount.Inside == Look.id;
            if (rides && !attended)
            {
                medic = medic ?? new SeatedFigure(hull, "Medic");
                TownLook other = Look;
                other.seed = (byte)(Look.seed + 91);
                medic.HomeYaw = AmbulanceMesh.MedicLooks.x;
                medic.HomePitch = AmbulanceMesh.MedicLooks.y;
                medic.Sit(DriverLooks(other), AmbulanceMesh.MedicSeat, 270f, AmbulanceMesh.OnLap);
            }
            else if (!rides && attended)
            {
                medic.Leave();
            }
            attended = rides;
            if (rides)
            {
                medic.Show(0f, 1f, 1f, 0);
            }
        }

        private bool attended;
    }
}
