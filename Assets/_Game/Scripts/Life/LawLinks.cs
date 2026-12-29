using CityGame.Characters;
using CityGame.Phones;
using CityGame.Vehicles;
using CityGame.Voice;
using CityGame.World.Interiors;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Server: ties the law to cars, doors, phones, the radio and the cameras along the road. They only know small rules, never this service.</summary>
    public sealed class LawLinks : IDoorLocks
    {
        private readonly LifeWorld life;

        public LawLinks(LifeWorld life)
        {
            this.life = life;
        }

        public void Begin()
        {
            CityDoorsNet.LawLocks = this;
            VehicleService.KeyRule = life.HasCarKey;
            VehicleService.StartRule = life.MayStart;
            VehicleService.HandsRule = Hands;
            VehicleService.DriverRule = client => life.Medical.WhyNoDriving(life.OwnerOf(client));
            VehicleService.NoKeyRule = life.Cars.Theft.NoKey;
            VehicleService.AwayRule = car => life.Cars.Theft.IsAway(car.saved.id);
            VehicleService.EnterInstead = life.Companies.InsteadOfSeat;
            PhoneService.HandsRule = PhoneHands;
            PhoneService.HelpRule = life.Emergency.Dial;
            PlayerPose.Emoted += OnEmote;
            VehicleService.Removed += OnCarGone;
            life.Cars.Begin();
            life.Haul.Begin();
            CharacterLicences.Since = LicenceTicks;
            TrafficEvents.RedLightPassed += OnRed;
            TrafficEvents.SpeedCameraPassed += OnSpeed;
        }

        public void End()
        {
            CityDoorsNet.LawLocks = null;
            VehicleService.KeyRule = null;
            VehicleService.StartRule = null;
            VehicleService.HandsRule = null;
            VehicleService.DriverRule = null;
            VehicleService.NoKeyRule = null;
            VehicleService.AwayRule = null;
            VehicleService.EnterInstead = null;
            PhoneService.HandsRule = null;
            PhoneService.HelpRule = null;
            PlayerPose.Emoted -= OnEmote;
            VehicleService.Removed -= OnCarGone;
            life.Cars.End();
            life.Haul.End();
            CharacterLicences.Since = null;
            TrafficEvents.RedLightPassed -= OnRed;
            TrafficEvents.SpeedCameraPassed -= OnSpeed;
        }

        /// <summary>A few times a second: who has a radio, and whose stolen car is driven by its owner again.</summary>
        public void Tick()
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer player = life.Players[i];
                if (VoiceService.Current != null)
                {
                    VoicePeer peer = VoiceService.Current.PeerOf(player.client);
                    if (peer != null)
                    {
                        peer.radio = player.duty == Jobs.Police && !player.cuffed;
                    }
                }
                if (VehicleService.Exists && VehicleService.Current.SeatOf(player.client, out VehicleEntry car) == 0)
                {
                    life.OwnerDrives(player.owner, car);
                }
            }
        }

        public string WhyShut(ulong clientId, DoorSpec door)
        {
            return life.WhyShut(clientId, door);
        }

        private string Hands(ulong clientId)
        {
            LifePlayer player = life.Player(clientId);
            return player == null ? null : player.pallet ? "Put the pallet down first." : player.cuffed ? "You are handcuffed." : player.downUntil > life.Clock() || life.Medical.Of(player.owner).body.down ? "You are lying on the ground." : null;
        }

        private string PhoneHands(ulong clientId, PhoneOp op)
        {
            LifePlayer player = life.Player(clientId);
            if (player == null)
            {
                return null;
            }
            if (player.cuffed)
            {
                return "You are handcuffed.";
            }
            bool cars = op == PhoneOp.Cars || op == PhoneOp.BrandCars || op == PhoneOp.CarCommand;
            return cars && life.IsDetained(player.owner) ? "The car app does not work in a cell." : null;
        }

        /// <summary>For the ID card.</summary>
        private long LicenceTicks(ulong client)
        {
            System.DateTime? since = life.Cars.LicenceSince(life.OwnerOf(client));
            return since.HasValue ? since.Value.Ticks : 0;
        }

        private void OnEmote(ulong client, byte emote)
        {
            if (emote == CityGame.Characters.Animation.Emotes.Wave)
            {
                life.Hailing.Waved(client);
            }
        }

        private void OnCarGone(VehicleEntry car)
        {
            life.CarGone(car.saved.id);
        }

        private static ulong DriverOf(VehicleEntry car)
        {
            return car.net != null ? car.net.Driver : ulong.MaxValue;
        }

        private void OnRed(long car, int arm, double time)
        {
            VehicleEntry entry = VehicleService.Current.FindId(car);
            if (entry != null)
            {
                life.Town.RedLight(entry, DriverOf(entry));
            }
            // In a driving test the examiner is stricter than a camera.
            if (entry != null && !life.Cars.IsTestCar(entry) && TrafficLights.HasCamera(TrafficLights.Arms[arm].junction))
            {
                Vector2 at = TrafficLights.Arms[arm].centre;
                OffenceEntry offence = life.config.Offence("red_light");
                life.CameraFine(car, entry.saved.ownerAccountId, DriverOf(entry), "red_light", offence != null ? offence.cents : 0,
                    LifeWorld.PlaceName(new Vector3(at.x, 0f, at.y)) + ", " + entry.saved.plate, "Red-light camera");
            }
        }

        private void OnSpeed(long car, int camera, float kmh, int limit, double time)
        {
            VehicleEntry entry = VehicleService.Current.FindId(car);
            if (entry == null || life.Cars.IsTestCar(entry))
            {
                return;
            }
            string street = System.Array.Find(SpeedZones.City.cameras, c => c.id == camera).name;
            life.CameraFine(car, entry.saved.ownerAccountId, DriverOf(entry), "speeding", life.SpeedingCents(kmh, limit),
                street + ", " + entry.saved.plate + ", " + Mathf.RoundToInt(kmh) + " km/h", "Speed camera");
        }
    }
}
