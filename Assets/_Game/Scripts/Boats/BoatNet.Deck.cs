using CityGame.Core;
using CityGame.Life;
using CityGame.Network;
using CityGame.Player;
using CityGame.Player.Deck;
using CityGame.World;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Boats
{
    /// <summary>A boat one can walk around on: the yacht. Seats, the helm, the anchor, the ladder and the music are things to look at and use.</summary>
    public sealed partial class BoatNet : IDeck
    {
        private const float UseReach = 2.6f;

        private readonly NetworkVariable<bool> anchored = new NetworkVariable<bool>();
        private readonly NetworkVariable<byte> music = new NetworkVariable<byte>();
        private DeckMount[] walkers = new DeckMount[0];

        // Server: where they walked last. Somebody who disconnects has no body any more when the question comes where they were.
        private Vector3[] walked = new Vector3[0];

        public Transform DeckRoot => transform;
        public DeckShape Shape { get; private set; }
        public byte DeckId => (byte)(1 + NetworkObjectId % 255);
        public DeckUse[] Uses { get; private set; }
        public Vector3 DeckExit => transform.TransformPoint(new Vector3(0f, -0.9f, -Spec.length * 0.5f - 1f));
        public bool Walkable => Spec.walkers > 0;
        public bool Anchored => anchored.Value;

        /// <summary>0 is off, else the number of a station.</summary>
        public int Music => music.Value;

        private void BeginDeck()
        {
            if (!Walkable)
            {
                return;
            }
            Shape = YachtPlan.Shape();
            walkers = new DeckMount[Spec.walkers];
            walked = new Vector3[Spec.walkers];
            for (int i = 0; i < walkers.Length; i++)
            {
                walkers[i] = new DeckMount(this, YachtPlan.AfterBoarding, 0f);
            }
            System.Collections.Generic.List<DeckUse> uses = new System.Collections.Generic.List<DeckUse>();
            for (int i = 0; i < YachtPlan.Seats.Length; i++)
            {
                int place = i;
                Vector3 centre = i == 0 ? new Vector3(-0.75f, 1.62f, 1.2f) : YachtPlan.Seats[i] + new Vector3(0f, 0.5f, 0f);
                Vector3 size = i == 0 ? new Vector3(1.1f, 0.9f, 1.3f) : new Vector3(0.75f, 0.9f, 0.75f);
                uses.Add(new DeckUse(1 + i, centre, size, () => crew.Value[place] != BoatCrew.Empty ? null : place == 0 ? "E: Take the helm" : "E: Sit down"));
            }
            uses.Add(new DeckUse(YachtPlan.Anchor, new Vector3(0f, 1.85f, 5.02f), new Vector3(0.5f, 0.55f, 0.6f), () => anchored.Value ? "E: Raise the anchor" : "E: Drop the anchor"));
            uses.Add(new DeckUse(YachtPlan.Ladder, new Vector3(1.3f, 0.3f, -6.5f), new Vector3(0.7f, 0.9f, 0.4f), () => "E: Down the swim ladder"));
            uses.Add(new DeckUse(YachtPlan.Music, new Vector3(1.02f, 2.1f, -2.45f), new Vector3(0.5f, 0.55f, 0.35f), MusicPrompt));
            uses.Add(new DeckUse(YachtPlan.Bed, new Vector3(0f, 0.1f, 4.2f), new Vector3(1.5f, 0.6f, 1.7f), () => "E: About this bed"));
            for (int i = 0; i < YachtPlan.FishingSpots.Length; i++)
            {
                uses.Add(new DeckUse(YachtPlan.Fish + i, YachtPlan.FishingSpots[i] + new Vector3(0f, 0.75f, 0f), new Vector3(0.35f, 0.7f, 0.35f), () => "Fishing spot"));
            }
            Uses = uses.ToArray();
            if (!HeadlessMode.Active)
            {
                GameObject ladder = new GameObject("Ladder");
                ladder.transform.SetParent(transform, false);
                ladder.AddComponent<BoatLadder>().Set(this, new Vector3(1.3f, -0.4f, -6.75f), new Vector3(1.1f, 1.7f, 0.6f));
                gameObject.AddComponent<BoatMusic>().Set(this);
            }
        }

        private string MusicPrompt()
        {
            string on = BoatMusic.NameOf(music.Value);
            return on == null ? "E: Music on" : "E: Next station  (" + on + ")";
        }

        /// <summary>Somebody starts to walk: where the server says, beside the seat they leave, or where one comes on board.</summary>
        private void PlaceWalker(PlayerController rider, DeckMount mount, int before)
        {
            if (walkFrom.HasValue)
            {
                mount.Start = walkFrom.Value;
                mount.StartYaw = walkYaw;
                walkFrom = null;
                return;
            }
            bool sat = before >= 0 && before < YachtPlan.Seats.Length;
            bool swam = rider.transform.position.y < MapLayout.WaterLevel - 0.3f;
            mount.Start = sat ? YachtPlan.Beside[before] : swam ? YachtPlan.AfterSwimming : YachtPlan.AfterBoarding;
            mount.StartYaw = sat ? YachtPlan.Yaws[before] : 0f;
        }

        // Server: the place of the next one who starts to walk, when it is not where one normally begins.
        private Vector3? walkFrom;
        private float walkYaw;

        public void ServerWalkFrom(Vector3 local, float yaw)
        {
            walkFrom = local;
            walkYaw = yaw;
        }

        public void ServerAnchor(bool down)
        {
            anchored.Value = down;
        }

        public void ServerMusic(int station)
        {
            music.Value = (byte)station;
        }

        /// <summary>Server: where somebody walks now, or null when they sit or are not here.</summary>
        public Vector3? WalksAt(ulong client)
        {
            PlayerController player = ControllerOf(client);
            int place = crew.Value.SeatOf(client) - mounts.Length;
            if (player == null && place >= 0)
            {
                return walked[place];
            }
            return player != null && player.OnDeck != null && ReferenceEquals(player.OnDeck.Deck, this) ? player.DeckState.position : (Vector3?)null;
        }

        public void ServerOverboard(ulong client, Vector3 local)
        {
            if (LifeWorld.Exists)
            {
                Tell(client, LifeWorld.Current.Boats.Overboard(client, transform.TransformPoint(local)));
            }
        }

        public void LocalUse(int id)
        {
            UseRpc((byte)id);
        }

        public void RequestAnchor()
        {
            UseRpc(YachtPlan.Anchor);
        }

        public void RequestLadder()
        {
            EnterRpc();
        }

        [Rpc(SendTo.Server)]
        private void UseRpc(byte id, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            int place = crew.Value.SeatOf(sender);
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || !LifeWorld.Exists || !Walkable || place < 0)
            {
                return;
            }
            DeckUse use = DeckMount.Find(this, id);
            Vector3? at = WalksAt(sender);
            // The anchor also has a switch at the helm.
            bool allowed = place == 0 ? id == YachtPlan.Anchor : use != null && at.HasValue && use.Distance(at.Value + Vector3.up) <= UseReach;
            if (allowed)
            {
                Tell(sender, LifeWorld.Current.Boats.Use(sender, entry, id));
            }
        }
    }

    /// <summary>The swim ladder from the water.</summary>
    public sealed class BoatLadder : Interactable
    {
        private BoatNet boat;

        public void Set(BoatNet owner, Vector3 centre, Vector3 size)
        {
            boat = owner;
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.center = centre;
            box.size = size;
        }

        public override string Prompt => boat == null || !boat.IsSpawned ? null : boat.Locked ? "Swim ladder  (locked)" : "E: Climb the swim ladder";

        public override void Interact(bool repeat)
        {
            if (!repeat && boat != null && boat.IsSpawned)
            {
                boat.RequestLadder();
            }
        }
    }
}
