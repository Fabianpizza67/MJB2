using System.Collections.Generic;
using CityGame.Health;
using CityGame.Phones;
using CityGame.Player;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>Fuel and charge use, crash damage, what damage does to driving, and walking players who are hit.</summary>
    public sealed partial class VehicleService
    {
        private const float BigHitCooldown = 0.35f;
        /// <summary>From here a hit is felt: it pushes the other car and ends the cruise control. Damage starts later (min_impact_kmh).</summary>
        private const float FeltFromKmh = 15f;
        private const float PedestrianCooldown = 1.5f;
        /// <summary>Engine running on the spot: litres (or kWh) per hour.</summary>
        private const float IdlePerHour = 0.6f;
        private const float HybridElectricBelow = 50f / 3.6f;
        private const float RestSaveSeconds = 1f;
        private const float FlatTyreSpeed = 0.4f;

        private readonly Dictionary<long, float> pedestrianHits = new Dictionary<long, float>();

        /// <summary>Server, every frame per car: what the simulation reported since the last frame.</summary>
        public void ServerFrame(VehicleNet net, float impact, Vector2 impactLocal, ulong impactOther, float energy, float recovered, float distance, float dt)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return;
            }
            bool running = net.EngineOn;
            if (running || energy > 0f)
            {
                UseEnergy(entry, net, energy, recovered, running ? dt : 0f);
            }
            if (impact > 0f)
            {
                Crash(entry, impact, impactLocal, impactOther);
            }
            if (distance > 0.001f)
            {
                entry.dirty = true;
                entry.idleSeconds = 0f;
            }
            else if (!running && net.Seats.Count == 0)
            {
                // An empty car that rolled on (driver left at speed, pushed, hit) is saved again once it has come to rest.
                float before = entry.idleSeconds;
                entry.idleSeconds += dt;
                if (before < RestSaveSeconds && entry.idleSeconds >= RestSaveSeconds && entry.dirty)
                {
                    Save(entry);
                }
            }
            WatchRollover(entry, impact, dt);
            WatchCargo(entry, dt);
            WatchWater(entry);
            VehicleStatus wanted = StatusOf(entry, net.Status.level);
            net.ServerSetStatus(wanted);
            WatchCabin(entry, dt);
        }

        /// <summary>What the car may do now: power from fuel and engine health, pull and top speed from the wheels.</summary>
        public VehicleStatus StatusOf(VehicleEntry entry, int level)
        {
            VehicleConfig config = VehicleConfigStore.Current;
            VehicleModelConfig model = config.Model(entry.modelIndex);
            SavedVehicle v = entry.saved;
            byte[] parts = v.damage ?? VehicleParts.Full();
            bool hasEnergy = HasEnergy(model, v);
            float engine = parts[VehicleParts.Engine];
            float lossBelow = config.damage.power_loss_below;
            float enginePower = engine <= 0f || v.engineBroken || Drowned(entry) ? 0f : engine >= lossBelow ? 1f : Mathf.Max(0.25f, engine / lossBelow);
            float pull = (parts[VehicleParts.WheelFrontLeft] - parts[VehicleParts.WheelFrontRight]) / 100f * 0.9f;
            if (parts[VehicleParts.Front] < 50)
            {
                pull += (50 - parts[VehicleParts.Front]) / 50f * 0.25f;
            }
            int worstWheel = Mathf.Min(Mathf.Min(parts[VehicleParts.WheelFrontLeft], parts[VehicleParts.WheelFrontRight]),
                Mathf.Min(parts[VehicleParts.WheelRearLeft], parts[VehicleParts.WheelRearRight]));
            // On a rim it still rolls, but not fast.
            float top = worstWheel == 0 ? FlatTyreSpeed : 0.5f + 0.5f * worstWheel / 100f;
            VehicleCondition condition = new VehicleCondition { power = hasEnergy ? enginePower : 0f, pull = Mathf.Clamp(pull, -1f, 1f), topSpeed = top, wornFront = 1f - v.tyreFront * 0.01f, wornRear = 1f - v.tyreRear * 0.01f };
            float fuel = model.UsesFuel && model.fuel_litres > 0f ? v.fuel / model.fuel_litres : 0f;
            float charge = model.UsesBattery && model.battery_kwh > 0f ? v.charge / model.battery_kwh : 0f;
            VehicleStatus status = VehicleStatus.Make(condition, fuel, charge, level, parts);
            status.EngineBroken = v.engineBroken;
            return status;
        }

        public static bool HasEnergy(VehicleModelConfig model, SavedVehicle v)
        {
            switch (model.Energy)
            {
                case EnergyKind.Electric: return v.charge > 0.0001f;
                case EnergyKind.Hybrid: return v.fuel > 0.0001f || v.charge > 0.0001f;
                default: return v.fuel > 0.0001f;
            }
        }

        /// <summary>
        /// Turns the engine's work into litres or kWh. The model's figure per 100 km is what steady driving at 100 km/h uses; everything
        /// else (accelerating, slow traffic, idling) follows from the work the simulation reports.
        /// </summary>
        private void UseEnergy(VehicleEntry entry, VehicleNet net, float joules, float recoveredJoules, float idleSeconds)
        {
            VehicleModelConfig model = net.Model;
            VehicleTuning t = net.Simulator.Tuning;
            SavedVehicle v = entry.saved;
            joules *= t.thirst;
            float v100 = 100f / 3.6f;
            float work100 = (t.dragK * v100 * v100 * v100 + t.rolling * v100) * 3600f;
            float speed = net.Authority.State.velocity.magnitude;
            bool electricNow = model.Energy == EnergyKind.Electric || (model.Energy == EnergyKind.Hybrid && v.charge > 0.0001f && speed < HybridElectricBelow);
            if (model.UsesBattery && model.battery_kwh_per_100km > 0f)
            {
                float joulesPerKwh = work100 / model.battery_kwh_per_100km;
                if (electricNow)
                {
                    v.charge -= joules / joulesPerKwh;
                }
                v.charge += recoveredJoules * 0.5f / joulesPerKwh;
                v.charge = Mathf.Clamp(v.charge, 0f, model.battery_kwh);
            }
            if (model.UsesFuel && !electricNow && model.fuel_l_per_100km > 0f)
            {
                float joulesPerLitre = work100 / model.fuel_l_per_100km;
                v.fuel -= joules / joulesPerLitre + IdlePerHour * idleSeconds / 3600f;
                v.fuel = Mathf.Clamp(v.fuel, 0f, model.fuel_litres);
            }
            entry.dirty = true;
        }

        /// <summary>A hit into the world or another car: damage to the parts on that side, and the other car gets its share and a push.</summary>
        private void Crash(VehicleEntry entry, float impact, Vector2 local, ulong otherId)
        {
            float kmh = impact * 3.6f;
            if (kmh < FeltFromKmh || Time.unscaledTime - entry.lastBigHit < BigHitCooldown)
            {
                return;
            }
            entry.lastBigHit = Time.unscaledTime;
            ApplyHit(entry, kmh, local);
            HurtOccupants(entry.net, kmh);
            if (kmh >= CabinRules.CruiseCrashKmh)
            {
                VehicleCabin cabin = entry.net.Cabin;
                cabin.CruiseOn = false;
                entry.net.ServerSetCabin(cabin);
            }
            VehicleEntry other = otherId != 0 ? FindNetwork(otherId) : null;
            if (other != null && other != entry && other.net != null)
            {
                // The other car is hit from where this one is.
                Vector3 towardUs = entry.net.transform.position - other.net.transform.position;
                Vector3 inOther = other.net.transform.InverseTransformDirection(towardUs);
                Vector2 otherLocal = new Vector2(inOther.x, inOther.z).normalized;
                if (Time.unscaledTime - other.lastBigHit >= BigHitCooldown)
                {
                    other.lastBigHit = Time.unscaledTime;
                    ApplyHit(other, kmh, otherLocal);
                    HurtOccupants(other.net, kmh);
                }
                VehicleNet moved = other.net.Truck != null ? other.net.Truck : other.net;
                if (moved.Seats.Driver != VehicleSeats.Empty && moved != entry.net)
                {
                    Vector3 push = -towardUs;
                    push.y = 0f;
                    float share = entry.net.Model.mass_kg / (entry.net.Model.mass_kg + other.net.Model.mass_kg + (moved != other.net ? moved.Model.mass_kg : 0f));
                    moved.Authority.Push(new Vector2(push.x, push.z).normalized * (impact * share * 0.6f));
                }
                Log(entry.saved.plate + " hit " + other.saved.plate + " at " + kmh.ToString("0") + " km/h.");
            }
        }

        /// <summary>Everybody in a car that hit something hard. Who collapses is taken out of the car, so this works on a copy of the seats.</summary>
        private static void HurtOccupants(VehicleNet net, float kmh)
        {
            float damage = HealthRules.Crash(PlayerConfigStore.Current.health, kmh);
            if (net == null || damage <= 0f)
            {
                return;
            }
            HurtCargo(net, kmh, damage);
            VehicleSeats seats = net.Seats;
            VehicleCabin belts = net.Cabin;
            float factor = VehicleConfigStore.Current.damage.seatbelt_injury_factor;
            for (int i = 0; i < VehicleSeats.Max; i++)
            {
                if (seats[i] != VehicleSeats.Empty)
                {
                    PlayerHealth.Hurt(seats[i], CabinRules.Injury(damage, belts.Belted(i), factor), "a car crash at " + kmh.ToString("0") + " km/h");
                }
            }
        }

        /// <summary>Takes health from the part groups facing the hit. Public for the self-tests.</summary>
        public void ApplyHit(VehicleEntry entry, float kmh, Vector2 local)
        {
            DamageConfig d = VehicleConfigStore.Current.damage;
            float points = Mathf.Max(0f, kmh - d.min_impact_kmh) * d.points_per_kmh;
            if (points <= 0f)
            {
                return;
            }
            byte[] parts = entry.saved.damage;
            bool front = local.y > 0.5f;
            bool rear = local.y < -0.5f;
            bool left = local.x < -0.5f;
            bool right = local.x > 0.5f;
            if (front)
            {
                Hurt(parts, VehicleParts.Front, points);
                Hurt(parts, VehicleParts.Engine, points * 0.6f);
                Hurt(parts, VehicleParts.WheelFrontLeft, points * (left ? 0.5f : 0.2f));
                Hurt(parts, VehicleParts.WheelFrontRight, points * (right ? 0.5f : 0.2f));
            }
            if (rear)
            {
                Hurt(parts, VehicleParts.Rear, points);
                Hurt(parts, VehicleParts.Engine, points * 0.1f);
                Hurt(parts, VehicleParts.WheelRearLeft, points * (left ? 0.4f : 0.15f));
                Hurt(parts, VehicleParts.WheelRearRight, points * (right ? 0.4f : 0.15f));
            }
            if (left)
            {
                Hurt(parts, VehicleParts.Left, points);
                Hurt(parts, front ? VehicleParts.WheelFrontLeft : VehicleParts.WheelRearLeft, points * 0.35f);
            }
            if (right)
            {
                Hurt(parts, VehicleParts.Right, points);
                Hurt(parts, front ? VehicleParts.WheelFrontRight : VehicleParts.WheelRearRight, points * 0.35f);
            }
            if (!front && !rear && !left && !right)
            {
                Hurt(parts, VehicleParts.Front, points * 0.5f);
            }
            if (kmh >= d.lights_break_kmh && (front || rear))
            {
                Hurt(parts, VehicleParts.Lights, points * 1.5f);
            }
            if (kmh >= d.glass_breaks_kmh)
            {
                Hurt(parts, VehicleParts.Windows, points * 1.2f);
                HurtWindows(parts, points, front, rear, left, right);
            }
            entry.dirty = true;
            LoseParts(entry, kmh, front || (!rear && !left && !right), rear, left, right);
            if (entry.net != null)
            {
                entry.net.ServerSetStatus(StatusOf(entry, entry.net.Status.level));
            }
        }

        private static void Hurt(byte[] parts, int part, float points)
        {
            parts[part] = (byte)Mathf.Clamp(Mathf.RoundToInt(parts[part] - points), 0, 100);
        }

        /// <summary>The car touched walking players: push them out of its way and, above walking pace, hurt them.</summary>
        public void PedestriansTouched(VehicleNet net, VehicleSimulator sim)
        {
            VehicleEntry entry = Find(net);
            if (entry == null)
            {
                return;
            }
            DamageConfig d = VehicleConfigStore.Current.damage;
            float kmh = sim.Tuning != null ? net.Authority.State.SpeedKmh : 0f;
            for (int i = 0; i < sim.PedestrianCount; i++)
            {
                NetworkObject victim = FindPlayerObject(sim.Pedestrians[i]);
                if (victim == null || victim.GetComponent<PlayerController>() == null || victim.GetComponent<PlayerController>().Mount != null)
                {
                    continue;
                }
                ulong clientId = victim.OwnerClientId;
                long key = (long)(clientId * 100003UL) ^ entry.saved.id;
                if (pedestrianHits.TryGetValue(key, out float at) && Time.unscaledTime - at < PedestrianCooldown)
                {
                    continue;
                }
                pedestrianHits[key] = Time.unscaledTime;
                PushAside(net, victim);
                PlayerHealth.Hurt(clientId, HealthRules.CarHit(PlayerConfigStore.Current.health, kmh), "hit by a car at " + kmh.ToString("0") + " km/h");
                if (kmh < d.pedestrian_hurt_kmh)
                {
                    continue;
                }
                bool hospital = kmh >= d.pedestrian_hospital_kmh;
                Log(entry.saved.plate + " hit " + NameOf(clientId) + " at " + kmh.ToString("0") + " km/h" + (hospital ? " (hard)." : "."));
                PlayerMessages.Send(clientId, "You were hit by a car (" + kmh.ToString("0") + " km/h).");
                PedestrianHit?.Invoke(clientId, kmh, hospital);
                HitSomebody?.Invoke(entry, kmh);
            }
        }

        /// <summary>Moves a walking player out of the car's box, to the side they are on.</summary>
        private static void PushAside(VehicleNet net, NetworkObject victim)
        {
            Vector3 origin = Footprint(net, out Quaternion heading);
            Vector3 local = Quaternion.Inverse(heading) * (victim.transform.position - origin);
            float side = local.x >= 0f ? 1f : -1f;
            float half = net.Model.width * 0.5f + 0.75f;
            Vector3 target = origin + heading * new Vector3(side * half, 0f, Mathf.Clamp(local.z, -net.Model.length * 0.5f, net.Model.length * 0.5f));
            if (!Free(target, out Vector3 ground))
            {
                target = origin + heading * new Vector3(-side * half, 0f, local.z);
                if (!Free(target, out ground))
                {
                    ground = victim.transform.position + heading * new Vector3(0f, 0f, net.Model.length + 1f);
                }
            }
            victim.GetComponent<PlayerController>().ServerTeleport(ground, victim.transform.eulerAngles.y);
        }

        private static NetworkObject FindPlayerObject(ulong networkId)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.SpawnManager == null)
            {
                return null;
            }
            return manager.SpawnManager.SpawnedObjects.TryGetValue(networkId, out NetworkObject found) && found.IsPlayerObject ? found : null;
        }
    }
}
