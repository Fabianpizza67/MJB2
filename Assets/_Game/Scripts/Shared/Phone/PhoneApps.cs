using System;
using System.Collections.Generic;

namespace CityGame.Phones
{
    /// <summary>One app of the phone.</summary>
    public sealed class PhoneAppInfo
    {
        /// <summary>Stored in the database, so it never changes.</summary>
        public string id;
        public string name;

        /// <summary>Which code-made picture to draw (see PhoneIcons) and its background colour (0xRRGGBB).</summary>
        public string icon;
        public int colour;
        public string about;

        /// <summary>On every new phone.</summary>
        public bool installedByDefault;

        /// <summary>Cannot be removed (the app store and the settings).</summary>
        public bool fixedApp;

        /// <summary>Not shown anywhere, for apps that are not ready yet.</summary>
        public bool hidden;

        /// <summary>A car brand's app: only for owners of a car that comes with it.</summary>
        public bool needsCar;
    }

    /// <summary>The one list of phone apps. To add an app: one entry here, one picture in PhoneIcons and one page in PhoneWindow.</summary>
    public static class PhoneApps
    {
        public const string Phone = "phone";
        public const string Messages = "messages";
        public const string Contacts = "contacts";
        public const string Bank = "bank";
        public const string Maps = "maps";
        public const string Radio = "radio";
        public const string Notes = "notes";
        public const string Store = "store";
        public const string Settings = "settings";
        public const string Work = "work";
        public const string Fines = "fines";
        public const string Police = "police";
        public const string Welcome = "welcome";
        public const string Company = "company";
        public const string CarMarket = "carmarket";
        public const string Tow = "tow";
        public const string Races = "races";
        public const string Papers = "papers";
        public const string Homes = "homes";
        public const string Farm = "farm";
        public const string Freight = "freight";
        public const string Rides = "rides";
        public const string Emergency = "emergency";
        public const string Pictures = "pictures";
        public const string Designs = "designs";
        public const string Television = "tv";
        public const string NeedsCarText = "Needs a compatible car";

        public static readonly PhoneAppInfo[] All =
        {
            App(Phone, "Phone", 0x2E9E4F, "Call people and see who called."),
            App(Messages, "Messages", 0x2F7FD6, "Chats with one person or a group."),
            App(Contacts, "Contacts", 0x8A6B4A, "Names and numbers, and your own."),
            App(Bank, "Bank", 0x1F5C7A, "Your balance and last transactions."),
            App(Maps, "Maps", 0x3B8F6B, "The city, where you are, your cars."),
            App(Radio, "Radio", 0xB5472F, "Listen to a stream link."),
            App(Notes, "Notes", 0xC79A1E, "Short notes, kept on the server."),
            Life(Work, "My work", "work", 0x3F6FA8, "Your jobs, your hours and your parcels."),
            Life(Fines, "Fines", "fine", 0xA8483F, "Fines you still have to pay."),
            Life(Police, "Police", "badge", 0x27476E, "Report a car. The tablet of an officer at work."),
            Life(Company, "Company", "shop", 0x2F8F86, "Run your company: sales, stock, prices, staff and money."),
            Life(Papers, "Contracts", "paper", 0x7A6A4F, "Write a contract with somebody, and sign what waits for you."),
            Life(Homes, "Homes", "house", 0xB0643C, "Rent or buy a home, let people in, and see your loans."),
            Life(Farm, "Fields", "apple", 0x7A9A3F, "Your fields in the polder: what grows, when it is ripe, and the tool of your tractor."),
            Life(Freight, "Freight", "box", 0x8A6A3C, "Crates, orders between companies, and deliveries that you can take."),
            Life(CarMarket, "Used cars", "carmarket", 0x4B6F9E, "Buy a car from somebody else, or sell your own."),
            Life(Tow, "Tow service", "tow", 0x2D6E8E, "Brings a car or boat back that lies in the water."),
            Life(Rides, "Rides", "ride", 0x3A7D5C, "Somebody drives you in their own car, or you drive others."),
            Life(Emergency, "112", "emergency", 0xB3322E, "Police or ambulance. 112 and 911 also work in the Phone app."),
            Life(Pictures, "Pictures", "picture", 0x9A5B86, "Your own pictures, for the wall, the floor and your clothes."),
            Life(Designs, "Clothes designer", "tshirt", 0x4A6FA5, "Draw your own clothes, and let shops use your designs."),
            Life(Television, "My channels", "tv", 0x8A3A3F, "Make television: your own channels, live shows and recordings."),
            Life(Races, "Races", "races", 0x8E2D3A, "The racetrack: races, bets, records and your pit stop."),
            Life(Welcome, "Help", "welcome", 0xD07A2E, "What you can do now, all the keys, and how the city works."),
            Fixed(Store, "App store", 0x5B55B8, "Add and remove apps."),
            Fixed(Settings, "Settings", 0x5A626B, "PIN, silent mode and display."),
            CarBrand("lindro", "Lindro", 0x7A4C86),
            CarBrand("corvane", "Corvane", 0x2F7F8C),
            CarBrand("astrel", "Astrel", 0xA8571C)
        };

        private static readonly Dictionary<string, PhoneAppInfo> ById = Index();

        public static PhoneAppInfo Find(string id)
        {
            return id != null && ById.TryGetValue(id, out PhoneAppInfo app) ? app : null;
        }

        /// <summary>Whether an app is on a phone, given the owner's choices and the brand apps that fit their cars (null = no cars).</summary>
        public static bool IsInstalled(PhoneAppInfo app, Dictionary<string, bool> choices, ICollection<string> fitting = null)
        {
            if (app.hidden || app.needsCar && (fitting == null || !fitting.Contains(app.id)))
            {
                return false;
            }
            return app.fixedApp || (choices.TryGetValue(app.id, out bool installed) ? installed : app.installedByDefault);
        }

        private static Dictionary<string, PhoneAppInfo> Index()
        {
            Dictionary<string, PhoneAppInfo> index = new Dictionary<string, PhoneAppInfo>(StringComparer.Ordinal);
            for (int i = 0; i < All.Length; i++)
            {
                index.Add(All[i].id, All[i]);
            }
            return index;
        }

        private static PhoneAppInfo App(string id, string name, int colour, string about)
        {
            return new PhoneAppInfo { id = id, name = name, icon = id, colour = colour, about = about, installedByDefault = true };
        }

        private static PhoneAppInfo Life(string id, string name, string icon, int colour, string about)
        {
            PhoneAppInfo app = App(id, name, colour, about);
            app.icon = icon;
            return app;
        }

        private static PhoneAppInfo Fixed(string id, string name, int colour, string about)
        {
            PhoneAppInfo app = App(id, name, colour, about);
            app.fixedApp = true;
            return app;
        }

        private static PhoneAppInfo CarBrand(string brand, string name, int colour)
        {
            return new PhoneAppInfo
            {
                id = "car_" + brand, name = name, icon = "car", colour = colour, about = "Lock, find and warm up your " + name + ".", needsCar = true
            };
        }
    }
}
