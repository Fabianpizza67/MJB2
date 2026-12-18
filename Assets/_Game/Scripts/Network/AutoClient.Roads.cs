#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Phones;
using CityGame.Vehicles;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for roads, parts and the brand apps: lights n (writes down all traffic lights at n half seconds of the shared
    /// clock), untilparts bits, untilsignal, installapp id, carapp id command on|off (on the nearest car), lamps bits.
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator RoadStep(string[] words)
        {
            switch (words[0])
            {
                case "lights":
                {
                    // Colours change on whole seconds, so both computers look in the middle between two.
                    long last = (long)System.Math.Floor(TrafficLightsView.SharedTime - 0.5d);
                    for (int i = 0; i < (int)Number(words, 1);)
                    {
                        double now = TrafficLightsView.SharedTime;
                        long second = (long)System.Math.Floor(now - 0.5d);
                        if (second > last)
                        {
                            last = second;
                            i++;
                            Say("lights " + second + " " + TrafficLights.Describe(now));
                        }
                        yield return null;
                    }
                    break;
                }
                case "untilparts":
                {
                    ushort wanted = (ushort)Number(words, 1);
                    yield return WaitFor(() => NearestCar(60f) != null && NearestCar(60f).MissingParts == wanted);
                    Say("untilparts " + wanted + " is " + (NearestCar(60f) != null ? NearestCar(60f).MissingParts.ToString() : "none"));
                    break;
                }
                case "untilsignal":
                    yield return WaitFor(() => NearestCar(60f) != null && NearestCar(60f).IsSignalling);
                    Say("untilsignal " + (NearestCar(60f) != null && NearestCar(60f).IsSignalling));
                    break;
                case "installapp":
                    yield return AskPhone(() => PhoneClient.AskText(PhoneOp.InstallApp, words[1]), "installapp " + words[1]);
                    break;
                case "carapp":
                {
                    long id = words.Length > 4 ? (long)Number(words, 4) : PhoneClient.BrandCars != null && PhoneClient.BrandCars.cars.Length > 0 ? PhoneClient.BrandCars.cars[0].id : 0;
                    if (id == 0)
                    {
                        PhoneClient.AskText(PhoneOp.BrandCars, words[1]);
                        yield return WaitFor(() => PhoneClient.BrandCars != null && PhoneClient.BrandCars.cars.Length > 0);
                        id = PhoneClient.BrandCars != null && PhoneClient.BrandCars.cars.Length > 0 ? PhoneClient.BrandCars.cars[0].id : 0;
                    }
                    yield return AskPhone(() => PhoneClient.Command(words[1], id, words[2], words[3] == "on"), "carapp " + words[2] + " " + words[3]);
                    break;
                }
                case "lamps":
                {
                    VehicleNet car = VehicleNet.LocalVehicle;
                    if (car != null)
                    {
                        car.RequestLamps((ushort)Number(words, 1));
                        yield return WaitFor(() => car.Lamps == (ushort)Number(words, 1));
                    }
                    Say("lamps " + (car != null ? car.Lamps.ToString() : "no car"));
                    break;
                }
                default:
                    Say("unknown step " + words[0]);
                    break;
            }
        }
    }
}
#endif
