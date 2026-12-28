using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Life;
using CityGame.Town;
using UnityEngine;

namespace CityGame.Drugs
{
    /// <summary>What the police can do: a drug test, a pat-down, a search, a dog that smells people and labs, and taking a lab away.</summary>
    public sealed partial class DrugWorld
    {
        private const float SmellAgain = 25f;

        /// <summary>A dog that walks with a player of the police.</summary>
        private sealed class Handler
        {
            public ulong client;
            public TownAgent dog;
            public readonly Dictionary<long, double> told = new Dictionary<long, double>();
            public double pointsUntil;
            public Vector3 pointsAt;
        }

        private sealed class Warrant
        {
            public int home;
            public long company;
            public double until;
        }

        private readonly List<Handler> dogs = new List<Handler>();
        private readonly List<Warrant> warrants = new List<Warrant>();

        public bool HasDog(ulong client) => dogs.Exists(d => d.client == client);

        // ---------------------------------------------------------------- the menu with people

        private void PoliceRows(LifePlayer officer, MenuPage page)
        {
            LifePlayer near = life.Player(life.InFrontOf(officer.client));
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                if (p == officer || p != near && p.escortedBy != officer.client)
                {
                    continue;
                }
                string who = life.NameOf(p.owner);
                page.Button("Drug test for " + who, "drug test." + p.owner);
                page.Button("Pat down " + who, "drug pat." + p.owner);
                if (p.cuffed || p.handsUp)
                {
                    page.Button("Search the pockets of " + who + " for drugs", "drug search." + p.owner);
                }
            }
            page.Button(HasDog(officer.client) ? "Send the police dog back" : "Let a police dog come along", "drug dog");
        }

        private string PoliceAct(LifePlayer officer, string act)
        {
            if (act == "dog")
            {
                if (HasDog(officer.client))
                {
                    DogAway(officer);
                    return "The dog goes back to the station.";
                }
                dogs.Add(new Handler { client = officer.client });
                return "The dog comes along. It smells drugs on people and in buildings.";
            }
            string[] parts = act.Split('.');
            LifePlayer target = parts.Length == 2 && long.TryParse(parts[1], out long owner) ? life.Player(life.ClientOf(owner)) : null;
            if (target == null || target == officer || !Close(officer, target))
            {
                return "They are too far away.";
            }
            life.Act(officer);
            switch (parts[0])
            {
                case "test": return Test(officer, target);
                case "pat":
                    int found = Carries(target.owner, out _);
                    life.Tell(target.client, "An officer pats you down.");
                    // Through clothes one or two small things are easy to miss.
                    bool feels = found >= 3 || found > 0 && life.random.NextDouble() < 0.6d;
                    return feels ? "You feel small bags in a pocket. Let them put their hands up, or handcuff them, and search them." : "You feel nothing special.";
                case "search": return target.cuffed || target.handsUp ? Search(officer, target) : "Let them put their hands up first, or handcuff them.";
                default: return null;
            }
        }

        private string Test(LifePlayer officer, LifePlayer target)
        {
            life.Tell(target.client, "An officer gives you a drug test.");
            DrugUser u = Of(target.owner);
            bool positive = u.lastUse.HasValue && (life.Now() - u.lastUse.Value).TotalMinutes < Rules.test_minutes;
            if (!positive)
            {
                return "The test shows nothing.";
            }
            string name = DrugBook.Find(u.lastDrug)?.name ?? "something";
            return "The test shows " + name + ". You can write a fine for it: \"" + life.OffenceTitle("drug_use") + "\".";
        }

        /// <summary>How many portions and leaves somebody has on them; leaves count for less than a portion.</summary>
        private int Carries(long owner, out int portions)
        {
            Pack pack = life.Items.PackOf(owner);
            int all = 0;
            portions = 0;
            for (int slot = 0; slot < Pack.Most; slot++)
            {
                ItemDef def = Items.Find(pack.ItemAt(slot));
                if (DrugBook.Illegal(def))
                {
                    all += pack.CountAt(slot);
                    portions += DrugBook.Portion(def) != null ? pack.CountAt(slot) : 0;
                }
            }
            return all;
        }

        /// <summary>Takes everything that is not allowed out of the pockets of somebody. How many things it was.</summary>
        public int TakeIllegal(long owner, LifeChange change)
        {
            Pack pack = life.Items.PackOf(owner);
            int taken = 0;
            for (int slot = 0; slot < Pack.Most; slot++)
            {
                if (DrugBook.Illegal(Items.Find(pack.ItemAt(slot))))
                {
                    taken += pack.CountAt(slot);
                    pack.TakeFrom(slot, pack.CountAt(slot), change);
                }
            }
            return taken;
        }

