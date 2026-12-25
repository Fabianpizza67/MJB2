using CityGame.Core;
using CityGame.Player.Deck;
using CityGame.Player.Movement;
using UnityEngine;

namespace CityGame.Player
{
    /// <summary>
    /// Walking around in a vehicle that may move. The same prediction, checks and playback as on the street, but in the space of the vehicle: the
    /// server and the clients exchange places on board, and every computer puts them where it shows the vehicle.
    /// </summary>
    public partial class PlayerController
    {
        private MoveAuthority deckAuthority;
        private bool deckKnown = true;

        /// <summary>The vehicle walked in now, 0 on the street.</summary>
        private byte DeckNow => deck != null ? deck.Deck.DeckId : (byte)0;

        /// <summary>Server: the simulation that counts now.</summary>
        private MoveAuthority Walking => deckAuthority ?? authority;

        /// <summary>The place that the walking is measured in: on board that of the vehicle.</summary>
        public Vector3 MotionPlace => deck != null ? deck.Local : transform.position;

        /// <summary>Server: where somebody on board really is.</summary>
        public MoveState DeckState => deckAuthority != null ? deckAuthority.State : default;

        /// <summary>Somebody steps on board, off, or from one place on board to another.</summary>
        private void ChangeDeck(DeckMount before)
        {
            if (deck == null && before == null)
            {
                return;
            }
            glide = Vector3.zero;
            if (deck != null)
            {
                deckSimulator.Shape = deck.Deck.Shape;
                deck.Move(deck.Start, deck.StartYaw);
            }
            if (IsServer && authority != null)
            {
                if (deckAuthority != null)
                {
                    authority.Follow(deckAuthority.Handled);
                    deckAuthority = null;
                }
                if (deck != null)
                {
                    placement++;
                    deckAuthority = new MoveAuthority(deckSimulator, new MoveState(deck.Start));
                    deckAuthority.Place(deck.Start, deck.StartYaw);
                    deckAuthority.Follow(authority.Handled);
                }
            }
            if (predictor != null)
            {
                predictor.Switch(deck != null ? deckSimulator : (IMoveSimulator)simulator, new MoveState(deck != null ? deck.Start : transform.position));
                for (int i = 0; i < sentUpTo.Length; i++)
                {
                    sentUpTo[i] = predictor.Newest;
                }
                deckKnown = false;
            }
            if (playback != null)
            {
                playback = NewPlayback();
            }
            if (deck != null)
            {
                awaitingPlacement = false;
                if (IsOwner)
                {
                    view.ToDeck(deck.Vehicle);
                }
                Transform root = deck.Vehicle;
                transform.SetPositionAndRotation(root.TransformPoint(deck.Local), root.rotation * Quaternion.Euler(0f, deck.Yaw, 0f));
            }
        }

        private void UpdateDeck()
        {
            Vector3 local = deck.Local;
            float yaw = deck.Yaw;
            if (deckAuthority != null)
            {
                deckAuthority.Frozen = authority.Frozen;
            }
            if (IsOwner)
            {
                MoveOwn();
                local = predictor != null ? predictor.Current.position : deckAuthority.State.position;
                yaw = view.Yaw;
            }
            else if (IsServer)
            {
                deckAuthority.Elapse(Time.unscaledDeltaTime);
                local = deckAuthority.State.position;
                yaw = deckAuthority.Yaw;
            }
            else if (playback.Read(Time.unscaledTimeAsDouble, Time.unscaledDeltaTime, out Vector3 shown, out float turned))
            {
                local = shown;
                yaw = turned;
            }
            deck.Move(local, yaw);
            Transform root = deck.Vehicle;
            transform.SetPositionAndRotation(root.TransformPoint(local), root.rotation * Quaternion.Euler(0f, yaw, 0f));
            if (IsServer && !deck.Deck.Shape.inside.Contains(deckAuthority.State.position))
            {
                deck.Deck.ServerOverboard(OwnerClientId, deckAuthority.State.position);
            }
        }

        /// <summary>Server: a jolt of the vehicle throws somebody on board some metres, up to the first wall.</summary>
        public void ServerJolt(Vector3 by)
        {
            if (deckAuthority == null || deck == null)
            {
                return;
            }
            DeckShape shape = deck.Deck.Shape;
            Vector3 at = deckAuthority.State.position;
            const int parts = 8;
            for (int i = 0; i < parts; i++)
            {
                at = shape.Slide(at, by.x / parts, 0, DeckSimulator.StepUp);
                at = shape.Slide(at, by.z / parts, 2, DeckSimulator.StepUp);
            }
            deckAuthority.Shove(at);
        }
    }
}
