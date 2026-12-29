using System.Collections.Generic;
using CityGame.World.Interiors;

namespace CityGame.Life
{
    /// <summary>
    /// Police gear from the locker. What is out is written down per officer, so it comes back to the locker when the work stops, when somebody
    /// disconnects, and when the server starts after a crash.
    /// </summary>
    public sealed partial class LifeWorld
    {
        private readonly Dictionary<long, Dictionary<string, int>> gearOut = new Dictionary<long, Dictionary<string, int>>();

        private void LoadGear(LifeData data)
        {
            foreach (LifeRow row in data.Rows(LifeTables.Gear))
            {
                GearOf(row.Long(0))[row.Text(1)] = row.Int(2);
            }
            foreach (long owner in new List<long>(gearOut.Keys))
            {
                TakeGearBack(owner);
            }
        }

        private Dictionary<string, int> GearOf(long owner)
        {
            if (!gearOut.TryGetValue(owner, out Dictionary<string, int> gear))
            {
                gear = new Dictionary<string, int>();
                gearOut.Add(owner, gear);
            }
            return gear;
        }

        private string WhyNoJob(long owner, JobDef job)
        {
            return job.id == Jobs.Bus ? NeedsLicence(owner, job) : job.id != Jobs.Police ? null : NeedsLicence(owner, job) ?? (IsWanted(owner) ? "Pay your fines first." : IsDetained(owner) ? "Not now." : null);
        }

        private string NeedsLicence(long owner, JobDef job)
        {
            if (job.id == Jobs.Bus)
            {
                return Cars.HasLicence(owner) ? null : "A bus driver needs a driving licence. The driving school is on the map of your phone.";
            }
            return job.id == Jobs.Police && config.cars.police_requires_licence && !Cars.HasLicence(owner) ? "A police officer needs a driving licence. The driving school is on the map of your phone." : null;
        }

        /// <summary>Why somebody may not drive a bus, or null.</summary>
        public string WhyNoBus(long owner)
        {
            return NeedsLicence(owner, Jobs.Find(Jobs.Bus));
        }

        private string StartGear(LifePlayer player, JobDef job)
        {
            if (job.id != Jobs.Police)
            {
                return null;
            }
            KeyValuePair<string, int>[] kit =
            {
                new KeyValuePair<string, int>(Life.Items.Handcuffs, 1), new KeyValuePair<string, int>(Life.Items.Taser, 1), new KeyValuePair<string, int>(Life.Items.Baton, 1),
                new KeyValuePair<string, int>(Life.Items.Pistol, 1), new KeyValuePair<string, int>(Life.Items.Ammo, config.law.gun_ammo)
            };
            TakeGearBack(player.owner);
            Pack pack = Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            Dictionary<string, int> gear = GearOf(player.owner);
            for (int i = 0; i < kit.Length; i++)
            {
                if (pack.Put(Life.Items.Find(kit[i].Key), kit[i].Value, change))
                {
                    gear[kit[i].Key] = kit[i].Value;
                    change.Write(LifeTables.Gear, player.owner, kit[i].Key, kit[i].Value);
                    continue;
                }
                // Back out: nothing or everything.
                Store(change);
                TakeGearBack(player.owner);
                return "Your gear needs 5 free pockets. Put something away first, or buy a backpack.";
            }
            Items.Done(player.owner, change);
            return null;
        }

        private string EndGear(LifePlayer player)
        {
            if (player.duty != Jobs.Police)
            {
                return null;
            }
            if (!CanReach(player.client, DeskKind.PoliceLocker))
            {
                return "Hand in your gear at the lockers.";
            }
            string missing = MissingGear(player.owner);
            if (missing != null)
            {
                return "You cannot stop yet. Missing: " + missing + ". Get it back, or report it lost.";
            }
            TakeGearBack(player.owner);
            return null;
        }

        /// <summary>What does not have to be there: used rounds.</summary>
        private string MissingGear(long owner)
        {
            string missing = null;
            foreach (string item in GearOf(owner).Keys)
            {
                if (item != Life.Items.Ammo && !Items.Has(owner, item))
                {
                    missing = (missing == null ? string.Empty : missing + ", ") + Life.Items.Find(item).name.ToLowerInvariant();
                }
            }
            return missing;
        }

