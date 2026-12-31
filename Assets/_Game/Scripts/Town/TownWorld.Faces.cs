using CityGame.Characters;
using CityGame.Life;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Town
{
    /// <summary>
    /// How well the police know somebody again. They look for the car and the clothes they saw last. Whoever changes one of those while nobody looks is only
    /// known from close by, and is given up sooner.
    /// </summary>
    public sealed partial class TownWorld
    {
        private const float FaceMetres = 18f;
        private const float OnFootNow = 45f;
        private const float ParkedDark = 35f;
        private const float DisguiseHelps = 0.6f;

        private static long CarOf(ulong client)
        {
            return VehicleService.Exists && VehicleService.Current.SeatOf(client, out VehicleEntry car) >= 0 ? car.saved.id : 0;
        }

        private static int ClothesOf(ulong client)
        {
            CharacterEntry entry = CharacterService.Exists ? CharacterService.Current.Find(client) : null;
            if (entry == null)
            {
                return 0;
            }
            CharacterLooks l = entry.record.looks;
            return 1 + l.top + (l.bottom << 8) + (l.shoes << 16) + (l.uniform << 24) ^ (l.clothes.Plain.GetHashCode() & ~1);
        }

        /// <summary>Nobody sees them: did they change car or clothes?</summary>
        private void Disguise(TownCase c, double now)
        {
            if (now - c.seenAt < 2d)
            {
                return;
            }
            long car = CarOf(c.client);
            c.disguised = car != 0 && car != c.carSeen || ClothesOf(c.client) != c.clothesSeen;
        }

        /// <summary>Somebody sees them: from now on they look for this car and these clothes.</summary>
        private void Known(TownCase c, LifePlayer p, double now)
        {
            if (c.disguised)
            {
                c.disguised = false;
                life.Tell(p.client, "They recognise you!");
            }
            if (now - c.seenAt > 1d || c.carSeen == 0)
            {
                c.carSeen = CarOf(c.client);
                c.clothesSeen = ClothesOf(c.client);
            }
        }

        /// <summary>From how far they see somebody they are after.</summary>
        private float SightOf(TownCase c, bool drives, double now)
        {
            float metres = drives ? SeesDriver : SeesWalker;
            if (now - c.seenAt < 2d)
            {
                return metres;
            }
            if (c.disguised)
            {
                return FaceMetres;
            }
            if (!drives)
            {
                return c.carSeen != 0 ? OnFootNow : metres;
            }
            return c.stands > 3f && Dark(c.client) ? ParkedDark : metres;
        }

        /// <summary>A car between the others with its lamps and engine off.</summary>
        private static bool Dark(ulong client)
        {
            return VehicleService.Exists && VehicleService.Current.SeatOf(client, out VehicleEntry car) >= 0 && car.net != null && !car.net.EngineOn
                && (car.net.Lamps & VehicleLamps.Headlights) == 0;
        }

        /// <summary>Somebody who is still searched for later: is this the car, or are these the clothes, that they remember?</summary>
        private static bool Remembers(Eyed e, ulong client, bool drives)
        {
            return drives ? e.searchedCar == CarOf(client) : e.searchedClothes == ClothesOf(client);
        }
    }
}
