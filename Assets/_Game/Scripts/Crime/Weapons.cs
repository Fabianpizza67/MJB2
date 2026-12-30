using CityGame.Life;

namespace CityGame.Crime
{
    /// <summary>What a stroke with something does.</summary>
    public struct Blow
    {
        /// <summary>The words for the medical part of the game, see HurtRules.</summary>
        public string cause;
        public float damage;
        public float reach;
        public float wait;

        /// <summary>Percent that is stopped by somebody who blocks.</summary>
        public float block;

        /// <summary>How hard it hits a door or a window: 0 is a bare hand.</summary>
        public int force;
        public bool fist;
    }

    /// <summary>Which things are weapons, and what they do. The numbers come from life.config.json.</summary>
    public static class Weapons
    {
        public const string PunchCause = "a punch";
        public const string KnifeCause = "a knife";
        public const string StrokeCause = "a stroke";
        public const string ThrowCause = "something that was thrown";
        public const string ShotCause = "a gunshot";
        private const float ArmReach = 2f;

        /// <summary>The rules of a gun, or null for something else.</summary>
        public static GunRules Gun(LifeConfig config, string item)
        {
            switch (item)
            {
                case Items.Pistol:
                case Items.DockPistol: return config.guns.pistol;
                case Items.Shotgun: return config.guns.shotgun;
                case Items.Rifle: return config.guns.rifle;
                case Items.Carbine: return config.guns.carbine;
                default: return null;
            }
        }

        public static bool IsGun(string item)
        {
            return item == Items.Pistol || item == Items.DockPistol || IsLong(item);
        }

        /// <summary>A gun for two hands.</summary>
        public static bool IsLong(string item)
        {
            return item == Items.Shotgun || item == Items.Rifle || item == Items.Carbine;
        }

        public static string RoundsOf(string gun)
        {
            return gun == Items.Shotgun ? Items.Shells : gun == Items.Rifle || gun == Items.Carbine ? Items.RifleRounds : Items.Ammo;
        }

        public static bool IsRounds(string item)
        {
            return item == Items.Ammo || item == Items.Shells || item == Items.RifleRounds;
        }

        /// <summary>Something to threaten people with.</summary>
        public static bool Threatens(string item)
        {
            return IsGun(item) || item == Items.Knife;
        }

        public static bool IsMelee(string item)
        {
            return item == Items.Knife || item == Items.Bat || item == Items.Crowbar || item == Items.Hammer;
        }

        public static Blow Fist(CombatRules rules)
        {
            return new Blow { cause = PunchCause, damage = rules.fist_damage, reach = ArmReach, wait = rules.fist_wait_seconds, block = rules.block_percent, fist = true };
        }

        public static Blow Melee(CombatRules rules, string item)
        {
            Blow blow = new Blow { cause = StrokeCause, reach = ArmReach + 0.4f, wait = rules.melee_wait_seconds, block = rules.block_percent };
            switch (item)
            {
                case Items.Knife:
                    blow.cause = KnifeCause;
                    blow.damage = rules.knife_damage;
                    blow.reach = ArmReach;
                    blow.block = rules.block_knife_percent;
                    blow.force = 1;
                    break;
                case Items.Bat:
                    blow.damage = rules.bat_damage;
                    blow.force = 2;
                    break;
                case Items.Crowbar:
                    blow.damage = rules.crowbar_damage;
                    blow.force = 3;
                    break;
                default:
                    blow.damage = rules.tool_damage;
                    blow.force = 2;
                    break;
            }
            return blow;
        }
    }
}
