using System;
using System.Collections.Generic;
using System.Reflection;
using CityGame.Characters;
using CityGame.Vehicles;

namespace CityGame.Life
{
    /// <summary>
    /// Server only: puts the "services" and "start" blocks of life.config.json over the prices of other files: fuel and repairs in vehicles.config.json, and the
    /// fees and starting money of characters. The fields have the same names, so they find each other.
    /// </summary>
    public sealed class ServicePrices
    {
        private static readonly FieldInfo[] Own = typeof(ServiceRules).GetFields(BindingFlags.Public | BindingFlags.Instance);
        private readonly LifeConfig config;
        private int seen = -1;

        public ServicePrices(LifeConfig config)
        {
            this.config = config;
            Apply();
        }

        /// <summary>The vehicle numbers were read again: ours go over them again.</summary>
        public void Second()
        {
            if (seen != VehicleConfigStore.Generation)
            {
                Apply();
            }
        }

        public void Apply()
        {
            CharacterSettings.Current.starting_money_cents = config.start.money_cents;
            for (int i = 0; i < Own.Length; i++)
            {
                int cents = (int)Own[i].GetValue(config.services);
                if (cents >= 0)
                {
                    FieldInfo field = Target(Own[i].Name, out object owner);
                    field.SetValue(owner, RuleFields.As(cents, field.FieldType));
                }
            }
            seen = VehicleConfigStore.Generation;
        }

        private static FieldInfo Target(string name, out object owner)
        {
            FieldInfo field = typeof(VehicleEconomyConfig).GetField(name);
            owner = field != null ? (object)VehicleConfigStore.Current.economy : CharacterSettings.Current;
            return field ?? typeof(CharacterSettings).GetField(name);
        }

        /// <summary>All of them as numbers that an admin can change, with what they are now.</summary>
        public List<MoneyNumbers.Entry> Numbers()
        {
            List<MoneyNumbers.Entry> all = new List<MoneyNumbers.Entry>();
            for (int i = 0; i < Own.Length; i++)
            {
                FieldInfo own = Own[i];
                MoneyNumbers.Entry entry = MoneyNumbers.Amount("services_" + MoneyNumbers.Plain(own.Name), own, config.services);
                entry.get = () =>
                {
                    FieldInfo field = Target(own.Name, out object owner);
                    return Convert.ToInt64(field.GetValue(owner)) / 100d;
                };
                all.Add(entry);
            }
            return all;
        }
    }
}
