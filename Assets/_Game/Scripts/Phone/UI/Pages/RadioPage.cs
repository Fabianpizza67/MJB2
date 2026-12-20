using System.Collections.Generic;
using CityGame.Radio;
using UnityEngine;

namespace CityGame.Phones.UI
{
    /// <summary>Radio: the built-in stations, or paste a link to a stream or a file and keep it as a station; volume, stop.</summary>
    public sealed class RadioPage : PhonePage
    {
        private const float VolumeStep = 0.1f;

        private string link = string.Empty;
        private string stationName = string.Empty;
        private string status = string.Empty;
        private string volume = string.Empty;
        private RadioState shownState = (RadioState)255;
        private string shownError;
        private int shownVolume = -1;
        private float scroll;

        public override string Title => "Radio";

        public override void Draw(Rect area)
        {
            BuildTexts();
            float width = area.width - 2f * Pad;
            float y = area.y;
            bool entered = Ui.Entered("radio.link");
            link = Ui.Field("radio.link", new Rect(Pad, y, width, 40f), link, PhoneRadio.MaxLink, "Paste a radio or mp3 link: https://...");
            y += 46f;
            bool on = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            if (Ui.Button(new Rect(Pad, y, width * 0.5f - 4f, 42f), "Play", true) || entered)
            {
                PhoneRadio.Play(link);
            }
            if (Ui.Button(new Rect(Pad + width * 0.5f + 4f, y, width * 0.5f - 4f, 42f), "Stop", on ? Theme.bad : Theme.card, on && Theme.contrast ? Color.black : Theme.text))
            {
                PhoneRadio.Stop();
            }
            y += 50f;
            Ui.Label(new Rect(Pad, y, width, 42f), status, Theme.centre, PhoneRadio.State == RadioState.Failed ? Theme.bad : Theme.text);
            y += 46f;
            if (Ui.Button(new Rect(Pad, y, 54f, 38f), "-"))
            {
                PhoneRadio.Volume -= VolumeStep;
            }
            Rect bar = new Rect(Pad + 62f, y + 16f, width - 124f, 6f);
            Ui.Fill(bar, Theme.card, 3f);
            Ui.Fill(new Rect(bar.x, bar.y, bar.width * PhoneRadio.Volume, bar.height), Theme.accent, 3f);
            Ui.Label(new Rect(bar.x, y - 4f, bar.width, 18f), volume, Theme.smallCentre);
            if (Ui.Button(new Rect(Pad + width - 54f, y, 54f, 38f), "+"))
            {
                PhoneRadio.Volume += VolumeStep;
            }
            y += 50f;
            stationName = Ui.Field("radio.name", new Rect(Pad, y, width - 118f, 38f), stationName, PhoneText.MaxName, "Station name");
            if (Ui.Button(new Rect(Pad + width - 110f, y, 110f, 38f), "Save link"))
            {
                Save();
            }
            y += 46f;
            DrawStations(new Rect(area.x, y, area.width, area.yMax - y));
        }

        private void BuildTexts()
        {
            if (shownState != PhoneRadio.State || shownError != PhoneRadio.Error)
            {
                shownState = PhoneRadio.State;
                shownError = PhoneRadio.Error;
                status = shownState == RadioState.Loading ? "Connecting..." : shownState == RadioState.Playing ? "Playing. It goes on when you put the phone away."
                    : shownState == RadioState.Failed ? shownError : "Nothing is playing.";
            }
            int percent = Mathf.RoundToInt(PhoneRadio.Volume * 100f);
            if (percent != shownVolume)
            {
                shownVolume = percent;
                volume = "Volume " + percent + " %";
            }
        }

        private void Save()
        {
            if (PhoneRadio.Check(link, out string problem) == null)
            {
                Phone.Toast(problem);
                return;
            }
            if (PhoneRadio.Stations.Count >= PhoneRadio.MaxStations)
            {
                Phone.Toast("Your list is full. Remove a station first.");
                return;
            }
            string name = PhoneText.Clean(stationName, PhoneText.MaxName, false);
            PhoneRadio.Stations.Add(new PhoneRadio.Station { name = name.Length > 0 ? name : "Station " + (PhoneRadio.Stations.Count + 1), link = link.Trim() });
            PhoneRadio.SaveStations();
            stationName = string.Empty;
        }

        private void DrawStations(Rect list)
        {
            List<PhoneRadio.Station> stations = PhoneRadio.Stations;
            float width = list.width - 2f * Pad;
            List<RadioStations.Entry> builtIn = RadioStations.All;
            if (stations.Count + builtIn.Count == 0)
            {
                Ui.Label(new Rect(Pad, list.y, width, 60f), "Your station list is empty. Save a link to keep it here (only on this computer).", Theme.smallCentre);
                return;
            }
            bool on = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            int remove = -1;
            scroll = Ui.BeginList(list, scroll, (stations.Count + builtIn.Count) * 48f);
            for (int i = 0; i < stations.Count; i++)
            {
                float y = i * 48f;
                if (!Ui.Near(y, 42f))
                {
                    continue;
                }
                if (Ui.Button(new Rect(Pad, y, width - 62f, 42f), stations[i].name, on && stations[i].link == PhoneRadio.Link))
                {
                    link = stations[i].link;
                    PhoneRadio.Play(link);
                }
                if (Ui.IconButton(new Rect(Pad + width - 54f, y, 54f, 42f), "erase", Theme.card, Theme.text, 10f))
                {
                    remove = i;
                }
            }
            for (int i = 0; i < builtIn.Count; i++)
            {
                float y = (stations.Count + i) * 48f;
                if (Ui.Near(y, 42f) && Ui.Button(new Rect(Pad, y, width, 42f), builtIn[i].name, on && builtIn[i].link == PhoneRadio.Link))
                {
                    PhoneRadio.Play(builtIn[i].link);
                }
            }
            Ui.EndList();
            if (remove >= 0)
            {
                stations.RemoveAt(remove);
                PhoneRadio.SaveStations();
            }
        }
    }
}
