using System;
using CityGame.Characters.Animation;
using UnityEngine;

namespace CityGame.Player.Deck
{
    /// <summary>Something on board that can be used: a seat, a door, the helm.</summary>
    public sealed class DeckUse
    {
        public int id;
        public Vector3 min;
        public Vector3 max;

        /// <summary>What it says now, or null when there is nothing to do.</summary>
        public Func<string> prompt;

        public DeckUse(int id, Vector3 centre, Vector3 size, Func<string> prompt)
        {
            this.id = id;
            min = centre - size * 0.5f;
            max = centre + size * 0.5f;
            this.prompt = prompt;
        }

        /// <summary>Metres from a point to the box.</summary>
        public float Distance(Vector3 from)
        {
            return Vector3.Distance(from, Vector3.Min(max, Vector3.Max(min, from)));
        }
    }

    /// <summary>A vehicle people can walk around in.</summary>
    public interface IDeck
    {
        /// <summary>The picture of the vehicle: everybody on board is drawn in its space.</summary>
        Transform DeckRoot { get; }
        DeckShape Shape { get; }

        /// <summary>Never 0. Goes with every message about somebody on board, so a late one about another place is not mixed up.</summary>
        byte DeckId { get; }
        DeckUse[] Uses { get; }

        /// <summary>A free place beside the vehicle, shown until the place of the server comes.</summary>
        Vector3 DeckExit { get; }

        /// <summary>The local player uses something.</summary>
        void LocalUse(int id);

        /// <summary>Server: somebody walked, fell or was thrown off.</summary>
        void ServerOverboard(ulong client, Vector3 local);
    }

    /// <summary>Being on board on your own feet. The vehicle carries you; within it you walk as anywhere else.</summary>
    public sealed class DeckMount : IPlayerMount
    {
        private readonly Transform eye;

        public DeckMount(IDeck deck, Vector3 start, float startYaw)
        {
            Deck = deck;
            Start = start;
            StartYaw = startYaw;
            Local = start;
            Yaw = startYaw;
            eye = new GameObject("DeckEye").transform;
            eye.SetParent(deck.DeckRoot, false);
            eye.localPosition = start + Vector3.up * deck.Shape.eye;
        }

        public IDeck Deck { get; }

        /// <summary>Where somebody begins. The server may set it just before it puts somebody here.</summary>
        public Vector3 Start { get; set; }
        public float StartYaw { get; set; }

        /// <summary>Where they are now, in the space of the vehicle, and which way they look in it.</summary>
        public Vector3 Local { get; private set; }
        public float Yaw { get; private set; }

        public Transform Vehicle => Deck.DeckRoot;
        public Vector3 SeatPosition => Vehicle.TransformPoint(Local);
        public float SeatYaw => Vehicle.eulerAngles.y + Yaw;
        public Transform EyeAnchor => eye;
        public Vector3 DoorPoint => eye.position;
        public float LookUp => -85f;
        public float LookDown => 85f;
        public float FieldOfView => 0f;
        public Vector3 ExitSpot => Deck.DeckExit;

        public void Move(Vector3 local, float yaw)
        {
            Local = local;
            Yaw = yaw;
            eye.localPosition = local + Vector3.up * Deck.Shape.eye;
        }

        public bool Fit(byte bodyType, Vector3 size, SeatPose into)
        {
            return false;
        }

        /// <summary>The use somebody looks at, before anything solid is in the way. Null when there is none.</summary>
        public static DeckUse Aim(IDeck deck, Vector3 from, Vector3 way, float reach)
        {
            DeckUse[] uses = deck.Uses;
            float wall = Mathf.Min(reach, deck.Shape.Ray(from, way) + 0.25f);
            DeckUse best = null;
            for (int i = 0; uses != null && i < uses.Length; i++)
            {
                if (DeckShape.Hit(uses[i].min, uses[i].max, from, way, out float at) && at <= wall && uses[i].prompt() != null)
                {
                    wall = at;
                    best = uses[i];
                }
            }
            return best;
        }

        public static DeckUse Find(IDeck deck, int id)
        {
            DeckUse[] uses = deck.Uses;
            for (int i = 0; uses != null && i < uses.Length; i++)
            {
                if (uses[i].id == id)
                {
                    return uses[i];
                }
            }
            return null;
        }
    }
}
