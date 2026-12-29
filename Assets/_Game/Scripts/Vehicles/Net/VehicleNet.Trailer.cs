using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// A truck and its trailer. Both are vehicles of their own with a plate and an owner. While they are coupled only the truck moves: the angle of the
    /// trailer is part of the truck's own state, and every computer draws the trailer from where it draws the truck, so there is never a gap between them.
    /// </summary>
    public sealed partial class VehicleNet
    {
        private const float PitchFollows = 10f;

        private readonly NetworkVariable<VehicleHaul> haul = new NetworkVariable<VehicleHaul>();
        private VehicleNet partner;
        private BoxCollider cab;
        private VehicleHaul rigFor;
        private int rigGeneration = -1;
        private float shownPitch;
        private bool wasBehind;

        /// <summary>How it stood when this computer first saw it, and whether anything was heard of this vehicle since.</summary>
        private float firstYaw;
        private bool heard;

        /// <summary>What it carries and pulls.</summary>
        public VehicleHaul Haul => haul.Value;

        /// <summary>A trailer that hangs behind a truck.</summary>
        public bool IsCoupled => haul.Value.partner != 0 && Model.IsTrailer;

        /// <summary>The trailer behind this truck or the truck in front of this trailer, when this computer has it.</summary>
        public VehicleNet Partner
        {
            get
            {
                ulong id = haul.Value.partner;
                if (id == 0 || !IsSpawned)
                {
                    return null;
                }
                if (partner == null || !partner.IsSpawned || partner.NetworkObjectId != id)
                {
                    partner = NetworkManager.SpawnManager.SpawnedObjects.TryGetValue(id, out NetworkObject found) ? found.GetComponent<VehicleNet>() : null;
                }
                return partner;
            }
        }

        /// <summary>The trailer behind this truck, or null.</summary>
        public VehicleNet Trailer => Model.IsTrailer ? null : Partner;

        /// <summary>The truck in front of this trailer, or null.</summary>
        public VehicleNet Truck => Model.IsTrailer ? Partner : null;

        /// <summary>The boxes of a truck (a low frame and a high cab) and of a trailer (nothing under its floor) are not one block from the road to the roof.</summary>
        private void ShapeBoxes(VehicleModelConfig model)
        {
            bool trailer = model.IsTrailer;
            if (trailer)
            {
                const float low = 0.45f;
                box.center = new Vector3(0f, (low + model.height) * 0.5f, 0f);
                box.size = new Vector3(model.width - 0.06f, model.height - low, model.length - 0.06f);
            }
            else if (model.IsSemi)
            {
                float low = VehicleTuning.Clearance;
                box.center = new Vector3(0f, (low + 1.05f) * 0.5f, 0f);
                box.size = new Vector3(model.width - 0.04f, 1.05f - low, model.length - 0.04f);
                if (cab == null)
                {
                    cab = gameObject.AddComponent<BoxCollider>();
                }
                float rear = VehicleStyle.SleeperRear;
                float front = model.length * 0.5f - 0.02f;
                cab.center = new Vector3(0f, (low + model.height) * 0.5f, (rear + front) * 0.5f);
                cab.size = new Vector3(model.width - 0.04f, model.height - low, front - rear);
                VehiclePhysicsWorld.RegisterVehicle(cab, NetworkObjectId);
                world.Cab = cab;
            }
            VehiclePhysicsWorld.RegisterVehicle(box, NetworkObjectId, trailer);
        }

        private void EndTrailer()
        {
            if (cab != null)
            {
                VehiclePhysicsWorld.UnregisterVehicle(cab);
            }
            partner = null;
            world.Partner = null;
            world.PartnerCab = null;
        }

        /// <summary>Every frame before anything moves: the weights the simulation works with.</summary>
        private void RefreshRig()
        {
            VehicleNet other = Partner;
            world.Partner = other != null ? other.box : null;
            world.PartnerCab = other != null ? other.cab : null;
            if (IsServer && other == null && IsCoupled)
            {
                VehicleHaul alone = haul.Value;
                alone.partner = 0;
                haul.Value = alone;
            }
            VehicleHaul now = haul.Value;
            if (rigGeneration == VehicleConfigStore.Generation && now.Equals(rigFor))
            {
                return;
            }
            rigGeneration = VehicleConfigStore.Generation;
            rigFor = now;
            VehicleModelConfig own = Model;
            VehicleModelConfig behind = own.IsSemi && now.partner != 0 ? VehicleConfigStore.Current.Model(now.model) : null;
            simulator.Rig = VehicleRig.Of(own, now.LoadKg, behind, now.BehindKg);
        }

        /// <summary>After the truck moved this frame: the trailer comes along.</summary>
        private void PullTrailer(float seconds)
        {
            VehicleNet trailer = Trailer;
            if (IsServer && haul.Value.partner != 0 && !Model.IsTrailer && (trailer == null || authority.State.tumbling))
            {
                // A truck on its side lets go of it; a trailer that is gone leaves nothing behind.
                if (trailer != null && VehicleService.Exists)
                {
                    VehicleService.Current.Uncouple(VehicleService.Current.Find(this));
                }
                else
                {
                    ServerUncouple();
                }
                return;
            }
            if (trailer == null || trailer.visualRoot == null)
            {
                return;
            }
            if (IsServer)
            {
                VehicleState s = authority.State;
                simulator.TrailerPose(s, out Vector3 at, out Quaternion rotation);
                trailer.transform.SetPositionAndRotation(at, rotation);
                VehicleState before = trailer.authority.State;
                Vector3 flat = new Vector3(at.x - before.position.x, 0f, at.z - before.position.z);
                VehicleState next = new VehicleState(at, s.trailerYaw) { pitch = simulator.TrailerPitch, selector = GearSelector.Neutral };
                next.velocity = seconds > 0.0001f ? Vector2.ClampMagnitude(new Vector2(flat.x, flat.z) / seconds, 60f) : Vector2.zero;
                trailer.authority.Drag(next, seconds);
                trailer.frameDistance += flat.magnitude;
            }
            VehicleSnapshot shown = Shown;
            if (!IsServer && !heard)
            {
                // A parked truck says nothing about itself: for who just came in, the trailer hangs as it stood there.
                shown.trailerYaw = trailer.firstYaw;
                Shown = shown;
            }
            VehicleState drawn = new VehicleState(visualRoot.position, shown.yaw) { pitch = shown.pitch, roll = shown.roll, trailerYaw = shown.trailerYaw };
            simulator.TrailerPose(drawn, out Vector3 place, out Quaternion turned);
            float pitch = simulator.TrailerPitch;
            trailer.shownPitch = trailer.wasBehind ? Mathf.Lerp(trailer.shownPitch, pitch, 1f - Mathf.Exp(-PitchFollows * Time.deltaTime)) : pitch;
            Vector3 pin = place + turned * new Vector3(0f, 0f, simulator.Rig.pin);
            turned = Quaternion.Euler(trailer.shownPitch, shown.trailerYaw, 0f);
            place = pin - turned * new Vector3(0f, 0f, simulator.Rig.pin);
            float bend = Mathf.DeltaAngle(shown.yaw, shown.trailerYaw) * Mathf.Deg2Rad;
            trailer.Shown = new VehicleSnapshot
            {
                position = place, yaw = shown.trailerYaw, pitch = trailer.shownPitch, trailerYaw = shown.trailerYaw, speed = shown.speed * Mathf.Cos(bend),
                flags = (byte)(shown.flags & (VehicleSnapshot.BrakeFlag | VehicleSnapshot.ReverseFlag | VehicleSnapshot.HandbrakeFlag))
            };
            trailer.wasBehind = true;
            if (!IsServer)
            {
                trailer.transform.SetPositionAndRotation(place, turned);
            }
            trailer.visualRoot.SetPositionAndRotation(place, turned);
        }

        /// <summary>A trailer that was just taken off stays where it was drawn until the server says more.</summary>
        private void LetGo()
        {
            if (!wasBehind)
            {
                return;
            }
            wasBehind = false;
            VehicleSnapshot rest = Shown;
            rest.speed = 0f;
            rest.flags = 0;
            Shown = rest;
            if (playback != null)
            {
                playback.Clear();
                playback.Add(0d, rest, true, Time.unscaledTimeAsDouble);
            }
        }

        // ---------------------------------------------------------------- the driver asks

        /// <summary>Couple the trailer behind the truck, or let it go.</summary>
        public void RequestCoupling()
        {
            if (IsSpawned && Model.IsSemi && IsLocalDriver)
            {
                CouplingRpc();
            }
        }

        [Rpc(SendTo.Server)]
        private void CouplingRpc(RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender == Driver && RpcGuard.Allow(sender, RpcGuard.Kind.Action) && VehicleService.Exists)
            {
                Tell(sender, VehicleService.Current.Coupling(this, sender));
            }
        }

        /// <summary>For the driver: is there a trailer the plate would close on now? Null without one.</summary>
        public VehicleNet TrailerInReach()
        {
            if (!Model.IsSemi || haul.Value.partner != 0)
            {
                return null;
            }
            Vector3 at = transform.position;
            float yaw = transform.eulerAngles.y;
            float wheelbase = Model.wheelbase;
            for (int i = 0; i < All.Count; i++)
            {
                VehicleNet t = All[i];
                if (t != this && t.Model.IsTrailer && t.haul.Value.partner == 0
                    && TrailerShape.Fits(at, yaw, wheelbase, t.transform.position, t.transform.eulerAngles.y, t.Model.length))
                {
                    return t;
                }
            }
            return null;
        }

        // ---------------------------------------------------------------- server

        public void ServerCouple(VehicleNet trailer)
        {
            if (!IsServer || trailer == null || haul.Value.partner != 0 || trailer.haul.Value.partner != 0)
            {
                return;
            }
            VehicleHaul own = haul.Value;
            VehicleHaul behind = trailer.haul.Value;
            own.partner = trailer.NetworkObjectId;
            own.model = trailer.model.Value;
            own.BehindKg = behind.LoadKg;
            behind.partner = NetworkObjectId;
            VehicleState s = authority.State;
            s.trailerYaw = trailer.authority.State.yaw;
            haul.Value = own;
            trailer.haul.Value = behind;
            placement++;
            authority.Place(s);
            RefreshRig();
            trailer.RefreshRig();
        }

        /// <summary>The trailer stands on its legs from here.</summary>
        public void ServerUncouple()
        {
            VehicleNet trailer = Trailer;
            if (!IsServer || haul.Value.partner == 0 || Model.IsTrailer)
            {
                return;
            }
            VehicleHaul own = haul.Value;
            own.partner = 0;
            own.BehindKg = 0f;
            haul.Value = own;
            placement++;
            RefreshRig();
            if (trailer == null)
            {
                return;
            }
            VehicleHaul behind = trailer.haul.Value;
            behind.partner = 0;
            trailer.haul.Value = behind;
            VehicleState at = trailer.authority.State;
            trailer.authority.Drag(new VehicleState(at.position, at.yaw) { pitch = at.pitch }, 0f);
            trailer.placement++;
            trailer.RefreshRig();
        }

        /// <summary>What is in it changed.</summary>
        public void ServerSetLoad(float kilograms, LoadLook look, int count, bool cooling)
        {
            if (!IsServer)
            {
                return;
            }
            VehicleHaul now = haul.Value;
            now.LoadKg = kilograms;
            now.look = look;
            now.count = (byte)Mathf.Clamp(count, 0, 255);
            now.cooling = cooling;
            if (!now.Equals(haul.Value))
            {
                haul.Value = now;
            }
            VehicleNet truck = Truck;
            if (truck != null && truck.haul.Value.BehindKg != now.LoadKg)
            {
                VehicleHaul pulls = truck.haul.Value;
                pulls.BehindKg = now.LoadKg;
                truck.haul.Value = pulls;
            }
        }
    }
}
