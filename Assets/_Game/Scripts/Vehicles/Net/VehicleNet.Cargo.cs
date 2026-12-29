using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using CityGame.Player.Deck;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// The back of a delivery van, a truck or a closed trailer: two doors that really open, the crates that are loaded, and people who ride there between them. They stand on their
    /// own feet and nothing holds them. What happens to them is decided in VehicleService.Cargo.cs.
    /// </summary>
    public sealed partial class VehicleNet : IDeck
    {
        private const int DoorUse = 1;
        private const int CrateUse = 2;
        private const float CountSeconds = 0.7f;

        private readonly NetworkVariable<VehicleSeats> cargo = new NetworkVariable<VehicleSeats>(VehicleSeats.None);
        private readonly NetworkVariable<bool> rearOpen = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> crates = new NetworkVariable<byte>();
        private readonly NetworkVariable<byte> crateRoom = new NetworkVariable<byte>();

        private DeckMount[] cargoMounts;
        private VehicleSeats appliedCargo = VehicleSeats.None;
        private int shapeCrates = -1;
        private bool shapeOpen;
        private bool hasCargo;
        private float countIn;
        private GameObject back;
        private CargoBack open;
        private CargoPrompts words;

        /// <summary>Who rides in the back.</summary>
        public VehicleSeats Cargo => cargo.Value;
        public bool RearOpen => rearOpen.Value || HasCargoSpace && VehicleLooseParts.Has(missingParts.Value, VehicleLooseParts.Boot);
        public int Crates => crates.Value;

        /// <summary>How many pallets of a job stand in it.</summary>
        public int Pallets => haul.Value.look == LoadLook.Pallets || haul.Value.look == LoadLook.Food ? haul.Value.count : 0;

        /// <summary>How many crates fit now, in every kind of vehicle. 0 when none do.</summary>
        public int CrateRoom => crateRoom.Value;

        /// <summary>A car with a boot for loose things.</summary>
        public bool HasBoot => BootWorld.HasBoot(Model);

        /// <summary>What E does with crates at the back now, or null.</summary>
        public string CargoText => (words = words ?? new CargoPrompts(this)).Now;
        public bool HasCargoSpace => hasCargo;

        /// <summary>The van the local player rides in the back of, or null.</summary>
        public static VehicleNet LocalCargo { get; private set; }

        public Transform DeckRoot => visualRoot;
        public DeckShape Shape { get; private set; }
        public byte DeckId => (byte)(1 + NetworkObjectId % 255);
        public DeckUse[] Uses { get; private set; }
        public Vector3 DeckExit => visualRoot.TransformPoint(new Vector3(0f, 0.1f, VanCargo.Rear(Model) - 0.8f));

        private void BeginCargo()
        {
            hasCargo = VanCargo.Has(Model);
            float rear = VanCargo.Rear(Model);
            if (!hasCargo)
            {
                if (!HeadlessMode.Active)
                {
                    back = new GameObject("Back");
                    back.transform.SetParent(transform, false);
                    open = back.AddComponent<CargoBack>();
                    open.Set(this, new Vector3(0f, 0.95f, rear - 0.12f), new Vector3(Model.width, 1.5f, 0.5f));
                }
                return;
            }
            CargoRoom room = CargoRoom.Of(Model);
            Shape = VanCargo.Shape(Model);
            Uses = new[]
            {
                new DeckUse(DoorUse, new Vector3(0f, (room.floor + room.doorTop) * 0.5f, rear), new Vector3(room.doorHalf * 2f + 0.1f, room.doorTop - room.floor + 0.1f, 0.12f), () => RearOpen ? "E: Close the back doors" : "E: Open the back doors"),
                new DeckUse(CrateUse, new Vector3(0f, room.floor + 0.24f * room.levels, room.front - 1.24f), new Vector3(1.86f, 0.5f * room.levels, 2.4f), () => Crates > 0 ? "E: Step out with a crate (" + Crates + " inside)" : null)
            };
            cargoMounts = new DeckMount[VanCargo.MostPeople];
            for (int i = 0; i < cargoMounts.Length; i++)
            {
                cargoMounts[i] = new DeckMount(this, VanCargo.Start(Model, i), 0f);
            }
            if (!HeadlessMode.Active)
            {
                back = new GameObject("Back");
                back.transform.SetParent(transform, false);
                back.AddComponent<VanBack>().Set(this, new Vector3(0f, (0.5f + room.doorTop) * 0.5f, rear - 0.1f), new Vector3(room.doorHalf * 2f + (room.tall ? 0f : 0.7f), room.doorTop - 0.42f, 0.24f));
            }
            RefreshShape();
        }

        private void EndCargo()
        {
            ApplyCargo(VehicleSeats.None);
            if (LocalCargo == this)
            {
                LocalCargo = null;
            }
        }

        private void RefreshShape()
        {
            int now = crates.Value | Pallets << 8;
            if (shapeCrates != now)
            {
                shapeCrates = now;
                VanCargo.Crates(Shape, Model, crates.Value, Pallets);
            }
            if (shapeOpen != RearOpen)
            {
                shapeOpen = RearOpen;
                DoorSound();
            }
            VanCargo.Doors(Shape, shapeOpen);
        }

        /// <summary>Every frame, before people move.</summary>
        private void UpdateCargo()
        {
            if (IsServer && (countIn -= Time.deltaTime) <= 0f)
            {
                countIn = CountSeconds;
                if (LifeWorld.Exists && VehicleService.Exists)
                {
                    VehicleEntry entry = VehicleService.Current.Find(this);
                    crates.Value = (byte)(entry != null ? Mathf.Min(LifeWorld.Current.Freight.InVehicle(entry.saved.id), 255) : 0);
                    crateRoom.Value = (byte)(entry != null ? Mathf.Min(LifeWorld.Current.Freight.RoomOf(entry), 255) : 0);
                }
            }
            if (open != null)
            {
                open.Refresh();
            }
            if (!hasCargo)
            {
                return;
            }
            RefreshShape();
        }

        private void ApplyCargo(VehicleSeats now)
        {
            if (cargoMounts == null)
            {
                return;
            }
            for (int i = 0; i < cargoMounts.Length; i++)
            {
                ulong was = appliedCargo[i];
                PlayerController leaving = was != VehicleSeats.Empty && now.SeatOf(was) < 0 ? ControllerOf(was) : null;
                if (leaving != null && ReferenceEquals(leaving.Mount, cargoMounts[i]))
                {
                    leaving.SetMount(null);
                }
            }
            appliedCargo = now;
            for (int i = 0; i < cargoMounts.Length; i++)
            {
                PlayerController rider = now[i] != VehicleSeats.Empty ? ControllerOf(now[i]) : null;
                if (rider != null && !ReferenceEquals(rider.Mount, cargoMounts[i]))
                {
                    rider.SetMount(cargoMounts[i]);
                }
            }
            bool mine = IsSpawned && IsClient && now.SeatOf(NetworkManager.LocalClientId) >= 0;
            LocalCargo = mine ? this : LocalCargo == this ? null : LocalCargo;
        }

        // ---------------------------------------------------------------- the local player asks

        public void LocalUse(int id)
        {
            if (id == CrateUse)
            {
                RequestCargo();
                return;
            }
            RequestDoors();
        }

        /// <summary>Load the crate in the arms, or take one out: the server knows which.</summary>
        public void RequestCargo()
        {
            LifeNet.Instance?.Ask(LifeAsk.Cargo, (long)NetworkObjectId);
        }

        public void RequestDoors()
        {
            DoorsRpc();
        }

        public void RequestClimb()
        {
            ClimbRpc();
        }

        public void RequestLeaveCargo()
        {
            LeaveCargoRpc();
        }

        [Rpc(SendTo.Server)]
        private void DoorsRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (hasCargo && RpcGuard.Allow(sender, RpcGuard.Kind.Action) && VehicleService.Exists)
            {
                Tell(sender, VehicleService.Current.BackDoors(this, sender));
            }
        }

        [Rpc(SendTo.Server)]
        private void ClimbRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (hasCargo && RpcGuard.Allow(sender, RpcGuard.Kind.Action) && VehicleService.Exists)
            {
                Tell(sender, VehicleService.Current.ClimbIn(this, sender));
            }
        }

        [Rpc(SendTo.Server)]
        private void LeaveCargoRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (hasCargo && RpcGuard.Allow(sender, RpcGuard.Kind.Action) && VehicleService.Exists)
            {
                Tell(sender, VehicleService.Current.LeaveCargo(this, sender, false));
            }
        }

        // ---------------------------------------------------------------- server

        public void ServerOverboard(ulong client, Vector3 local)
        {
            if (VehicleService.Exists)
            {
                Tell(client, VehicleService.Current.FallOut(this, client));
            }
        }

        public void ServerSetCargo(VehicleSeats value)
        {
            cargo.Value = value;
            ApplyCargo(value);
        }

        /// <summary>Where somebody in the back stands now, in the space of the van.</summary>
        public Vector3 MountPlace(ulong clientId)
        {
            PlayerController rider = ControllerOf(clientId);
            return rider != null && rider.OnDeck != null ? rider.DeckState.position : new Vector3(0f, CargoRoom.Of(Model).floor, VanCargo.Rear(Model) + 0.4f);
        }

        public void ServerSetRear(bool open)
        {
            rearOpen.Value = open;
        }
    }

    /// <summary>
    /// The back of a van from outside. With crates to load or to take out that is what E does wherever somebody looks between the doors, also when they are
    /// shut: the doors open by themselves. Climbing in is above the crates, and closing is at the edge, where an open door hangs.
    /// </summary>
    public sealed class VanBack : Interactable
    {
        private VehicleNet van;

        public void Set(VehicleNet owner, Vector3 centre, Vector3 size)
        {
            van = owner;
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = centre;
            box.size = size;
        }

        /// <summary>Above this height somebody looks over the crates.</summary>
        private const float OverCrates = 1.8f;

        /// <summary>In a high one the left half of the doorway is for crates and the right half for people.</summary>
        private bool AtCrates(Vector2 at)
        {
            return CargoRoom.Of(van.Model).tall ? at.x < 0f : at.y < OverCrates;
        }

        /// <summary>The doors of a high one reach over the whole back: they are shut at the edges, or by looking at the sill under the floor.</summary>
        private bool AtDoor(Vector2 at)
        {
            CargoRoom room = CargoRoom.Of(van.Model);
            return room.tall ? Mathf.Abs(at.x) > room.doorHalf - 0.22f || at.y < room.floor - 0.05f : Mathf.Abs(at.x) > room.doorHalf;
        }

        /// <summary>Where the look goes through the doorway, in the space of the van.</summary>
        private Vector2 Looked
        {
            get
            {
                Camera eye = Camera.main;
                if (eye == null)
                {
                    return Vector2.up;
                }
                Vector3 from = transform.InverseTransformPoint(eye.transform.position);
                Vector3 way = transform.InverseTransformDirection(eye.transform.forward);
                float t = Mathf.Abs(way.z) > 0.01f ? (VanCargo.Rear(van.Model) - from.z) / way.z : 0f;
                return new Vector2(from.x + way.x * t, from.y + way.y * t);
            }
        }

        /// <summary>What E does with a crate for this look, or null.</summary>
        private string CrateText(Vector2 at)
        {
            bool door = van.RearOpen && AtDoor(at);
            return CargoPrompts.Carries || !door && AtCrates(at) ? van.CargoText : null;
        }

        public override string Prompt
        {
            get
            {
                if (van == null || !van.IsSpawned || van.OffWheels)
                {
                    return null;
                }
                Vector2 at = Looked;
                string crate = CrateText(at);
                if (crate != null)
                {
                    return crate;
                }
                if (!van.RearOpen)
                {
                    return van.Locked ? "E: Open the back doors (locked)" : "E: Open the back doors";
                }
                if (AtDoor(at))
                {
                    return "E: Close the back doors";
                }
                return van.Cargo.Count < VanCargo.Room(van.Model, van.Crates, van.Pallets) ? "E: Climb in the back" : "The back is full";
            }
        }

        public override void Interact(bool repeat)
        {
            if (repeat || van == null || !van.IsSpawned)
            {
                return;
            }
            Vector2 at = Looked;
            if (CrateText(at) != null)
            {
                van.RequestCargo();
            }
            else if (van.RearOpen && !AtDoor(at))
            {
                van.RequestClimb();
            }
            else
            {
                van.RequestDoors();
            }
        }
    }
}
