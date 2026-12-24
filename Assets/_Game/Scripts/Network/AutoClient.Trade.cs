#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections;
using System.Collections.Generic;
using CityGame.Characters;
using CityGame.Companies;
using CityGame.Companies.Scene;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>
    /// Steps of the test client for shops of companies and the car trade: untilshop building (the board outside and what stands inside), untilexaminer
    /// (a car with an examiner in it), untillicence, page key (opens a page of the phone and writes down what it says).
    /// Companies and contracts: see AutoClient.Companies.cs.
    /// </summary>
    public partial class AutoClient
    {
        private static IEnumerator TradeStep(string[] words)
        {
            switch (words[0])
            {
                case "untilshop":
                {
                    int building = (int)Number(words, 1);
                    yield return WaitFor(() => ShopFronts.All.ContainsKey(building) && ShopFronts.All[building].open && ShopScene.FittingsOf(building) != null);
                    IReadOnlyList<Fitting> inside = ShopScene.FittingsOf(building);
                    Say("untilshop " + (ShopFronts.All.TryGetValue(building, out ShopFront front) ? front.name + " open " + front.open : "none") + " fittings " + (inside != null ? inside.Count : 0));
                    break;
                }
                case "untilexaminer":
                    yield return WaitFor(() => Examiner());
                    Say("untilexaminer " + (Examiner()));
                    break;
                case "untillicence":
                    yield return WaitFor(() => PlayerCharacter.Local != null && PlayerCharacter.Local.OwnCard().licenceTicks > 0);
                    Say("untillicence " + (PlayerCharacter.Local != null && PlayerCharacter.Local.OwnCard().licenceTicks > 0));
                    break;
                case "page":
                {
                    // As the phone opens it.
                    MenuPage came = null;
                    void Take(bool phone, MenuPage next)
                    {
                        came = phone && next.key == words[1] ? next : came;
                    }
                    LifeClient.PageCame += Take;
                    LifeNet.Instance.OpenPage(words[1], true);
                    yield return WaitFor(() => came != null);
                    LifeClient.PageCame -= Take;
                    Say("page " + words[1] + ": " + (came != null ? came.title + ", " + came.rows.Count + " rows" : "none"));
                    break;
                }
                default:
                    yield return CompanyStep(words);
                    break;
            }
        }

        /// <summary>Only the mark on the car: a client without a screen makes no figures.</summary>
        private static bool Examiner()
        {
            for (int i = 0; i < VehicleNet.All.Count; i++)
            {
                if (VehicleNet.All[i].Examiner)
                {
                    return true;
                }
            }
            return false;
        }
    }
}
#endif
