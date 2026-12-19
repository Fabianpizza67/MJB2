using UnityEngine;

namespace CityGame.Vehicles.EditorTools
{
    /// <summary>
    /// Measures the drawn wheels of a car against its body: the real points of both meshes, at a steering angle and a place of the springs.
    /// Used by the self-tests for all levels of detail and by the play test on real cars.
    /// </summary>
    public static class WheelFitCheck
    {
        public struct Result
        {
            /// <summary>Metres the widest point of a wheel is inside the widest point of the body (negative: it sticks out).</summary>
            public float sideways;
            /// <summary>Metres of air between the top of a tyre and the edge of its arch.</summary>
            public float above;
            /// <summary>Metres between the highest points of a tyre and the hood or boot over them.</summary>
            public float hood;

            public bool Fits => sideways >= 0f && above >= 0f && hood >= 0f;
        }

        /// <summary>The widest point of the body itself; mirrors stand out and do not count.</summary>
        public static float HalfWidth(CarBodyMesh body)
        {
            float widest = 0f;
            for (int i = 0; i < body.vertices.Length; i++)
            {
                int part = body.parts[i] - 1;
                if (part != VehicleLooseParts.MirrorLeft && part != VehicleLooseParts.MirrorRight)
                {
                    widest = Mathf.Max(widest, Mathf.Abs(body.vertices[i].x));
                }
            }
            return widest;
        }

        public static Result Measure(VehicleModelMeshes meshes, CarDetail detail, float steer, float maxSteer, float travel)
        {
            Result all = new Result { sideways = 1f, above = 1f, hood = 1f };
            float half = HalfWidth(meshes.Body(detail));
            Vector3[] points = meshes.Wheel(detail).vertices;
            float degrees = CarDrawRules.SteerDegrees(steer, maxSteer);
            for (int w = 0; w < 4; w++)
            {
                Add(ref all, meshes.shape, half, points, Matrix4x4.TRS(CarDrawRules.WheelAt(meshes.style, w, degrees, travel), CarDrawRules.WheelTurn(w, degrees), Vector3.one), w);
            }
            return all;
        }

        /// <summary>One wheel as it really stands on a car (from the wheel's space to the car's).</summary>
        public static void Add(ref Result all, CarBodyShape c, float half, Vector3[] points, Matrix4x4 toCar, int wheel)
        {
            VehicleStyle s = c.s;
            float axle = wheel < 2 ? s.frontAxleZ : s.rearAxleZ;
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = toCar.MultiplyPoint3x4(points[i]);
                all.sideways = Mathf.Min(all.sideways, half - Mathf.Abs(p.x));
                if (p.y <= s.wheelRadius)
                {
                    continue;
                }
                float fromAxle = new Vector2(p.y - s.wheelRadius, p.z - axle).magnitude;
                all.above = Mathf.Min(all.above, c.archRadius - fromAxle);
                if (p.z > s.windshieldBottomZ || p.z < s.rearGlassBottomZ)
                {
                    all.hood = Mathf.Min(all.hood, c.HoodY(p.x / c.HalfWidth(1f, p.z), p.z) - p.y);
                }
            }
        }
    }
}
