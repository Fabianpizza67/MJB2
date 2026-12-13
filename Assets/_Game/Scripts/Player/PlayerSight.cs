using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Player
{
    /// <summary>
    /// Server: can any player see a box? Rebuilds every player's real camera frustum from the server position,
    /// the server yaw and the reported pitch / FOV / aspect / far plane, widened by a margin on all sides.
    /// Walls are ignored on purpose (frustum only), which errs on the side of "visible".
    /// </summary>
    public static class PlayerSight
    {
        private static readonly Plane[] Planes = new Plane[6];

        /// <summary>True when the bounds are inside at least one player's widened view frustum.</summary>
        public static bool AnyPlayerSees(Bounds bounds, float marginDegrees)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer)
            {
                return false;
            }
            IReadOnlyList<NetworkClient> clients = manager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject player = clients[i].PlayerObject;
                if (player == null)
                {
                    continue;
                }
                PlayerViewReport view = player.GetComponent<PlayerViewReport>();
                float pitch = view != null ? view.Pitch : 0f;
                float fov = view != null ? view.VerticalFov : 70f;
                float aspect = view != null ? view.Aspect : 16f / 9f;
                float far = view != null ? view.FarPlane : 300f;
                float eye = view != null ? view.EyeHeight : 1.65f;
                Vector3 position = player.transform.position + Vector3.up * eye;
                Quaternion rotation = Quaternion.Euler(pitch, player.transform.eulerAngles.y, 0f);
                if (Sees(position, rotation, fov, aspect, far, marginDegrees, bounds))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Frustum test for one camera, widened by marginDegrees on every side.</summary>
        public static bool Sees(Vector3 position, Quaternion rotation, float verticalFov, float aspect, float far,
            float marginDegrees, Bounds bounds)
        {
            float halfVertical = verticalFov * 0.5f * Mathf.Deg2Rad;
            float halfHorizontal = Mathf.Atan(Mathf.Tan(halfVertical) * aspect);
            float margin = marginDegrees * Mathf.Deg2Rad;
            float widenedVertical = Mathf.Min(halfVertical + margin, 89f * Mathf.Deg2Rad);
            float widenedHorizontal = Mathf.Min(halfHorizontal + margin, 89f * Mathf.Deg2Rad);
            float widenedAspect = Mathf.Tan(widenedHorizontal) / Mathf.Tan(widenedVertical);

            Matrix4x4 projection = Matrix4x4.Perspective(widenedVertical * 2f * Mathf.Rad2Deg, widenedAspect, 0.1f, far);
            Matrix4x4 worldToCamera = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(position, rotation, Vector3.one).inverse;
            GeometryUtility.CalculateFrustumPlanes(projection * worldToCamera, Planes);
            return GeometryUtility.TestPlanesAABB(Planes, bounds);
        }
    }
}
