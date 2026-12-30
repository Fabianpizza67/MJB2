using System;

namespace CityGame.Life
{
    /// <summary>One gun: what a bullet does, how fast it shoots and how it kicks.</summary>
    [Serializable]
    public sealed class GunRules
    {
        [Rule(0d, 200d, "Damage of one bullet (health is 100)")] public float damage;
        [Rule(1d, 12d, "Bullets that leave the barrel with one shot")] public int pellets = 1;
        [Rule(1d, 60d, "Rounds that fit in the gun")] public int magazine;
        [Rule(0.05d, 5d, "Seconds between two shots")] public float wait_seconds;
        [Rule(0.2d, 15d, "Seconds that reloading takes")] public float reload_seconds;
        [Rule(5d, 200d, "How far it hits, in metres")] public float range;
        [Rule(0d, 20d, "Degrees that a first shot can be off")] public float spread;
        [Rule(0d, 10d, "Degrees that every shot adds to that, and that the view kicks up")] public float recoil;
        [Rule(0d, 1d, "1: keeps shooting while the button is held, 0: one shot for every press")] public int automatic;
    }

    /// <summary>The guns of the city: the "guns" block of life.config.json.</summary>
    [Serializable]
    public sealed class GunList
    {
        /// <summary>Damage and range of a pistol are law.gun_damage and law.gun_range, as before.</summary>
        public GunRules pistol = new GunRules { damage = 34f, magazine = 12, wait_seconds = 0.35f, reload_seconds = 1.8f, range = 60f, spread = 0.6f, recoil = 1.4f };
        public GunRules shotgun = new GunRules { damage = 11f, pellets = 7, magazine = 6, wait_seconds = 0.95f, reload_seconds = 3.6f, range = 28f, spread = 3.2f, recoil = 3.2f };
        public GunRules rifle = new GunRules { damage = 52f, magazine = 5, wait_seconds = 1.3f, reload_seconds = 3f, range = 140f, spread = 0.15f, recoil = 2.6f };
        public GunRules carbine = new GunRules { damage = 24f, magazine = 30, wait_seconds = 0.11f, reload_seconds = 2.6f, range = 90f, spread = 0.7f, recoil = 0.75f, automatic = 1 };

        public void Limit()
        {
            RuleFields.Limit(pistol);
            RuleFields.Limit(shotgun);
            RuleFields.Limit(rifle);
            RuleFields.Limit(carbine);
        }
    }

    /// <summary>Fighting without a gun, throwing, breaking things: the "combat" block of life.config.json. Money in cents.</summary>
    [Serializable]
    public sealed class CombatRules
    {
        /// <summary>With these numbers somebody has to hit without a stop for about three minutes before the other one collapses.</summary>
        [Rule(0d, 20d, "Damage of one punch (health is 100)")] public float fist_damage = 0.35f;
        [Rule(0.3d, 5d, "Seconds between two punches")] public float fist_wait_seconds = 0.6f;
        [Rule(3d, 200d, "Punches in a short time that knock somebody down for a moment")] public int fist_knock_punches = 24;
        [Rule(1d, 60d, "Seconds on the ground after too many punches")] public float fist_down_seconds = 7f;
        [Rule(0d, 100d, "Percent of a punch or stroke that somebody stops who blocks")] public float block_percent = 85f;
        [Rule(0d, 100d, "Percent of a knife that somebody stops who blocks")] public float block_knife_percent = 45f;

        [Rule(0d, 200d, "Damage of a knife")] public float knife_damage = 19f;
        [Rule(0d, 200d, "Damage of a bat")] public float bat_damage = 14f;
        [Rule(0d, 200d, "Damage of a crowbar")] public float crowbar_damage = 13f;
        [Rule(0d, 200d, "Damage of a hammer or another tool")] public float tool_damage = 10f;
        [Rule(0.3d, 5d, "Seconds between two strokes with something in the hand")] public float melee_wait_seconds = 0.8f;
        [Rule(1d, 20d, "Strokes in a short time that knock somebody down")] public int melee_knock_strokes = 3;
        [Rule(1d, 20d, "Bullets in a short time that knock somebody down")] public int gun_knock_hits = 2;

        [Rule(1d, 30d, "How hard things are thrown, in metres per second")] public float throw_speed = 11f;
        [Rule(0d, 50d, "Damage of something that is thrown")] public float throw_damage = 3f;

        [Rule(1d, 50d, "Strokes that break a window")] public int window_strokes = 2;
        [Rule(1d, 100d, "Strokes with a crowbar that break a door open")] public int door_strokes = 9;
        [Rule(1d, 50d, "Strokes that break something in the street")] public int street_strokes = 4;
        [Rule(1d, 50d, "Strokes that break a piece of furniture")] public int furniture_strokes = 5;
        [Rule(0.5d, 1440d, "Minutes until the town repairs what is broken in the street and on its own buildings")] public float town_repair_minutes = 12f;
        public long repair_window_cents = 1500;
        public long repair_door_cents = 2500;
        [Rule(0d, 50d, "Repairing a piece of furniture: percent of its price")] public float repair_furniture_percent = 8f;

        [Rule(0d, 600d, "Seconds that blood on the ground is seen, 0 is no blood")] public float blood_seconds = 60f;

        public void Limit()
        {
            RuleFields.Limit(this);
            repair_window_cents = Math.Min(Math.Max(repair_window_cents, 0), 10000000);
            repair_door_cents = Math.Min(Math.Max(repair_door_cents, 0), 10000000);
        }
    }
}
