using System;
using CityGame.Life;
using CityGame.Town;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// Throwing what is in the hand. The whole way is worked out at once: the thing goes from the pocket to the place where it lands in one change, so it is
    /// never in two places or in none, also when the server stops while it flies. Computers show it flying.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private const float FlySeconds = 3f;
        private const float FlyStep = 0.04f;
        private const float FlyWeight = 14f;

        /// <summary>Something flies: which thing on the ground it becomes, what it is, from where, how fast, and for how long.</summary>
        public event Action<long, ItemDef, Vector3, Vector3, float> Thrown;

        /// <summary>From where and which way a player looks. Replaceable for the self-tests.</summary>
        public delegate bool EyeOf(ulong client, out Vector3 from, out Vector3 way);
        public EyeOf Eye = LifeAim.Eye;

        public string Throw(ulong client)
        {
            string no = life.Blocked(client);
            LifePlayer player = life.Player(client);
            ItemDef held = no == null ? life.Held(player) : null;
            if (held == null)
            {
                return no ?? "Take something in your hand first.";
            }
            no = life.Items.Keep(client, held);
            if (no != null || held.use == "read" || held.use == "wear")
            {
                return no ?? "You cannot throw that.";
            }
            if (life.Clock() < player.fighter.blowAt || !Eye(client, out Vector3 from, out Vector3 way))
            {
                return null;
            }
            player.fighter.blowAt = life.Clock() + 0.6d;
            Vector3 speed = way * Combat.throw_speed + Vector3.up * 2f;
            Vector3 start = from + way * 0.45f;
            Pack pack = life.Items.PackOf(player.owner);
            int slot = player.heldSlot;
            int mark = pack.MarkAt(slot);
            LifeChange change = new LifeChange();
            Vector3 end = Fly(player, start, speed, out float seconds, out LifePlayer target, out TownAgent agent, out RaycastHit hit);
            if (!pack.TakeFrom(slot, 1, change))
            {
                return null;
            }
            DroppedItem drop = life.Items.PutDown(held.id, 1, end, change, null, mark);
            life.Items.Done(player.owner, change);
            player.blow++;
            player.blowKind = BlowKind.Throw;
            life.ShowStatus(player);
            Thrown?.Invoke(drop.id, held, start, speed, seconds);
            if (target != null)
            {
                no = WhyNot(player, target.owner);
                if (no != null)
                {
                    TellOnce(player, no);
                    return null;
                }
                Attacks(player);
                Hurt(player, target, Combat.throw_damage, Weapons.ThrowCause);
                Show(HitKind.Thud, end, -way);
                Note(player, target.owner, Weapons.ThrowCause);
            }
            else if (agent != null && !life.IsNewHere(player.owner))
            {
                life.Town.Struck(agent, player, Weapons.ThrowCause, Combat.throw_damage, true);
            }
            else if (hit.collider != null && Weapons.IsMelee(held.id) && !life.IsNewHere(player.owner))
            {
                BreakAt(player, hit, 2, false);
            }
            return null;
        }

        /// <summary>The way through the air until something is in between. Returns the place just before that.</summary>
        private Vector3 Fly(LifePlayer player, Vector3 at, Vector3 speed, out float seconds, out LifePlayer target, out TownAgent agent, out RaycastHit hit)
        {
            target = null;
            agent = null;
            hit = default;
            for (seconds = 0f; seconds < FlySeconds; seconds += FlyStep)
            {
                Vector3 step = speed * FlyStep;
                if (Physics.Raycast(at, step.normalized, out hit, step.magnitude, VehiclePhysicsWorld.Mask, QueryTriggerInteraction.Ignore))
                {
                    return hit.point + hit.normal * 0.15f;
                }
                at += step;
                speed += Vector3.down * FlyWeight * FlyStep;
                for (int i = 0; i < life.Players.Count; i++)
                {
                    LifePlayer p = life.Players[i];
                    if (p != player && Touches(life.Where(p.client), at))
                    {
                        target = p;
                        return at;
                    }
                }
                agent = life.Town.PersonAt(at, 0.45f);
                if (agent != null)
                {
                    return at;
                }
            }
            return at;
        }

        private static bool Touches(Vector3? feet, Vector3 at)
        {
            return feet.HasValue && at.y > feet.Value.y && at.y < feet.Value.y + 1.9f && new Vector2(at.x - feet.Value.x, at.z - feet.Value.z).sqrMagnitude < 0.45f * 0.45f;
        }
    }
}
