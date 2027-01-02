using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace CityGame.Core.EditorTools
{
    /// <summary>
    /// City/Run Self-Tests: quick edit-mode checks of the generated city and the pure game logic.
    /// City/Run Self-Tests In Play Mode: checks on the loaded scene (quality swapping, light pool).
    /// Results go to the console as one "SELFTEST PASS" / "PLAYTEST PASS" (or FAIL) line plus details.
    /// </summary>
    public static class SelfTests
    {
        private static readonly List<string> Failures = new List<string>();
        private static int checks;

        [MenuItem("City/Run Self-Tests", priority = 100)]
        public static void RunAll()
        {
            Failures.Clear();
            checks = 0;

            Run("Furniture", SelfTestsFurniture.Run);
            Run("DayNight", SelfTestsDayNight.Run);
            Run("Settings", SelfTestsSettings.Run);
            Run("Text", SelfTestsText.Run);
            Run("Radio", CityGame.Radio.EditorTools.SelfTestsRadio.Run);
            Run("Update", CityGame.Updates.EditorTools.SelfTestsUpdate.Run);
            Run("OldStore", CityGame.Shop.EditorTools.SelfTestsOldStore.Run);
            Run("Goods", CityGame.Shop.EditorTools.SelfTestsGoods.Run);
            Run("Money", CityGame.Economy.EditorTools.SelfTestsMoney.Run);
            Run("ShopRules", CityGame.Shop.EditorTools.SelfTestsShopRules.Run);
            Run("Map", CityGame.World.EditorTools.SelfTestsMap.Run);
            Run("Trees", CityGame.World.EditorTools.SelfTestsTrees.Run);
            Run("Roofs", CityGame.World.EditorTools.SelfTestsRoofs.Run);
            Run("Island", CityGame.World.EditorTools.SelfTestsIsland.Run);
            Run("Swimming", CityGame.Life.EditorTools.SelfTestsSwimming.Run);
            Run("Boats", CityGame.Boats.EditorTools.SelfTestsBoats.Run);
            Run("Bikes", CityGame.Bikes.EditorTools.SelfTestsBikes.Run);
            Run("Buses", CityGame.Transit.EditorTools.SelfTestsBuses.Run);
            Run("Deck", CityGame.Player.EditorTools.SelfTestsDeck.Run);
            Run("Races", CityGame.Races.EditorTools.SelfTestsRaces.Run);
            Run("Coast", CityGame.World.EditorTools.SelfTestsCoast.Run);
            Run("Ambience", CityGame.Ambience.EditorTools.SelfTestsAmbience.Run);
            Run("Life", CityGame.Life.EditorTools.SelfTestsLife.Run);
            Run("Town", CityGame.Town.EditorTools.SelfTestsTown.Run);
            Run("Semis", CityGame.Town.EditorTools.SelfTestsSemis.Run);
            Run("Bends", CityGame.Town.EditorTools.SelfTestsBends.Run);
            Run("TownLaw", CityGame.Town.EditorTools.SelfTestsTownLaw.Run);
            Run("TownArmy", CityGame.Town.EditorTools.SelfTestsTownArmy.Run);
            Run("TownSearch", CityGame.Town.EditorTools.SelfTestsTownSearch.Run);
            Run("TownForce", CityGame.Town.EditorTools.SelfTestsTownForce.Run);
            Run("TownRides", CityGame.Town.EditorTools.SelfTestsTownRides.Run);
            Run("TownHorn", CityGame.Town.EditorTools.SelfTestsTownHorn.Run);
            Run("Aim", CityGame.Player.EditorTools.SelfTestsAim.Run);
            Run("Pictures", CityGame.Pictures.EditorTools.SelfTestsPictures.Run);
            Run("Tv", CityGame.Tv.EditorTools.SelfTestsTv.Run);
            Run("Clothes", CityGame.Clothing.EditorTools.SelfTestsClothes.Run);
            Run("Companies", CityGame.Companies.EditorTools.SelfTestsCompanies.Run);
            Run("Shops", CityGame.Companies.EditorTools.SelfTestsCompanies.RunShops);
            Run("Farms", CityGame.Farms.EditorTools.SelfTestsFarms.Run);
            Run("Kitchen", CityGame.Kitchen.EditorTools.SelfTestsKitchen.Run);
            Run("Papers", CityGame.Papers.EditorTools.SelfTestsPapers.Run);
            Run("Housing", CityGame.Housing.EditorTools.SelfTestsHousing.Run);
            Run("Freight", CityGame.Freight.EditorTools.SelfTestsFreight.Run);
            Run("Cars", CityGame.CarTrade.EditorTools.SelfTestsCars.Run);
            Run("Theft", CityGame.CarTrade.EditorTools.SelfTestsTheft.Run);
            Run("Crime", CityGame.Crime.EditorTools.SelfTestsCrime.Run);
            Run("Homes", CityGame.Homes.EditorTools.SelfTestsHomes.Run);
            Run("Quality", CityGame.World.EditorTools.SelfTestsQuality.Run);
            Run("Weather", CityGame.World.EditorTools.SelfTestsWeather.Run);
            Run("WorldControls", CityGame.World.EditorTools.SelfTestsWorldControls.Run);
            Run("Movement", CityGame.Player.EditorTools.SelfTestsMovement.Run);
            Run("Auth", CityGame.Network.Server.EditorTools.SelfTestsAuth.Run);
            Run("Invites", CityGame.Network.Server.EditorTools.SelfTestsInvites.Run);
            Run("Hospital", CityGame.World.EditorTools.SelfTestsHospital.Run);
            Run("Medical", CityGame.Medical.EditorTools.SelfTestsMedical.Run);
            Run("Drugs", CityGame.Drugs.EditorTools.SelfTestsDrugs.Run);
            Run("Economy", CityGame.Life.EditorTools.SelfTestsEconomy.Run);
            Run("Store", CityGame.Network.Server.EditorTools.SelfTestsStore.Run);
            Run("LifeStore", CityGame.Life.EditorTools.SelfTestsLifeStore.Run);
            Run("Scripts", SelfTestsScripts.Run);
            Run("AdminMoney", CityGame.Network.Server.EditorTools.SelfTestsAdminMoney.Run);
            Run("AdminApp", CityGame.Network.Server.EditorTools.SelfTestsAdminApp.Run);
            Run("Repository", CityGame.Network.Server.EditorTools.SelfTestsRepository.Run);
            Run("CharacterRules", CityGame.Characters.EditorTools.SelfTestsCharacterRules.Run);
            Run("Characters", CityGame.Characters.EditorTools.SelfTestsCharacterService.Run);
            Run("Animation", CityGame.Characters.EditorTools.SelfTestsAnimation.Run);
            Run("Phone", CityGame.Phones.EditorTools.SelfTestsPhone.Run);
            Run("PhoneScreens", CityGame.Phones.EditorTools.SelfTestsPhoneScreens.Run);
            Run("Health", CityGame.Health.EditorTools.SelfTestsHealth.Run);
            Run("Voice", CityGame.Voice.EditorTools.SelfTestsVoice.Run);
            Run("Audio", CityGame.Audio.EditorTools.SelfTestsAudio.Run);
            RunVehicleGroups();
            Report("SELFTEST");
        }

        /// <summary>Only the voice chat group.</summary>
        [MenuItem("City/Run Voice Self-Tests", priority = 103)]
        public static void RunVoice()
        {
            Failures.Clear();
            checks = 0;
            Run("Voice", CityGame.Voice.EditorTools.SelfTestsVoice.Run);
            Report("SELFTEST");
        }

        /// <summary>Only the vehicle groups, for quick work on cars (the full run includes them).</summary>
        [MenuItem("City/Run Vehicle Self-Tests", priority = 102)]
        public static void RunVehicles()
        {
            Failures.Clear();
            checks = 0;
            RunVehicleGroups();
            Report("SELFTEST");
        }

        /// <summary>Only the phone and health groups (the full run includes them, also on MariaDB).</summary>
        [MenuItem("City/Run Phone Self-Tests", priority = 103)]
        public static void RunPhone()
        {
            Failures.Clear();
            checks = 0;
            Run("Phone", CityGame.Phones.EditorTools.SelfTestsPhone.Run);
            Run("PhoneScreens", CityGame.Phones.EditorTools.SelfTestsPhoneScreens.Run);
            Run("Text", SelfTestsText.Run);
            Run("Health", CityGame.Health.EditorTools.SelfTestsHealth.Run);
            Report("SELFTEST");
        }

        /// <summary>Only the radio: decoder, streams from a test server, and real stations when there is internet.</summary>
        [MenuItem("City/Run Radio Self-Tests", priority = 104)]
        public static void RunRadio()
        {
            Failures.Clear();
            checks = 0;
            Run("Radio", CityGame.Radio.EditorTools.SelfTestsRadio.Run);
            Report("SELFTEST");
        }

        [MenuItem("City/Run Update Self-Tests", priority = 105)]
        public static void RunUpdate()
        {
            Failures.Clear();
            checks = 0;
            Run("Update", CityGame.Updates.EditorTools.SelfTestsUpdate.Run);
            Report("SELFTEST");
        }

        [MenuItem("City/Run Account Self-Tests", priority = 106)]
        public static void RunAccounts()
        {
            Failures.Clear();
            checks = 0;
            Run("Auth", CityGame.Network.Server.EditorTools.SelfTestsAuth.Run);
            Run("Invites", CityGame.Network.Server.EditorTools.SelfTestsInvites.Run);
            Run("Store", CityGame.Network.Server.EditorTools.SelfTestsStore.Run);
            Run("AdminMoney", CityGame.Network.Server.EditorTools.SelfTestsAdminMoney.Run);
            Run("AdminApp", CityGame.Network.Server.EditorTools.SelfTestsAdminApp.Run);
            Report("SELFTEST");
        }

        private static void RunVehicleGroups()
        {
            Run("VehiclePhysics", CityGame.Vehicles.EditorTools.SelfTestsVehiclePhysics.Run);
            Run("VehicleRules", CityGame.Vehicles.EditorTools.SelfTestsVehicleRules.Run);
            Run("Handling", CityGame.Vehicles.EditorTools.SelfTestsHandling.Run);
            Run("Tuning", CityGame.Vehicles.EditorTools.SelfTestsTuning.Run);
            Run("Haul", CityGame.Haulage.EditorTools.SelfTestsHaul.Run);
            Run("Trailer", CityGame.Vehicles.EditorTools.SelfTestsTrailer.Run);
            Run("Garage", CityGame.Companies.EditorTools.SelfTestsCompanies.RunGarage);
            Run("Dealer", CityGame.Companies.EditorTools.SelfTestsCompanies.RunDealer);
            Run("Rides", CityGame.Hailing.EditorTools.SelfTestsRides.Run);
            Run("Help112", CityGame.Hailing.EditorTools.SelfTestsHelp.Run);
            Run("Boot", CityGame.Hailing.EditorTools.SelfTestsBoot.Run);
            Run("Brakes", CityGame.Vehicles.EditorTools.SelfTestsBrakes.Run);
            Run("Gears", CityGame.Vehicles.EditorTools.SelfTestsGears.Run);
            Run("Clutch", CityGame.Vehicles.EditorTools.SelfTestsClutch.Run);
            Run("Downshift", CityGame.Vehicles.EditorTools.SelfTestsDownshift.Run);
            Run("Realism", CityGame.Vehicles.EditorTools.SelfTestsRealism.Run);
            Run("Rollover", CityGame.Vehicles.EditorTools.SelfTestsRollover.Run);
            Run("Damage", CityGame.Vehicles.EditorTools.SelfTestsDamage.Run);
            Run("Bridges", CityGame.Vehicles.EditorTools.SelfTestsBridges.Run);
            Run("Force", CityGame.Vehicles.EditorTools.SelfTestsForce.Run);
            Run("Together", CityGame.Vehicles.EditorTools.SelfTestsTogether.Run);
            Run("WheelInput", CityGame.Vehicles.EditorTools.SelfTestsWheelInput.Run);
            Run("VehicleLamps", CityGame.Vehicles.EditorTools.SelfTestsVehicleLamps.Run);
            Run("Roads", CityGame.Vehicles.EditorTools.SelfTestsRoads.Run);
            Run("Navigation", CityGame.Vehicles.EditorTools.SelfTestsNavigation.Run);
            Run("CarBodies", CityGame.Vehicles.EditorTools.SelfTestsCarBodies.Run);
            Run("Estate", CityGame.Vehicles.EditorTools.SelfTestsEstate.Run);
            Run("CarLights", CityGame.Vehicles.EditorTools.SelfTestsCarLights.Run);
            Run("CarSound", CityGame.Vehicles.EditorTools.SelfTestsCarSound.Run);
            Run("CarParts", CityGame.Vehicles.EditorTools.SelfTestsCarParts.Run);
            Run("Cabin", CityGame.Vehicles.EditorTools.SelfTestsCabin.Run);
            Run("Parking", CityGame.Vehicles.EditorTools.SelfTestsParking.Run);
            Run("Spawning", CityGame.Vehicles.EditorTools.SelfTestsSpawning.Run);
        }

        /// <summary>Checks that need the loaded, merged scene: enter Play mode first.</summary>
        [MenuItem("City/Run Self-Tests In Play Mode", priority = 101)]
        public static void RunPlay()
        {
            Failures.Clear();
            checks = 0;
            if (!Application.isPlaying)
            {
                Debug.LogError("PLAYTEST FAIL: enter Play mode first.");
                return;
            }
            Run("QualityPlay", CityGame.World.EditorTools.SelfTestsQuality.RunPlay);
            Run("WeatherPlay", CityGame.World.EditorTools.SelfTestsWeather.RunPlay);
            Report("PLAYTEST");
        }

        private static void Report(string label)
        {
            StringBuilder report = new StringBuilder();
            report.Append(label).Append(Failures.Count == 0 ? " PASS" : " FAIL").Append(" (").Append(checks).Append(" checks, ")
                .Append(Failures.Count).Append(" failed)");
            for (int i = 0; i < Failures.Count; i++)
            {
                report.Append("\n - ").Append(Failures[i]);
            }

            if (Failures.Count == 0)
            {
                Debug.Log(report.ToString());
            }
            else
            {
                Debug.LogError(report.ToString());
            }
        }

        public static void Check(bool condition, string description)
        {
            checks++;
            if (!condition)
            {
                Failures.Add(description);
            }
        }

        /// <summary>From the command line: run only these groups, or (with <see cref="OnlyIsExcept"/>) all groups but these. Null = everything.</summary>
        public static string[] Only { get; set; }

        public static bool OnlyIsExcept { get; set; }

        private static void Run(string group, System.Action test)
        {
            if (Only != null && System.Array.IndexOf(Only, group) >= 0 == OnlyIsExcept)
            {
                return;
            }
            System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                test();
            }
            catch (System.Exception e)
            {
                Failures.Add(group + " threw " + e.GetType().Name + ": " + e.Message + (e.StackTrace != null ? " " + e.StackTrace.Split('\n')[0].Trim() : string.Empty));
            }
            if (Application.isBatchMode)
            {
                System.Console.WriteLine("SUITE " + group + " " + watch.Elapsed.TotalSeconds.ToString("0.0") + " s");
            }
        }
    }
}
