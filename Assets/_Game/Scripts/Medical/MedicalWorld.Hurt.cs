using System;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>From damage to injuries, and first aid.</summary>
    public sealed partial class MedicalWorld
    {
        /// <summary>Before health is taken: how much of a hit counts. New players always keep some health, and other people cannot hurt them.</summary>
        public float Soften(ulong client, float amount, string cause, float health)
        {
            LifePlayer player = life.Player(client);
            if (player == null)
            {
                return amount;
            }
            if (player.bed >= 0)
            {
                // Nobody is hurt in the hospital bed.
                return 0f;
            }
            if (IsNew(player.owner))
            {
                // Under water there is no mercy, but it costs nothing: see Falls.
                return cause == "drowning" ? amount : HurtRules.ByOthers(cause) ? 0f : Mathf.Min(amount, Mathf.Max(0f, health - Rules.new_player_least_health));
            }
            return amount * (1f - life.Drugs.NumbPart(player.owner));
        }

        /// <summary>A hit that counts: what it leaves behind.</summary>
        public void Hurt(ulong client, float amount, string cause)
        {
            LifePlayer player = life.Player(client);
            if (player == null || IsNew(player.owner))
            {
                return;
            }
            MedPerson p = Of(player.owner);
            if (!HurtRules.Hurt(Rules, p.body, amount, cause, life.random))
            {
                return;
            }
            Changed(p);
            Injury worst = null;
            for (int i = 0; i < p.body.injuries.Count; i++)
            {
                Injury one = p.body.injuries[i];
                worst = worst == null || one.severity > worst.severity || one.severity == worst.severity && one.bleeding > worst.bleeding ? one : worst;
            }
            if (worst.Serious && !p.body.down)
            {
                life.Tell(client, BodyText.Of(worst) + ". Go to the hospital" + (p.body.Bleeding > 0 ? ", and stop the bleeding with a bandage or a first aid kit." : "."));
            }
        }

        /// <summary>Health does not grow back by itself further than this.</summary>
        public float HealthCap(ulong client)
        {
            LifePlayer player = life.Player(client);
            return player != null ? Of(player.owner).body.Cap(Rules) : float.MaxValue;
        }

        /// <summary>Uses something from the pharmacy. <paramref name="slot"/> is its place in the pockets. Null when it is not for the body.</summary>
        public string UseCare(LifePlayer player, int slot, ItemDef def, LifePlayer other)
        {
            LifePlayer target = other ?? player;
            MedPerson p = Of(target.owner);
            LifeChange change = new LifeChange();
            if (def.id == Items.Pills)
            {
                if (p.body.sickness == Sickness.None)
                {
                    return other == null ? "You are not sick." : "They are not sick.";
                }
                if (p.body.sickness >= Sickness.Pneumonia)
                {
                    return "Pills do not help against that. A doctor has to look at it.";
                }
                life.Items.PackOf(player.owner).TakeFrom(slot, 1, change);
                p.body.sickness = Sickness.None;
                p.body.cold = 0f;
                Changed(p, change);
                life.Items.Done(player.owner, change);
                return other == null ? "You feel better." : "They feel better.";
            }
            bool kit = def.id == Items.FirstAidKit;
            if (!p.body.down && p.body.Bleeding == 0 && (!kit || HealthOf(target.client) >= Rules.kit_health || p.body.injuries.Count == 0))
            {
                return other == null ? "You do not need that now." : "They do not need that now.";
            }
            if (p.body.down && !kit)
            {
                // A bandage only stops the blood of somebody who lies on the ground.
                p.body.Bandage();
                life.Items.PackOf(player.owner).TakeFrom(slot, 1, change);
                Changed(p, change);
                life.Items.Done(player.owner, change);
                return "The bleeding stops. They still need a doctor, or a first aid kit.";
            }
            life.Items.PackOf(player.owner).TakeFrom(slot, 1, change);
            p.body.Bandage();
            if (p.body.down)
            {
                BringRound(target, p, Rules.round_health, "Somebody helped you. You can stand again, but you need a doctor.");
            }
            else if (kit)
            {
                Raise(target.client, Rules.kit_health);
            }
            Changed(p, change);
            life.Items.Done(player.owner, change);
            life.Act(player);
            if (other != null)
            {
                life.Tell(target.client, "Somebody gave you first aid.");
            }
            return (other == null ? "The bleeding stops." : "You gave them first aid.") + (p.body.Untreated(true) > 0 ? " It is not healed: a doctor has to look at it." : string.Empty);
        }

        /// <summary>First aid with what is in the hand: for the person in front, else for oneself.</summary>
        public string UseHeld(LifePlayer player, ItemDef def)
        {
            LifePlayer other = life.Player(life.InFrontOf(player.client)) ?? NearestDown(player);
            if (other != null)
            {
                BodyState body = Of(other.owner).body;
                bool sick = def.id == Items.Pills && body.sickness != Sickness.None && body.sickness < Sickness.Pneumonia;
                bool hurt = def.id != Items.Pills && (body.down || body.Bleeding > 0);
                other = sick || hurt ? other : null;
            }
            return UseCare(player, player.heldSlot, def, other);
        }

        /// <summary>Somebody who lies on the ground within reach. They are too low to be "in front" of somebody who looks ahead.</summary>
        public LifePlayer NearestDown(LifePlayer player)
        {
            Vector3? at = life.Where(player.client);
            LifePlayer best = null;
            float nearest = 2.6f * 2.6f;
            for (int i = 0; i < life.Players.Count && at.HasValue; i++)
            {
                LifePlayer other = life.Players[i];
                Vector3? there = other != player && Of(other.owner).body.down ? life.Where(other.client) : null;
                if (there.HasValue && (there.Value - at.Value).sqrMagnitude < nearest)
                {
                    nearest = (there.Value - at.Value).sqrMagnitude;
                    best = other;
                }
            }
            return best;
        }
    }
}
