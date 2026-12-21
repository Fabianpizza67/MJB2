using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How much of a car is heard.</summary>
    public enum CarSoundLevel
    {
        Silent,
        /// <summary>One plain loop and the horn.</summary>
        Simple,
        Full
    }

    /// <summary>
    /// All sounds of one car: the engine (VehicleAudio.Engine.cs), tyres and road (VehicleAudio.Road.cs), what happens once, doors and the radio
    /// others hear (VehicleAudio.Events.cs), and here the horn and the siren. Everything follows what every computer already knows of the car.
    /// <see cref="CarSoundMixer"/> decides how much of it is heard and calls <see cref="Tick"/>.
    /// </summary>
    public sealed partial class VehicleAudio : MonoBehaviour
    {
        private VehicleNet car;
        private VehicleModelConfig model;
        private EngineKind kind;
        private EngineVoice voice;
        private CarSound hornSound;
        private bool solidDoors;

        private CarLoop engineA;
        private CarLoop engineB;
        private CarLoop third;
        private CarLoop squeal;
        private CarLoop roadLoop;
        private CarLoop wind;
        private CarLoop scrapeLoop;
        private CarLoop horn;
        private CarLoop siren;

        /// <summary>How closed the own car is, 0..1, moving smoothly. 0 for other cars.</summary>
        private float shut;
        private bool known;
        private bool wasInside;

        internal CarSoundLevel Wanted { get; set; }
        internal bool SirenWanted { get; set; }

        /// <summary>How many cars have all their sounds now (tests, performance overlay).</summary>
        public static int AudibleCount => CarSoundMixer.FullCount;

        public CarSoundLevel Level { get; private set; }
        public bool Audible => Level != CarSoundLevel.Silent;
        public bool Usable => car != null && car.IsSpawned;
        /// <summary>The local player sits in it.</summary>
        public bool Own => car.HasLocalPlayer;
        public bool SirenOn => (car.ShownLamps & VehicleLamps.AnySiren) != 0;
        public EngineKind Kind => kind;
        public CarLoop HornLoop => horn;
        public CarLoop SirenLoop => siren;

        public void Build(VehicleNet owner)
        {
            car = owner;
            model = owner.Model;
            kind = EngineVoices.KindOf(model);
            voice = EngineVoices.Of(kind);
            hornSound = CarSoundRules.HornOf(model.Tier);
            solidDoors = model.Tier != VehicleTier.Cheap;
            engineA = new CarLoop(gameObject, 4f, CarSoundRules.MaxDistance, 100);
            engineB = new CarLoop(gameObject, 4f, CarSoundRules.MaxDistance, 100);
            third = new CarLoop(gameObject, 3f, CarSoundRules.MaxDistance, 120);
            squeal = new CarLoop(gameObject, 4f, CarSoundRules.MaxDistance, 110);
            roadLoop = new CarLoop(gameObject, 3f, 45f, 150);
            wind = new CarLoop(gameObject, 4f, 20f, 60);
            scrapeLoop = new CarLoop(gameObject, 4f, CarSoundRules.MaxDistance, 110);
            horn = new CarLoop(gameObject, 6f, CarSoundRules.MaxDistance, 70);
            siren = new CarLoop(gameObject, 10f, CarSoundRules.SirenDistance, 50);
            CarSoundMixer.Add(this);
        }

        private void OnEnable()
        {
            if (car != null)
            {
                CarSoundMixer.Add(this);
            }
        }

        private void OnDisable()
        {
            CarSoundMixer.Remove(this);
            if (car != null)
            {
                SetLevel(CarSoundLevel.Silent);
                siren.Stop();
            }
        }

        /// <summary>Once a frame, from the mixer.</summary>
        internal void Tick(float dt)
        {
            if (!Usable)
            {
                return;
            }
            if (Wanted != Level)
            {
                SetLevel(Wanted);
            }
            if (Level == CarSoundLevel.Silent && !SirenWanted)
            {
                siren.Stop();
                return;
            }
            bool own = Own;
            VehicleSnapshot shown = car.Shown;
            VehicleCabin cabin = car.Cabin;
            if (own != wasInside)
            {
                wasInside = own;
                SetInside(own);
            }
            shut = own ? Mathf.MoveTowards(shut, CabinSound.Closed(cabin.windows, (car.MissingParts & CabinSound.Doors) != 0), dt * 2f) : 0f;
            float doppler = own ? 1f : Doppler(shown);
            ushort lamps = car.ShownLamps;
            Siren(lamps, doppler);
            if (Level == CarSoundLevel.Silent)
            {
                return;
            }
            VehicleStatus status = car.Status;
            float other = VehicleClientSettings.OtherCarSound;
            horn.Play(CarSoundBank.Get(hornSound), (lamps & VehicleLamps.Horn) != 0 ? other * (own ? Mathf.Lerp(0.9f, 0.6f, shut) : 1f) : 0f, doppler);
            if (Level == CarSoundLevel.Simple)
            {
                SimpleEngine(shown, status, doppler);
                return;
            }
            if (!known)
            {
                Remember(shown, status);
            }
            Events(shown, status, other);
            Engine(shown, status, doppler, dt);
            Tyres(shown, doppler, dt);
            Indicators(lamps, other);
            Radio(cabin);
        }

        private float Doppler(in VehicleSnapshot shown)
        {
            Vector3 to = transform.position - CarSoundMixer.Ear;
            float distance = to.magnitude;
            return distance < 1f ? 1f : CarSoundRules.Doppler(Vector3.Dot(CarSoundMixer.Velocity(shown) - CarSoundMixer.EarVelocity, to) / distance);
        }

        private void Siren(ushort lamps, float doppler)
        {
            bool wail = (lamps & VehicleLamps.SirenWail) != 0;
            bool on = SirenWanted && (wail || (lamps & VehicleLamps.Siren) != 0);
            siren.Play(CarSoundBank.Get(wail ? CarSound.Wail : CarSound.TwoTone), on ? VehicleClientSettings.OtherCarSound * (Own ? Mathf.Lerp(0.75f, 0.4f, shut) : 1f) : 0f, doppler);
        }

        private void SetInside(bool inside)
        {
            engineA.Inside(inside);
            engineB.Inside(inside);
            third.Inside(inside);
            squeal.Inside(inside);
            roadLoop.Inside(inside);
            wind.Inside(inside);
            scrapeLoop.Inside(inside);
            horn.Inside(inside);
            siren.Inside(inside);
            if (shots != null)
            {
                CarLoop.SetInside(shots, inside, ShotPriority);
            }
        }

        private void SetLevel(CarSoundLevel level)
        {
            Level = level;
            known = false;
            if (level == CarSoundLevel.Full)
            {
                return;
            }
            HeardRpm = 0f;
            engineB.Stop();
            third.Stop();
            squeal.Stop();
            roadLoop.Stop();
            wind.Stop();
            scrapeLoop.Stop();
            if (radio != null)
            {
                radio.Stop();
            }
            if (radioCounted)
            {
                radioCounted = false;
                outsideRadios--;
            }
            if (level == CarSoundLevel.Silent)
            {
                engineA.Stop();
                horn.Stop();
            }
        }
    }
}