        private string Search(LifePlayer officer, LifePlayer target)
        {
            Carries(target.owner, out int portions);
            LifeChange change = new LifeChange();
            int taken = TakeIllegal(target.owner, change);
            if (taken == 0)
            {
                life.Tell(target.client, "An officer searched you and found nothing.");
                return "They have no drugs on them.";
            }
            life.Items.Done(target.owner, change);
            bool sells = portions >= Rules.dealing_from;
            string offence = sells ? "drug_dealing" : "drugs";
            long cents = life.OffenceCents(offence);
            if (cents > 0)
            {
                life.GiveFine(target.owner, offence, cents, LifeWorld.PlaceName(life.Where(officer.client)), life.NameOf(officer.owner));
            }
            if (sells)
            {
                life.AddRecord(target.owner, offence, "fine", life.NameOf(officer.owner));
            }
            life.Tell(target.client, "The police took your drugs.");
            return "Taken: " + taken + " thing(s). They got a fine: " + life.OffenceTitle(offence) + ".";
        }

        // ---------------------------------------------------------------- the dog

        private void DogAway(LifePlayer officer)
        {
            for (int i = dogs.Count - 1; i >= 0; i--)
            {
                if (dogs[i].client == officer.client)
                {
                    life.Town.DropDog(dogs[i].dog);
                    dogs.RemoveAt(i);
                }
            }
        }

        private void PoliceSecond()
        {
            double now = life.Clock();
            warrants.RemoveAll(w => now > w.until);
            for (int i = dogs.Count - 1; i >= 0; i--)
            {
                Handler h = dogs[i];
                LifePlayer officer = life.Player(h.client);
                if (officer == null || officer.duty != Jobs.Police)
                {
                    life.Town.DropDog(h.dog);
                    dogs.RemoveAt(i);
                    continue;
                }
                Vector3? at = life.Where(h.client);
                if (!at.HasValue || life.Medical.InCar(h.client))
                {
                    // It jumps in the car too.
                    life.Town.DropDog(h.dog);
                    h.dog = null;
                    continue;
                }
                bool points = now < h.pointsUntil;
                h.dog = life.Town.WalkDog(h.dog, at.Value, points ? h.pointsAt : at.Value, points);
                Smell(h, officer, h.dog != null ? h.dog.now.at : at.Value, now);
            }
        }

        private static bool Again(Handler h, long key, double now)
        {
            if (h.told.TryGetValue(key, out double at) && now < at)
            {
                return false;
            }
            h.told[key] = now + SmellAgain;
            return true;
        }

        private void Smell(Handler h, LifePlayer officer, Vector3 nose, double now)
        {
            for (int i = 0; i < life.Players.Count; i++)
            {
                LifePlayer p = life.Players[i];
                Vector3? at = p != officer && p.duty != Jobs.Police ? life.Where(p.client) : null;
                if (!at.HasValue || (at.Value - nose).sqrMagnitude > Rules.dog_person_metres * Rules.dog_person_metres || Carries(p.owner, out _) == 0 || !Again(h, p.owner, now))
                {
                    continue;
                }
                h.pointsAt = at.Value;
                h.pointsUntil = now + 5d;
                life.Tell(officer.client, "The dog barks at " + life.NameOf(p.owner) + ": it smells drugs. That is reason enough for a search.");
                life.Tell(p.client, "A police dog barks at you!");
            }
            for (int i = 0; i < pieces.Count; i++)
            {
                LabPiece lab = pieces[i];
                Vector3 far = lab.at - nose;
                bool smells = lab.drug != null || !lab.tent;
                if (!smells || far.x * far.x + far.z * far.z > Rules.dog_lab_metres * Rules.dog_lab_metres || Mathf.Abs(far.y) > 14f || !Again(h, -1 - (lab.home > 0 ? lab.home : 1000000 + lab.company), now))
                {
                    continue;
                }
                h.pointsAt = nose + new Vector3(far.x, 0f, far.z).normalized * 1.5f;
                h.pointsUntil = now + 5d;
                Warn(officer, lab, now);
            }
        }

