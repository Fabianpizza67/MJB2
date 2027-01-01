using CityGame.Characters.Animation;
using CityGame.Characters.Seats;
using CityGame.Player;
using CityGame.Player.Deck;
using CityGame.Player.Movement;
using CityGame.Tv;
using UnityEngine;

namespace CityGame.Characters
{
    /// <summary>What a television needs to draw this player somewhere else: the same things that the other players get, out of the state of the server.</summary>
    public sealed partial class PlayerPose
    {
        /// <summary>Server: fills in the place, the way they face and what they do. <paramref name="velocity"/> is how fast they move in the world.</summary>
        internal void FillTv(ref TvPersonStep s, Vector3 velocity)
        {
            s.emote = emote.Value;
            s.flags = s.item != 0 || character != null && character.Holding ? TvPersonStep.Holding : (byte)0;
            IPlayerMount mount = controller.Mount;
            DeckMount deck = controller.OnDeck;
            MoveAuthority walking = controller.Authority;
            s.yaw = deck != null ? deck.Vehicle.eulerAngles.y + deck.Yaw : walking != null ? walking.Yaw : transform.eulerAngles.y;
            float pitch = Mathf.Clamp(controller.LookPitch, -Look.MaxPitch, Look.MaxPitch);
            bool still = mount != null && deck == null;
            bool lies = mount is Vehicles.VehicleSeatMount place && place.Resting || mount is Medical.BedMount || mount is Life.EscortMount led && led.Lies || mount is Life.RideMount ride && ride.Lies;
            if (lies)
            {
                s.yaw = mount.SeatYaw;
                s.stance = (byte)Stance.Bed;
                pitch = 0f;
            }
            else if (mount is Life.EscortMount || mount is Life.RideMount walks && walks.Walks)
            {
                s.yaw = mount.SeatYaw;
                still = false;
            }
            else if (still)
            {
                s.flags |= TvPersonStep.Seated;
                s.at = mount.SeatPosition;
                s.yaw = mount.SeatYaw;
                s.stance = mount is Boats.BoatMount boat ? (byte)boat.Stance : s.stance == (byte)Stance.Down ? (byte)Stance.None : s.stance;
            }
            else if (IsSeated && SeatRegistry.TryGet(seat.Value, out SeatInfo info))
            {
                still = true;
                s.flags |= TvPersonStep.Seated;
                s.at = info.position;
                s.yaw = info.yaw;
                s.stance = info.lies ? (byte)Stance.Bed : s.stance;
            }
            Vector3 local = still || lies ? Vector3.zero : Quaternion.Euler(0f, -s.yaw, 0f) * velocity;
            bool grounded = still || lies || deck != null || walking == null || walking.State.grounded;
            s.anim = AnimPack.From(new Vector2(local.x, local.z), walking != null && !still ? walking.State.verticalVelocity : 0f, grounded, !still && walking != null && walking.Sprinting, pitch).ToUInt();
        }
    }
}
