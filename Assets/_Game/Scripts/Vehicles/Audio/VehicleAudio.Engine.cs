using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The engine of one car. Two sources play the two loops around the real engine speed (the even steps on one, the odd on the other) and fade
    /// between them; a third plays the electric motor or the turbo. Hybrids fade between motor and engine.
    /// </summary>
    public sealed partial class VehicleAudio
    {
        private const float DipSeconds = 0.12f;
        private const float StarterSeconds = 0.5f;
        private const float HybridFade = 1.4f;
        /// <summary>Times the motor loop's own speed per metre per second.</summary>
        private const float TurnsPerSpeed = 1f / 32f;
        private const int SimpleStep = 2;
        private const float ThumpsPerSecond = 9f;

        private float runs;
        private float runsFrom;
        private float onBattery;
        private float revs;
        private float load;
        private float spool;
        private float dipUntil;
        private float lastLoad;
        private float crackleUntil;
        private float nextCrackle;
        private int crackles;
        private int lastGear;
        private bool wasOn;
        private bool wasStalled;
        private bool muffled;
        private float muffleFade = 1f;

        /// <summary>The engine speed the loops play at now (0 = not playing), and how loud engine and motor are (tests).</summary>
        public float HeardRpm { get; private set; }
        public float EngineVolume => engineA.Volume + engineB.Volume;
        public float MotorVolume => voice.motor != 0 ? third.Volume : 0f;
        public bool Muffled => muffled;

        private void Engine(in VehicleSnapshot shown, in VehicleStatus status, float doppler, float dt)
        {
            bool stalled = car.EngineStalled;
            bool on = status.power > 0 && car.EngineOn && !stalled;
            if (on != wasOn || stalled != wasStalled)
            {
                Switched(on, stalled);
            }
            runs = Mathf.MoveTowards(runs, on && Time.time >= runsFrom ? 1f : 0f, dt * (on ? 3f : 6f));
            float speed = Mathf.Abs(shown.speed);
            load = Mathf.Lerp(load, shown.load, 1f - Mathf.Exp(-dt * 12f));
            revs = Mathf.Lerp(revs, Mathf.Max(shown.rpm, voice.idle * 0.85f), 1f - Mathf.Exp(-dt * 22f));
            bool battery = CarSoundRules.OnBattery(model, speed, shown.rpm, status.charge > 0);
            onBattery = Mathf.MoveTowards(onBattery, battery ? 1f : 0f, dt * HybridFade);
            Muffle(dt);

            float sound = VehicleClientSettings.EngineGain(Own) * runs * (Own ? Mathf.Lerp(0.8f, 0.62f, shut) : 1f);
            if (voice.HasEngine)
            {
                Combustion(shown, sound * CarSoundRules.FadeOut(onBattery), doppler);
            }
            if (voice.motor != 0)
            {
                // Driving on the engine a hybrid's motor is still there, only softly.
                float part = voice.HasEngine ? Mathf.Lerp(0.25f, 1f, CarSoundRules.FadeIn(onBattery)) : 1f;
                Motor(third, sound * part, speed, load, doppler);
            }
            else if (voice.turbo)
            {
                Turbo(shown, sound, doppler, dt);
            }
        }

        private void Motor(CarLoop loop, float sound, float speed, float work, float doppler)
        {
            float turns = speed * TurnsPerSpeed;
            loop.Play(CarSoundBank.Get(voice.motor == 1 ? CarSound.MotorSmall : CarSound.MotorBig), sound * voice.motorLoud * CarSoundRules.MotorVolume(work, turns),
                Mathf.Clamp(0.12f + turns, 0.12f, 2.4f) * doppler);
        }

        /// <summary>1 for a car as it left the factory; a sport exhaust and a loud one are louder.</summary>
        private float ExhaustLoudness => VehicleConfigStore.Current.tuning.Loudness(car.Tuning[TuningPart.Exhaust]);

        private void Combustion(in VehicleSnapshot shown, float sound, float doppler)
        {
            float part = revs / model.redline_rpm;
            if (shown.gear != lastGear)
            {
                if (shown.gear != 0 && lastGear != 0)
                {
                    dipUntil = Time.time + DipSeconds;
                }
                lastGear = shown.gear;
            }
            if (Time.time < dipUntil)
            {
                sound *= 0.55f;
            }
            sound *= voice.loud * ExhaustLoudness * CarSoundRules.EngineVolume(load, part) * CarSoundRules.Limiter(shown.rpm, model.redline_rpm, shown.load, Time.time) * muffleFade;
            Overrun(shown, part, sound);
            float shake = car.Struggle;
            if (shake > 0f)
            {
                // Pulled far below its speed: it thumps instead of humming.
                sound *= 1f + shake * 0.55f * Mathf.Sin(Time.time * ThumpsPerSecond * 2f * Mathf.PI);
            }

            int lower = CarSoundRules.Band(voice, revs, out float toNext);
            bool lowerIsEven = (lower & 1) == 0;
            CarLoop low = lowerIsEven ? engineA : engineB;
            CarLoop high = lowerIsEven ? engineB : engineA;
            float lowRpm = CarSoundBank.EngineRpm(kind, lower);
            float highRpm = CarSoundBank.EngineRpm(kind, lower + 1);
            AudioClip highClip = CarSoundBank.Engine(kind, lower + 1, muffled);
            AudioClip lowClip = CarSoundBank.Engine(kind, lower, muffled);
            bool lowBegins = low.Play(lowClip, sound * CarSoundRules.FadeOut(toNext), CarSoundRules.Pitch(revs, lowRpm) * doppler);
            bool highBegins = high.Play(highClip, sound * CarSoundRules.FadeIn(toNext), CarSoundRules.Pitch(revs, highRpm) * doppler);
            // The new one starts at the same point of the engine's turn as the one that plays, or they would cancel each other out.
            if (highBegins && low.Playing && !lowBegins)
            {
                high.Place = CarSoundRules.SamePlace(low.Place, lowRpm, highRpm, CarSoundBank.EngineLength(kind, lower + 1));
            }
            else if (lowBegins && high.Playing && !highBegins)
            {
                low.Place = CarSoundRules.SamePlace(high.Place, highRpm, lowRpm, CarSoundBank.EngineLength(kind, lower));
            }
            HeardRpm = low.Playing || high.Playing ? revs : 0f;
        }

        /// <summary>The car farther away: one loop for all speeds.</summary>
        private void SimpleEngine(in VehicleSnapshot shown, in VehicleStatus status, float doppler)
        {
            bool on = status.power > 0 && car.EngineOn && !car.EngineStalled;
            float sound = on ? VehicleClientSettings.EngineGain(Own) : 0f;
            if (CarSoundRules.OnBattery(model, shown.speed, shown.rpm, status.charge > 0))
            {
                Motor(engineA, sound, Mathf.Abs(shown.speed), shown.load, doppler);
                return;
            }
            float rpm = Mathf.Max(shown.rpm, voice.idle * 0.85f);
            engineA.Play(CarSoundBank.Engine(kind, SimpleStep, false), sound * voice.loud * ExhaustLoudness * CarSoundRules.EngineVolume(shown.load, rpm / model.redline_rpm),
                CarSoundRules.Pitch(rpm, CarSoundBank.EngineRpm(kind, SimpleStep)) * doppler);
        }

        private void Switched(bool on, bool stalled)
        {
            bool electric = !voice.HasEngine || onBattery > 0.5f;
            float sound = VehicleClientSettings.EngineGain(Own);
            if (stalled && !wasStalled)
            {
                Shot(CarSound.Stall, 0.9f * sound);
            }
            else if (on && !wasOn)
            {
                runsFrom = Time.time + (electric ? 0f : StarterSeconds);
                Shot(electric ? CarSound.ElectricOn : voice.bigStarter ? CarSound.StartBig : CarSound.StartSmall, 0.8f * sound);
            }
            else if (wasOn && !on && !stalled)
            {
                Shot(electric ? CarSound.ElectricOff : voice.bigStarter ? CarSound.StopBig : CarSound.StopSmall, 0.7f * sound);
            }
            wasOn = on;
            wasStalled = stalled;
        }

        private void Turbo(in VehicleSnapshot shown, float sound, float doppler, float dt)
        {
            float wanted = shown.load * Mathf.Clamp01(shown.rpm / model.redline_rpm * 1.4f);
            if (wanted < 0.15f && spool > 0.5f)
            {
                Shot(CarSound.BlowOff, 0.55f * spool * sound);
                spool = 0.2f;
            }
            spool = Mathf.MoveTowards(spool, wanted, dt * (wanted > spool ? 0.9f : 1.6f));
            third.Play(CarSoundBank.Get(CarSound.Turbo), 0.3f * spool * spool * sound, (0.55f + 0.65f * spool) * doppler);
        }

        /// <summary>Off the throttle at high revs the supercar, and every car with a loud exhaust, spits a few times.</summary>
        private void Overrun(in VehicleSnapshot shown, float part, float sound)
        {
            if (!voice.crackle && car.Tuning[TuningPart.Exhaust] != CarTuning.ExhaustLoud)
            {
                return;
            }
            float now = Time.time;
            bool off = shown.load < 0.15f;
            if (off && lastLoad > 0.5f && part > 0.45f)
            {
                crackleUntil = now + 1.3f;
                nextCrackle = now + 0.08f;
            }
            // Only the two ends count: on the way down the throttle passes the middle.
            lastLoad = off || shown.load > 0.5f ? shown.load : lastLoad;
            if (off && now < crackleUntil && now >= nextCrackle)
            {
                crackles++;
                nextCrackle = now + 0.26f + 0.07f * (crackles * 5 % 4);
                Shot(CarSound.CrackleA + crackles % 3, Mathf.Clamp01(1.5f * sound));
            }
        }

        /// <summary>Inside with the windows shut the dull loops play. The change is hidden in a very short dip.</summary>
        private void Muffle(float dt)
        {
            bool wanted = Own && shut > 0.5f;
            muffleFade = Mathf.MoveTowards(muffleFade, wanted == muffled ? 1f : 0f, dt * 14f);
            if (wanted != muffled && muffleFade <= 0f)
            {
                muffled = wanted;
            }
        }
    }
}
