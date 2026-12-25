using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>What is heard once: crashes, glass, lost parts, the handbrake, the lock, doors, buttons and indicator ticks. Also the radio others hear.</summary>
    public sealed partial class VehicleAudio
    {
        private const float RadioDistance = 15f;
        /// <summary>At most this many car radios are heard at the same time on one computer.</summary>
        public const int MaxOutsideRadios = 2;
        private static int outsideRadios;
        private bool radioCounted;
        private const int ShotPriority = 80;
        private const float DoorSeconds = 0.75f;

        private AudioSource shots;
        private AudioSource radio;
        private AudioLowPassFilter radioMuffle;
        private int lastHealth;
        private int lastPanes;
        private int lastMissing;
        private bool lastLocked;
        private bool lastHandbrake;
        private bool lastBlink;
        private float shutsAt;

        /// <summary>The last sound that was played once, and how often each one was (tests).</summary>
        public CarSound LastShot { get; private set; } = CarSound.Count;
        private readonly int[] played = new int[(int)CarSound.Count];

        public int Played(CarSound sound)
        {
            return played[(int)sound];
        }

        /// <summary>A car that just came within earshot: nothing that happened before is played.</summary>
        private void Remember(in VehicleSnapshot shown, in VehicleStatus status)
        {
            known = true;
            lastHealth = Health(status);
            lastPanes = PanesGone(status);
            lastMissing = car.MissingParts;
            lastLocked = car.Locked;
            lastHandbrake = shown.Handbrake;
            lastGear = shown.gear;
            wasStalled = car.EngineStalled;
            wasOn = status.power > 0 && car.EngineOn && !wasStalled;
            runs = wasOn ? 1f : 0f;
            runsFrom = 0f;
            revs = shown.rpm;
            load = lastLoad = shown.load;
            spool = 0f;
            onBattery = CarSoundRules.OnBattery(model, shown.speed, shown.rpm, status.charge > 0) ? 1f : 0f;
            rollQuarter = Quarter(shown);
            shutsAt = 0f;
        }

        private static int Health(in VehicleStatus status)
        {
            int health = 0;
            // Without the glass: a window that is smashed is no crash.
            for (int i = 0; i < VehicleParts.FirstWindow; i++)
            {
                health += i != VehicleParts.Windows ? status.Part(i) : 0;
            }
            return health;
        }

        private static int PanesGone(in VehicleStatus status)
        {
            int gone = 0;
            for (int i = VehicleParts.FirstWindow; i < VehicleParts.Count; i++)
            {
                gone += status.Part(i) == 0 ? 1 : 0;
            }
            return gone;
        }

        private void Events(in VehicleSnapshot shown, in VehicleStatus status, float other)
        {
            int health = Health(status);
            int lost = lastHealth - health;
            lastHealth = health;
            if (lost >= 3)
            {
                bool heavy = CarSoundRules.IsHeavy(lost);
                Shot(!heavy ? CarSound.CrashLight : (lost & 1) == 0 ? CarSound.CrashHeavy : CarSound.CrashHeavyB, other * CarSoundRules.CrashVolume(lost));
            }
            int panes = PanesGone(status);
            if (panes > lastPanes)
            {
                Shot(CarSound.Glass, 0.8f * other);
            }
            lastPanes = panes;
            int missing = car.MissingParts;
            if ((missing & ~lastMissing) != 0)
            {
                Shot(CarSound.PartOff, 0.8f * other);
            }
            lastMissing = missing;
            if (shown.Handbrake != lastHandbrake)
            {
                lastHandbrake = shown.Handbrake;
                if (Own)
                {
                    Shot(lastHandbrake ? CarSound.HandbrakeOn : CarSound.HandbrakeOff, 0.6f * other);
                }
            }
            bool locked = car.Locked;
            if (locked != lastLocked)
            {
                lastLocked = locked;
                Shot(CarSound.Chirp, 0.5f * other);
            }
            if (shutsAt > 0f && Time.time >= shutsAt)
            {
                shutsAt = 0f;
                Shot(solidDoors ? CarSound.DoorShutSolid : CarSound.DoorShutThin, 0.8f * other);
            }
        }

        /// <summary>The relay ticks behind the dashboard; from outside you only hear it standing next to the car.</summary>
        private void Indicators(ushort lamps, float other)
        {
            bool blinking = (lamps & (VehicleLamps.IndicatorLeft | VehicleLamps.IndicatorRight | VehicleLamps.Hazards)) != 0;
            bool on = blinking && VehicleLamps.BlinkOn(car.NetworkManager.ServerTime.Time);
            if (on == lastBlink)
            {
                return;
            }
            lastBlink = on;
            if (blinking)
            {
                float near = Own ? 1f : CarSoundRules.TickOutside(Vector3.Distance(transform.position, CarSoundMixer.Ear));
                Shot(on ? CarSound.TickOn : CarSound.TickOff, 0.6f * near * other);
            }
        }

        /// <summary>Somebody got in or out: the door opens now and falls shut a moment later.</summary>
        public void Door()
        {
            if (Level == CarSoundLevel.Full)
            {
                shutsAt = Time.time + DoorSeconds;
                Shot(CarSound.DoorOpen, 0.8f * VehicleClientSettings.OtherGain);
            }
        }

        /// <summary>The local player pressed something on the dashboard.</summary>
        public void Click()
        {
            if (Level == CarSoundLevel.Full)
            {
                Shot(CarSound.Click, 0.5f * VehicleClientSettings.OtherGain);
            }
        }

        private void Shot(CarSound sound, float volume)
        {
            if (volume < 0.01f || !CarSoundBank.Ready)
            {
                return;
            }
            if (shots == null)
            {
                shots = CarLoop.Make(gameObject, false, 4f, CarSoundRules.MaxDistance, ShotPriority);
                CarLoop.SetInside(shots, wasInside, ShotPriority);
            }
            shots.PlayOneShot(CarSoundBank.Get(sound), volume);
            LastShot = sound;
            played[(int)sound]++;
        }

        /// <summary>
        /// Whether a radio in another car is heard from outside: only with a window open (a shut car keeps it in), within 15 metres, never on
        /// Low and never more than two at once. The same simple tune for every car: the real station of a car is not streamed a second time here.
        /// </summary>
        public static bool RadioHeard(int percent, bool windowOpen, float metres, CityGame.Settings.GraphicsPreset quality, int othersPlaying)
        {
            return percent > 0 && windowOpen && metres <= RadioDistance && quality != CityGame.Settings.GraphicsPreset.Low && othersPlaying < MaxOutsideRadios;
        }

        /// <summary>A radio in somebody else's car, heard from outside, only through an open window.</summary>
        private void Radio(in VehicleCabin cabin)
        {
            // The player who just got out hears the real station of this car already (PhoneRadio).
            bool heard = !Own && CityGame.Phones.UI.PhoneRadio.Outside != transform && RadioHeard(cabin.radio, cabin.windows != 0, (transform.position - CarSoundMixer.Ear).magnitude, CityGame.Settings.QualityTier.Current,
                outsideRadios - (radioCounted ? 1 : 0));
            if (!heard)
            {
                if (radioCounted)
                {
                    radioCounted = false;
                    outsideRadios--;
                }
                if (radio != null && radio.isPlaying)
                {
                    radio.Stop();
                }
                return;
            }
            if (!radioCounted)
            {
                radioCounted = true;
                outsideRadios++;
            }
            if (radio == null)
            {
                GameObject go = new GameObject("Radio");
                go.transform.SetParent(transform, false);
                go.transform.localPosition = new Vector3(0f, 1f, 0.5f);
                radio = CarLoop.Make(go, true, 2f, RadioDistance, 100);
                radio.clip = VehicleSoundBank.Music;
                radioMuffle = go.AddComponent<AudioLowPassFilter>();
            }
            if (!radio.isPlaying)
            {
                radio.Play();
            }
            bool open = cabin.windows != 0;
            radio.volume = RadioVolume(cabin.radio, open) * CityGame.Audio.GameAudio.Gain(CityGame.Audio.SoundGroup.CarMusic);
            radioMuffle.cutoffFrequency = 5000f;
        }

        public static float RadioVolume(int percent, bool windowOpen)
        {
            return percent / 100f * (windowOpen ? 0.55f : 0.16f);
        }
    }
}
