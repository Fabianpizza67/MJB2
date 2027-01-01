using CityGame.Characters;
using CityGame.Characters.Seats;
using UnityEngine;

namespace CityGame.Player
{
    /// <summary>The own eyes on a sofa or in a bed. The walking body waits beside it, so only the picture goes there; looking round stays free.</summary>
    public partial class PlayerView
    {
        private const float SitSeconds = 0.6f;

        /// <summary>Above an ordinary seat, measured from the floor.</summary>
        private const float SittingEyes = 1.17f;

        /// <summary>Above the mattress, and from the middle of the body to the pillow.</summary>
        private const float LyingEyes = 0.3f;
        private const float ToPillow = 0.68f;

        /// <summary>0 on the feet, 1 on the furniture.</summary>
        private float settled;
        private bool onFurniture;
        private Vector3 furnitureEyes;
        private Quaternion satDownLooking;

        private void FromFurniture(ref Vector3 at, ref Quaternion way)
        {
            SeatInfo seat = default;
            bool now = PlayerPose.Local != null && PlayerPose.Local.OnFurniture(out seat);
            if (!now && settled <= 0f)
            {
                onFurniture = false;
                return;
            }
            if (now)
            {
                furnitureEyes = seat.lies ? seat.position + Vector3.up * LyingEyes - Quaternion.Euler(0f, seat.yaw, 0f) * Vector3.forward * ToPillow : seat.position + Vector3.up * SittingEyes;
                if (!onFurniture)
                {
                    // Sitting down turns to where the furniture looks.
                    satDownLooking = way;
                    yaw = Mathf.Repeat(seat.yaw, 360f);
                    pitch = seat.lies ? -12f : 4f;
                    way = Quaternion.Euler(pitch, yaw, 0f);
                }
            }
            onFurniture = now;
            if ((at - furnitureEyes).sqrMagnitude > LongestSlide * LongestSlide)
            {
                // Put somewhere else by the server.
                settled = 0f;
                return;
            }
            settled = Mathf.MoveTowards(settled, now ? 1f : 0f, Time.deltaTime / SitSeconds);
            float t = Mathf.SmoothStep(0f, 1f, settled);
            at = Vector3.Lerp(at, furnitureEyes, t);
            if (now && settled < 1f)
            {
                way = Quaternion.Slerp(satDownLooking, way, t);
            }
        }
    }
}
