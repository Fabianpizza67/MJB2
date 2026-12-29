using System.Collections.Generic;
using CityGame.World;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Haulage
{
    /// <summary>Somebody who gets freight from the harbour.</summary>
    public sealed class HaulPlace
    {
        /// <summary>Stored with a job: never change one.</summary>
        public string id;
        public string name;

        /// <summary>Where pallets are put down.</summary>
        public Vector3 at;

        /// <summary>The kinds of trailer that can come here.</summary>
        public string bodies;
    }

    /// <summary>Where the loads of the harbour go: shops and people of the town, petrol stations, and places outside the city.</summary>
    public static class HaulPlaces
    {
        /// <summary>How far the middle of the trailer may be from the place: a truck stops in the street.</summary>
        public const float Reach = 26f;

        /// <summary>The scales in the road, on the ways out of the harbour.</summary>
        public static readonly Vector2[] Scales = { new Vector2(690f, 13f), new Vector2(900f, -75f), new Vector2(880f, -160f) };

        private static HaulPlace[] all;

        public static HaulPlace[] All
        {
            get
            {
                if (all == null)
                {
                    List<HaulPlace> list = new List<HaulPlace>();
                    Shop(list, "supermarket", "the supermarket, Marktstraat", "Supermarkt", "box fridge");
                    Shop(list, "cafe", "Cafe De Linde, Lindenkade", "Cafe De Linde", "box fridge");
                    Shop(list, "foodbank", "the food bank, Postlaan", "Voedselbank", "box fridge");
                    Shop(list, "flats", "the apartments Wilgenhof, Wilgenkade", "Wilgenhof", "box");
                    Shop(list, "town_hall", "the town hall", "Town hall", "box");
                    Shop(list, "hospital", "the hospital, Postlaan", "Ziekenhuis", "box fridge");
                    foreach (FillingStation station in IslandData.Current.stations)
                    {
                        if (station.name.StartsWith("Petrol station", System.StringComparison.Ordinal))
                        {
                            list.Add(new HaulPlace { id = "station" + station.id, name = "petrol station " + station.street, at = new Vector3(station.x, MapLayout.SidewalkTop, station.z), bodies = "tank" });
                        }
                    }
                    Site(list, "racetrack", "the racetrack", 768f, -404f);
                    Site(list, "farm", "the farms on the Polderweg", 30f, -160f);
                    Site(list, "airport", "the building site on the Dijkstraat", 800f, -160f);
                    Site(list, "prison", "the bridge to the prison", 985f, -138f);
                    Site(list, "west_dyke", "the works on the Westdijk", -140f, -240f);
                    all = list.ToArray();
                }
                return all;
            }
        }

        private static void Shop(List<HaulPlace> list, string id, string name, string building, string bodies)
        {
            IslandBuilding b = CityPlaces.Named(building);
            if (b != null)
            {
                Vector3 front = b.World(new Vector3(b.door, 0f, 2.2f));
                list.Add(new HaulPlace { id = id, name = name, at = new Vector3(front.x, MapLayout.SidewalkTop, front.z), bodies = bodies });
            }
        }

        private static void Site(List<HaulPlace> list, string id, string name, float x, float z)
        {
            list.Add(new HaulPlace { id = id, name = name, at = new Vector3(x, 0.05f, z), bodies = "flat" });
        }

        public static HaulPlace Find(string id)
        {
            return System.Array.Find(All, p => p.id == id);
        }

        /// <summary>The way over the road from the truck yard, in kilometres.</summary>
        public static float Km(HaulPlace place)
        {
            RoadRoute route = new RoadRoute();
            Vector2 from = new Vector2(TruckYard.Middle.x, TruckYard.Middle.z);
            Vector2 to = new Vector2(place.at.x, place.at.z);
            float metres = RoadGraph.City.Find(from, to, route) ? route.length : (to - from).magnitude * 1.3f;
            return Mathf.Round(metres / 10f) / 100f;
        }
    }
}
