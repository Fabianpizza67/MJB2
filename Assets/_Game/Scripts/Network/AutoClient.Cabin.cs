#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for the inside of a car: cabin action value (asks the server), untilcabin flags windows wipers belts (waits until
    /// the nearest car looks like that), cabinstate, interior part value.
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator CabinStep(string[] words)
        {
            VehicleNet car = VehicleNet.LocalVehicle != null ? VehicleNet.LocalVehicle : NearestCar(25f);
            switch (words[0])
            {
                case "cabin":
                    VehicleNet.TestKeepEngine = true;
                    if (car != null)
                    {
                        car.RequestCabin((CabinAction)(int)Number(words, 1), (int)Number(words, 2));
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                    Say("cabin " + words[1] + " " + Describe(car));
                    break;
                case "untilcabin":
                {
                    string wanted = words[1] + " " + words[2] + " " + words[3] + " " + words[4];
                    yield return WaitFor(() => Describe(NearestCar(25f)) == wanted);
                    Say("untilcabin " + wanted + " is " + Describe(NearestCar(25f)));
                    break;
                }
                case "cabinstate":
                    Say("cabinstate " + Describe(car) + " interior " + (car != null ? car.Interior.ToText() : "none") + " lamps " + (car != null ? car.Lamps.ToString() : "none"));
                    break;
                case "interior":
                    if (car != null)
                    {
                        car.RequestInterior((InteriorPart)(int)Number(words, 1), (byte)Number(words, 2));
                    }
                    yield return new WaitForSecondsRealtime(0.5f);
                    Say("interior " + (car != null ? car.Interior.ToText() : "none"));
                    break;
                default:
                    yield return VoiceStep(words);
                    break;
            }
        }

        private static IEnumerator CabinUnknown(string[] words)
        {
            switch (words[0])
            {
                default:
                    Say("unknown step " + words[0]);
                    yield break;
            }
        }

        private static string Describe(VehicleNet car)
        {
            return car == null ? "none" : (car.Cabin.EngineOn ? 1 : 0) + " " + car.Cabin.windows + " " + car.Cabin.wipers + " " + car.Cabin.belts;
        }
    }
}
#endif
