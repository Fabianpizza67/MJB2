using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using CityGame.Rides;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Transit
{
    /// <summary>
    /// A bus in the world. Without a player at the wheel the computer driver of the server moves it; with one, their steps count like those of a bike.
    /// This file: who may do what, and what every computer knows. BusNet.View.cs: how it looks and sounds.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class BusNet : RideNet
    {
        public const string PrefabResource = "Life/Bus";

        private readonly NetworkVariable<byte> number = new NetworkVariable<byte>();
        private readonly NetworkVariable<bool> doors = new NetworkVariable<bool>();
        private readonly NetworkVariable<bool> off = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> next = new NetworkVariable<byte>();
        private readonly NetworkVariable<sbyte> stopped = new NetworkVariable<sbyte>(-1);
        private readonly NetworkVariable<double> start = new NetworkVariable<double>();

        /// <summary>Seconds behind the timetable, in steps of five.</summary>
        private readonly NetworkVariable<short> late = new NetworkVariable<short>();

        private BusEntry entry;
        private float solidIn;

        public override RideSpec Spec => BusBody.Spec;
        public int Number => number.Value;
        public bool Doors => doors.Value;

        /// <summary>"Not in service" on the sign.</summary>
        public bool Off => off.Value;
        public int Next => next.Value;
        public int Stopped => stopped.Value;
        public double LapStart => start.Value;
        public float Late => late.Value;

        /// <summary>The clock of the timetable.</summary>
        public double Now2 => NetworkManager.ServerTime.Time;

        /// <summary>Every bus in the world, on every computer.</summary>
        public static readonly System.Collections.Generic.List<BusNet> All = new System.Collections.Generic.List<BusNet>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetOnPlay()
        {
            All.Clear();
        }

        /// <summary>Server, before Spawn.</summary>
        public void Prepare(BusEntry from)
        {
            entry = from;
            RideState at = BusLine.City.PoseAt(from.pilot.at, 0f, BusBody.Spec);
            at.y = from.at.y;
            PrepareAt(at);
        }

        protected override float EnterReach => 5f;

        protected override IPlayerMount[] MakeMounts()
        {
            IPlayerMount[] made = new IPlayerMount[BusBody.Places];
            made[0] = new BusMount(this, BusBody.Driver, false);
            for (int i = 0; i < BusBody.Seats.Length; i++)
            {
                made[BusBody.FirstSeat + i] = new BusMount(this, BusBody.Seats[i], false);
            }
            for (int i = 0; i < BusBody.Standing.Length; i++)
            {
                made[BusBody.FirstStanding + i] = new BusMount(this, BusBody.Standing[i], true);
            }
            return made;
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                number.Value = (byte)entry.number;
                Share();
            }
            base.OnNetworkSpawn();
            City.peopleStop = true;
            All.Add(this);
            if (!HeadlessMode.Active)
            {
                BeginView();
            }
        }

        public override void OnNetworkDespawn()
        {
            All.Remove(this);
            base.OnNetworkDespawn();
        }

        // ---------------------------------------------------------------- server

        private void Share()
        {
            BusPilot pilot = entry.pilot;
            doors.Value = pilot.doors;
            off.Value = entry.off;
            next.Value = (byte)pilot.next;
            stopped.Value = (sbyte)pilot.stopped;
            start.Value = pilot.start;
            late.Value = (short)(Mathf.RoundToInt(Mathf.Clamp(pilot.Late(Now2), -3000f, 3000f) / 5f) * 5);
        }

        protected override void ServerAlone(float dt)
        {
            if (!LifeWorld.Exists)
            {
                return;
            }
            BusStreet.Asks = Box;
            if (!LifeWorld.Current.Transit.Drive(entry, dt, out RideState pose))
            {
                StepAlone(dt);
                return;
            }
            RideMotion.Ground(ref pose, Now, Spec, City, dt);
            pose.steer = Mathf.Clamp(Mathf.DeltaAngle(BusLine.City.PoseAt(entry.pilot.at, 0f, Spec).yaw, BusLine.City.PoseAt(entry.pilot.at + 4f, 0f, Spec).yaw) * 1.3f, -40f, 40f);
            pose.handled = Now.handled;
            ServerSet(pose);
        }

        protected override void ServerFrame()
        {
            Share();
            // While it passes what is in the way it is not solid, and becomes so again when nobody is inside it.
            bool solid = !entry.pilot.passing || Driver != Nobody;
            if (Box.enabled != solid && (solidIn -= Time.deltaTime) <= 0f)
            {
                solidIn = 0.3f;
                BusStreet.Asks = Box;
                if (!solid || LifeWorld.Current.Transit.Street.Free(Now))
                {
                    SolidRpc(solid);
                    Box.enabled = solid;
                }
            }
        }

        protected override void ServerMoved()
        {
            if (LifeWorld.Exists)
            {
                LifeWorld.Current.Transit.Moved(entry, Now);
            }
        }

        protected override string ServerEnter(ulong client, int place)
        {
            return LifeWorld.Current.Transit.Enter(client, entry);
        }

        protected override string ServerExit(ulong client)
        {
            return LifeWorld.Current.Transit.Exit(client, false);
        }

        protected override RideCommand Allowed(RideCommand command)
        {
            // With open doors the brake is on.
            return doors.Value ? new RideCommand { brake = true, turn = command.turn } : command;
        }

        public void ServerHorn()
        {
            SoundRpc(0);
        }

        public void ServerBeep()
        {
            SoundRpc(1);
        }

        /// <summary>"Next stop": the chime, and the name for everybody on board.</summary>
        public void ServerAnnounce(int stop)
        {
            AnnounceRpc((byte)stop);
        }

        [Rpc(SendTo.Server)]
        private void KeyRpc(byte key, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !LifeWorld.Exists || PlaceOf(sender) < 0)
            {
                return;
            }
            TransitWorld transit = LifeWorld.Current.Transit;
            bool drives = sender == Driver;
            switch ((RideKey)key)
            {
                case RideKey.Bell when drives:
                    ServerHorn();
                    break;
                case RideKey.Lock when drives:
                    Tell(sender, transit.Doors(sender));
                    break;
                case RideKey.Announce when drives:
                    transit.Announce(sender);
                    break;
                case RideKey.Sign when drives:
                    transit.Sign(sender);
                    break;
                case RideKey.Swap when !drives:
                    Tell(sender, transit.Swap(sender));
                    break;
            }
        }

        // ---------------------------------------------------------------- the local player

        public override void LocalKey(RideKey key)
        {
            if (key == RideKey.Exit)
            {
                RequestExit();
                return;
            }
            if (Driver == NetworkManager.LocalClientId ? key != RideKey.Swap && key != RideKey.Lights : key == RideKey.Swap)
            {
                KeyRpc((byte)key);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SolidRpc(bool solid)
        {
            Box.enabled = solid;
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void SoundRpc(byte what)
        {
            if (!HeadlessMode.Active)
            {
                Sound(what == 0 ? BusSounds.Horn : BusSounds.Beep, what == 0 ? 1f : 0.7f);
            }
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void AnnounceRpc(byte stop)
        {
            if (HeadlessMode.Active || Local != this || stop >= BusLine.City.stops.Length)
            {
                return;
            }
            Sound(BusSounds.Chime, 0.8f);
            GameMessages.Show((stopped.Value == stop ? "This is " : "Next stop: ") + BusLine.City.stops[stop].name);
        }
    }
}
