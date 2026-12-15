using UnityEngine;

namespace CityGame.Characters.Body
{
    /// <summary>
    /// The head as a deformed low-poly ball. A point is given by its longitude (0 = the middle of the face, positive
    /// towards +X, the character's right) and its height t (0 = chin, 1 = top). Hair and beards are shells over the same
    /// surface, slightly larger, so they always fit every face shape.
    /// </summary>
    public struct HeadShape
    {
        public const int Around = 12;
        public const int Rings = 9;

        public Vector3 center;
        public Vector3 radius;
        /// <summary>0 round sides, near 1 boxy sides (square face).</summary>
        public float boxy;
        public byte shape;

        public static HeadShape For(byte faceShape)
        {
            HeadShape head = new HeadShape { center = new Vector3(0f, 1.627f, 0.005f), shape = faceShape };
            switch (faceShape)
            {
                case 0: head.radius = new Vector3(0.105f, 0.122f, 0.114f); break;            // round
                case 2: head.radius = new Vector3(0.101f, 0.122f, 0.11f); head.boxy = 0.55f; break; // square
                case 3: head.radius = new Vector3(0.106f, 0.124f, 0.112f); break;            // heart
                case 4: head.radius = new Vector3(0.092f, 0.136f, 0.108f); break;            // long
                default: head.radius = new Vector3(0.096f, 0.128f, 0.11f); break;            // oval
            }
            return head;
        }

        /// <summary>Width of the head at height t, as a factor of the radius.</summary>
        private float Width(float t)
        {
            switch (shape)
            {
                case 0: return 1f;
                case 1: return t < 0.4f ? Mathf.Lerp(0.78f, 1f, t / 0.4f) : 1f;
                case 2: return t < 0.25f ? Mathf.Lerp(0.9f, 1f, t / 0.25f) : 1f;
                case 3: return t < 0.55f ? Mathf.Lerp(0.6f, 1.04f, t / 0.55f) : 1.04f;
                default: return t < 0.35f ? Mathf.Lerp(0.82f, 1f, t / 0.35f) : 1f;
            }
        }

        public Vector3 Point(float longitude, float t, float scale)
        {
            float latitude = Mathf.Lerp(-Mathf.PI * 0.5f, Mathf.PI * 0.5f, t);
            // Cos(±90°) comes out a hair below zero; a power of a negative number would be NaN (boxy faces).
            float ring = Mathf.Max(0f, Mathf.Cos(latitude));
            float sx = Mathf.Sin(longitude);
            float sz = Mathf.Cos(longitude);
            if (boxy > 0f)
            {
                sx = Mathf.Sign(sx) * Mathf.Pow(Mathf.Abs(sx), 1f - boxy * 0.6f);
                sz = Mathf.Sign(sz) * Mathf.Pow(Mathf.Abs(sz), 1f - boxy * 0.6f);
                ring = Mathf.Pow(ring, 1f - boxy * 0.4f);
            }
            float w = Width(t) * ring;
            return center + new Vector3(radius.x * w * sx, radius.y * Mathf.Sin(latitude), radius.z * w * sz) * scale;
        }

        public void Surface(BodyMeshKit kit, Color32 color)
        {
            Shell(kit, color, 0f, 1f, -Mathf.PI, Mathf.PI, 1f, Around, Rings);
        }

        /// <summary>A piece of the head surface, scaled out from the centre (hair caps, beards).</summary>
        public void Shell(BodyMeshKit kit, Color32 color, float t0, float t1, float lon0, float lon1, float scale, int around, int rings)
        {
            for (int r = 0; r < rings; r++)
            {
                float ta = Mathf.Lerp(t0, t1, r / (float)rings);
                float tb = Mathf.Lerp(t0, t1, (r + 1) / (float)rings);
                for (int s = 0; s < around; s++)
                {
                    float la = Mathf.Lerp(lon0, lon1, s / (float)around);
                    float lb = Mathf.Lerp(lon0, lon1, (s + 1) / (float)around);
                    Vector3 p00 = Point(la, ta, scale);
                    Vector3 p10 = Point(lb, ta, scale);
                    Vector3 p11 = Point(lb, tb, scale);
                    Vector3 p01 = Point(la, tb, scale);
                    kit.Quad(p00, p10, p11, p01, color);
                }
            }
        }
    }
}
