using System.Collections.Generic;
using CityGame.Phones;
using CityGame.Phones.UI;
using CityGame.Radio;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The phone's radio on the car screen: the built-in stations, the player's own, a link, volume and a stop button.</summary>
    public sealed class CarRadioPage : CarPage
    {
        private const float VolumeStep = 0.1f;

        private readonly NumberText volume = new NumberText("Volume ", " %");
        private string link = string.Empty;
        private float scroll;

        public override string Title => "Radio";

        public override void Draw(PhoneUi ui, Rect area)
        {
            float side = Mathf.Min(190f, area.width * 0.42f);
            float x = area.xMax - side;
            float w = side - Pad;
            bool on = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            ui.Label(new Rect(x, area.y, w, 34f), Status(), ui.Theme.smallCentre, PhoneRadio.State == RadioState.Failed ? ui.Theme.bad : ui.Theme.text);
            float third = (w - 10f) / 3f;
            float y = area.y + 38f;
            if (ui.IconButton(new Rect(x, y, third, 38f), "previous", ui.Theme.card, ui.Theme.text, 8f))
            {
                Step(-1);
            }
            if (ui.IconButton(new Rect(x + third + 5f, y, third, 38f), "stop", on ? ui.Theme.bad : ui.Theme.card, on && ui.Theme.contrast ? Color.black : ui.Theme.text, 8f))
            {
                PhoneRadio.Stop();
            }
            if (ui.IconButton(new Rect(x + 2f * (third + 5f), y, third, 38f), "next", ui.Theme.card, ui.Theme.text, 8f))
            {
                Step(1);
            }
            y += 44f;
            DrawVolume(ui, new Rect(x, y, w, 34f), volume);
            y += 42f;
            bool entered = ui.Entered("carradio.link");
            link = ui.Field("carradio.link", new Rect(x, y, w, 30f), link, PhoneRadio.MaxLink, "Paste a link");
            y += 34f;
            if (ui.Button(new Rect(x, y, w, 30f), "Play link", link.Length > 0) || entered)
            {
                PhoneRadio.Play(link);
            }
            DrawStations(ui, new Rect(area.x, area.y, area.width - side - 4f, area.height - 4f));
        }

        /// <summary>- [bar] +, also used by the small screen.</summary>
        public static void DrawVolume(PhoneUi ui, Rect row, NumberText text)
        {
            if (ui.Button(new Rect(row.x, row.y, 38f, row.height), "-"))
            {
                PhoneRadio.Volume -= VolumeStep;
            }
            Rect bar = new Rect(row.x + 44f, row.yMax - 10f, row.width - 88f, 6f);
            ui.Label(new Rect(bar.x, row.y, bar.width, row.height - 10f), text.Of(Mathf.RoundToInt(PhoneRadio.Volume * 100f)), ui.Theme.smallCentre);
            ui.Fill(bar, ui.Theme.card, 3f);
            ui.Fill(new Rect(bar.x, bar.y, bar.width * PhoneRadio.Volume, bar.height), ui.Theme.accent, 3f);
            if (ui.Button(new Rect(row.xMax - 38f, row.y, 38f, row.height), "+"))
            {
                PhoneRadio.Volume += VolumeStep;
            }
        }

        public static string Status()
        {
            switch (PhoneRadio.State)
            {
                case RadioState.Loading: return "Connecting...";
                case RadioState.Playing: return PlayingName();
                case RadioState.Failed: return PhoneRadio.Error;
                default: return "Nothing is playing";
            }
        }

        private static string PlayingName()
        {
            int station = RadioStations.IndexOf(PhoneRadio.Link);
            if (station >= 0)
            {
                return RadioStations.All[station].name;
            }
            station = Own();
            return station >= 0 ? PhoneRadio.Stations[station].name : "Playing your link";
        }

        /// <summary>The place of what plays in the player's own list, or -1.</summary>
        private static int Own()
        {
            List<PhoneRadio.Station> stations = PhoneRadio.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                if (stations[i].link == PhoneRadio.Link)
                {
                    return i;
                }
            }
            return -1;
        }

        /// <summary>The next or previous built-in station, around the end. Without built-in stations the player's own list.</summary>
        public static void Step(int by)
        {
            int count = RadioStations.All.Count;
            if (count > 0)
            {
                PhoneRadio.Play(RadioStations.All[After(RadioStations.IndexOf(PhoneRadio.Link), by, count)].link);
                return;
            }
            count = PhoneRadio.Stations.Count;
            if (count > 0)
            {
                PhoneRadio.Play(PhoneRadio.Stations[After(Own(), by, count)].link);
            }
        }

        public static int After(int now, int by, int count)
        {
            return now < 0 ? (by > 0 ? 0 : count - 1) : (now + by + count) % count;
        }

        private void DrawStations(PhoneUi ui, Rect list)
        {
            List<RadioStations.Entry> builtIn = RadioStations.All;
            List<PhoneRadio.Station> own = PhoneRadio.Stations;
            int count = builtIn.Count + own.Count;
            if (count == 0)
            {
                ui.Label(new Rect(list.x + Pad, list.y, list.width - Pad, 80f), "No stations yet. Save links in the Radio app on your phone, or paste one here.", ui.Theme.smallCentre);
                return;
            }
            scroll = ui.BeginList(list, scroll, count * (Row + Gap));
            bool on = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            for (int i = 0; i < count; i++)
            {
                float y = i * (Row + Gap);
                if (!ui.Near(y, Row))
                {
                    continue;
                }
                bool mine = i >= builtIn.Count;
                string name = mine ? own[i - builtIn.Count].name : builtIn[i].name;
                string address = mine ? own[i - builtIn.Count].link : builtIn[i].link;
                if (ui.Button(new Rect(Pad, y, list.width - Pad - 4f, Row), name, on && address == PhoneRadio.Link))
                {
                    PhoneRadio.Play(address);
                }
            }
            ui.EndList();
        }
    }
}
