#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for a car without a key: wires tries (turns the engine on, joins every wire right, and waits and does it again when the car
    /// does not want to), wirepage (only opens the page and leaves it), wrongwires (joins them wrong until it is over),
    /// handsup (raises the hands, or lowers them again).
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator TheftStep(string[] words)
        {
            HearPages();
            VehicleNet car = VehicleNet.LocalVehicle;
            switch (words[0])
            {
                case "wirepage":
                    yield return OpenWires(car);
                    Say("wirepage: " + PageText() + " message '" + CityGame.Core.GameMessages.Last + "'");
                    break;
                case "wires":
                case "wrongwires":
                {
                    int tries = words.Length > 1 ? (int)Number(words, 1) : 1;
                    for (int i = 0; i < tries && car != null && !car.EngineOn; i++)
                    {
                        yield return OpenWires(car);
                        int joined = 0;
                        while (shownPage != null && !shownPage.close && shownPage.wires.left.Length > 0 && joined++ < 14)
                        {
                            yield return new WaitForSecondsRealtime(0.6f);
                            int to = System.Array.IndexOf(shownPage.wires.right, shownPage.wires.left[shownPage.wires.at]);
                            to = words[0] == "wires" ? to : (to + 1) % shownPage.wires.right.Length;
                            yield return CompanyStep(new[] { "press", "to+" + to });
                        }
                        yield return new WaitForSecondsRealtime(1f);
                        Say(words[0] + " try " + (i + 1) + ": engine " + (car != null && car.EngineOn ? "on" : "off") + ", " + PageText());
                        if (car != null && !car.EngineOn && i + 1 < tries)
                        {
                            yield return new WaitForSecondsRealtime(12.5f);
                        }
                    }
                    break;
                }
                case "handsup":
                    LifeNet.Instance.Ask(LifeAsk.HandsUp);
                    yield return new WaitForSecondsRealtime(0.8f);
                    Say("handsup");
                    break;
                default:
                    yield return FreightStep(words);
                    break;
            }
        }

        private static IEnumerator OpenWires(VehicleNet car)
        {
            shownPage = null;
            lifeAnswer = null;
            asked = true;
            if (car != null)
            {
                VehicleNet.TestKeepEngine = true;
                car.RequestCabin(CabinAction.Engine, 1);
            }
            float until = Time.unscaledTime + 3f;
            while (shownPage == null && Time.unscaledTime < until)
            {
                yield return null;
            }
        }
    }
}
#endif
