using CityGame.Characters.Animation;
using CityGame.Characters.Body;
using UnityEngine;

namespace CityGame.Vehicles
{
    /// <summary>
    /// Makes a seated pose to measure: the seat goes down and back for tall people, they lean back and slide forward a little, the legs bend
    /// to put the feet on the floor, and the hands go to the steering wheel or the lap. Only what is left over after that is squeezed.
    /// Only numbers, no meshes or objects, so the tests can try every size in every car.
    /// </summary>
    public static class SeatFit
    {
        // The body at the reference height, from CharacterMeshBuilder.
        private const float HipsY = 0.95f;
        private const float Thigh = 0.41f;
        private const float Shin = 0.49f;
        private const float HeadUp = 0.48f;
        private const float HeadTop = 0.41f;
        private const float HeadBack = 0.17f;
        private const float HeadFront = 0.15f;
        private const float Heel = 0.1f;
        private const float Toe = 0.17f;

        private const float Margin = 0.02f;
        private const float SeatPress = 0.03f;
        private const float LeastRecline = 8f;
        private const float MostRecline = 36f;
        private const float MostSlide = 0.12f;
        public const float MostSqueezeUp = 0.16f;
        public const float NarrowestSqueeze = 0.62f;
        private const float MostShift = 0.045f;

        private static readonly Vector3[] Pivots = new Vector3[CharacterBones.Count];

        public static void Solve(CabinLayout cabin, int seat, byte bodyType, Vector3 size, SeatPose into)
        {
            CharacterMeshBuilder.BonePivots(bodyType, Pivots);
            Vector3 top = cabin.SeatTop(seat);
            Vector3 origin = cabin.seats.SeatFeet(seat);
            bool rear = seat >= 2;

            // How far down, back and forward: the cheapest combination that keeps the head under the roof.
            float bestCost = float.MaxValue;
            float recline = MostRecline;
            float slide = MostSlide;
            float squeezeUp = 1f - MostSqueezeUp;
            bool fits = false;
            for (float lean = LeastRecline; lean <= MostRecline; lean += 2f)
            {
                for (float forward = 0f; forward <= MostSlide + 0.001f; forward += 0.03f)
                {
                    for (float squeeze = 1f; squeeze >= 1f - MostSqueezeUp - 0.001f; squeeze -= 0.02f)
                    {
                        float over = Over(cabin, top, size, lean, forward, squeeze);
                        bool ok = over <= 0f;
                        float comfort = (lean - 12f) * (lean - 12f) * 0.004f + forward * 4f + (1f - squeeze) * 14f;
                        float cost = ok ? comfort : 1000f + over * 10000f + comfort;
                        if (cost < bestCost)
                        {
                            bestCost = cost;
                            fits = ok;
                            recline = lean;
                            slide = forward;
                            squeezeUp = squeeze;
                        }
                        if (ok)
                        {
                            break;
                        }
                    }
                }
            }
            Vector3 scale = new Vector3(size.x, size.y * squeezeUp, size.z);
            Quaternion hipsTurn = Quaternion.Euler(-recline, 0f, 0f);
            Vector3 hips = new Vector3(top.x, HipHeight(top.y, scale.y), top.z - 0.02f + slide);

            // Wide shoulders: a little towards the middle of the car, then narrower.
            float shoulderY = hips.y + 0.48f * Mathf.Cos(recline * Mathf.Deg2Rad) * scale.y;
            float outer = OuterShoulder(bodyType) * size.x;
            float room = cabin.HalfWidthAt(shoulderY) - Mathf.Abs(top.x) - 0.012f;
            float shift = Mathf.Abs(top.x) > 0.05f ? Mathf.Clamp(outer - room, 0f, MostShift) : 0f;
            hips.x -= Mathf.Sign(top.x) * shift;
            float squeezeSide = Mathf.Clamp((room + shift) / outer, NarrowestSqueeze, 1f);
            scale.x *= squeezeSide;

            into.recline = recline;
            into.fits = fits;
            into.squeeze = new Vector3(squeezeSide, squeezeUp, 1f);
            PoseBuffer pose = into.pose;
            pose.Reset();
            Vector3 hipsLocal = Divide(hips - origin, scale);
            pose.hipsOffset = hipsLocal - new Vector3(0f, HipsY, 0f);
            pose.rotations[(int)Bone.Hips] = hipsTurn;
            pose.Set(Bone.Head, recline, 0f, 0f);

            Legs(cabin, rear, pose, hipsLocal, origin, scale, recline);
            Arms(cabin, seat, pose, hipsLocal, origin, scale, hipsTurn);
            into.Grip(bodyType);
        }

        private static float HipHeight(float cushion, float scaleY)
        {
            return cushion + 0.085f * scaleY - SeatPress;
        }

        /// <summary>From the middle of the body to the outside of the upper arm, at the reference size.</summary>
        private static float OuterShoulder(byte bodyType)
        {
            return Pivots[(int)Bone.UpperArmRight].x + (bodyType >= 2 ? 0.068f : bodyType == 1 ? 0.057f : 0.049f) + 0.008f;
        }

        /// <summary>How much the head is through the roof or the glass, in metres (0 or less: it fits).</summary>
        private static float Over(CabinLayout cabin, Vector3 seat, Vector3 size, float lean, float forward, float squeeze)
        {
            float up = size.y * squeeze;
            float a = lean * Mathf.Deg2Rad;
            float neckY = HipHeight(seat.y, up) + HeadUp * Mathf.Cos(a) * up;
            float neckZ = seat.z - 0.02f + forward - HeadUp * Mathf.Sin(a) * size.z;
            float top = neckY + HeadTop * up + Margin;
            float side = neckY + HeadTop * 0.78f * up + Margin;
            float over = top - Mathf.Min(cabin.CeilingAt(neckZ - 0.08f * size.z), cabin.CeilingAt(neckZ + 0.08f * size.z));
            over = Mathf.Max(over, side - cabin.CeilingAt(neckZ - HeadBack * size.z));
            return Mathf.Max(over, side - cabin.CeilingAt(neckZ + HeadFront * size.z));
        }

