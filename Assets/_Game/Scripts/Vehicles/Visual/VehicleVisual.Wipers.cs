using UnityEngine;
using UnityEngine.Rendering;

namespace CityGame.Vehicles
{
    /// <summary>The wipers. The rain they clear away is in VehicleVisual.Rain.cs.</summary>
    public sealed partial class VehicleVisual
    {
        private const float RestDegrees = 86f;
        private const float FarDegrees = 4f;
        private static readonly float[] WipePeriod = { 0f, 2.6f, 1.15f };
        private static readonly float[] WipeSweep = { 0.6f, 0.6f, 0.45f };
        /// <summary>For the hidden picture tool of the editor: every car as its driver sees it.</summary>
        public static bool ForPictures { get; set; }
        public static float PictureSpeed { get; set; }
        public static int PictureWipers { get; set; }

        private readonly Transform[] wiperArms = new Transform[2];
        private readonly MeshRenderer[] wiperRenderers = new MeshRenderer[2];
        private Quaternion wiperBase;
        private float wipePhase;
        private float wipeIdle = 1000f;
        private bool wiping;
        private Vector4 wiperShape;

        /// <summary>Degrees the arms are away from lying down (0 = at rest).</summary>
        public float WiperDegrees { get; private set; }

        /// <summary>The part 0..1 of the way up a wiper is at, for a part of one wipe (up and down again).</summary>
        public static float WipeAt(float seconds, float sweep)
        {
            float x = seconds < sweep ? seconds / sweep : seconds < 2f * sweep ? 2f - seconds / sweep : 0f;
            return 0.5f - 0.5f * Mathf.Cos(Mathf.PI * Mathf.Clamp01(x));
        }

        private void BuildWipers()
        {
            VehicleStyle s = meshes.style;
            Vector3 bottom = new Vector3(0f, s.beltY, s.windshieldBottomZ);
            Vector3 top = new Vector3(0f, s.roofY - 0.05f, s.roofFrontZ);
            Vector3 up = (top - bottom).normalized;
            Vector3 outward = Vector3.Cross(up, Vector3.right).normalized;
            if (outward.z < 0f)
            {
                outward = -outward;
            }
            float high = (top - bottom).magnitude;
            float length = Mathf.Min(0.64f, high * 0.82f);
            wiperBase = Quaternion.LookRotation(outward, up);
            float left = -s.halfWidth * 0.72f;
            float right = -0.02f;
            for (int i = 0; i < 2; i++)
            {
                if (wiperArms[i] == null)
                {
                    wiperRenderers[i] = Part("Wiper", out MeshFilter filter, transform);
                    wiperRenderers[i].shadowCastingMode = ShadowCastingMode.Off;
                    wiperArms[i] = wiperRenderers[i].transform;
                }
                wiperRenderers[i].GetComponent<MeshFilter>().sharedMesh = meshes.Wiper(length);
                wiperRenderers[i].sharedMaterial = materials != null ? materials.body : null;
                wiperArms[i].localPosition = bottom + new Vector3(i == 0 ? left : right, 0f, 0f) + up * 0.015f + outward * 0.022f;
            }
            // x and y of the glass in metres: pivots, length and height for the shader that keeps the wiped part clear.
            wiperShape = new Vector4(left, right, length, high);
            WiperDegrees = -1f;
            TurnWipers(0f);
        }

        private void TurnWipers(float up)
        {
            float degrees = (RestDegrees - FarDegrees) * up;
            if (Mathf.Abs(degrees - WiperDegrees) < 0.01f)
            {
                return;
            }
            WiperDegrees = degrees;
            // The glass seen from outside: local X points to the car's left there, so a positive turn lays the arm to the car's right.
            Quaternion turn = wiperBase * Quaternion.Euler(0f, 0f, WiperSide * (RestDegrees - degrees));
            wiperArms[0].localRotation = turn;
            wiperArms[1].localRotation = turn;
        }

        private float WiperSide => (wiperBase * Vector3.right).x > 0f ? -1f : 1f;

        private void ShowWipers(bool localInside, float carSpeed)
        {
            int speed = Mathf.Clamp(ForPictures ? PictureWipers : net.Cabin.wipers, 0, CabinRules.MaxWipers);
            float dt = Time.deltaTime;
            bool near = bodyDetail != CarDetail.Far && !net.Model.OpenSeat;
            if (wiperRenderers[0].enabled != near)
            {
                wiperRenderers[0].enabled = wiperRenderers[1].enabled = near;
            }
            float sweep = WipeSweep[speed];
            if (speed > 0 || wiping)
            {
                // Switched off in the middle of a wipe: it finishes and then lies down.
                bool wasWiping = wiping;
                wipePhase += dt;
                if (speed > 0 && wipePhase >= WipePeriod[speed] || speed > 0 && !wasWiping && wipeIdle > 0f)
                {
                    wipePhase = 0f;
                }
                wiping = speed > 0 || wipePhase < 2f * sweep;
                wipeIdle = 0f;
                if (!wiping)
                {
                    wipePhase = 0f;
                }
            }
            else
            {
                wipeIdle += dt;
            }
            if (near)
            {
                TurnWipers(wiping ? WipeAt(wipePhase, sweep) : 0f);
            }
            ShowRain(localInside, carSpeed, speed, sweep);
        }
    }
}
