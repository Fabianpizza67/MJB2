using System.Text;
using CityGame.Core;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The car block in the HUD panel while you sit in a car: speed in km/h, gear, fuel and/or charge, the worst damage, lamps, lock and
    /// handling level. The text is rebuilt only when a shown number changes, and at most 8 times a second.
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
            int worst = 0;
            byte worstHealth = 100;
            for (int i = 0; i < VehicleParts.Count; i++)
            {
                byte health = status.Part(i);
                if (health < worstHealth)
                {
                    worstHealth = health;
                    worst = i;
                }
            }
            int key = kmh;
            key = key * 31 + shown.gear;
            key = key * 31 + status.fuel;
            key = key * 31 + status.charge;
            key = key * 31 + worst * 101 + worstHealth;
            key = key * 31 + car.Lamps;
            key = key * 31 + (car.Locked ? 1 : 0);
            key = key * 31 + status.level;
            key = key * 31 + (car.IsLocalDriver ? 1 : 0);
            if (key == lastKey || Time.unscaledTime - lastBuilt < RebuildInterval && text != null)
            {
                return;
            }
            lastKey = key;
            lastBuilt = Time.unscaledTime;
            Build(car, kmh, shown.gear, status, worst, worstHealth);
        }

        private void Build(VehicleNet car, int kmh, sbyte gear, VehicleStatus status, int worst, byte worstHealth)
        {
            VehicleModelConfig model = car.Model;
            builder.Length = 0;
            builder.Append(model.brand).Append(' ').Append(model.name).Append("   ").Append(car.Plate);
            builder.Append('\n').Append(kmh).Append(" km/h   ");
            if (gear < 0)
            {
                builder.Append('R');
            }
            else if (gear == 0)
            {
                builder.Append('N');
            }
            else
            {
                builder.Append(gear);
            }
            if (model.UsesFuel)
            {
                builder.Append("\nFuel   ").Append(status.fuel).Append(" %");
            }
            if (model.UsesBattery)
            {
                builder.Append(model.UsesFuel ? "   Battery   " : "\nBattery   ").Append(status.charge).Append(" %");
            }
            if (worstHealth < 100)
            {
                builder.Append("\nDamage: ").Append(VehicleParts.Names[worst]).Append(' ').Append(worstHealth).Append(" %");
                if (status.power == 0 && status.fuel > 0 && status.charge > 0)
                {
                    builder.Append(" (engine dead: use a repair kit, J)");
                }
            }
            if (status.power == 0 && (model.UsesFuel && status.fuel == 0 && (!model.UsesBattery || status.charge == 0)
                || !model.UsesFuel && status.charge == 0))
            {
                builder.Append("\nOut of energy: push it to a pump or charger");
            }
            int lamps = car.Lamps;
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
