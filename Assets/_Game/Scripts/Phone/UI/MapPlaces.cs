using System;
using System.Collections.Generic;
using CityGame.Vehicles;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Something with a name on the map: a place, a street or an address.</summary>
    public sealed class MapPlace
    {
        public enum Kind : byte
        {
            Place,
            Street,
            Address
        }

        public Kind kind;
        public string name;

        /// <summary>The street or district, for the line under the name.</summary>
        public string under;
        public Vector2 at;

        /// <summary>For the order of addresses in one street.</summary>
        public int number;
    }

    /// <summary>
    /// Every place, street and address of the island, from the same files as the signs and house numbers; and the search of the phone and the cars.
    /// Made once, when a map is opened for the first time.
    /// </summary>
    public static class MapPlaces
    {
        private const float SamePlace = 130f;
        private const float StreetMetres = 25f;

        /// <summary>Drawn first (and so never hidden by another name) when there is no room for all.</summary>
        private static readonly string[] First =
        {
            "Town hall", "Marina", "Racetrack", "Police station", "Hospital", "Ferry terminal", "Prison island", "Supermarket", "Supermarket Marktstraat", "Car dealer", "Garage", "Bank",
            "West beach", "South beach", "North beach", "Beach", "Park", "Market", "Post office", "Driving school", "Harbour office", "Church", "Cafe"
        };

        private static List<MapPlace> places;
        private static List<MapPlace> all;

        /// <summary>The named places, the best known ones first.</summary>
        public static List<MapPlace> Places
        {
            get
            {
                if (places == null)
                {
                    places = FindPlaces();
                }
                return places;
            }
        }

        /// <summary>Places, then streets, then addresses.</summary>
        public static List<MapPlace> All
        {
            get
            {
                if (all == null)
                {
                    all = FindAll();
                }
                return all;
            }
        }

        private static List<MapPlace> FindPlaces()
        {
            List<MapPlace> found = new List<MapPlace>(80);
            foreach (NamedPlace p in IslandData.Current.places)
            {
                Add(found, p.name, new Vector2(p.x, p.z));
            }
            foreach (RoadPlace p in RoadGraph.City.places)
            {
                Add(found, p.name, p.At);
            }
            foreach (Transit.BusStop stop in Transit.BusLine.City.stops)
            {
                found.Add(new MapPlace { kind = MapPlace.Kind.Place, name = "Bus stop " + stop.name, at = new Vector2(stop.shelter.x, stop.shelter.z), under = "Bus line " + Transit.BusLine.Name });
            }
            Vector3 depot = Transit.BusPlaces.DepotDesk;
            Add(found, "Bus depot", new Vector2(depot.x, depot.z));
            Add(found, "Bike shop", new Vector2(Bikes.BikePlaces.ShopDesk.x, Bikes.BikePlaces.ShopDesk.z));
            foreach (Bikes.BikeRack rack in Bikes.BikePlaces.Racks)
            {
                Add(found, "Bikes " + rack.name, new Vector2(rack.at.x, rack.at.z));
            }
            foreach (Bikes.BikeShed shed in Bikes.BikePlaces.Sheds)
            {
                Add(found, "Bike shed", new Vector2(shed.at.x, shed.at.z));
            }
            Add(found, "Market", Companies.MarketPlan.Middle);
            Add(found, "Car park Schippersstraat", new Vector2(427f, -88f));
            Add(found, "Car park supermarket", new Vector2(500f, -137f));
            Add(found, "Sign to the test area", new Vector2(VehicleTestAreaLayout.CitySign.x, VehicleTestAreaLayout.CitySign.z));
            AddTest(found, "Car lot and kiosk", VehicleTestAreaLayout.KioskLocal);
            AddTest(found, "Fuel pumps", VehicleTestAreaLayout.PumpALocal);
            AddTest(found, "Car charger", VehicleTestAreaLayout.ChargerLocal);
            AddTest(found, "Test area garage", VehicleTestAreaLayout.GarageCounterLocal);
            AddTest(found, "Car gate to the city", VehicleTestAreaLayout.PadGateMaxLocal);
            List<MapPlace> sorted = new List<MapPlace>(found.Count);
            foreach (string name in First)
            {
                sorted.AddRange(found.FindAll(p => p.name == name));
            }
            sorted.AddRange(found.FindAll(p => Array.IndexOf(First, p.name) < 0));
            return sorted;
        }

        private static void AddTest(List<MapPlace> found, string name, Vector3 local)
        {
            Vector3 at = VehicleTestAreaLayout.World(local);
            Add(found, name, new Vector2(at.x, at.z));
        }

        private static void Add(List<MapPlace> found, string name, Vector2 at)
        {
            if (!found.Exists(p => p.name == name && (p.at - at).magnitude < SamePlace))
            {
                found.Add(new MapPlace { kind = MapPlace.Kind.Place, name = name, at = at, under = PhoneMap.InTestArea(at.y) ? "Test area" : Where(at) });
            }
        }

        /// <summary>"Havenweg, Harbour": the street and the district.</summary>
        private static string Where(Vector2 at)
        {
            StreetLine street = IslandData.Current.StreetAt(at.x, at.y, StreetMetres);
            string district = street != null ? street.district : IslandData.Current.DistrictAt(at.x, at.y);
            return street == null ? district : string.IsNullOrEmpty(district) ? street.name : street.name + ", " + district;
        }

        private static List<MapPlace> FindAll()
        {
            List<MapPlace> found = new List<MapPlace>(Places);
            HashSet<string> known = new HashSet<string>();
            foreach (StreetLine s in IslandData.Current.streets)
            {
                if (known.Add(s.name))
                {
                    found.Add(new MapPlace { kind = MapPlace.Kind.Street, name = s.name, under = string.IsNullOrEmpty(s.district) ? "Street" : s.district, at = AlongLine(s.points, 0.5f) });
                }
            }
            List<MapPlace> addresses = new List<MapPlace>(560);
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                AddAddress(addresses, known, b.street, b.number, new Vector2(b.x, b.z), b.name);
            }
            foreach (NumberPlate p in IslandData.Current.plates)
            {
                AddAddress(addresses, known, p.street, p.number, new Vector2(p.x, p.z), null);
            }
            addresses.Sort((a, b) =>
            {
                int street = string.CompareOrdinal(StreetOf(a.name), StreetOf(b.name));
                return street != 0 ? street : a.number != b.number ? a.number.CompareTo(b.number) : string.CompareOrdinal(a.name, b.name);
            });
            found.AddRange(addresses);
            return found;
        }

        private static string StreetOf(string address)
        {
            return address.Substring(0, address.LastIndexOf(' '));
        }

        private static void AddAddress(List<MapPlace> addresses, HashSet<string> known, string street, string number, Vector2 at, string name)
        {
            if (string.IsNullOrEmpty(street) || string.IsNullOrEmpty(number) || !known.Add(street + " " + number))
            {
                return;
            }
            int digits = 0;
            while (digits < number.Length && char.IsDigit(number[digits]))
            {
                digits++;
            }
            int.TryParse(number.Substring(0, digits), out int value);
            addresses.Add(new MapPlace
            {
                kind = MapPlace.Kind.Address, name = street + " " + number, number = value, at = at, under = !string.IsNullOrEmpty(name) ? name : IslandData.Current.DistrictAt(at.x, at.y)
            });
        }

        /// <summary>The point at a part (0 to 1) of the length of a line of x, z numbers.</summary>
        public static Vector2 AlongLine(float[] points, float part)
        {
            float length = 0f;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                length += Vector2.Distance(new Vector2(points[i], points[i + 1]), new Vector2(points[i + 2], points[i + 3]));
            }
            float left = length * part;
            for (int i = 0; i + 3 < points.Length; i += 2)
            {
                Vector2 a = new Vector2(points[i], points[i + 1]);
                Vector2 b = new Vector2(points[i + 2], points[i + 3]);
                float leg = Vector2.Distance(a, b);
                if (left <= leg)
                {
                    return Vector2.Lerp(a, b, leg > 0f ? left / leg : 0f);
                }
                left -= leg;
            }
            return new Vector2(points[points.Length - 2], points[points.Length - 1]);
        }

        /// <summary>
        /// Everything that has all the words in its name, best first: names that start with the text, then words that do, then the rest. Within that places
        /// come before streets and streets before addresses. An empty text gives the places.
        /// </summary>
        public static void Search(string text, List<MapPlace> found, int most)
        {
            found.Clear();
            string wanted = (text ?? string.Empty).Trim();
            if (wanted.Length == 0)
            {
                found.AddRange(Places);
                return;
            }
            string[] words = wanted.Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int pass = 0; pass < 3; pass++)
            {
                for (int i = 0; i < All.Count && found.Count < most; i++)
                {
                    if (Fits(All[i], wanted, words) == pass)
                    {
                        found.Add(All[i]);
                    }
                }
            }
        }

        private static int Fits(MapPlace p, string wanted, string[] words)
        {
            if (p.name.StartsWith(wanted, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }
            bool starts = true;
            for (int i = 0; i < words.Length; i++)
            {
                int at = p.name.IndexOf(words[i], StringComparison.OrdinalIgnoreCase);
                bool under = at < 0 && p.under != null && p.under.IndexOf(words[i], StringComparison.OrdinalIgnoreCase) >= 0;
                if (at < 0 && !under)
                {
                    return -1;
                }
                starts &= at == 0 || at > 0 && p.name[at - 1] == ' ';
            }
            return starts ? 1 : 2;
        }

        /// <summary>What is at a point somebody tapped: a place within <paramref name="reach"/> metres, a building with its address, or just the point.</summary>
        public static MapPlace At(Vector2 point, float reach)
        {
            MapPlace best = null;
            foreach (MapPlace p in Places)
            {
                float distance = Vector2.Distance(p.at, point);
                if (distance < reach)
                {
                    reach = distance;
                    best = p;
                }
            }
            if (best != null)
            {
                return best;
            }
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                if (Mathf.Abs(b.x - point.x) < 80f && Mathf.Abs(b.z - point.y) < 80f && !string.IsNullOrEmpty(b.number) && WalkPaths.Inside(b, point, 0.5f))
                {
                    string address = b.street + " " + b.number;
                    return new MapPlace { kind = MapPlace.Kind.Address, name = address, under = string.IsNullOrEmpty(b.name) ? b.kind == "farm" ? "Farm" : "Address" : b.name, at = new Vector2(b.x, b.z) };
                }
            }
            StreetLine street = PhoneMap.InTestArea(point.y) ? null : IslandData.Current.StreetAt(point.x, point.y, StreetMetres);
            return new MapPlace { kind = MapPlace.Kind.Street, name = street != null ? "Point on the map, " + street.name : "Point on the map", under = "The place you tapped", at = point };
        }
    }
}
