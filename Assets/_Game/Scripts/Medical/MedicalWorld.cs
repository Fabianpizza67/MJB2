using System;
using System.Collections.Generic;
using CityGame.Health;
using CityGame.Life;
using CityGame.Player;
using CityGame.World;
using Unity.Netcode;
using UnityEngine;

namespace CityGame.Medical
{
    /// <summary>What the server knows about the body of one person.</summary>
    public sealed class MedPerson
    {
        public long owner;
        public readonly BodyState body = new BodyState();

        /// <summary>On the clock of LifeWorld: since when and until when somebody lies on the ground.</summary>
        public double downSince;
        public double downUntil;
        public float extra;
        public bool rideCalled;
        public bool byAmbulance;
        public string note = string.Empty;

        /// <summary>The doctor of the town is busy with this person until then; 0 = not asked.</summary>
        public double townDoctorUntil;

        /// <summary>Keys of the injuries that have a row in the store.</summary>
        public readonly HashSet<int> stored = new HashSet<int>();
        public bool storedState;
        public Vector3? lastAt;

        /// <summary>Seconds that a serious cut has been open without a doctor.</summary>
        public float dirty;

        /// <summary>What somebody hears when the ambulance is at the hospital.</summary>
        public string arrivalWords = "You are in the hospital.";
        public float saveIn;

        /// <summary>The bed they lay in when they logged out, and what happened to their body since then.</summary>
        public int lastBed = -1;
        public string missed;

        /// <summary>What the owner saw last, so nothing is sent twice.</summary>
        public int shownBreath = 10;
        public int hurtTold;
    }

    /// <summary>
    /// Server: injuries, lying on the ground, the ambulance and the hospital. Part of <see cref="LifeWorld"/> and stored with it. This file: who has what,
    /// what goes on every second, and what others see of it.
    /// </summary>
    public sealed partial class MedicalWorld
    {
        private const float WalkMetres = 4f;
        private const float SaveEvery = 60f;

        private readonly LifeWorld life;
        private readonly Dictionary<long, MedPerson> people = new Dictionary<long, MedPerson>();

        // Replaceable for the self-tests.
        public Func<ulong, float> HealthOf = PlayerHealth.ValueOf;
        public Action<ulong, float> Raise = PlayerHealth.Raise;
        public Func<ulong, bool> OnFoot = DefaultOnFoot;
        public Func<ulong, bool> InRain = DefaultInRain;

        /// <summary>1 in normal rain, more when it is colder: at night and in a storm.</summary>
        public Func<float> Chill = DefaultChill;

        public MedicalWorld(LifeWorld life, LifeData data)
        {
            this.life = life;
            life.TownRules.AddAll("medical_", life.config.medical);
            life.TownRules.AddAll("medical_", life.config.care);
            life.TownRules.AddAll("transport_", life.config.transport);
            foreach (LifeRow row in data.Rows(MedicalTables.Injuries))
            {
                int key = row.Int(1);
                if (key < 0 || key >= BodyState.Parts * 4)
                {
                    continue;
                }
                MedPerson p = Of(row.Long(0));
                p.stored.Add(key);
                p.body.injuries.Add(new Injury
                {
                    part = (BodyPart)(key / 4), kind = (InjuryKind)(key % 4), severity = Mathf.Clamp(row.Int(2), 1, 3), bleeding = Mathf.Clamp(row.Int(3), 0, 3),
                    bandaged = row.Bool(4), treated = row.Bool(5), left = Mathf.Max(1f, row.Float(6)), worseIn = Rules.bleed_worse_minutes * 60f
                });
            }
            foreach (LifeRow row in data.Rows(MedicalTables.Bodies))
            {
                MedPerson p = Of(row.Long(0));
                p.storedState = true;
                p.body.sickness = (Sickness)Mathf.Clamp(row.Int(1), 0, (int)Sickness.WoundInfection);
                p.body.sickLeft = row.Float(2);
                if (row.Bool(3) && row.Time(4).HasValue)
                {
                    inBedSince[p.owner] = row.Time(4).Value;
                }
            }
            LoadHospital(data);
        }

        public MedicalRules Rules => life.config.medical;

        public MedPerson Of(long owner)
        {
            if (!people.TryGetValue(owner, out MedPerson person))
            {
                person = new MedPerson { owner = owner };
                people.Add(owner, person);
            }
            return person;
        }

        public BodyState BodyOf(ulong client)
        {
            LifePlayer player = life.Player(client);
            return player != null ? Of(player.owner).body : null;
        }

