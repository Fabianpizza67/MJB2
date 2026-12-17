using UnityEngine;

namespace CityGame.Player
{
    /// <summary>
    /// Something a player rides in (a car seat). While mounted the player's walking body is switched off and follows the seat on every
    /// computer; the camera sits at the eye point and looks around relative to the vehicle. Leaving is always decided by the server,
    /// which puts the player somewhere with a placement, like a teleport.
    /// </summary>
    public interface IPlayerMount
    {
        /// <summary>Where the feet of a seated body go and which way it faces (a seat top is 0.48 m above this point, like a bench).</summary>
        Vector3 SeatPosition { get; }
        float SeatYaw { get; }

        /// <summary>Camera position and the vehicle's rotation (the look is relative to it).</summary>
        Transform EyeAnchor { get; }

        /// <summary>A sensible place beside the seat, shown until the server's real place arrives, and saved on a disconnect.</summary>
        Vector3 ExitSpot { get; }
    }
}