        private void TakeGearBack(long owner)
        {
            Dictionary<string, int> gear = GearOf(owner);
            if (gear.Count == 0)
            {
                return;
            }
            Pack pack = Items.PackOf(owner);
            LifeChange change = new LifeChange();
            foreach (KeyValuePair<string, int> one in gear)
            {
                int have = pack.Count(one.Key);
                if (have > 0)
                {
                    pack.Take(one.Key, have, change);
                }
                change.Delete(LifeTables.Gear, owner, one.Key);
            }
            gear.Clear();
            Items.Done(owner, change);
        }

        /// <summary>The work stops without a visit to the lockers.</summary>
        private void LostGear(LifePlayer player)
        {
            if (player.duty == Jobs.Police)
            {
                TakeGearBack(player.owner);
                LetGoAll(player);
            }
        }

        private void AddLocker()
        {
            AddMenu("locker", (p, a) => CanReach(p.client, DeskKind.PoliceLocker) ? Blocked(p.client) : "Walk up to the lockers first.", LockerPage, LockerAct);
        }

        private MenuPage LockerPage(LifePlayer player, string arg)
        {
            MenuPage page = new MenuPage { title = "Police lockers", text = "Your uniform and gear: handcuffs, taser, baton, service pistol, " + config.law.gun_ammo + " rounds and the police radio." };
            WorkRows(player, Jobs.Police, page);
            Police.Rows(player, page);
            if (player.duty != Jobs.Police)
            {
                return page;
            }
            bool radar = Items.Has(player.owner, Life.Items.Radar);
            page.Button(radar ? "Hand in the radar gun" : "Take a radar gun", "radar");
            page.Button("Fill up the rounds", "ammo");
            if (MissingGear(player.owner) != null)
            {
                page.Button("Report as lost: " + MissingGear(player.owner), "lost", true);
            }
            return page;
        }

        private string LockerAct(LifePlayer player, string arg, string act, string typed)
        {
            if (act == "start" || act == "stop")
            {
                return WorkAct(player, Jobs.Police, act);
            }
            if (act == "chief" || act == "nochief")
            {
                return Police.Act(player, act);
            }
            if (player.duty != Jobs.Police)
            {
                return null;
            }
            Pack pack = Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            Dictionary<string, int> gear = GearOf(player.owner);
            switch (act)
            {
                case "radar":
                    if (Items.Has(player.owner, Life.Items.Radar))
                    {
                        pack.Take(Life.Items.Radar, 1, change);
                        gear.Remove(Life.Items.Radar);
                        change.Delete(LifeTables.Gear, player.owner, Life.Items.Radar);
                    }
                    else if (gear.ContainsKey(Life.Items.Radar) || !pack.Put(Life.Items.Find(Life.Items.Radar), 1, change))
                    {
                        return gear.ContainsKey(Life.Items.Radar) ? "You already took one." : "Your pockets are full.";
                    }
                    else
                    {
                        gear[Life.Items.Radar] = 1;
                        change.Write(LifeTables.Gear, player.owner, Life.Items.Radar, 1);
                    }
                    Items.Done(player.owner, change);
                    return "Done.";
                case "ammo":
                    int more = config.law.gun_ammo - pack.Count(Life.Items.Ammo);
                    if (more <= 0 || !pack.Put(Life.Items.Find(Life.Items.Ammo), more, change))
                    {
                        return more <= 0 ? "You have all your rounds." : "Your pockets are full.";
                    }
                    gear[Life.Items.Ammo] = config.law.gun_ammo;
                    change.Write(LifeTables.Gear, player.owner, Life.Items.Ammo, config.law.gun_ammo);
                    Items.Done(player.owner, change);
                    return "Done.";
                case "lost":
                    string missing = MissingGear(player.owner);
                    if (missing == null)
                    {
                        return null;
                    }
                    foreach (string item in new List<string>(gear.Keys))
                    {
                        if (item != Life.Items.Ammo && !Items.Has(player.owner, item))
                        {
                            gear.Remove(item);
                            change.Delete(LifeTables.Gear, player.owner, item);
                        }
                    }
                    Store(change);
                    WriteCrime("gear_lost", Where(player.client), player.owner, 0, "lost: " + missing);
                    AlertPolice(NameOf(player.owner) + " reports lost gear: " + missing + ".");
                    return "It is reported. An admin sees it too.";
                default: return null;
            }
        }
    }
}