        /// <summary>The dog smelled a lab: for a while every officer at work may go into that building.</summary>
        private void Warn(LifePlayer officer, LabPiece lab, double now)
        {
            warrants.RemoveAll(w => w.home == lab.home && w.company == lab.company);
            warrants.Add(new Warrant { home = lab.home, company = lab.company, until = now + Rules.raid_minutes * 60d });
            for (int i = 0; i < life.Players.Count; i++)
            {
                if (life.Players[i].duty == Jobs.Police && lab.home > 0)
                {
                    life.Housing.PoliceIn(life.Players[i].owner, lab.home, Rules.raid_minutes);
                }
            }
            string text = "a dog smells a drug lab at " + PlaceName(lab) + ". The police may go in for " + BodyMinutes(Rules.raid_minutes * 60f) + ".";
            life.TownRadio(text);
        }

        /// <summary>For the door of a company building: may this player go in for a raid?</summary>
        public bool MayRaid(ulong client, long company)
        {
            LifePlayer p = life.Player(client);
            double now = life.Clock();
            return p != null && p.duty == Jobs.Police && warrants.Exists(w => w.company == company && company != 0 && now < w.until);
        }

        // ---------------------------------------------------------------- taking a lab away

        /// <summary>Everything of the owner in this building goes, and the owner gets a fine, a line in their file and, when they are here, a cell.</summary>
        private string Raid(LifePlayer officer, LabPiece found)
        {
            LifeChange change = new LifeChange();
            List<LabPiece> all = pieces.FindAll(p => p.home == found.home && p.company == found.company);
            string place = PlaceName(found);
            bool grows = false;
            for (int i = 0; i < all.Count; i++)
            {
                grows |= all[i].drug != null || !all[i].tent;
                Remove(all[i], change);
            }
            life.Store(change);
            life.GoTo(string.Empty);
            if (!grows)
            {
                return "You took an empty tent away. That is no crime by itself.";
            }
            string name = life.NameOf(officer.owner);
            life.GiveFine(found.owner, "drug_lab", life.OffenceCents("drug_lab"), place, name);
            life.AddRecord(found.owner, "drug_lab", "raid", name);
            life.TellOwner(found.owner, "The police found your drug lab at " + place + " and took it away.");
            LifePlayer owner = life.Player(life.ClientOf(found.owner));
            if (owner != null && owner.cuffed && Rules.lab_cell_minutes > 0f && !life.IsDetained(owner.owner))
            {
                life.Detain(owner.owner, life.OffenceTitle("drug_lab"), Rules.lab_cell_minutes, name, false);
                return "The lab is gone, and " + life.NameOf(owner.owner) + " goes to a cell.";
            }
            return "The lab is gone. " + life.NameOf(found.owner) + " got a fine and a line in the file. When you arrest them, book them at the station.";
        }

        // ---------------------------------------------------------------- admins

        public const string Help =
              "  drugs                                all plant tents and lab tables, and who is addicted\n"
            + "  sober <name>                         ends what somebody took, and the addiction\n";

        public static readonly string[] Commands = { "drugs", "sober" };

        public string Admin(string by, string name, List<string> args)
        {
            if (Array.IndexOf(Commands, name) < 0)
            {
                return null;
            }
            if (name == "sober")
            {
                LifePerson who = args.Count > 0 ? life.FindPerson(args[0]) : null;
                if (who == null)
                {
                    return "Use: sober <player>";
                }
                DrugUser u = Of(who.id);
                u.drug = null;
                u.crash = 0f;
                u.wave = 0f;
                SetPoints(u, 0f);
                LifeChange change = new LifeChange();
                Write(u, change);
                life.Store(change);
                life.LogAdmin(by, "sober " + who.username);
                LifePlayer player = life.Player(life.ClientOf(who.id));
                if (player != null)
                {
                    Show(player);
                }
                return who.username + " is sober and not addicted.";
            }
            List<string> rows = new List<string> { "Tents and tables\t" + pieces.Count };
            for (int i = 0; i < pieces.Count; i++)
            {
                LabPiece p = pieces[i];
                rows.Add(life.Person(p.owner).username + "\t" + (p.tent ? "tent" : "table") + " at " + PlaceName(p) + (p.drug != null ? ", " + p.drug.plant + " " + Mathf.RoundToInt(100f * Grown(p, out _) / (Rules.grow_minutes * 60f)) + "%" : string.Empty));
            }
            foreach (DrugUser u in users.Values)
            {
                float points = Points(u);
                if (points > 0.5f || u.crash > 0f)
                {
                    rows.Add(life.Person(u.owner).username + "\taddiction " + Mathf.RoundToInt(points) + " of " + Mathf.RoundToInt(Rules.addict_at) + (points >= Rules.addict_at ? ", ADDICTED" : string.Empty) + (u.crash > 0f ? ", crash" : string.Empty));
                }
            }
            return string.Join("\n", rows);
        }
    }
}
