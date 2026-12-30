using UnityEngine;

namespace CityGame.Characters.Animation
{
    /// <summary>
    /// Everything an animation is made from: a few movement values, where the player looks, the seat and the emote.
    /// The own player fills it from its prediction, other players from the small values the server sends
    /// (<see cref="AnimPack"/>, the seat and the emote). Poses themselves are never sent.
    /// </summary>
    public struct AnimInputs
    {
        /// <summary>Horizontal speed in the look direction (x = to the right, y = forward), metres per second.</summary>
        public Vector2 velocity;
        public float verticalVelocity;
        public bool grounded;
        public bool sprint;
        /// <summary>World yaw the player looks at, degrees.</summary>
        public float lookYaw;
        /// <summary>Degrees, positive = looking down.</summary>
        public float lookPitch;
        public bool seated;
        public Vector3 seatPosition;
        public float seatYaw;
        /// <summary>The pose made for this body in this seat (cars), or null for the standard one (benches).</summary>
        public SeatPose fit;
        /// <summary>With <see cref="fit"/>: how the seat itself is turned, so people tilt with their car.</summary>
        public Quaternion seatTurn;
        /// <summary>On their feet in a vehicle: they turn and tilt with it, without steps of their own.</summary>
        public bool carried;
        public float carryYaw;
        public Quaternion carryTilt;
        /// <summary>0 = none (see <see cref="Emotes"/>).</summary>
        public byte emote;
        /// <summary>Changes every time an emote starts, so the same emote twice plays twice.</summary>
        public byte emoteSerial;
        public bool holding;
        /// <summary>What the arms (or the whole body) do instead of swinging along, see <see cref="Stance"/>.</summary>
        public Stance stance;
        /// <summary>-1 the left leg hurts, 1 the right one, 0 none.</summary>
        public sbyte limp;
        /// <summary>With an oar or a wheel in the hands: where these are now.</summary>
        public float arms;
        /// <summary>On a wall, a ladder or a drainpipe.</summary>
        public bool climbing;
        /// <summary>Counts up with every punch, stroke, throw and reload, and which of them it was.</summary>
        public byte blow;
        public Crime.BlowKind blowKind;
    }

    /// <summary>
    /// Four bytes per state message: speed forward and sideways (0.1 m/s steps), flags (grounded, sprint, rising, falling, valid)
    /// and look pitch (1 degree steps). The server makes it from its own simulation, never from what a client claims.
    /// </summary>
    public struct AnimPack
    {
        public const float SpeedStep = 0.1f;
        private const byte Grounded = 1;
        private const byte Sprint = 2;
        private const byte Rising = 4;
        private const byte Falling = 8;
        private const byte Climbing = 16;
        /// <summary>Always set by the server, so an all-zero pack means "nothing received yet".</summary>
        private const byte Valid = 128;
        public const float RisingSpeed = 0.5f;
        public const float FallingSpeed = -3f;

        public sbyte forward;
        public sbyte side;
        public byte flags;
        public sbyte pitch;

        public static AnimPack From(Vector2 velocity, float verticalVelocity, bool grounded, bool sprint, float pitchDegrees)
        {
            return new AnimPack
            {
                forward = Quantize(velocity.y),
                side = Quantize(velocity.x),
                flags = (byte)(Valid | (grounded ? Grounded : 0) | (sprint ? Sprint : 0)
                    | (!grounded && verticalVelocity > RisingSpeed ? Rising : 0) | (!grounded && verticalVelocity < FallingSpeed ? Falling : 0)
                    | (Player.Movement.ClimbRules.IsClimbing(verticalVelocity, grounded) ? Climbing : 0)),
                pitch = PackPitch(pitchDegrees)
            };
        }

        public static sbyte PackPitch(float degrees)
        {
            return (sbyte)Mathf.Clamp(Mathf.RoundToInt(degrees), -Look.MaxPitch, Look.MaxPitch);
        }

        private static sbyte Quantize(float metresPerSecond)
        {
            return (sbyte)Mathf.Clamp(Mathf.RoundToInt(metresPerSecond / SpeedStep), -127, 127);
        }

        public Vector2 Velocity => new Vector2(side * SpeedStep, forward * SpeedStep);
        public bool IsValid => (flags & Valid) != 0;
        /// <summary>Nothing received yet counts as standing on the ground.</summary>
        public bool IsGrounded => (flags & Grounded) != 0 || !IsValid;
        public bool IsSprinting => (flags & Sprint) != 0;
        /// <summary>A vertical speed that picks the same air state as the real one did.</summary>
        public float VerticalVelocity => (flags & Rising) != 0 ? 3f : (flags & Falling) != 0 ? -6f : 0f;
        public float Pitch => Mathf.Clamp(pitch, -Look.MaxPitch, Look.MaxPitch);

        /// <summary>Fills the movement and look part of the inputs.</summary>
        public void ApplyTo(ref AnimInputs inputs)
        {
            inputs.velocity = Velocity;
            inputs.verticalVelocity = VerticalVelocity;
            inputs.grounded = IsGrounded;
            inputs.sprint = IsSprinting;
            inputs.lookPitch = Pitch;
            inputs.climbing = (flags & Climbing) != 0;
        }

        public uint ToUInt()
        {
            return (uint)(byte)forward | ((uint)(byte)side << 8) | ((uint)flags << 16) | ((uint)(byte)pitch << 24);
        }

        public static AnimPack FromUInt(uint value)
        {
            return new AnimPack { forward = (sbyte)(value & 0xFF), side = (sbyte)((value >> 8) & 0xFF), flags = (byte)((value >> 16) & 0xFF), pitch = (sbyte)(value >> 24) };
        }
    }

    /// <summary>Limits of looking around, the same for everyone.</summary>
    public static class Look
    {
        public const int MaxPitch = 85;
        /// <summary>Head and spine together turn at most this far from the body before the body turns along.</summary>
        public const float TurnBodyAt = 70f;
        public const float HeadYawLimit = 70f;
        public const float SpineYawLimit = 30f;
        /// <summary>In a car seat or on a saddle: the back stays against the seat and the hands stay where they are.</summary>
        public const float SeatSpineYaw = 12f;
        public const float BoatSpineYaw = 6f;
        public const float HeadPitchUp = -45f;
        public const float HeadPitchDown = 55f;
    }
}
