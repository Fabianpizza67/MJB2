using CityGame.Audio;
using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using CityGame.Rides;
using CityGame.Vehicles;
using CityGame.World;
using CityGame.World.Island;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Bikes
{
    /// <summary>
    /// One bike in the world. Parked it is a still object that does nothing and stops nobody. How it leans, sways and pedals is worked out on every
    /// computer from its speed.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed class BikeNet : RideNet
    {
        public const string PrefabResource = "Life/Bike";
        private const float KnockSpeed = 7f;
        private static readonly Collider[] Hits = new Collider[8];
        private static AudioClip bell;

        /// <summary>Every bike in the world that this computer knows.</summary>
        public static readonly System.Collections.Generic.List<BikeNet> All = new System.Collections.Generic.List<BikeNet>();

        private readonly NetworkVariable<byte> model = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> paint = new NetworkVariable<byte>();
        private readonly NetworkVariable<int> frame = new NetworkVariable<int>();
        private readonly NetworkVariable<int> rent = new NetworkVariable<int>();
        private readonly NetworkVariable<bool> locked = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> lights = new NetworkVariable<bool>();

        private BikeEntry entry;
        private int rentAsked;
        private BikeMount saddle;
        private Transform pedals;
        private GameObject lamps;
        private Light beam;
        private AudioSource sound;
        private float turned;
        private float lean;
        private float foot;
        private float knockIn;
        private string rentText;

        public BikeSpec Kind => BikeSpec.All[Mathf.Min(model.Value, BikeSpec.All.Length - 1)];
        public override RideSpec Spec => Aboard > 1 ? Kind.WithFriend : Kind.ride;
        public bool Rental => frame.Value < 0;
        public int Paint => paint.Value;
        public bool Locked => locked.Value;
        public bool Lights => lights.Value;
        public int Frame => frame.Value;
        public string RentText => rentText ?? (rentText = Economy.Money.Format(rent.Value));

        /// <summary>Server, before Spawn.</summary>
        public void Prepare(BikeEntry from, int rentCents)
        {
            entry = from;
            rentAsked = rentCents;
            PrepareAt(RideState.At(from.at, from.yaw));
        }

        protected override bool MaySleep => true;

        protected override IPlayerMount[] MakeMounts()
        {
            saddle = new BikeMount(transform, true, Kind.sporty);
            return new IPlayerMount[] { saddle, new BikeMount(transform, false, false) };
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                model.Value = (byte)BikeSpec.IndexOf(entry.model);
                paint.Value = (byte)entry.paint;
                frame.Value = (int)entry.id;
                rent.Value = rentAsked;
                locked.Value = entry.locked;
            }
            base.OnNetworkSpawn();
            All.Add(this);
            if (HeadlessMode.Active)
            {
                return;
            }
            GameObject body = IslandWorld.MeshObject(transform, "Bike", BikeMesh.Of(Kind, paint.Value), IslandWorld.Material, true);
            body.layer = CityLayers.Props;
            GameObject crank = IslandWorld.MeshObject(transform, "Pedals", BikeMesh.Pedals, IslandWorld.Material, false);
            crank.layer = CityLayers.DetailSmall;
            crank.transform.localPosition = BikeMesh.Crank;
            pedals = crank.transform;
            lamps = IslandWorld.MeshObject(transform, "Lamps", BikeMesh.Lamps, IslandWorld.Material, false);
            lamps.layer = CityLayers.Props;
            lights.OnValueChanged += OnLights;
            OnLights(false, lights.Value);
        }

        public override void OnNetworkDespawn()
        {
            lights.OnValueChanged -= OnLights;
            All.Remove(this);
            base.OnNetworkDespawn();
        }

        private void OnLights(bool before, bool on)
        {
            if (lamps != null)
            {
                lamps.SetActive(on);
            }
        }

        // ---------------------------------------------------------------- server

        public void ServerLock(bool value)
        {
            locked.Value = value;
        }

        protected override string ServerEnter(ulong client, int place)
        {
            return LifeWorld.Current.Bikes.Enter(client, entry);
        }

        protected override string ServerExit(ulong client)
        {
            return LifeWorld.Current.Bikes.Exit(client, false);
        }

        protected override void ServerMoved()
        {
            entry.at = Now.Position;
            entry.yaw = Now.yaw;
        }

        protected override void ServerAlone(float dt)
        {
            StepAlone(dt);
            if (Now.speed == 0f && lights.Value && Aboard == 0)
            {
                lights.Value = false;
            }
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsServer || Aboard == 0 || (knockIn -= Time.fixedDeltaTime) > 0f)
            {
                return;
            }
            // A car that drives into them fast: they come off, gently.
            knockIn = 0.1f;
            int count = Physics.OverlapBoxNonAlloc(Now.Position + Vector3.up * 0.8f, new Vector3(0.3f, 0.5f, 0.8f), Hits, Now.Rotation, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                RideNet bus = Hits[i].GetComponent<Transit.BusNet>();
                if (bus != null && LifeWorld.Exists && Mathf.Abs(bus.Now.speed) > KnockSpeed)
                {
                    LifeWorld.Current.Bikes.Knock(entry);
                    return;
                }
                VehicleNet car = VehiclePhysicsWorld.IsVehicle(Hits[i]) ? Hits[i].GetComponentInParent<VehicleNet>() : null;
                if (car != null && car.Authority != null && car.Authority.State.velocity.magnitude > KnockSpeed && LifeWorld.Exists)
                {
                    LifeWorld.Current.Bikes.Knock(entry);
                    return;
                }
            }
        }

        [Rpc(SendTo.Server)]
        private void KeyRpc(byte key, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !LifeWorld.Exists)
            {
                return;
            }
            switch ((RideKey)key)
            {
                case RideKey.Bell when sender == Driver:
                    rangAt = Time.time;
                    BellRpc();
                    break;
                case RideKey.Lights when sender == Driver:
                    lights.Value = !lights.Value;
                    break;
                case RideKey.Lock when ServerChecks.CanReach(sender, Box, EnterReach):
                    Tell(sender, LifeWorld.Current.Bikes.ToggleLock(sender, entry));
                    break;
            }
        }

        // ---------------------------------------------------------------- every computer

        private float rangAt = -10f;

        /// <summary>Server: the bell rang just now.</summary>
        public bool Rings => Time.time - rangAt < 0.6f;

        public void RequestLock()
        {
            KeyRpc((byte)RideKey.Lock);
        }

        public override void LocalKey(RideKey key)
        {
            if (key == RideKey.Exit)
            {
                RequestExit();
            }
            else if (key == RideKey.Bell || key == RideKey.Lights || key == RideKey.Lock)
            {
                KeyRpc((byte)key);
            }
        }

        protected override void LocalAboard(bool drives)
        {
            if (drives)
            {
                GameMessages.Show("Brake: S or " + RideControls.Label(RideKey.Swap) + "   Bell: " + RideControls.Label(RideKey.Bell) + "   Lights: " + RideControls.Label(RideKey.Lights) + "   Get off: "
                    + RideControls.Label(RideKey.Exit));
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void BellRpc()
        {
            if (HeadlessMode.Active)
            {
                return;
            }
            if (sound == null)
            {
                sound = CarLoop.Make(gameObject, false, 3f, 45f, 100);
            }
            sound.PlayOneShot(Bell(), 0.9f * GameAudio.Gain(SoundGroup.Effects));
        }

        /// <summary>Two strikes on a small brass bell.</summary>
        public static float[] BellSamples()
        {
            float[] data = new float[(int)(SoundMath.Rate * 0.9f)];
            float[] tones = { 2093f, 4210f, 5630f, 7100f };
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)SoundMath.Rate;
                float late = t - 0.16f;
                for (int k = 0; k < tones.Length; k++)
                {
                    float gain = 0.5f / (k + 1f);
                    data[i] += gain * Mathf.Sin(6.2832f * tones[k] * t) * Mathf.Exp(-t * (6f + k * 5f));
                    data[i] += late > 0f ? gain * Mathf.Sin(6.2832f * tones[k] * 1.01f * late) * Mathf.Exp(-late * (6f + k * 5f)) : 0f;
                }
            }
            return SoundMath.Edges(SoundMath.Level(data, 0.16f), 0.002f, 0.05f);
        }

        private static AudioClip Bell()
        {
            if (bell == null)
            {
                float[] data = BellSamples();
                bell = AudioClip.Create("BikeBell", data.Length, 1, SoundMath.Rate, false);
                bell.SetData(data, 0);
            }
            return bell;
        }

        protected override void Pose(float dt)
        {
            RideState s = Shown;
            float speed = Mathf.Abs(s.speed);
            // Leaning into the turn, a little sway when slow, and more of it with somebody on the back.
            float turning = s.speed * s.speed * Mathf.Tan(s.steer * Mathf.Deg2Rad) / 1.1f;
            float want = -Mathf.Atan(turning / 9.8f) * Mathf.Rad2Deg;
            if (Driver == Nobody)
            {
                want = speed < 0.1f ? 7f : 0f;
            }
            else
            {
                float sway = Aboard > 1 ? 2.6f : 0.9f;
                want += speed < 0.15f ? 3f : Mathf.Sin(Time.time * (2.2f + speed * 0.5f)) * sway * Mathf.Clamp01(1.4f - speed / 9f);
            }
            lean = dt > 0f ? Mathf.Lerp(lean, want, 1f - Mathf.Exp(-6f * dt)) : want;
            transform.SetPositionAndRotation(s.Position, s.Rotation * Quaternion.Euler(0f, 0f, lean));
            if (HeadlessMode.Active || pedals == null || Driver == Nobody)
            {
                return;
            }
            // Backwards the rider walks it: the pedals stand still.
            turned = Mathf.Repeat(turned + Mathf.Max(0f, s.speed) * dt * 62f, 360f);
            foot = Mathf.MoveTowards(foot, speed < 0.35f ? 1f : 0f, dt * 4f);
            pedals.localRotation = Quaternion.Euler(turned, 0f, 0f);
            saddle.Pedal(turned, foot);
            Beam();
        }

        /// <summary>Real light only in front of the local rider: one lamp without shadows.</summary>
        private void Beam()
        {
            bool on = lights.Value && Local == this;
            if (on && beam == null)
            {
                GameObject go = new GameObject("Beam");
                go.transform.SetParent(transform, false);
                go.transform.SetLocalPositionAndRotation(new Vector3(0f, 0.86f, 0.55f), Quaternion.Euler(9f, 0f, 0f));
                beam = go.AddComponent<Light>();
                beam.type = LightType.Spot;
                beam.spotAngle = 62f;
                beam.range = 16f;
                beam.intensity = 9f;
                beam.color = new Color(1f, 0.95f, 0.82f);
                beam.shadows = LightShadows.None;
            }
            if (beam != null && beam.enabled != on)
            {
                beam.enabled = on;
            }
        }
    }
}
