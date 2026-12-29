using CityGame.Characters.Animation;
using CityGame.Player;
using CityGame.Town;
using CityGame.Town.Scene;
using CityGame.Vehicles;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// With the police or the ambulance of the town: beside an officer, in the back of the car, or on the stretcher. Every computer hangs the body on its own
    /// picture of that car or person, so nothing shakes; a server without pictures follows the numbers.
    /// </summary>
    public sealed class RideMount : IPlayerMount
    {
        private static readonly Vector3 Side = new Vector3(0.6f, 0f, 0.45f);
        private static CabinLayout police;

        private readonly Vector3 place;
        private readonly float turn;
        private readonly bool mine;
        private GameObject root;
        private GameObject eye;
        private GameObject bed;
        private TownView view;
        private TownAgent agent;
        private Vector3 before;
        private Vector2 velocity;
        private int frame = -1;

        /// <summary>The number of the town car that the own player is in, or 0: that one shows its inside.</summary>
        public static ushort Inside { get; private set; }

        public ushort Id { get; }
        public RideSeat Seat { get; }
        public bool Lies => Seat == RideSeat.Stretcher || Seat == RideSeat.Rolled;
        public bool Walks => Seat == RideSeat.Beside;

        public RideMount(ushort id, RideSeat seat, Transform who, bool mine)
        {
            Id = id;
            Seat = seat;
            this.mine = mine;
            if (seat == RideSeat.Back && police == null)
            {
                police = new CabinLayout(VehicleConfigStore.Current.Model(VehicleConfigStore.Current.ModelIndex(LifeWorld.PoliceModel)));
            }
            int back = seat == RideSeat.Back ? Mathf.Min(police.seats.seats - 1, 3) : 0;
            place = seat == RideSeat.Back ? police.seats.SeatFeet(back) : seat == RideSeat.Stretcher ? AmbulanceMesh.Patient : seat == RideSeat.Rolled ? new Vector3(0f, 0.78f, 1.45f) : Side;
            turn = seat == RideSeat.Stretcher ? 180f : 0f;
            before = who.position;
            Make();
            root.transform.SetPositionAndRotation(who.position - Quaternion.Euler(0f, who.eulerAngles.y, 0f) * place, Quaternion.Euler(0f, who.eulerAngles.y, 0f));
            eye.transform.localPosition = seat == RideSeat.Back ? VehicleSeatMount.EyeAt(police, police.seats.eye[back], Vector2.zero, 0f)
                : place + (Lies ? Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0.38f, -0.7f) : Vector3.up * 1.62f);
            eye.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            Camera camera = Camera.main;
            FieldOfView = camera != null ? camera.fieldOfView : 65f;
            if (mine)
            {
                Inside = seat == RideSeat.Stretcher || seat == RideSeat.Back ? id : (ushort)0;
            }
            Tick();
        }

        private void Make()
        {
            Vector3 eyeAt = eye != null ? eye.transform.localPosition : Vector3.zero;
            root = new GameObject("Ride");
            eye = new GameObject("RideEye");
            eye.transform.SetParent(root.transform, false);
            eye.transform.localPosition = eyeAt;
            eye.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            if (Seat == RideSeat.Rolled && !Core.HeadlessMode.Active)
            {
                bed = Medical.Scene.StretcherMesh.Make(root.transform, place);
            }
        }

        public void End()
        {
            if (root != null)
            {
                Object.Destroy(root);
            }
            if (mine && Inside == Id)
            {
                Inside = 0;
            }
        }

        /// <summary>Every frame: hangs on to the picture as soon as there is one, and lets go when it is used for somebody else.</summary>
        public void Tick()
        {
            if (view != null && (!view.isActiveAndEnabled || view.Look.id != Id))
            {
                view = null;
                root?.transform.SetParent(null, true);
            }
            if (root == null)
            {
                Make();
                root.transform.position = before;
            }
            if (view == null)
            {
                view = TownScene.Find(Id);
                if (view != null)
                {
                    root.transform.SetParent(view is TownCar car ? car.Hull : view.transform, false);
                    root.transform.localPosition = Vector3.zero;
                    root.transform.localRotation = Quaternion.identity;
                }
                else if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsServer && LifeWorld.Exists)
                {
                    agent = agent ?? LifeWorld.Current.Town.Find(Id);
                    if (agent != null && !agent.gone)
                    {
                        root.transform.SetPositionAndRotation(agent.now.at, Quaternion.Euler(0f, agent.now.yaw, 0f));
                    }
                }
            }
        }

        /// <summary>How fast they walk along, in the direction they look.</summary>
        public Vector2 Velocity
        {
            get
            {
                if (frame != Time.frameCount && root != null)
                {
                    frame = Time.frameCount;
                    Vector3 now = root.transform.position;
                    Vector3 step = root.transform.InverseTransformVector(now - before) / Mathf.Max(0.001f, Time.deltaTime);
                    before = now;
                    velocity = Vector2.Lerp(velocity, Vector2.ClampMagnitude(new Vector2(step.x, step.z), 7f), 0.3f);
                }
                return velocity;
            }
        }

        public Vector3 SeatPosition => root != null ? root.transform.TransformPoint(place) : before;
        public float SeatYaw => root != null ? root.transform.eulerAngles.y + turn : 0f;
        public Transform EyeAnchor => eye != null ? eye.transform : null;
        public Transform Vehicle => root != null ? root.transform : null;
        public Vector3 DoorPoint => eye != null ? eye.transform.position : before;
        public float LookUp => Seat == RideSeat.Back ? -48f : -70f;
        public float LookDown => Seat == RideSeat.Back ? 74f : 60f;
        public float FieldOfView { get; }

        /// <summary>Beside the car, never in it.</summary>
        public Vector3 ExitSpot => root == null ? before : Seat == RideSeat.Back || Seat == RideSeat.Stretcher ? root.transform.TransformPoint(new Vector3(1.6f, 0.1f, 0f)) : root.transform.position;

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            if (Seat != RideSeat.Back)
            {
                return false;
            }
            SeatFit.Solve(police, Mathf.Min(police.seats.seats - 1, 3), bodyType, size, into);
            return true;
        }
    }
}