        /// <summary>The first hour of playing: nothing serious happens to somebody.</summary>
        public bool IsNew(long owner)
        {
            return life.Of(owner).onlineSeconds < Rules.new_player_minutes * 60f;
        }

        // ---------------------------------------------------------------- the outside world

        private static bool DefaultOnFoot(ulong client)
        {
            NetworkObject body = PlayerRegistry.Get(client);
            PlayerController controller = body != null ? body.GetComponent<PlayerController>() : null;
            return controller != null && controller.Mount == null;
        }

        private static bool DefaultInRain(ulong client)
        {
            NetworkObject body = PlayerRegistry.Get(client);
            return WeatherService.IsRaining && body != null && DefaultOnFoot(client)
                && !Physics.Raycast(body.transform.position + Vector3.up * 1.9f, Vector3.up, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private static float DefaultChill()
        {
            DayNightCycle clock = DayNightCycle.Instance;
            bool night = clock != null && (clock.ServerHours < 7f || clock.ServerHours > 21f);
            return (night ? 1.6f : 1f) * (WeatherService.IsStorm ? 1.5f : 1f);
        }

        // ---------------------------------------------------------------- coming and going

        public void Join(LifePlayer player)
        {
            MedPerson p = Of(player.owner);
            p.lastAt = null;
            p.lastBed = -1;
            p.body.breath = 1f;
            p.body.winded = false;
            CuredInBed(player, p);
            ReadPager(player);
            if (p.missed != null)
            {
                life.Tell(player.client, p.missed);
                p.missed = null;
            }
        }

        public void Leave(LifePlayer player)
        {
            MedPerson p = Of(player.owner);
            LifeChange change = new LifeChange();
            DropPatients(player);
            LeaveHospital(player, p);
            Save(p, change);
            life.Store(change);
        }

        /// <summary>Writes the injuries and the sickness as they are now, and takes away the rows of what has healed.</summary>
        private void Save(MedPerson p, LifeChange change)
        {
            p.saveIn = SaveEvery;
            foreach (int key in new List<int>(p.stored))
            {
                if (p.body.Find((BodyPart)(key / 4), (InjuryKind)(key % 4)) == null)
                {
                    p.stored.Remove(key);
                    change.Delete(MedicalTables.Injuries, p.owner, key);
                }
            }
            for (int i = 0; i < p.body.injuries.Count; i++)
            {
                Injury n = p.body.injuries[i];
                p.stored.Add(n.Key);
                change.Write(MedicalTables.Injuries, p.owner, n.Key, n.severity, n.bleeding, n.bandaged, n.treated, Math.Round(n.left, 1));
            }
            bool bed = inBedSince.TryGetValue(p.owner, out DateTime since);
            if (p.body.sickness != Sickness.None || bed)
            {
                p.storedState = true;
                change.Write(MedicalTables.Bodies, p.owner, (int)p.body.sickness, Math.Round(p.body.sickLeft, 1), bed, bed ? since : life.Now());
            }
            else if (p.storedState)
            {
                p.storedState = false;
                change.Delete(MedicalTables.Bodies, p.owner);
            }
        }

        /// <summary>Something about a body changed: stored, and shown to everybody.</summary>
        private void Changed(MedPerson p, LifeChange change = null)
        {
            LifeChange own = change ?? new LifeChange();
            Save(p, own);
            if (change == null)
            {
                life.Store(own);
            }
            LifePlayer player = life.Player(life.ClientOf(p.owner));
            if (player != null)
            {
                life.ShowStatus(player);
                life.Notify(p.owner, LifeView.Body);
            }
        }

        // ---------------------------------------------------------------- every second

        public void Second()
        {
            for (int i = life.Players.Count - 1; i >= 0; i--)
            {
                Second(life.Players[i], Of(life.Players[i].owner));
            }
            HospitalSecond();
        }

        private void Second(LifePlayer player, MedPerson p)
        {
            BodyState body = p.body;
            if (body.down)
            {
                DownSecond(player, p);
                return;
            }
            float strength = (body.sickness == Sickness.Cold ? 0.65f : body.sickness == Sickness.Pneumonia ? 0.35f : body.sickness != Sickness.None ? 0.5f : 1f) * life.Drugs.Strength(player.owner);
            bool endless = life.Drugs.Endless(player.owner);
            if (body.Run(Rules, 1f, Runs(player, p), strength, endless))
            {
                life.ShowStatus(player);
                if (body.winded && life.Clock() > p.hurtTold)
                {
                    p.hurtTold = (int)life.Clock() + 120;
                    life.Tell(player.client, "You are out of breath. Walk for a moment.");
                }
            }
            int breath = Mathf.CeilToInt(body.breath * 10f);
            if (breath != p.shownBreath)
            {
                p.shownBreath = breath;
                life.Notify(p.owner, LifeView.Body);
            }
            bool heals = player.bed < 0 || !body.NeedsDoctor;
            if (body.injuries.Count > 0 || body.sickness != Sickness.None)
            {
                float lost = body.Tick(Rules, heals ? 1f : 0.25f, out bool changed);
                if (changed)
                {
                    Changed(p);
                }
                if (lost > 0f && player.bed < 0)
                {
                    life.Hurt(player.client, lost, "bleeding");
                }
            }
            if ((p.saveIn -= 1f) <= 0f && (body.injuries.Count > 0 || p.storedState))
            {
                LifeChange change = new LifeChange();
                Save(p, change);
                life.Store(change);
            }
            Weather(player, p);
            Infection(player, p);
            BedSecond(player, p);
        }

        /// <summary>Did somebody run in the last second? Worked out from how far they came, on their own feet.</summary>
        private bool Runs(LifePlayer player, MedPerson p)
        {
            Vector3? at = life.Where(player.client);
            Vector3? before = p.lastAt;
            p.lastAt = at;
            if (!at.HasValue || !before.HasValue || !OnFoot(player.client))
            {
                return false;
            }
            float metres = new Vector2(at.Value.x - before.Value.x, at.Value.z - before.Value.z).magnitude;
            return metres > WalkMetres * 1.15f * Mathf.Max(1f, life.StatusOf(player).Pace) && metres < 14f;
        }

        /// <summary>A long time in the rain gives a cold; under a roof somebody dries.</summary>
        private void Weather(LifePlayer player, MedPerson p)
        {
            BodyState body = p.body;
            if (!InRain(player.client))
            {
                body.cold = Mathf.Max(0f, body.cold - 2f);
                return;
            }
            bool lungs = body.sickness == Sickness.Cold || body.sickness == Sickness.Flu;
            if (body.sickness != Sickness.None && !lungs || IsNew(player.owner))
            {
                return;
            }
            float before = body.cold;
            float whole = Rules.rain_minutes * 60f;
            body.cold += Chill();
            if (before < whole * 0.7f && body.cold >= whole * 0.7f)
            {
                life.Tell(player.client, "You are cold and wet. Find a roof before you get sick.");
            }
            if (body.cold >= whole)
            {
                body.cold = 0f;
                if (lungs)
                {
                    Sicken(p, Sickness.Pneumonia, Rules.pneumonia_minutes);
                    life.Tell(player.client, "You are ill and still in the rain: now you have pneumonia. Pills do not help, go to the hospital.");
                    return;
                }
                bool flu = life.random.NextDouble() * 100d < Rules.flu_percent;
                Sicken(p, flu ? Sickness.Flu : Sickness.Cold, flu ? Rules.flu_minutes : Rules.cold_minutes);
                life.Tell(player.client, (flu ? "You caught the flu." : "You caught a cold.") + " Pills from the pharmacy help.");
            }
        }

        /// <summary>A serious cut that no doctor looked at for a long time can get infected.</summary>
        private void Infection(LifePlayer player, MedPerson p)
        {
            BodyState body = p.body;
            bool open = false;
            for (int i = 0; i < body.injuries.Count; i++)
            {
                open |= body.injuries[i].kind == InjuryKind.Cut && body.injuries[i].Serious && !body.injuries[i].treated;
            }
            if (!open || player.bed >= 0 || body.sickness != Sickness.None || IsNew(player.owner))
            {
                p.dirty = open ? p.dirty : 0f;
                return;
            }
            if ((p.dirty += 1f) < Rules.infection_minutes * 60f || Rules.infection_minutes <= 0f)
            {
                return;
            }
            p.dirty = 0f;
            Sicken(p, Sickness.WoundInfection, Rules.pneumonia_minutes);
            life.Tell(player.client, "Your wound is red and hot: it is infected. Go to the hospital.");
        }

        private void Sicken(MedPerson p, Sickness what, float minutes)
        {
            p.body.sickness = what;
            p.body.sickLeft = minutes * 60f;
            Changed(p);
        }

        /// <summary>Somebody ate food that had gone off.</summary>
        public void AteSpoiled(long owner)
        {
            MedPerson p = Of(owner);
            if (!IsNew(owner) && life.random.NextDouble() * 100d < Rules.spoiled_sick_percent)
            {
                Sicken(p, Sickness.Stomach, Rules.spoiled_sick_minutes);
                life.TellOwner(owner, "That was not good any more. Your stomach hurts.");
            }
        }

        // ---------------------------------------------------------------- what others see, and the player

        /// <summary>Puts the state of the body into what everybody sees.</summary>
        public void Show(LifePlayer player, ref LifeStatus status)
        {
            MedPerson p = Of(player.owner);
            BodyState body = p.body;
            status.wounds = body.Look;
            status.bed = (byte)(player.bed + 1);
            if (body.down)
            {
                status.flags |= LifeStatus.DownFlag;
                status.marks |= LifeStatus.HelpMark;
                status.item = 0;
            }
            if (player.Led && player.stretcher)
            {
                status.marks |= LifeStatus.StretcherMark;
            }
            float pace = life.Drugs.Pace(player.owner);
            bool numb = life.Drugs.Numb(player.owner);
            if (!numb && body.HurtLeg)
            {
                status.marks |= body.Worst(BodyPart.LeftLeg) >= body.Worst(BodyPart.RightLeg) ? LifeStatus.LimpLeftMark : LifeStatus.LimpRightMark;
                pace = Mathf.Min(pace, 1f) * Rules.limp_pace;
            }
            else if (body.winded)
            {
                // Just below normal: walking, and no running.
                pace = Mathf.Min(pace, 0.99f);
            }
            status.paceChange = (sbyte)Mathf.Clamp(Mathf.RoundToInt((pace - 1f) * 100f), -90, 100);
        }

        /// <summary>Degrees that the hands of somebody are off.</summary>
        public float Shake(long owner)
        {
            BodyState body = Of(owner).body;
            float own = life.Drugs.Numb(owner) ? 0f : body.HurtArm ? Rules.shake_degrees * (body.Worst(BodyPart.LeftArm) >= 3 || body.Worst(BodyPart.RightArm) >= 3 ? 1.5f : 1f) : 0f;
            return Mathf.Max(own, life.Drugs.Shake(owner));
        }

        /// <summary>Why somebody cannot lift a crate now, or null.</summary>
        public string WhyNoCarry(long owner)
        {
            return Of(owner).body.HurtArm && !life.Drugs.Numb(owner) ? "Your arm hurts too much to carry that. A doctor can help." : null;
        }

        /// <summary>Why somebody cannot sit behind a steering wheel now, or null.</summary>
        public string WhyNoDriving(long owner)
        {
            BodyState body = Of(owner).body;
            for (int i = 0; i < body.injuries.Count; i++)
            {
                if (body.injuries[i].severity >= 3 && !body.injuries[i].treated && !body.injuries[i].bandaged)
                {
                    return "You are hurt too badly to drive. Let somebody else drive, or call for help.";
                }
            }
            return null;
        }

        public BodyView ViewOf(long owner)
        {
            MedPerson p = Of(owner);
            BodyState body = p.body;
            LifePlayer player = life.Player(life.ClientOf(owner));
            BodyView view = new BodyView
            {
                breath = p.shownBreath, bleeds = body.Bleeding > 0, down = body.down, note = p.note, bed = player != null && player.bed >= 0,
                shake = Mathf.RoundToInt(Shake(owner) * 10f)
            };
            int lines = body.injuries.Count + (body.sickness != Sickness.None ? 1 : 0);
            view.lines = new string[lines];
            for (int i = 0; i < body.injuries.Count; i++)
            {
                view.lines[i] = BodyText.Of(body.injuries[i]);
            }
            if (body.sickness != Sickness.None)
            {
                view.lines[lines - 1] = BodyText.Of(body.sickness);
            }
            float blur = life.Drugs.Numb(owner) ? 0f : body.Worst(BodyPart.Head) * Rules.blur_percent / 3f + (body.sickness == Sickness.Stomach ? 15f : 0f);
            view.blur = Mathf.RoundToInt(Mathf.Clamp(Mathf.Max(blur, life.Drugs.Blur(owner)), 0f, 100f));
            if (body.down)
            {
                view.downLeft = (float)Math.Max(0d, p.downUntil - life.Clock());
                view.giveUpIn = (float)Math.Max(0d, p.downSince + Rules.give_up_seconds - life.Clock());
            }
            life.Drugs.Fill(owner, view);
            return view;
        }
    }
}
