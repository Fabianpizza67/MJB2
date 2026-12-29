using CityGame.Core;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    public enum VehicleSignal : byte
    {
        /// <summary>The owner looks for the car: the lights flash and the horn sounds once.</summary>
        Find = 0,
        /// <summary>The car warms up: a little white vapour at the back.</summary>
        Heat = 1,
        /// <summary>Somebody broke in: the horn and the lights, over and over.</summary>
        Alarm = 2
    }

    /// <summary>Short effects the server sends to everybody. They do not change the lamps the driver chose.</summary>
    public sealed partial class VehicleNet
    {
        private const float FindSeconds = 3f;
        private const float HonkSeconds = 0.35f;
        public const float AlarmSeconds = 24f;
        private const float FlashSeconds = 0.3f;
        private const float VapourSeconds = 6f;

        private float findStart = float.NegativeInfinity;
        private float alarmStart = float.NegativeInfinity;
        private ParticleSystem vapour;
        private float vapourUntil;

        /// <summary>The lamps as they look and sound right now: the driver's choice plus a short signal.</summary>
        public ushort ShownLamps
        {
            get
            {
                VehicleNet truck = Truck;
                if (truck != null)
                {
                    // Its lamps are on the wire of the truck.
                    return (ushort)(truck.ShownLamps & ~(VehicleLamps.Horn | VehicleLamps.AnySiren));
                }
                float rings = Time.unscaledTime - alarmStart;
                if (rings <= AlarmSeconds)
                {
                    bool on = Mathf.Repeat(rings, 1f) < 0.5f;
                    int all = VehicleLamps.IndicatorLeft | VehicleLamps.IndicatorRight | (on ? VehicleLamps.Headlights | VehicleLamps.Horn : 0);
                    return (ushort)(lamps.Value & ~(VehicleLamps.Headlights | VehicleLamps.HighBeam) | all);
                }
                float since = Time.unscaledTime - findStart;
                if (since > FindSeconds)
                {
                    return EffectiveLamps;
                }
                int shown = lamps.Value & ~(VehicleLamps.Headlights | VehicleLamps.HighBeam);
                shown |= Mathf.Repeat(since, 2f * FlashSeconds) < FlashSeconds ? VehicleLamps.Headlights : 0;
                return (ushort)(shown | VehicleLamps.IndicatorLeft | VehicleLamps.IndicatorRight | (since < HonkSeconds ? VehicleLamps.Horn : 0));
            }
        }

        public bool IsSignalling => Time.unscaledTime - findStart <= FindSeconds || Time.unscaledTime - alarmStart <= AlarmSeconds;

        public bool HasVapour => Time.unscaledTime < vapourUntil;

        public void ServerSignal(VehicleSignal signal)
        {
            if (IsServer && IsSpawned)
            {
                SignalRpc(signal);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SignalRpc(VehicleSignal signal)
        {
            if (signal == VehicleSignal.Find)
            {
                findStart = Time.unscaledTime;
                return;
            }
            if (signal == VehicleSignal.Alarm)
            {
                alarmStart = Time.unscaledTime;
                return;
            }
            vapourUntil = Time.unscaledTime + VapourSeconds;
            if (vapour == null && !HeadlessMode.Active)
            {
                VehicleMaterials materials = VehicleMaterials.Get();
                vapour = VehicleSmoke.Create(visualRoot, new Vector3(0.35f, 0.3f, -box.size.z * 0.5f), materials != null ? materials.smoke : null);
                ParticleSystem.MainModule main = vapour.main;
                main.startColor = new Color(0.95f, 0.96f, 1f, 0.35f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.3f);
            }
        }

        private Vector3 lastPlace;

        /// <summary>A car that drives or falls into the water splashes and leaves a wake until it has gone under.</summary>
        private void Splash()
        {
            Vector3 at = Shown.position;
            float dt = Mathf.Max(Time.deltaTime, 0.001f);
            Vector3 way = (at - lastPlace) / dt;
            lastPlace = at;
            float level = World.MapLayout.WaterLevel;
            if (at.y < level + 0.1f && at.y > level - 1.5f && way.sqrMagnitude < 3600f)
            {
                World.Coast.WaterEffects.Touch(GetInstanceID(), World.Coast.WaterThing.Car, at, way, box.size.x, -way.y);
            }
        }

        private void UpdateVapour()
        {
            if (vapour != null)
            {
                ParticleSystem.EmissionModule emission = vapour.emission;
                emission.enabled = HasVapour;
            }
        }
    }
}
