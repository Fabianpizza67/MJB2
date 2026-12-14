using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Player
{
    /// <summary>
    /// The owner tells the server how its camera really looks (pitch, vertical FOV, aspect ratio, far plane),
    /// a few times per second and only when something changed. The server uses it to keep NPC spawns out of
    /// every player's view, including ultrawide screens. The server only trusts sane, clamped values.
    /// </summary>
    public class PlayerViewReport : NetworkBehaviour
    {
        private const float SendInterval = 0.25f;

        [SerializeField] private Camera playerCamera;

        private float sendTimer;
        private float sentPitch = float.NaN;
        private float sentFov;
        private float sentAspect;
        private float sentFar;

        /// <summary>Server: latest reported camera pitch in degrees (positive looks down).</summary>
        public float Pitch { get; private set; }

        /// <summary>Server: vertical field of view in degrees.</summary>
        public float VerticalFov { get; private set; } = 70f;

        /// <summary>Server: width / height of the player's screen.</summary>
        public float Aspect { get; private set; } = 16f / 9f;

        /// <summary>Server: camera far plane (view distance) in metres.</summary>
        public float FarPlane { get; private set; } = 300f;

        /// <summary>Server: camera height above the player's feet.</summary>
        public float EyeHeight => playerCamera != null ? playerCamera.transform.localPosition.y : 1.65f;

        private void Update()
        {
            if (!IsSpawned || !IsOwner || playerCamera == null)
            {
                return;
            }
            sendTimer -= Time.deltaTime;
            if (sendTimer > 0f)
            {
                return;
            }
            sendTimer = SendInterval;

            float pitch = Mathf.DeltaAngle(0f, playerCamera.transform.eulerAngles.x);
            float fov = playerCamera.fieldOfView;
            float aspect = playerCamera.aspect;
            float far = playerCamera.farClipPlane;
            if (Mathf.Abs(pitch - sentPitch) < 1f && Mathf.Approximately(fov, sentFov)
                && Mathf.Abs(aspect - sentAspect) < 0.01f && Mathf.Approximately(far, sentFar))
            {
                return;
            }
            sentPitch = pitch;
            sentFov = fov;
            sentAspect = aspect;
            sentFar = far;
            ReportRpc(pitch, fov, aspect, far);
        }

        [Rpc(SendTo.Server)]
        private void ReportRpc(float pitch, float fov, float aspect, float far, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (sender != OwnerClientId || !RpcGuard.Allow(sender, RpcGuard.Kind.Report))
            {
                return;
            }
            if (float.IsNaN(pitch) || float.IsNaN(fov) || float.IsNaN(aspect) || float.IsNaN(far))
            {
                RpcGuard.Invalid(sender, "camera");
                return;
            }
            Pitch = Mathf.Clamp(pitch, -90f, 90f);
            VerticalFov = Mathf.Clamp(fov, 20f, 120f);
            Aspect = Mathf.Clamp(aspect, 0.5f, 6f);
            FarPlane = Mathf.Clamp(far, 50f, 2000f);
        }
    }
}
