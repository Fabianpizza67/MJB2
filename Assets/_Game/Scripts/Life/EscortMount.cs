using CityGame.Characters.Animation;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Being led by an officer, or taken along while badly hurt: in somebody's arms or on a stretcher in front of them. Works like a seat that walks along: on every computer the arrested person is simply shown at the officer's side, so
    /// nobody jerks and nobody can run off. The server puts them down again when it ends.
    /// </summary>
    public sealed class EscortMount : IPlayerMount
    {
        private static readonly Vector3 Side = new Vector3(0.6f, 0f, 0.45f);
        private static readonly Vector3 InArms = new Vector3(0.12f, 0.98f, 0.42f);
        private static readonly Vector3 OnStretcher = new Vector3(0f, 0.78f, 1.45f);

        private readonly Vector3 place;
        private readonly float turn;

        private readonly Transform officer;
        private readonly GameObject eye;
        private readonly GameObject bed;
        private Vector3 before;
        private int frame = -1;
        private Vector2 velocity;

        /// <summary>Lies instead of walking along.</summary>
        public bool Lies { get; }
        public bool Stretcher { get; }

        public EscortMount(Transform officer, bool lies = false, bool stretcher = false)
        {
            Lies = lies || stretcher;
            Stretcher = stretcher;
            place = stretcher ? OnStretcher : lies ? InArms : Side;
            turn = stretcher ? 0f : lies ? 90f : 0f;
            this.officer = officer;
            before = officer.position;
            eye = new GameObject("EscortEye");
            eye.transform.SetParent(officer, false);
            eye.transform.localPosition = place + (Lies ? Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0.32f, -0.72f) : Vector3.up * 1.62f);
            eye.transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            if (stretcher && !Core.HeadlessMode.Active)
            {
                bed = Medical.Scene.StretcherMesh.Make(officer, place);
            }
            Camera view = Camera.main;
            FieldOfView = view != null ? view.fieldOfView : 65f;
        }

        public void End()
        {
            if (eye != null)
            {
                Object.Destroy(eye);
            }
            if (bed != null)
            {
                Object.Destroy(bed);
            }
        }

        public bool Gone => officer == null || eye == null;

        /// <summary>How fast the two walk, in the direction they look.</summary>
        public Vector2 Velocity
        {
            get
            {
                if (frame != Time.frameCount && officer != null)
                {
                    frame = Time.frameCount;
                    Vector3 step = officer.InverseTransformVector(officer.position - before) / Mathf.Max(0.001f, Time.deltaTime);
                    before = officer.position;
                    velocity = Vector2.Lerp(velocity, Vector2.ClampMagnitude(new Vector2(step.x, step.z), 7f), 0.3f);
                }
                return velocity;
            }
        }

        public Vector3 SeatPosition => officer != null ? officer.TransformPoint(place) : before;
        public float SeatYaw => officer != null ? officer.eulerAngles.y + turn : 0f;
        public Transform EyeAnchor => eye != null ? eye.transform : null;
        public Transform Vehicle => officer;
        public Vector3 DoorPoint => eye.transform.position;
        public float LookUp => -70f;
        public float LookDown => 70f;
        public float FieldOfView { get; }
        public Vector3 ExitSpot => officer != null ? officer.position : before;

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            return false;
        }
    }
}
