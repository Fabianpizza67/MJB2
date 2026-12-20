using System;
using System.Collections.Generic;
using UnityEngine;

namespace CityGame.Radio
{
    /// <summary>The stations that come with the game, from Resources/RadioStations.txt: one "Name | link" per line.</summary>
    public static class RadioStations
    {
        public const string Resource = "RadioStations";
        public const int MaxName = 24;

        public sealed class Entry
        {
            public string name;
            public string link;
        }

        private static List<Entry> all;

        public static List<Entry> All
        {
            get
            {
                if (all == null)
                {
                    TextAsset file = Resources.Load<TextAsset>(Resource);
                    all = Parse(file != null ? file.text : string.Empty);
                }
                return all;
            }
        }

        /// <summary>Lines that are not right are skipped, so one typing mistake does not cost the whole list.</summary>
        public static List<Entry> Parse(string text)
        {
            List<Entry> found = new List<Entry>();
            foreach (string raw in text.Split('\n'))
            {
                string line = raw.Trim().TrimStart('\uFEFF');
                int bar = line.IndexOf('|');
                if (line.Length == 0 || line[0] == '#' || bar < 1)
                {
                    continue;
                }
                string name = line.Substring(0, bar).Trim();
                string link = line.Substring(bar + 1).Trim();
                if (name.Length > 0 && Uri.TryCreate(link, UriKind.Absolute, out Uri uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
                {
                    found.Add(new Entry { name = name.Length > MaxName ? name.Substring(0, MaxName) : name, link = link });
                }
            }
            return found;
        }

        /// <summary>The place of a link in the list, or -1.</summary>
        public static int IndexOf(string link)
        {
            List<Entry> stations = All;
            for (int i = 0; i < stations.Count; i++)
            {
                if (stations[i].link == link)
                {
                    return i;
                }
            }
            return -1;
        }
    }
}
