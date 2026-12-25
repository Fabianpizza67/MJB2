using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// What the ears hear of the outside while sitting in a car: with the windows shut everything outside is quieter and a little dull, with
    /// your window open it is normal. Works on the listener; the own car, the radio and the phone are marked to skip it. Also the soft
    /// seatbelt reminder. One filter, switched off on foot.
    /// </summary>
    public sealed class CabinSound : MonoBehaviour
    {
        public const float ShutVolume = 0.42f;
        public const float ShutCutoff = 1500f;
        public const int Doors = 1 << VehicleLooseParts.DoorFrontLeft | 1 << VehicleLooseParts.DoorFrontRight | 1 << VehicleLooseParts.DoorRearLeft | 1 << VehicleLooseParts.DoorRearRight;
        private const float FadeSeconds = 0.5f;
        private const float ChimeSeconds = 1.6f;
        private const int ChimesInRow = 12;
        private const float ChimePause = 45f;
        private const float ChimeFromKmh = 8f;

        private ListenerFilter filter;
        private AudioSource chime;
        private float shut;
        private float nextChime;
        private int chimes;

        /// <summary>0 = outside sounds are normal, 1 = fully behind glass.</summary>
        public float Shut => shut;

        public int ChimesPlayed { get; private set; }

        /// <summary>How closed the car is for the ears: shut windows and doors 1, one open window a third, more are fully open. Gone doors count as open.</summary>
        public static float Closed(byte openWindows, bool doorGone)
        {
            int open = 0;
            for (int i = 0; i < 4; i++)
            {
                open += (openWindows >> i) & 1;
            }
            return doorGone || open > 1 ? 0f : open == 1 ? 0.33f : 1f;
        }

        private void Update()
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            float target = 0f;
            if (car != null)
            {
                target = Closed(car.Cabin.windows, (car.MissingParts & Doors) != 0);
            }
            shut = Mathf.MoveTowards(shut, target, Time.unscaledDeltaTime / FadeSeconds);
            if (shut > 0f && filter == null && Camera.main != null && Camera.main.TryGetComponent(out AudioListener listener))
            {
                filter = listener.gameObject.AddComponent<ListenerFilter>();
            }
            if (filter != null)
            {
                filter.Set(Mathf.Lerp(1f, ShutVolume, shut), Mathf.Lerp(20000f, ShutCutoff, Mathf.Sqrt(shut)));
                filter.enabled = shut > 0f;
            }
            Remind(car);
        }

        private void Remind(VehicleNet car)
        {
            int seat = car != null ? car.Seats.SeatOf(car.NetworkManager.LocalClientId) : -1;
            bool remind = seat >= 0 && VehicleClientSettings.BeltChime && !car.Model.OpenSeat && !car.Cabin.Belted(seat) && Mathf.Abs(car.Shown.speed) * 3.6f > ChimeFromKmh;
            if (!remind)
            {
                chimes = 0;
                return;
            }
            if (Time.unscaledTime < nextChime)
            {
                return;
            }
            chimes++;
            nextChime = Time.unscaledTime + (chimes % ChimesInRow == 0 ? ChimePause : ChimeSeconds);
            if (chime == null)
            {
                chime = gameObject.AddComponent<AudioSource>();
                chime.playOnAwake = false;
                chime.spatialBlend = 0f;
                chime.bypassListenerEffects = true;
            }
            ChimesPlayed++;
            chime.PlayOneShot(VehicleSoundBank.Chime, 0.16f * CityGame.Audio.GameAudio.Gain(CityGame.Audio.SoundGroup.Effects));
        }
    }
}
