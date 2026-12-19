namespace CityGame.Vehicles
{
    /// <summary>Lamps, horn and siren as the driver switched them; synced to everyone, also late joiners.</summary>
    public static class VehicleLamps
    {
        public const ushort Headlights = 1;
        public const ushort HighBeam = 2;
        public const ushort IndicatorLeft = 4;
        public const ushort IndicatorRight = 8;
        public const ushort Hazards = 16;
        public const ushort Horn = 32;
        /// <summary>Police only: the light bar with the two-tone siren.</summary>
        public const ushort Siren = 64;
        /// <summary>Police only: the light bar with the quieter wail.</summary>
        public const ushort SirenWail = 128;
        /// <summary>The light dial stands on automatic: dipped lights when it is dark and the engine runs.</summary>
        public const ushort Auto = 256;
        public const ushort AnySiren = Siren | SirenWail;
        public const ushort All = Headlights | HighBeam | IndicatorLeft | IndicatorRight | Hazards | Horn | AnySiren | Auto;

        /// <summary>Automatic lights are on from this much night (0 = day, 1 = night; a storm counts as dark).</summary>
        public const float DarkFrom = 0.3f;

        /// <summary>Where the light dial stands: 0 off, 1 dipped, 2 high beam, 3 automatic.</summary>
        public static int LightsOf(ushort lamps)
        {
            return (lamps & Auto) != 0 ? 3 : (lamps & Headlights) == 0 ? 0 : (lamps & HighBeam) != 0 ? 2 : 1;
        }

        /// <summary>The light switch: off, dipped, high beam, automatic, off. The other lamps stay as they are.</summary>
        public static ushort NextLights(ushort lamps)
        {
            int rest = lamps & ~(Headlights | HighBeam | Auto);
            switch (LightsOf(lamps))
            {
                case 0: return (ushort)(rest | Headlights);
                case 1: return (ushort)(rest | Headlights | HighBeam);
                case 2: return (ushort)(rest | Auto);
                default: return (ushort)rest;
            }
        }

        /// <summary>The lamps that really shine: automatic lights worked out for this moment.</summary>
        public static ushort Effective(ushort lamps, float night, bool engineOn)
        {
            return (lamps & Auto) != 0 && engineOn && night >= DarkFrom ? (ushort)(lamps | Headlights) : lamps;
        }

        /// <summary>The siren key or the key for the wail: the same key again is off, the other key changes the sound.</summary>
        public static ushort NextSiren(ushort lamps, bool wail)
        {
            int wanted = wail ? SirenWail : Siren;
            int rest = lamps & ~AnySiren;
            return (ushort)((lamps & wanted) != 0 ? rest : rest | wanted);
        }

        /// <summary>Server: what is left of a driver's wish. Only a police car has a siren; without electrics only the simple lamps work.</summary>
        public static ushort Allowed(ushort wanted, bool police, bool electrics)
        {
            int allowed = police ? wanted : wanted & ~AnySiren;
            return (ushort)(electrics ? allowed : allowed & ~(Headlights | HighBeam | Auto));
        }

        /// <summary>Indicators blink on the server's clock, so every computer blinks in step: 0.36 s on, 0.36 s off.</summary>
        public static bool BlinkOn(double serverTime)
        {
            return serverTime % 0.72d < 0.36d;
        }

        /// <summary>The light bar flashes left and right in turn, also in step everywhere.</summary>
        public static bool BeaconLeft(double serverTime)
        {
            return serverTime % 0.5d < 0.25d;
        }
    }
}