        private static void Legs(CabinLayout cabin, bool rear, PoseBuffer pose, Vector3 hips, Vector3 origin, Vector3 scale, float recline)
        {
            float a = recline * Mathf.Deg2Rad;
            // The thighs start a little below the hips and turn with them.
            float hipY = hips.y - 0.05f * Mathf.Cos(a);
            float hipZ = hips.z + 0.05f * Mathf.Sin(a);
            float floor = (cabin.floorY + 0.012f - origin.y) / scale.y;
            float toes = rear ? cabin.seats.frontRowZ - 0.04f : cabin.dashBack + 0.3f;
            float room = (toes - origin.z) / scale.z - hipZ - Toe;
            float lift = 0f;
            float thigh = 0f;
            float shin = 0f;
            for (int i = 0; i < 4; i++)
            {
                float drop = hipY - (floor + lift);
                float reach = (Thigh + Shin) * 0.93f;
                float far = Mathf.Sqrt(Mathf.Max(0.01f, reach * reach - drop * drop));
                float ahead = Mathf.Clamp(room, 0.2f, far);
                float distance = Mathf.Sqrt(ahead * ahead + drop * drop);
                float down = Mathf.Atan2(drop, ahead);
                float bend = Mathf.Acos(Mathf.Clamp((Thigh * Thigh + distance * distance - Shin * Shin) / (2f * Thigh * distance), -1f, 1f));
                // Angles from hanging straight down, forward positive.
                thigh = Mathf.PI * 0.5f - down + bend;
                float kneeY = hipY - Thigh * Mathf.Cos(thigh);
                float kneeZ = Thigh * Mathf.Sin(thigh);
                shin = Mathf.Atan2(ahead - kneeZ, kneeY - (floor + lift));
                // The foot turns with the shin: the heel or the toes must not go through the floor.
                lift = Mathf.Max(0f, Mathf.Max(Heel * Mathf.Sin(shin), -Toe * Mathf.Sin(shin)));
            }
            float thighPitch = -thigh * Mathf.Rad2Deg;
            float shinPitch = -shin * Mathf.Rad2Deg;
            pose.Set(Bone.ThighLeft, thighPitch + recline, 0f, 0f);
            pose.Set(Bone.ThighRight, thighPitch + recline, 0f, 0f);
            pose.Set(Bone.ShinLeft, shinPitch - thighPitch, 0f, 0f);
            pose.Set(Bone.ShinRight, shinPitch - thighPitch, 0f, 0f);
        }

        private static void Arms(CabinLayout cabin, int seat, PoseBuffer pose, Vector3 hips, Vector3 origin, Vector3 scale, Quaternion hipsTurn)
        {
            Quaternion back = Quaternion.Inverse(hipsTurn);
            for (int side = -1; side <= 1; side += 2)
            {
                int upper = (int)(side < 0 ? Bone.UpperArmLeft : Bone.UpperArmRight);
                int fore = (int)(side < 0 ? Bone.ForearmLeft : Bone.ForearmRight);
                Vector3 shoulder = hips + hipsTurn * (Pivots[upper] - Pivots[(int)Bone.Hips]);
                Vector3 target;
                if (seat == 0)
                {
                    // Hands at a quarter to three, just in front of the rim.
                    Vector3 rim = cabin.wheelCentre + cabin.wheelRotation * new Vector3(side * cabin.wheelRadius * 0.96f, cabin.wheelRadius * 0.2f, -0.03f);
                    target = Divide(rim - origin, scale);
                }
                else
                {
                    // On the lap, halfway the thigh.
                    Quaternion leg = hipsTurn * pose.rotations[(int)Bone.ThighLeft];
                    target = hips + new Vector3(side * 0.09f, -0.05f, 0f) + leg * new Vector3(0f, -0.3f, 0f) + new Vector3(0f, 0.13f, 0f);
                }
                Vector3 restUpper = Pivots[fore] - Pivots[upper];
                Vector3 restFore = new Vector3(side * 0.008f, -0.325f, 0.02f);
                float a = restUpper.magnitude;
                float b = restFore.magnitude;
                Vector3 way = target - shoulder;
                float distance = Mathf.Clamp(way.magnitude, 0.12f, (a + b) * 0.985f);
                way.Normalize();
                float along = (a * a + distance * distance - b * b) / (2f * distance);
                float off = Mathf.Sqrt(Mathf.Max(0f, a * a - along * along));
                Vector3 pole = Vector3.ProjectOnPlane(new Vector3(0f, -1f, -0.25f), way).normalized;
                Vector3 elbow = shoulder + way * along + pole * off;
                Vector3 hand = shoulder + way * distance;
                Quaternion upperTurn = Quaternion.FromToRotation(restUpper, elbow - shoulder);
                Quaternion foreTurn = Quaternion.FromToRotation(restFore, hand - elbow);
                pose.rotations[upper] = back * upperTurn;
                pose.rotations[fore] = Quaternion.Inverse(upperTurn) * foreTurn;
            }
        }

        private static Vector3 Divide(Vector3 a, Vector3 b)
        {
            return new Vector3(a.x / b.x, a.y / b.y, a.z / b.z);
        }
    }
}
