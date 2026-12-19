using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Tyres, the road, the wind, bumps, scraping along a wall and rolling over.</summary>
    public sealed partial class VehicleAudio
    {
        private const float ProbeInterval = 0.2f;
        private const float BumpInterval = 0.05f;
        /// <summary>Change of the up or down speed, m/s, that is felt as a bump.</summary>
        private const float BumpFrom = 0.55f;

        private RoadKind road;
        private float nextProbe;
        private float nextBumpLook;
        private float bumpLookedAt;
        private float bumpHeight;
        private float bumpSpeed;
        private float quietBumpsUntil;
        private float scrape;
        private float rollTimer;
        private int rollQuarter;

        public RoadKind Road => road;
        public float SquealVolume => squeal.Volume;
        public float WindVolume => wind.Volume;
        public float RoadVolume => roadLoop.Volume;
        public float ScrapeVolume => scrapeLoop.Volume;

        private void Tyres(in VehicleSnapshot shown, float doppler, float dt)
        {
            float speed = Mathf.Abs(shown.speed);
            bool detailed = Own || CarSoundMixer.HighDetail;
            if (Time.time >= nextProbe && speed > 0.5f)
            {
                nextProbe = Time.time + ProbeInterval;
                road = detailed ? CarSoundRules.RoadOf(car.SurfaceBelow()) : RoadKind.Smooth;
            }
            float sound = VehicleClientSettings.RoadSound;
            float rolling = shown.OffWheels ? 0f : sound;
            squeal.Play(CarSoundBank.Get(CarSound.Squeal), 0.75f * rolling * CarSoundRules.SquealVolume(shown.slip, speed, road) * (Own ? Mathf.Lerp(1f, 0.6f, shut) : 1f),
                (0.88f + Mathf.Min(speed / 60f, 0.3f)) * doppler);
            if (detailed)
            {
                CarSound clip = road == RoadKind.Grass ? CarSound.RoadGrass : road == RoadKind.Rough ? CarSound.RoadRough : CarSound.RoadSmooth;
                roadLoop.Play(CarSoundBank.Get(clip), rolling * CarSoundRules.RoadVolume(speed, road) * (Own ? Mathf.Lerp(0.9f, 0.55f, shut) : 0.5f),
                    Mathf.Clamp(0.6f + speed / 35f, 0.6f, 1.7f) * doppler);
            }
            else
            {
                roadLoop.Stop();
            }
            if (Own)
            {
                wind.Play(CarSoundBank.Get(shut > 0.5f ? CarSound.WindShut : CarSound.WindOpen), sound * CarSoundRules.WindVolume(speed, shut), Mathf.Clamp(0.75f + speed / 80f, 0.75f, 1.4f));
                Bump(shown, speed, sound);
            }
            else
            {
                wind.Stop();
            }
            scrape = Mathf.MoveTowards(scrape, shown.Scraping && speed > 1f ? Mathf.Clamp01(0.35f + speed / 18f) : 0f, dt * (shown.Scraping ? 12f : 5f));
            scrapeLoop.Play(CarSoundBank.Get(CarSound.Scrape), 0.8f * scrape * VehicleClientSettings.OtherCarSound, Mathf.Clamp(0.75f + speed / 30f, 0.75f, 1.5f) * doppler);
            Roll(shown, dt);
        }

        /// <summary>A sudden change in how fast the car goes up or down: a kerb, a hole, the end of a slope.</summary>
        private void Bump(in VehicleSnapshot shown, float speed, float sound)
        {
            float now = Time.time;
            if (now < nextBumpLook)
            {
                return;
            }
            float passed = now - bumpLookedAt;
            bool recent = passed > 0f && passed < 0.3f;
            float climbs = recent ? (shown.position.y - bumpHeight) / passed : 0f;
            float jolt = Mathf.Abs(climbs - bumpSpeed);
            bumpHeight = shown.position.y;
            bumpSpeed = climbs;
            bumpLookedAt = now;
            nextBumpLook = now + BumpInterval;
            if (recent && jolt > BumpFrom && jolt < 30f && speed > 1.5f && !shown.OffWheels && now > quietBumpsUntil)
            {
                quietBumpsUntil = now + 0.22f;
                Shot(CarSound.Bump, sound * Mathf.Clamp(jolt / 3f, 0.2f, 1f));
            }
        }

        /// <summary>Rolling over: a thump when it leaves its wheels and again for every side it lands on.</summary>
        private void Roll(in VehicleSnapshot shown, float dt)
        {
            rollTimer = Mathf.Max(0f, rollTimer - dt);
            int quarter = Quarter(shown);
            if (quarter != rollQuarter && quarter != 0 && rollTimer <= 0f)
            {
                rollTimer = 0.35f;
                Shot(CarSound.RollThump, (rollQuarter == 0 ? 1f : 0.75f) * VehicleClientSettings.OtherCarSound);
            }
            rollQuarter = quarter;
        }

        private static int Quarter(in VehicleSnapshot shown)
        {
            return shown.OffWheels ? 1 + Mathf.RoundToInt(Mathf.Repeat(shown.roll, 360f) / 90f) % 4 : 0;
        }
    }
}
