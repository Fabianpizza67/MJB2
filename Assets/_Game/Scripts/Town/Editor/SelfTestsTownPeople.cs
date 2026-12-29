using System.Globalization;
using CityGame.Characters;
using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using CityGame.Core.EditorTools;
using CityGame.Town.Scene;
using CityGame.Transit;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town.EditorTools
{
    /// <summary>Edit-mode checks of who sits in the vehicles of the computer: their clothes, their seats and what they cost from far away.</summary>
    public static class SelfTestsTownPeople
    {
        public static void Run()
        {
            Clothes();
            Seats();
            Bus();
        }

        private static void Clothes()
        {
            bool[] faces = new bool[256];
            int kinds = 0;
            for (int seed = 0; seed < 256; seed++)
            {
                CharacterLooks a = TownCar.DriverLooks(new TownLook { kind = TownKind.Car, seed = (byte)seed });
                CharacterLooks b = TownCar.DriverLooks(new TownLook { kind = TownKind.Car, seed = (byte)seed, variant = 9, paint = 3 });
                SelfTests.Check(a.Equals(b), "driver " + seed + ": the same person whatever they drive");
                int face = a.faceShape * 16 + a.hairStyle;
                if (!faces[face & 255])
                {
                    faces[face & 255] = true;
                    kinds++;
                }
                int triangles = (int)(SeatedFigure.ShapeOf(a).GetIndexCount(0) / 3);
                SelfTests.Check(triangles <= 84, "driver " + seed + ": simple from far away (" + triangles + " triangles)");
            }
            SelfTests.Check(kinds > 15, "drivers: many different heads (" + kinds + ")");
            SelfTests.Check(TownCar.DriverLooks(new TownLook { kind = TownKind.PoliceCar, seed = 7 }).uniform == CharacterMeshBuilder.Police, "a police car is driven by the police");
            SelfTests.Check(TownCar.DriverLooks(new TownLook { kind = TownKind.Ambulance, seed = 7 }).uniform == CharacterMeshBuilder.Medic, "an ambulance is driven by a medic");
        }

        /// <summary>In the ambulance of the town the seat, the floor and the wheel have to be where the borrowed cab says.</summary>
        private static void Seats()
        {
            VehicleModelConfig model = VehicleConfigStore.Current.models[AmbulanceMesh.CabModel];
            CabinLayout cabin = new CabinLayout(model);
            Vector3 feet = cabin.seats.SeatFeet(0) + AmbulanceMesh.CabOffset;
            SelfTests.Check(Mathf.Abs(feet.x + 0.42f) < 0.06f && Mathf.Abs(feet.y + 0.48f - 1.06f) < 0.03f && Mathf.Abs(feet.z - 0.9f) < 0.12f, "ambulance: the driver sits on the seat " + feet.ToString("0.00", CultureInfo.InvariantCulture));
            Vector3 wheel = cabin.wheelCentre + AmbulanceMesh.CabOffset;
            SelfTests.Check(wheel.z < 1.62f && wheel.z > 1.2f && wheel.y > 1.2f && wheel.y < 1.6f, "ambulance: the wheel stands before the dashboard " + wheel.ToString("0.00", CultureInfo.InvariantCulture));
        }

        private static void Bus()
        {
            Vector3 centre = BusBody.Wheel - BusBody.Driver;
            for (byte body = 0; body < 3; body++)
            {
                for (float size = 0.92f; size < 1.1f; size += 0.08f)
                {
                    SeatPose pose = new SeatPose();
                    float miss = pose.AtWheel(body, Vector3.one * size, centre + BusBody.Column * new Vector3(-0.216f, -0.069f, -0.02f), centre + BusBody.Column * new Vector3(0.216f, -0.069f, -0.02f));
                    SelfTests.Check(miss < 0.03f, "bus: the hands of body " + body + " at size " + size.ToString("0.00", CultureInfo.InvariantCulture) + " reach the wheel (" + (miss * 100f).ToString("0.0", CultureInfo.InvariantCulture) + " cm)");
                }
            }
        }
    }
}
