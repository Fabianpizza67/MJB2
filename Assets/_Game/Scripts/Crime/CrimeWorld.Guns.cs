using CityGame.Life;
using CityGame.Town;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>
    /// Guns: rounds in the magazine, reloading, spread and recoil. The number of rounds in a gun is the mark of its place in the pockets, so it stays with the
    /// gun wherever that goes. Every round is taken from there before the shot, in the same change that is stored.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private const float KickMost = 9f;
        private const float KickBack = 6f;

        /// <summary>The view of this player kicks up: degrees up and to the side.</summary>
        public event System.Action<ulong, float, float> Kicked;

        /// <summary>The trigger is pulled or let go. With an empty gun it is reloaded.</summary>
        public string Trigger(ulong client, bool down)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return null;
            }
            player.fighter.trigger = false;
            if (!down)
            {
                return null;
            }
            string no = life.Blocked(client);
            ItemDef held = life.Held(player);
            GunRules gun = no == null && held != null ? Weapons.Gun(life.config, held.id) : null;
            if (gun == null)
            {
                return no;
            }
            no = Fire(player, held, gun);
            player.fighter.trigger = gun.automatic > 0 && no == null;
            return no;
        }

        private void StepGun(LifePlayer player)
        {
            Fighter f = player.fighter;
            if (f.reloadUntil >= 0d && life.Clock() >= f.reloadUntil)
            {
                f.reloadUntil = -1d;
                Load(player, f.reloadSlot);
            }
            if (!f.trigger)
            {
                return;
            }
            ItemDef held = life.Held(player);
            GunRules gun = held != null ? Weapons.Gun(life.config, held.id) : null;
            if (gun == null || gun.automatic <= 0 || life.Blocked(player.client) != null)
            {
                f.trigger = false;
                return;
            }
            if (life.Clock() >= f.shotAt && Fire(player, held, gun) != null)
            {
                f.trigger = false;
            }
        }

        private string Fire(LifePlayer player, ItemDef held, GunRules gun)
        {
            Fighter f = player.fighter;
            double now = life.Clock();
            if (now < f.shotAt || f.reloadUntil > now)
            {
                return null;
            }
            Pack pack = life.Items.PackOf(player.owner);
            int rounds = pack.MarkAt(player.heldSlot);
            if (rounds <= 0)
            {
                f.shotAt = now + 0.4d;
                return Reload(player.client) ?? "Click. Reloading...";
            }
            if (player.duty != Jobs.Police)
            {
                string no = WhyNot(player, 0);
                if (no != null)
                {
                    f.shotAt = now + 1d;
                    return no;
                }
            }
            LifeChange change = new LifeChange();
            pack.SetMark(player.heldSlot, rounds - 1, change);
            life.Items.Done(player.owner, change);
            f.shotAt = now + gun.wait_seconds;
            player.handsUp = false;
            f.blocks = false;
            float kick = KickOf(f, now);
            f.kick = Mathf.Min(KickMost, kick + gun.recoil);
            f.kickAt = now;
            life.Act(player);
            Attacks(player);
            bool hit = false;
            for (int i = 0; i < gun.pellets; i++)
            {
                hit |= Bullet(player, held.id, gun, gun.spread + kick);
            }
            Kicked?.Invoke(player.client, gun.recoil * (1f + 0.25f * (float)life.random.NextDouble()), gun.recoil * ((float)life.random.NextDouble() - 0.5f));
            NoteShot(player, hit);
            return null;
        }

        /// <summary>How far off the next shot can be because of the ones before it: it calms down by itself.</summary>
        private static float KickOf(Fighter f, double now)
        {
            return Mathf.Max(0f, f.kick - (float)(now - f.kickAt) * KickBack);
        }

        /// <summary>One bullet: the first body, car, window or wall on its way. True when it hit somebody who plays.</summary>
        private bool Bullet(LifePlayer player, string item, GunRules gun, float spread)
        {
            bool pistol = item == Items.Pistol || item == Items.DockPistol;
            float range = pistol ? life.config.law.gun_range : gun.range;
            float damage = pistol ? life.config.law.gun_damage : gun.damage;
            LifeAim.Spread = spread;
            LifePlayer target = life.Player(life.PersonAimedAt(player.client, range));
            LifeAim.Spread = 0f;
            if (target != null)
            {
                string no = player.duty == Jobs.Police && !life.IsDetained(target.owner) ? null : WhyNot(player, target.owner);
                if (no != null)
                {
                    TellOnce(player, no);
                    return false;
                }
                Vector3 there = life.Where(target.client) ?? Vector3.zero;
                Taken(target, 1, Combat.gun_knock_hits * Mathf.Max(1, gun.pellets / 2), life.config.law.knockout_seconds);
                Hurt(player, target, damage, Weapons.ShotCause);
                Show(HitKind.Blood, there + Vector3.up * 1.2f, (there - (life.Where(player.client) ?? there)).normalized);
                return true;
            }
            TownAgent agent = life.Town.AimedAt(player.client, range);
            if (agent != null)
            {
                Vector3 there = agent.now.at;
                life.Town.Struck(agent, player, Weapons.ShotCause, damage * Mathf.Max(1f, gun.pellets * 0.6f), false);
                Show(HitKind.Blood, there + Vector3.up * 1.2f, Vector3.zero);
                return false;
            }
            if (!life.Medical.HitAbsent(player, range))
            {
                ShootThing(player, range);
            }
            return false;
        }

        private void NoteShot(LifePlayer player, bool hit)
        {
            if (life.Clock() <= player.shotNoteAt && !hit)
            {
                return;
            }
            bool police = player.duty == Jobs.Police;
            if (life.Clock() > player.shotNoteAt)
            {
                life.WriteCrime("shots", life.Where(player.client), player.owner, 0, police ? "by an officer at work" : "with a gun");
                if (!police)
                {
                    life.AlertPolice("Shots fired at " + LifeWorld.PlaceName(life.Where(player.client)) + ".");
                }
            }
            player.shotNoteAt = life.Clock() + 20d;
        }

        /// <summary>The key for reloading. Null when it starts.</summary>
        public string Reload(ulong client)
        {
            LifePlayer player = life.Player(client);
            string no = life.Blocked(client);
            ItemDef held = player != null && no == null ? life.Held(player) : null;
            GunRules gun = held != null ? Weapons.Gun(life.config, held.id) : null;
            if (gun == null)
            {
                return no;
            }
            Pack pack = life.Items.PackOf(player.owner);
            if (player.fighter.reloadUntil > life.Clock())
            {
                return null;
            }
            if (pack.MarkAt(player.heldSlot) >= gun.magazine)
            {
                return "It is full.";
            }
            if (pack.Count(Weapons.RoundsOf(held.id)) == 0)
            {
                return "Click. No more rounds.";
            }
            player.fighter.reloadSlot = player.heldSlot;
            player.fighter.reloadUntil = life.Clock() + gun.reload_seconds;
            player.blow++;
            player.blowKind = BlowKind.Reload;
            life.ShowStatus(player);
            return null;
        }

        /// <summary>The end of reloading: rounds go from the pocket into the gun, all in one change. Nothing happens when the gun is not in the hand any more.</summary>
        private void Load(LifePlayer player, int slot)
        {
            ItemDef held = life.Held(player);
            GunRules gun = held != null && slot == player.heldSlot ? Weapons.Gun(life.config, held.id) : null;
            if (gun == null || life.Blocked(player.client) != null)
            {
                return;
            }
            Pack pack = life.Items.PackOf(player.owner);
            string rounds = Weapons.RoundsOf(held.id);
            int had = pack.MarkAt(slot);
            int part = Mathf.Min(gun.magazine - had, pack.Count(rounds));
            LifeChange change = new LifeChange();
            if (part > 0 && pack.Take(rounds, part, change))
            {
                pack.SetMark(slot, had + part, change);
                life.Items.Done(player.owner, change);
            }
        }

        /// <summary>A bullet that hits nobody: a car, a window or something in the street.</summary>
        private void ShootThing(LifePlayer player, float range)
        {
            VehicleEntry car = life.CarAimedAt(player.client, Mathf.Min(range, 45f));
            if (car != null)
            {
                BreakCar(player, car);
                return;
            }
            if (Look(player.client, range, out RaycastHit hit))
            {
                Show(HitKind.Dust, hit.point, hit.normal);
                BreakAt(player, hit, 2, false);
            }
        }
    }
}
