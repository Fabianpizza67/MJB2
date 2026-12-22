using CityGame.Characters.Animation;
using CityGame.Player;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>
    /// Being led by an officer. Works like a seat that walks along: on every computer the arrested person is simply shown at the officer's side, so
    /// nobody jerks and nobody can run off. The server puts them down again when it ends.
    /// </summary>
    public sealed class EscortMount : IPlayerMount
    {
        private static readonly Vector3 Side = new Vector3(0.6f, 0f, 0.45f);

        private readonly Transform officer;
        private readonly GameObject eye;
        private Vector3 before;
        private int frame = -1;
        private Vector2 velocity;

        public EscortMount(Transform officer)
        {
            this.officer = officer;
            before = officer.position;
            eye = new GameObject("EscortEye");
            eye.transform.SetParent(officer, false);
            eye.transform.localPosition = Side + Vector3.up * 1.62f;
            Camera view = Camera.main;
            FieldOfView = view != null ? view.fieldOfView : 65f;
        }

        public void End()
        {
            if (eye != null)
            {
                Object.Destroy(eye);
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

        public Vector3 SeatPosition => officer != null ? officer.TransformPoint(Side) : before;
        public float SeatYaw => officer != null ? officer.eulerAngles.y : 0f;
        public Transform EyeAnchor => eye.transform;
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
