using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// A car on a tow bar. The server moves it behind the car that pulls, with its own wheels on the ground; everybody else plays it back like a car that is
    /// driven, and sees the bar. Nobody drives a car that hangs on one.
    /// </summary>
    public sealed partial class VehicleNet
    {
        private const float ProbeUp = 1.6f;
        private const float ProbeDown = 5f;

        private readonly NetworkVariable<ulong> towedBy = new NetworkVariable<ulong>();
        private VehicleNet tower;
        private GameObject towBar;

        /// <summary>It hangs behind another car.</summary>
        public bool IsTowed => towedBy.Value != 0;

        /// <summary>The network number of the car that pulls it, 0 = none.</summary>
        public ulong TowedBy => towedBy.Value;

        public void ServerTow(VehicleNet by)
        {
            if (!IsServer || by == null || by == this || by.IsTowed)
            {
                return;
            }
            tower = by;
            towedBy.Value = by.NetworkObjectId;
            // Straight behind the car that pulls, on its wheels.
            VehicleState at = by.authority.State;
            float length = Model.length;
            Vector3 hitch = TowBar.Hitch(at.position, at.yaw, by.Model.length);
            ServerPlace(OnGround(hitch - Quaternion.Euler(0f, at.yaw, 0f) * Vector3.forward * (length * 0.5f), at.yaw, length, out _), at.yaw);
        }

        public void ServerUntow()
        {
            if (!IsServer || !IsTowed)
            {
                return;
            }
            tower = null;
            towedBy.Value = 0;
            VehicleState at = authority.State;
            authority.Drag(new VehicleState(at.position, at.yaw) { pitch = at.pitch }, 0f);
        }

        /// <summary>One frame behind the car that pulls. False when it does not hang on anything.</summary>
        private bool ServerFollow(float seconds)
        {
            if (!IsTowed)
            {
                return false;
            }
            if (tower == null || !tower.IsSpawned)
            {
                ServerUntow();
                return false;
            }
            VehicleState pull = tower.authority.State;
            VehicleState now = authority.State;
            float length = Model.length;
            TowBar.Follow(TowBar.Hitch(pull.position, pull.yaw, tower.Model.length), now.position, now.yaw, length, out Vector3 to, out float yaw);
            Vector3 flat = new Vector3(to.x - now.position.x, 0f, to.z - now.position.z);
            float moved = flat.magnitude;
            if (moved < 0.001f && Mathf.Abs(Mathf.DeltaAngle(yaw, now.yaw)) < 0.02f)
            {
                return true;
            }
            to.y = pull.position.y;
            to = OnGround(to, yaw, length, out float pitch);
            VehicleState next = new VehicleState(to, yaw) { pitch = pitch, selector = GearSelector.Neutral };
            next.velocity = seconds > 0.0001f ? new Vector2(flat.x, flat.z) / seconds : Vector2.zero;
            authority.Drag(next, seconds);
            frameDistance += moved;
            return true;
        }

        /// <summary>The height and the slope of the ground under the wheels.</summary>
        private Vector3 OnGround(Vector3 at, float yaw, float length, out float pitch)
        {
            Vector3 along = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * (length * 0.3f);
            float front = Ground(at + along, at.y);
            float rear = Ground(at - along, at.y);
            pitch = -Mathf.Atan2(front - rear, length * 0.6f) * Mathf.Rad2Deg;
            at.y = (front + rear) * 0.5f;
            return at;
        }

        private float Ground(Vector3 at, float otherwise)
        {
            return world.ProbeGround(new Vector3(at.x, at.y + ProbeUp, at.z), ProbeDown, out float distance, out _, out _) ? at.y + ProbeUp - distance : otherwise;
        }

        /// <summary>The bar between the two cars, on every computer that draws.</summary>
        private void ShowTowBar()
        {
            if (!IsClient || !IsTowed)
            {
                if (towBar != null)
                {
                    Destroy(towBar);
                    towBar = null;
                }
                return;
            }
            VehicleNet by = null;
            for (int i = 0; i < All.Count && by == null; i++)
            {
                by = All[i].NetworkObjectId == towedBy.Value ? All[i] : null;
            }
            if (by == null || by.visualRoot == null || visualRoot == null)
            {
                return;
            }
            if (towBar == null)
            {
                towBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                towBar.name = "Tow bar";
                Destroy(towBar.GetComponent<Collider>());
                towBar.GetComponent<Renderer>().sharedMaterial = VehicleMaterials.TowBar;
                towBar.transform.SetParent(transform, false);
            }
            Vector3 from = by.visualRoot.position - by.visualRoot.forward * (by.Model.length * 0.5f - 0.1f) + Vector3.up * 0.42f;
            Vector3 to = visualRoot.position + visualRoot.forward * (Model.length * 0.5f - 0.1f) + Vector3.up * 0.42f;
            Vector3 between = to - from;
            Transform bar = towBar.transform;
            bar.SetPositionAndRotation((from + to) * 0.5f, between.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(between) : bar.rotation);
            bar.localScale = new Vector3(0.09f, 0.09f, Mathf.Max(0.1f, between.magnitude));
        }

        private void EndTow()
        {
            tower = null;
            if (towBar != null)
            {
                Destroy(towBar);
                towBar = null;
            }
        }
    }
}
