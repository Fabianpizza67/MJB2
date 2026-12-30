using System.Collections.Generic;
using CityGame.Core;
using CityGame.Crime;
using CityGame.Crime.Scene;
using CityGame.Network;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>The keys for fighting. The numbers are sent.</summary>
    public enum FightAsk : byte
    {
        Punch = 0,
        Block = 1,
        Throw = 2,
        Reload = 3,

        /// <summary>The trigger of a gun: pressed or let go.</summary>
        Trigger = 4
    }

    /// <summary>
    /// Fighting over the network. A client only says which key went down or up; there is no answer to wait for, because the next punch must not wait either.
    /// What is seen of it goes only to whoever is close enough to see it.
    /// </summary>
    public sealed partial class LifeNet
    {
        private const float HitSeen = 70f;
        private const float ThrowSeen = 90f;

        private readonly HashSet<ulong> toldBroken = new HashSet<ulong>();

        private void BeginCrime()
        {
            life.Crime.HitSeen += OnHit;
            life.Crime.Thrown += OnThrown;
            life.Crime.Kicked += OnKick;
            life.Crime.BrokenChanged += OnBroken;
            Economy.Wallets.Service.Moved += life.Crime.CashMoved;
            World.Interiors.CityDoorsNet.BrokenDoor = life.Crime.IsDoorBroken;
            Shop.ShopController.Books = client => life.ShowPage(client, CityGame.Crime.CrimeWorld.BooksPage);
        }

        private void EndCrime()
        {
            life.Crime.HitSeen -= OnHit;
            life.Crime.Thrown -= OnThrown;
            life.Crime.Kicked -= OnKick;
            life.Crime.BrokenChanged -= OnBroken;
            if (Economy.Wallets.Current != null)
            {
                Economy.Wallets.Current.Moved -= life.Crime.CashMoved;
            }
            World.Interiors.CityDoorsNet.BrokenDoor = null;
            Shop.ShopController.Books = null;
            toldBroken.Clear();
        }

        private void TickCrime()
        {
            foreach (ulong id in here)
            {
                if (toldBroken.Add(id))
                {
                    IReadOnlyList<BrokenThing> all = life.Crime.Broken;
                    for (int i = 0; i < all.Count; i++)
                    {
                        Tell(all[i], RpcTarget.Single(id, RpcTargetUse.Temp));
                    }
                }
            }
            toldBroken.IntersectWith(here);
        }

        public void Fight(FightAsk what, bool on = true)
        {
            FightRpc((byte)what, on);
        }

        [Rpc(SendTo.Server)]
        private void FightRpc(byte what, bool on, RpcParams rpcParams = default)
        {
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!RpcGuard.Allow(sender, RpcGuard.Kind.Action) || life == null || life.Player(sender) == null)
            {
                return;
            }
            life.Player(sender).idle = 0f;
            string answer = null;
            switch ((FightAsk)what)
            {
                case FightAsk.Punch: answer = life.Crime.Punch(sender); break;
                case FightAsk.Block: life.Crime.SetBlock(sender, on); break;
                case FightAsk.Throw: answer = life.Crime.Throw(sender); break;
                case FightAsk.Reload: answer = life.Crime.Reload(sender); break;
                case FightAsk.Trigger: answer = life.Crime.Trigger(sender, on); break;
                default: RpcGuard.Invalid(sender, "fight request"); break;
            }
            if (!string.IsNullOrEmpty(answer))
            {
                life.Tell(sender, answer);
            }
        }

        private void OnHit(HitKind kind, Vector3 at, Vector3 way)
        {
            foreach (ulong id in here)
            {
                Vector3? eyes = life.Where(id);
                if (eyes.HasValue && (eyes.Value - at).sqrMagnitude < HitSeen * HitSeen)
                {
                    HitRpc((byte)kind, at, way, (ushort)life.config.combat.blood_seconds, RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams, Delivery = RpcDelivery.Unreliable)]
        private void HitRpc(byte kind, Vector3 at, Vector3 way, ushort seconds, RpcParams to)
        {
            HitScene.Show((HitKind)kind, at, way, seconds);
        }

        private void OnThrown(long drop, ItemDef def, Vector3 from, Vector3 speed, float seconds)
        {
            foreach (ulong id in here)
            {
                Vector3? eyes = life.Where(id);
                if (eyes.HasValue && (eyes.Value - from).sqrMagnitude < ThrowSeen * ThrowSeen)
                {
                    ThrownRpc(drop, (short)def.index, from, speed, seconds, RpcTarget.Single(id, RpcTargetUse.Temp));
                }
            }
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void ThrownRpc(long drop, short item, Vector3 from, Vector3 speed, float seconds, RpcParams to)
        {
            if (!HeadlessMode.Active)
            {
                FlyingItem.Show(drop, Items.At(item), from, speed, seconds);
            }
        }

        private void OnKick(ulong client, float up, float side)
        {
            KickRpc(up, side, RpcTarget.Single(client, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void KickRpc(float up, float side, RpcParams to)
        {
            if (PlayerLife.Local != null && !HeadlessMode.Active)
            {
                PlayerLife.Local.GetComponent<Player.PlayerView>().Kick(up, side);
            }
        }

        private void OnBroken(BrokenThing thing, bool on)
        {
            if (on)
            {
                Tell(thing, RpcTarget.ClientsAndHost);
            }
            else
            {
                MendedRpc(thing.id);
            }
        }

        private void Tell(BrokenThing thing, RpcParams to)
        {
            BreakSpot s = thing.spot;
            BrokenRpc(thing.id, (byte)s.kind, s.place, (short)s.part, s.at, s.yaw, s.width, s.height, to);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void BrokenRpc(long id, byte kind, long place, short part, Vector3 at, float yaw, float width, float height, RpcParams to)
        {
            BrokenScene.Set(id, new BreakSpot { kind = (BreakKind)kind, place = place, part = part, at = at, yaw = yaw, width = width, height = height });
        }

        [Rpc(SendTo.ClientsAndHost)]
        private void MendedRpc(long id)
        {
            BrokenScene.Remove(id);
        }
    }
}
