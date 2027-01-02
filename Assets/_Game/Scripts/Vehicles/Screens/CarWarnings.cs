using System;
using CityGame.Phones.UI;
using UnityEngine;

namespace CityGame.Vehicles.Screens
{
    /// <summary>The small lights in the instruments. The numbers are bits of <see cref="CarWarnings.Of"/>.</summary>
    [Flags]
    public enum CarWarning : ushort
    {
        None = 0,
        Left = 1,
        LowEnergy = 2,
        Damage = 4,
        Seatbelt = 8,
        Lights = 16,
        HighBeam = 32,
        Hazards = 64,
        Engine = 128,
        Cruise = 256,
        Locked = 512,
        Right = 1024,
        /// <summary>No lamp of its own: the engine lamp turns red.</summary>
        EngineBroken = 2048,
        /// <summary>The parking brake lamp (red, like the brake warning on a real dashboard).</summary>
        Handbrake = 4096,
        /// <summary>The driving aids work (blinking), or are switched off (always on).</summary>
        Abs = 8192,
        Traction = 16384,
        /// <summary>The tyres are nearly worn out.</summary>
        Tyres = 32768
    }

    /// <summary>Which warning lights are on, the same in every tier, and how they are drawn.</summary>
    public static class CarWarnings
    {
        public const int LowPercent = 12;
        public const int DamagePercent = 60;
        private const int Lamps = 15;
        /// <summary>The bit that has no lamp of its own (<see cref="CarWarning.EngineBroken"/>): lamp numbers after it are one bit higher.</summary>
        private const int SkippedBit = 11;

        private static readonly string[] Icons = { "left", "fuel", "damage", "belt", "lamp", "lamp", "hazard", "engine", "cruise", "lock", "right", "parking", "abs", "traction", "tyre" };
        private static readonly Color Green = new Color(0.25f, 0.9f, 0.4f);
        private static readonly Color Amber = new Color(1f, 0.65f, 0.15f);
        private static readonly Color Red = new Color(1f, 0.25f, 0.2f);
        private static readonly Color Blue = new Color(0.35f, 0.6f, 1f);
        private static readonly Color[] Colours = { Green, Amber, Amber, Red, Green, Blue, Red, Amber, Green, Red, Green, Red, Amber, Amber, Amber };
        private static readonly Color Dark = new Color(1f, 1f, 1f, 0.07f);

        /// <summary>The lights that should be on. Blinking ones are left out here: <paramref name="blink"/> says whether they are in their lit half.</summary>
        public static CarWarning Of(in VehicleCabin cabin, in VehicleStatus status, ushort missing, ushort lamps, bool locked, bool fuel, bool battery, int seat, bool blink)
        {
            CarWarning on = CarWarning.None;
            bool hazards = (lamps & VehicleLamps.Hazards) != 0;
            if (blink && (hazards || (lamps & VehicleLamps.IndicatorLeft) != 0))
            {
                on |= CarWarning.Left;
            }
            if (blink && (hazards || (lamps & VehicleLamps.IndicatorRight) != 0))
            {
                on |= CarWarning.Right;
            }
            if (blink && hazards)
            {
                on |= CarWarning.Hazards;
            }
            if (fuel && status.fuel <= LowPercent && (!battery || status.charge <= LowPercent) || !fuel && battery && status.charge <= LowPercent)
            {
                on |= CarWarning.LowEnergy;
            }
            status.Worst(out byte worst);
            if (worst < DamagePercent || missing != 0)
            {
                on |= CarWarning.Damage;
            }
            if (status.Part(VehicleParts.Engine) < DamagePercent || !cabin.EngineOn)
            {
                // Like a real car: it also shows while the engine is not running.
                on |= CarWarning.Engine;
            }
            if (status.EngineBroken)
            {
                on |= CarWarning.Engine | CarWarning.EngineBroken;
            }
            if (status.TyresWorn)
            {
                on |= CarWarning.Tyres;
            }
            if (!cabin.Belted(seat))
            {
                on |= CarWarning.Seatbelt;
            }
            if ((lamps & VehicleLamps.HighBeam) != 0)
            {
                on |= CarWarning.HighBeam;
            }
            else if ((lamps & VehicleLamps.Headlights) != 0)
            {
                on |= CarWarning.Lights;
            }
            if (cabin.CruiseOn)
            {
                on |= CarWarning.Cruise;
            }
            if (locked)
            {
                on |= CarWarning.Locked;
            }
            if (cabin.Handbrake)
            {
                on |= CarWarning.Handbrake;
            }
            return on;
        }

        /// <summary>The lamps of the driving aids: blinking while they work, steadily on while they are switched off.</summary>
        public static CarWarning Aids(bool abs, bool traction, bool off, bool blink)
        {
            return off ? CarWarning.Abs | CarWarning.Traction : blink ? (abs ? CarWarning.Abs : CarWarning.None) | (traction ? CarWarning.Traction : CarWarning.None) : CarWarning.None;
        }

        /// <summary>The whole row; lights that are off stay faintly visible, like behind dark glass.</summary>
        public static void Draw(PhoneUi ui, Rect row, CarWarning on)
        {
            float step = row.width / Lamps;
            float size = Mathf.Min(row.height, step - 1f);
            for (int i = 0; i < Lamps; i++)
            {
                int bit = i < SkippedBit ? i : i + 1;
                bool lit = ((int)on & (1 << bit)) != 0;
                Color colour = 1 << i == (int)CarWarning.Engine && (on & CarWarning.EngineBroken) != 0 ? Red : Colours[i];
                ui.Picture(new Rect(row.x + step * (i + 0.5f) - size * 0.5f, row.center.y - size * 0.5f, size, size), PhoneIcons.Get(Icons[i]), lit ? colour : Dark);
            }
        }
    }
}
