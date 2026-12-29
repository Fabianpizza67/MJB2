using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using CityGame.Player.Deck;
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
    public sealed partial class BusNet : RideNet, IDeck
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
        private BusMount mountOfDriver;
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
            made[0] = mountOfDriver = new BusMount(this, BusBody.Driver, true);
            for (int i = 0; i < BusBody.Seats.Length; i++)
            {
                made[BusBody.FirstSeat + i] = new BusMount(this, BusBody.Seats[i]);
            }
            Shape = BusDeck.Make();
            Uses = new DeckUse[BusBody.Seats.Length];
            for (int i = 0; i < Uses.Length; i++)
            {
                int seat = BusBody.FirstSeat + i;
                Uses[i] = new DeckUse(seat, BusBody.Seats[i] + new Vector3(0f, 0.62f, -0.05f), new Vector3(0.42f, 1.05f, 0.56f), () => Rider(seat) == Nobody ? "E: Sit down" : null);
            }
            for (int i = 0; i < BusBody.Walkers; i++)
            {
                made[BusBody.FirstStanding + i] = new DeckMount(this, BusDeck.Start(Vector3.zero, false), 0f);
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
            person?.Leave();
            base.OnNetworkDespawn();
        }

        // ---------------------------------------------------------------- walking around inside

        public Transform DeckRoot => transform;
        public DeckShape Shape { get; private set; }
        public byte DeckId => (byte)(1 + NetworkObjectId % 255);
        public DeckUse[] Uses { get; private set; }
        public Vector3 DeckExit => mountOfDriver.ExitSpot;

        /// <summary>Somebody starts to walk: inside the door they stood at, or beside the seat they leave.</summary>
        protected override void Placing(PlayerController rider, int place)
        {
            if (place < BusBody.FirstStanding || rider.OnDeck != null && rider.OnDeck.Deck == (IDeck)this)
            {
                return;
            }
            DeckMount mount = (DeckMount)MountAt(place);
            bool seated = rider.Mount != null && rider.Mount.Vehicle == transform;
            mount.Start = BusDeck.Start(transform.InverseTransformPoint(seated ? rider.Mount.SeatPosition : rider.transform.position), seated);
            mount.StartYaw = seated ? Mathf.DeltaAngle(0f, rider.transform.eulerAngles.y - transform.eulerAngles.y) : -90f;
        }

        public void LocalUse(int id)
        {
            SitRpc((byte)id);
        }

        [Rpc(SendTo.Server)]
        private void SitRpc(byte seat, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            PlayerController player = ControllerOf(sender);
            DeckUse use = DeckMount.Find(this, seat);
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !LifeWorld.Exists || use == null || PlaceOf(sender) < BusBody.FirstStanding || player == null
                || use.Distance(player.DeckState.position + Vector3.up) > 2.4f)
            {
                return;
            }
            Tell(sender, LifeWorld.Current.Transit.Sit(sender, seat));
        }

        /// <summary>Out of an open door.</summary>
        public void ServerOverboard(ulong client, Vector3 local)
        {
            Tell(client, LifeWorld.Exists ? LifeWorld.Current.Transit.Exit(client, !doors.Value) : null);
        }

        /// <summary>Server: how far to the front somebody walks now, or null.</summary>
        public float? WalksAt(ulong client)
        {
            PlayerController player = ControllerOf(client);
            return player != null && player.OnDeck != null ? player.DeckState.position.z : (float?)null;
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
            BusDeck.Doors(Shape, doors.Value);
            // While it passes what is in the way it is not solid, and becomes so again when nobody is inside it.
            bool solid = entry.pilot.Solid || Driver != Nobody;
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

        private float hornAt = -10f;

        /// <summary>Server: the horn sounded just now.</summary>
        public bool Honks => Time.time - hornAt < 0.6f;

        public void ServerHorn()
        {
            hornAt = Time.time;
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
