using CityGame.Core;
using UnityEngine;

namespace CityGame.Player
{
    /// <summary>
    /// Finds the desk or car somebody means when the dot in the middle of the screen is just beside it, above it or on something that stands on it.
    /// Only for things that say so (<see cref="Interactable.Forgiving"/>), only near ones, and never through a wall. The server still measures the distance.
    /// </summary>
    public static class AimAssist
    {
        /// <summary>Metres from the eye to the nearest part. The server allows a little more.</summary>
        public const float Reach = 3f;

        private const float MostAside = 42f;
        private const float MostUpDown = 65f;

        /// <summary>This close (seen from above) every direction is right: somebody leans over it.</summary>
        private const float Leaning = 0.45f;

        /// <summary>Glass and screens on a desk are part of it; a wall behind it is not.</summary>
        private const float OnTop = 0.12f;

        private static readonly Collider[] Near = new Collider[64];
        private static readonly RaycastHit[] Between = new RaycastHit[16];

        public static Interactable Find(Transform eye, Transform self)
        {
            Vector3 from = eye.position;
            Vector3 way = eye.forward;
            int count = Physics.OverlapSphereNonAlloc(from, Reach, Near, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            Interactable best = null;
            float least = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider c = Near[i];
                if (c.transform == self || !c.TryGetComponent(out Interactable thing) || !thing.isActiveAndEnabled || !thing.Forgiving)
                {
                    continue;
                }
                float cost = Cost(c, from, way, out Vector3 point);
                if (cost < least && !string.IsNullOrEmpty(thing.Prompt) && (Free(from, point, c, self) || Free(from, TopOf(c, from), c, self)))
                {
                    least = cost;
                    best = thing;
                }
            }
            return best;
        }

        /// <summary>How far somebody looks past it, or a very large number when they look somewhere else.</summary>
        private static float Cost(Collider c, Vector3 from, Vector3 way, out Vector3 point)
        {
            point = c.ClosestPoint(from);
            float least = float.MaxValue;
            for (int i = 0; i <= 6; i++)
            {
                Vector3 p = c.ClosestPoint(from + way * (Reach * i / 6f));
                float cost = Angle(p - from, way);
                if (cost < least)
                {
                    least = cost;
                    point = p;
                }
            }
            return least;
        }

        public static float Angle(Vector3 to, Vector3 way)
        {
            float distance = to.magnitude;
            if (distance > Reach)
            {
                return float.MaxValue;
            }
            float flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
            float aside = flat < Leaning ? 0f : Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg));
            float up = flat < Leaning ? 0f : Mathf.Abs(Mathf.Atan2(to.y, flat) - Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f))) * Mathf.Rad2Deg;
            return aside > MostAside || up > MostUpDown ? float.MaxValue : aside + up * 0.4f + distance * 5f;
        }

        private static Vector3 TopOf(Collider c, Vector3 from)
        {
            Vector3 top = c.ClosestPoint(new Vector3(from.x, c.bounds.max.y, from.z));
            return top;
        }

        /// <summary>Nothing solid stands between, apart from what stands on the thing itself.</summary>
        private static bool Free(Vector3 from, Vector3 point, Collider wanted, Transform self)
        {
            Vector3 to = point - from;
            float distance = to.magnitude;
            if (distance > Reach)
            {
                return false;
            }
            if (distance < 0.05f)
            {
                return true;
            }
            int count = Physics.RaycastNonAlloc(from, to / distance, Between, distance - 0.02f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider c = Between[i].collider;
                if (c == wanted || c.transform == self || c.transform.IsChildOf(wanted.transform))
                {
                    continue;
                }
                Vector3 hit = Between[i].point;
                Vector3 beside = wanted.ClosestPoint(new Vector3(hit.x, point.y, hit.z)) - hit;
                if (beside.x * beside.x + beside.z * beside.z > OnTop * OnTop)
                {
                    return false;
                }
            }
            return true;
        }
    }
}
