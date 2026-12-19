using System.Text;
using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The car block in the HUD panel while you sit in a car: the plate, problems (damage, no energy), the lock and the handling level. The
    /// instruments in the car show the rest; with the comfort setting on, the speed and the gear are here too. The text is rebuilt only when a shown number changes, and at most 8 times a second.
    /// </summary>
    public sealed class VehicleHud : MonoBehaviour, IHudSource
    {
        private const float RebuildInterval = 0.125f;

        private readonly StringBuilder builder = new StringBuilder(256);
        private string text;
        private int lastKey = int.MinValue;
        private float lastBuilt;

        public string HudText => text;

        private void OnEnable()
        {
            HudSources.Register(this);
        }

        private void OnDisable()
        {
            HudSources.Unregister(this);
        }

        private void Update()
        {
            VehicleNet car = VehicleNet.LocalVehicle;
            if (car == null)
            {
                text = null;
                lastKey = int.MinValue;
                return;
            }
            VehicleSnapshot shown = car.Shown;
            VehicleStatus status = car.Status;
            int kmh = Mathf.RoundToInt(shown.speed * 3.6f);
            int worst = status.Worst(out byte worstHealth);
            bool readout = VehicleClientSettings.SpeedReadout;
            char gear = shown.GearLetter;
            int key = readout ? kmh * 127 + gear : -1;
            key = key * 31 + (status.fuel == 0 ? 1 : 0) + (status.charge == 0 ? 2 : 0) + status.power * 4 + (status.EngineBroken ? 2048 : 0) + (shown.OffWheels ? 4096 : 0);
            key = key * 31 + worst * 101 + worstHealth;
            key = key * 31 + car.EffectiveLamps;
            key = key * 31 + (car.Locked ? 1 : 0);
            key = key * 31 + status.level;
            key = key * 31 + (car.IsLocalDriver ? 1 : 0);
            if (key == lastKey || Time.unscaledTime - lastBuilt < RebuildInterval && text != null)
            {
                return;
            }
            lastKey = key;
            lastBuilt = Time.unscaledTime;
            Build(car, readout, kmh, gear, status, worst, worstHealth);
        }

        private void Build(VehicleNet car, bool readout, int kmh, char gear, VehicleStatus status, int worst, byte worstHealth)
        {
            VehicleModelConfig model = car.Model;
            builder.Length = 0;
            builder.Append(model.brand).Append(' ').Append(model.name).Append("   ").Append(car.Plate);
            if (readout)
            {
                builder.Append('\n').Append(Mathf.Abs(kmh)).Append(" km/h   ").Append(gear);
            }
            if (car.OffWheels)
            {
                builder.Append("\nThe car is not on its wheels: get out and push it back");
            }
            if (status.EngineBroken)
            {
                builder.Append("\nEngine broken: ask the garage");
            }
            if (worstHealth < 100)
            {
                builder.Append("\nDamage: ").Append(VehicleParts.Names[worst]).Append(' ').Append(worstHealth).Append(" %");
                if (status.power == 0 && !status.EngineBroken && status.fuel > 0 && status.charge > 0)
                {
                    builder.Append(" (engine dead: use a repair kit, ").Append(InputLabels.Key("Vehicle/RepairKit")).Append(')');
                }
            }
            if (status.power == 0 && (model.UsesFuel && status.fuel == 0 && (!model.UsesBattery || status.charge == 0)
                || !model.UsesFuel && status.charge == 0))
            {
                builder.Append("\nOut of energy: push it to a pump or charger");
            }
            int lamps = car.EffectiveLamps;
            if (lamps != 0 || car.Locked)
            {
                builder.Append('\n');
                if ((lamps & VehicleLamps.Headlights) != 0)
                {
                    builder.Append((lamps & VehicleLamps.HighBeam) != 0 ? "High beam  " : "Lights  ");
                }
                if ((lamps & VehicleLamps.Hazards) != 0)
                {
                    builder.Append("Hazards  ");
                }
                else if ((lamps & VehicleLamps.IndicatorLeft) != 0)
                {
                    builder.Append("<- ");
                }
                else if ((lamps & VehicleLamps.IndicatorRight) != 0)
                {
                    builder.Append("-> ");
                }
                if (car.Locked)
                {
                    builder.Append("Locked");
                }
            }
            if (car.IsLocalDriver)
            {
                builder.Append("\nHandling: ").Append(VehicleClientSettings.LevelName(status.level));
            }
            text = builder.ToString();
        }
    }
}
