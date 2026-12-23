using CityGame.Net;
using CityGame.World;
using CityGame.World.Coast;
using UnityEngine;

namespace CityGame.Network
{
    /// <summary>Decides whether a saved position is still a good place to stand.</summary>
    public static class SpawnRules
    {
        private const float PlayerRadius = 0.3f;
        private const float PlayerHeight = 1.8f;
        private const float MaxHeight = 40f;

        /// <summary>The body is tested a little smaller and higher so standing on the ground never counts as "inside".</summary>
        private const float Skin = 0.1f;
        private const float GroundSearch = 3f;

        private static readonly Collider[] Hits = new Collider[16];

        /// <summary>False when the position was never saved or is unusable: use the default spawn point then.</summary>
        public static bool TryUse(SavedPosition saved, out Vector3 position, out float yaw)
        {
            position = new Vector3(saved.x, saved.y, saved.z);
            yaw = IsFinite(saved.yaw) ? Mathf.Repeat(saved.yaw, 360f) : 0f;
            if (!saved.exists || IsValid(position))
            {
                return saved.exists;
            }
            // In the water, or inside something that was not there before: the nearest good place, not the other end of the city.
            return (SafeSpots.InWater(position) || !MapLayout.InPlayArea(position)) && IsFinite(position.x) && IsFinite(position.z)
                && SafeSpots.Nearest(position, 160f, Stand, out position);
        }

        private static Vector3? Stand(Vector3 p)
        {
            Vector3? dry = SafeSpots.Dry(p);
            return dry.HasValue && IsValid(dry.Value + Vector3.up * 0.05f) ? dry.Value + Vector3.up * 0.05f : (Vector3?)null;
        }

        public static bool IsValid(Vector3 feet)
        {
            if (!IsFinite(feet.x) || !IsFinite(feet.y) || !IsFinite(feet.z) || !MapLayout.InPlayArea(feet))
            {
                return false;
            }
            if (feet.y < MapLayout.WaterLevel || feet.y > MaxHeight)
            {
                return false;
            }
            // A room only exists while somebody is near it, so the one this place is in is made first.
            World.Interiors.InteriorStreamer.Instance?.EnsureSolid(feet);
            Vector3 bottom = feet + Vector3.up * (PlayerRadius + Skin);
            Vector3 top = feet + Vector3.up * (PlayerHeight - PlayerRadius);
            int count = Physics.OverlapCapsuleNonAlloc(bottom, top, PlayerRadius - Skin, Hits, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                // Other players and NPCs walk away; only the scenery makes a place unusable.
                if (!(Hits[i] is CharacterController) && Hits[i].GetComponentInParent<UnityEngine.AI.NavMeshAgent>() == null)
                {
                    return false;
                }
            }
            return Physics.Raycast(feet + Vector3.up * 0.5f, Vector3.down, GroundSearch, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }
    }
}
