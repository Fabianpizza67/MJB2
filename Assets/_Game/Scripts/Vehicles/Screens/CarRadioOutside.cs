using CityGame.Phones.UI;
using CityGame.Radio;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>
    /// The radio of a car the player just got out of. While that car has power the music goes on, now from the place of the car: softer with
    /// the distance and dull behind shut windows. It ends when the car loses its power, when the player walks far away or sits down in
    /// another car. Getting back into the same car simply goes on.
    /// </summary>
    public sealed class CarRadioOutside
    {
        public const float Silent = 24f;
        public const float Forget = 60f;
        private const float Near = 2f;
        private const float OpenCutoff = 7000f;
        private const float ShutCutoff = 900f;

        private VehicleNet seatedIn;
        private VehicleNet left;
        private int station;

        /// <summary>Kept apart from the car: a car that is taken away while its radio plays is no longer there to compare with.</summary>
        private bool following;

        /// <summary>How loud a car radio is from outside at a distance.</summary>
        public static float Gain(float metres, bool windowOpen)
        {
            float near = Mathf.Clamp01(1f - (metres - Near) / (Silent - Near));
            return near * near * (windowOpen ? 0.85f : 0.4f);
        }

        /// <summary>Every frame, with the car the player sits in now (or null).</summary>
        public void Tick(VehicleNet now)
        {
            if (now != seatedIn)
            {
                Moved(seatedIn, now);
                seatedIn = now;
            }
            if (following)
            {
                Follow();
            }
        }

        private void Moved(VehicleNet from, VehicleNet to)
        {
            if (to != null)
            {
                if (left != null && left == to)
                {
                    PhoneRadio.PlaceInside();
                }
                else if (PhoneRadio.Outside != null || from != null)
                {
                    PhoneRadio.Stop();
                }
                left = null;
                following = false;
                return;
            }
            bool plays = PhoneRadio.State == RadioState.Playing || PhoneRadio.State == RadioState.Loading;
            if (from != null && from.IsSpawned && from.Cabin.Powered && plays)
            {
                left = from;
                following = true;
                station = from.ScreenShare.Station;
                PhoneRadio.PlaceOutside(from.transform);
                return;
            }
            PhoneRadio.Stop();
        }

        private void Follow()
        {
            bool gone = left == null || !left.IsSpawned;
            if (!gone && PhoneRadio.Outside == null)
            {
                // Stopped, or the player started something of their own on the phone.
                left = null;
                following = false;
                return;
            }
            Camera cam = Camera.main;
            if (gone || !left.Cabin.Powered || cam == null)
            {
                PhoneRadio.Stop();
                left = null;
                following = false;
                return;
            }
            Vector3 to = left.transform.position + Vector3.up - cam.transform.position;
            float metres = to.magnitude;
            int plays = left.ScreenShare.Station;
            if (metres > Forget || plays != station && plays < 0)
            {
                PhoneRadio.Stop();
                left = null;
                following = false;
                return;
            }
            if (plays != station && plays < RadioStations.All.Count)
            {
                // Somebody who still sits in it chose another station.
                station = plays;
                PhoneRadio.Play(RadioStations.All[plays].link);
                PhoneRadio.PlaceOutside(left.transform);
            }
            bool open = left.Cabin.windows != 0 || (left.MissingParts & CabinSound.Doors) != 0;
            float side = metres < 0.5f ? 0f : Vector3.Dot(cam.transform.right, to / metres) * 0.7f;
            PhoneRadio.PlaceSound(Gain(metres, open), open ? OpenCutoff : ShutCutoff, side);
        }
    }
}
