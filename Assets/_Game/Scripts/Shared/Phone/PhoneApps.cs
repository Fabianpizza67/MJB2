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

        /// <summary>Not empty = listed in the app store but not installable, with this reason.</summary>
        public string lockedReason = string.Empty;

        public bool Locked => lockedReason.Length > 0;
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
        private const string NeedsCar = "Needs a compatible car";

        public static readonly PhoneAppInfo[] All =
        {
            App(Phone, "Phone", 0x2E9E4F, "Call people and see who called."),
            App(Messages, "Messages", 0x2F7FD6, "Chats with one person or a group."),
            App(Contacts, "Contacts", 0x8A6B4A, "Names and numbers, and your own."),
            App(Bank, "Bank", 0x1F5C7A, "Your balance and last transactions."),
            App(Maps, "Maps", 0x3B8F6B, "The city, where you are, your cars."),
            App(Radio, "Radio", 0xB5472F, "Listen to a stream link."),
            App(Notes, "Notes", 0xC79A1E, "Short notes, kept on the server."),
            Fixed(Store, "App store", 0x5B55B8, "Add and remove apps."),
            Fixed(Settings, "Settings", 0x5A626B, "PIN, silent mode and display."),
            CarBrand("zeppa", "Zeppa", 0x3C6E91),
            CarBrand("orvik", "Orvik", 0x3F7F4C),
            CarBrand("lindro", "Lindro", 0x7A4C86),
            CarBrand("corvane", "Corvane", 0x8C3B3B),
            CarBrand("astrel", "Astrel", 0x2E2E3A),
            CarBrand("velcore", "Velcore", 0xA85F1C)
        };

        private static readonly Dictionary<string, PhoneAppInfo> ById = Index();

        public static PhoneAppInfo Find(string id)
        {
            return id != null && ById.TryGetValue(id, out PhoneAppInfo app) ? app : null;
        }

        /// <summary>Whether an app is on a phone, given the owner's choices.</summary>
        public static bool IsInstalled(PhoneAppInfo app, Dictionary<string, bool> choices)
        {
            if (app.hidden || app.Locked)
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
                id = "car_" + brand, name = name, icon = "car", colour = colour, about = "For owners of this brand.", lockedReason = NeedsCar
            };
        }
    }
}
