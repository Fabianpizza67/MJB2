using CityGame.Settings;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>How detailed a car is drawn at a distance, and where its wheels are. Only sums, so the tests use exactly what the game draws.</summary>
    public static class CarDrawRules
    {
        /// <summary>High: full detail up to here, then the simple shape.</summary>
        public const float HighDistance = 28f;
        /// <summary>A car has to come this much closer before it gets its detail back, so it does not flicker between two shapes.</summary>
        private const float Back = 0.92f;
        private static readonly float[] SimpleDistance = { 32f, 60f, 90f };

        /// <summary>The distance from which a car is its simplest shape: body and glass only, two draw calls.</summary>
        public static float FarFrom(GraphicsPreset preset)
        {
            return SimpleDistance[Mathf.Clamp((int)preset, 0, SimpleDistance.Length - 1)];
        }

        public static CarDetail Detail(GraphicsPreset preset, float distance)
        {
            if (distance >= FarFrom(preset))
            {
                return CarDetail.Far;
            }
            return preset == GraphicsPreset.High && distance < HighDistance ? CarDetail.High : CarDetail.Simple;
        }

        /// <summary>The same with the level it has now: going up takes a little more.</summary>
        public static CarDetail Detail(GraphicsPreset preset, float distance, CarDetail now)
        {
            CarDetail wanted = Detail(preset, distance);
            return wanted > now ? Detail(preset, distance / Back) : wanted;
        }

        // ---------------------------------------------------------------- wheels

        /// <summary>How far a front wheel is drawn turned. At most 26 degrees: the steering of the car itself goes further and is not changed by this.</summary>
        public static float SteerDegrees(float steer, float maxSteer)
        {
            return Mathf.Clamp(steer, -1f, 1f) * Mathf.Min(maxSteer, CarBodyShape.DrawnLock);
        }

        /// <summary>
        /// The middle of a wheel on the car: 0 front left, 1 front right, 2 rear left, 3 rear right. A turned front wheel slides inwards, so no
        /// part of it comes out of the body; <paramref name="travel"/> is how far it is pushed up into its arch, in metres.
        /// </summary>
        public static Vector3 WheelAt(VehicleStyle s, int wheel, float steerDegrees, float travel)
        {
            bool front = wheel < 2;
            float side = (wheel & 1) == 0 ? -1f : 1f;
            float x = front ? s.wheelX - CarBodyShape.SlideIn(s, steerDegrees) : s.rearX;
            return new Vector3(side * x, (front ? s.wheelRadius : s.rearRadius) + Mathf.Clamp(travel, -CarBodyShape.Travel, CarBodyShape.Travel), front ? s.frontAxleZ : s.rearAxleZ);
        }

        /// <summary>Without its spin: which way the rim looks and how far it is steered.</summary>
        public static Quaternion WheelTurn(int wheel, float steerDegrees)
        {
            return Quaternion.Euler(0f, (wheel < 2 ? steerDegrees : 0f) + ((wheel & 1) == 0 ? 180f : 0f), 0f);
        }

        /// <summary>Degrees the body leans when it speeds up or brakes, and to the outside of a bend: the same sums as the springs of the simulation.</summary>
        public static Vector2 Lean(float accelForward, float accelSide)
        {
            return new Vector2(-accelForward * (accelForward < 0f ? 0.15f : 0.32f), accelSide * 0.4f);
        }

        /// <summary>How far one wheel goes into its arch when the body leans while the wheel stays on the road.</summary>
        public static float TravelOf(VehicleStyle s, int wheel, Vector2 lean)
        {
            float z = wheel < 2 ? s.frontAxleZ : s.rearAxleZ;
            float x = (wheel & 1) == 0 ? -s.wheelX : s.wheelX;
            return Mathf.Clamp((lean.x * z - lean.y * x) * Mathf.Deg2Rad, -CarBodyShape.Travel, CarBodyShape.Travel);
        }
    }
}
