using System;
using System.Collections.Generic;
using CityGame.Companies;
using CityGame.Housing;
using CityGame.Life;
using UnityEngine;

namespace CityGame.Drugs
{
    /// <summary>A plant tent or a lab table that stands in a home or a company building.</summary>
    public sealed class LabPiece
    {
        public long id;
        public long owner;
        public bool tent;

        /// <summary>One of these two says where it stands.</summary>
        public int home;
        public long company;
        public Vector3 at;
        public float yaw;

        /// <summary>What grows in it, or null.</summary>
        public Drug drug;
        public float grown;
        public DateTime? wateredAt;
        public float dry;

        /// <summary>What everybody near sees: 0 a table, 1 an empty tent, else 2 + stage + 3 * (number of the drug - 1).</summary>
        public byte look;
    }

    /// <summary>Growing plants and cooking, with a bar for a steady hand. Better work gives more stars.</summary>
    public sealed partial class DrugWorld
    {
        private const float Reach = 2.7f;
        private const float Apart = 1.3f;

        private sealed class Cook
        {
            public long piece;
            public Drug drug;
            public SkillGame game;
        }

        private readonly List<LabPiece> pieces = new List<LabPiece>();
        private readonly Dictionary<long, Cook> cooks = new Dictionary<long, Cook>();
        private long nextPiece = 1;
        private float lookIn;

        public IReadOnlyList<LabPiece> Pieces => pieces;

        /// <summary>Which building of the city somebody is in: a home (number) or a company (id), or nothing. Replaceable for the self-tests.</summary>
        public Func<Vector3, int> HomeAt = World.Interiors.HomeBook.At;

        private void LoadLab(LifeData data)
        {
            foreach (LifeRow row in data.Rows(DrugTables.Pieces))
            {
                LabPiece p = new LabPiece
                {
                    id = row.Long(0), owner = row.Long(1), tent = row.Int(2) == 0, home = row.Int(3), company = row.Long(4), at = new Vector3(row.Float(5), row.Float(6), row.Float(7)), yaw = row.Float(8),
                    drug = DrugBook.Find(row.Text(9)), grown = row.Float(10), wateredAt = row.Time(11), dry = row.Float(12)
                };
                p.look = LookOf(p);
                pieces.Add(p);
                nextPiece = Math.Max(nextPiece, p.id + 1);
            }
        }

        private static void Write(LabPiece p, LifeChange change)
        {
            change.Write(DrugTables.Pieces, p.id, p.owner, p.tent ? 0 : 1, p.home, p.company, Math.Round(p.at.x, 2), Math.Round(p.at.y, 2), Math.Round(p.at.z, 2), Math.Round(p.yaw, 1),
                p.drug != null ? p.drug.id : string.Empty, Math.Round(p.grown, 1), p.wateredAt, Math.Round(p.dry, 1));
        }

        // ---------------------------------------------------------------- whose building

        /// <summary>The building of a place, when this person has something to say there.</summary>
        private bool MayWork(long owner, ulong client, Vector3 at, out int home, out long company)
        {
            home = HomeAt(at);
            company = 0;
            if (home > 0)
            {
                Home h = life.Housing.Look(home);
                return h != null && h.Lives(owner);
            }
            foreach (Company c in life.Companies.All)
            {
                if (c.premises != null && life.Companies.InShop(client, c))
                {
                    company = c.id;
                    return c.owner == owner || life.Companies.HasKey(owner, c);
                }
            }
            return false;
        }

        /// <summary>The person still has the home or the key of the building that a piece stands in.</summary>
        private bool StillTheirs(LabPiece p, long owner)
        {
            if (p.home > 0)
            {
                Home h = life.Housing.Look(p.home);
                return h != null && h.Lives(owner);
            }
            Company c = life.Companies.Find(p.company);
            return c != null && c.premises != null && (c.owner == owner || life.Companies.HasKey(owner, c));
        }

        public string PlaceName(LabPiece p)
        {
            return p.home > 0 ? life.Housing.HomeAt(p.home).Address : LifeWorld.PlaceName(p.at);
        }

        // ---------------------------------------------------------------- putting it down

        /// <summary>The tent or table in the hand is put down in front of somebody.</summary>
        public string PutDown(LifePlayer player, ItemDef def)
        {
            Vector3? here = life.Where(player.client);
            if (!here.HasValue || !MayWork(player.owner, player.client, here.Value, out int home, out long company))
            {
                return "Put this in your own home, or in a building of your company.";
            }
            float yaw = FacingOf(player.client);
            Vector3 at = here.Value + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * 1.25f;
            if (home > 0 && HomeAt(at) != home || !HasRoom(here.Value, at))
            {
                return "There is no room in front of you.";
            }
            int near = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                near += pieces[i].home == home && pieces[i].company == company ? 1 : 0;
                if ((pieces[i].at - at).sqrMagnitude < Apart * Apart)
                {
                    return "It is too close to the other one.";
                }
            }
            if (near >= Rules.most_per_building)
            {
                return "No more than " + Rules.most_per_building + " of these fit in one building.";
            }
            LifeChange change = new LifeChange();
            life.Items.PackOf(player.owner).TakeFrom(player.heldSlot, 1, change);
            LabPiece p = new LabPiece { id = nextPiece++, owner = player.owner, tent = def.id == DrugBook.Tent, home = home, company = company, at = at, yaw = Mathf.Round((yaw + 180f) / 15f) * 15f };
            p.look = LookOf(p);
            pieces.Add(p);
            Write(p, change);
            life.Items.Done(player.owner, change);
            life.Act(player);
            return p.tent ? "The tent stands. Put seeds in it, and give water now and then." : "The table stands. Cook leaves of your plants on it.";
        }

        private void Remove(LabPiece p, LifeChange change)
        {
            pieces.Remove(p);
            change.Delete(DrugTables.Pieces, p.id);
        }

        // ---------------------------------------------------------------- growing

        /// <summary>Seconds that a plant has grown: only while it had water.</summary>
        private float Grown(LabPiece p, out float dry)
        {
            dry = p.dry;
            if (p.drug == null || !p.wateredAt.HasValue)
            {
                return p.grown;
            }
            float since = (float)Math.Max(0d, (life.Now() - p.wateredAt.Value).TotalSeconds);
            float wet = Rules.water_minutes * 60f;
            float need = Mathf.Max(0f, Rules.grow_minutes * 60f - p.grown);
            // Ripe plants do not suffer any more.
            dry += need > wet ? Mathf.Max(0f, since - wet) : 0f;
            return p.grown + Mathf.Min(since, wet);
        }

        private bool Ripe(LabPiece p) => p.drug != null && Grown(p, out _) >= Rules.grow_minutes * 60f;

        private byte LookOf(LabPiece p)
        {
            if (!p.tent || p.drug == null)
            {
                return (byte)(p.tent ? 1 : 0);
            }
            float part = Grown(p, out _) / Mathf.Max(1f, Rules.grow_minutes * 60f);
            return (byte)(2 + (part >= 1f ? 2 : part > 0.4f ? 1 : 0) + 3 * (p.drug.number - 1));
        }

        private int Harvest(LabPiece p)
        {
            Grown(p, out float dry);
            return Mathf.Max(1, Rules.harvest - Mathf.FloorToInt(dry / (Rules.water_minutes * 60f)));
        }

        private void LabSecond()
        {
            if ((lookIn -= 1f) > 0f)
            {
                return;
            }
            lookIn = 15f;
            for (int i = pieces.Count - 1; i >= 0; i--)
            {
                LabPiece p = pieces[i];
                p.look = LookOf(p);
                if (StillTheirs(p, p.owner))
                {
                    continue;
                }
                // They moved out: whoever has the building now does not find a lab in it.
                LifeChange change = new LifeChange();
                Remove(p, change);
                ItemDef def = Items.Find(p.tent ? DrugBook.Tent : DrugBook.Table);
                bool back = life.Items.PackOf(p.owner).Put(def, 1, change);
                life.Items.Done(p.owner, change);
                life.TellOwner(p.owner, "You do not have " + PlaceName(p) + " any more. " + (back ? "Your " + def.name.ToLowerInvariant() + " is in your pockets." : "Your " + def.name.ToLowerInvariant() + " was left behind."));
            }
        }

        // ---------------------------------------------------------------- the pages

        private void AddLabMenus()
        {
            life.AddMenu("lab", WhyNoLab, LabPage, (p, a, act, t) => LabAct(p, FindPiece(a), act));
        }

        private LabPiece FindPiece(string arg)
        {
            return long.TryParse(arg, out long id) ? pieces.Find(p => p.id == id) : null;
        }

        private string WhyNoLab(LifePlayer player, string arg)
        {
            LabPiece p = FindPiece(arg);
            Vector3? here = life.Where(player.client);
            return p == null || !here.HasValue || (here.Value - p.at).sqrMagnitude > Reach * Reach ? "Stand next to it first." : life.Blocked(player.client);
        }

        private MenuPage LabPage(LifePlayer player, string arg)
        {
            LabPiece p = FindPiece(arg);
            MenuPage page = new MenuPage { title = p.tent ? "Plant tent" : "Lab table" };
            if (player.duty == Jobs.Police)
            {
                page.text = "This belongs to " + life.NameOf(p.owner) + (p.drug != null ? ". " + p.drug.plant + " grows in it, for " + p.drug.name + "." : ".");
                return page.Button("Take everything of this lab away and write it down", "raid", true);
            }
            if (!StillTheirs(p, player.owner))
            {
                page.text = "This is not yours.";
                return page;
            }
            if (p.tent)
            {
                TentRows(player, p, page);
            }
            else
            {
                TableRows(player, p, page);
            }
            return page;
        }

        private void TentRows(LifePlayer player, LabPiece p, MenuPage page)
        {
            Pack pack = life.Items.PackOf(player.owner);
            if (p.drug == null)
            {
                page.text = "The tent is empty.";
                for (int i = 0; i < DrugBook.All.Length; i++)
                {
                    ItemDef seeds = Items.Find(DrugBook.All[i].Seeds);
                    if (pack.Count(seeds.id) > 0)
                    {
                        page.Item("Plant " + DrugBook.All[i].plant + " (for " + DrugBook.All[i].name + ")", "plant " + DrugBook.All[i].id, seeds);
                    }
                }
                if (page.rows.Count == 0)
                {
                    page.Line("You need seeds. Somebody at the docks sells them.");
                }
            }
            else if (Ripe(p))
            {
                page.text = p.drug.plant + " is ripe.";
                page.Button("Pick " + Harvest(p) + " leaves", "pick");
            }
            else
            {
                float left = Mathf.Max(0f, Rules.grow_minutes * 60f - Grown(p, out _));
                float water = p.wateredAt.HasValue ? Rules.water_minutes * 60f - (float)(life.Now() - p.wateredAt.Value).TotalSeconds : 0f;
                page.text = p.drug.plant + " grows. Ripe in " + BodyMinutes(left) + " of growing. " + (water > 0f ? "It has water for " + BodyMinutes(water) + "." : "It is dry and does not grow!");
                page.Button("Give water", "water");
            }
            if (p.owner == player.owner && p.drug == null)
            {
                page.Button("Pack up the tent", "pack");
            }
        }

        private static string BodyMinutes(float seconds) => Medical.BodyText.Minutes(seconds);

        private void TableRows(LifePlayer player, LabPiece p, MenuPage page)
        {
            if (cooks.TryGetValue(player.owner, out Cook cook) && cook.piece == p.id)
            {
                page.text = "Making " + cook.drug.name + ". Press when the needle is in the green part: steady hands make better stuff.";
                cook.game.Show(page, "Next step", "Now!");
                return;
            }
            page.text = "Cook " + Rules.leaves_per_cook + " leaves into " + Rules.portions_per_cook + " portions.";
            Pack pack = life.Items.PackOf(player.owner);
            for (int i = 0; i < DrugBook.All.Length; i++)
            {
                Drug d = DrugBook.All[i];
                int have = pack.Count(d.Leaves);
                if (have >= Rules.leaves_per_cook)
                {
                    page.Item("Make " + d.name + " (you have " + have + " leaves)", "cook " + d.id, Items.Find(d.id));
                }
                else if (have > 0)
                {
                    page.Line("For " + d.name + " you have " + have + " leaves, you need " + Rules.leaves_per_cook + ".");
                }
            }
            if (page.rows.Count == 0)
            {
                page.Line("You have no leaves. Grow a plant in a tent first.");
            }
            if (p.owner == player.owner)
            {
                page.Button("Pack up the table", "pack");
            }
        }

        private string LabAct(LifePlayer player, LabPiece p, string act)
        {
            if (act == "raid")
            {
                return player.duty == Jobs.Police ? Raid(player, p) : null;
            }
            if (!StillTheirs(p, player.owner) || player.duty == Jobs.Police)
            {
                return null;
            }
            Pack pack = life.Items.PackOf(player.owner);
            LifeChange change = new LifeChange();
            if (act == "pack")
            {
                ItemDef def = Items.Find(p.tent ? DrugBook.Tent : DrugBook.Table);
                if (p.owner != player.owner || p.drug != null || !pack.Put(def, 1, change))
                {
                    return p.owner == player.owner && p.drug == null ? "Your pockets are full." : null;
                }
                Remove(p, change);
                life.Items.Done(player.owner, change);
                life.GoTo(string.Empty);
                return "Packed up.";
            }
            return p.tent ? TentAct(player, p, act, pack, change) : TableAct(player, p, act, pack, change);
        }

        private string TentAct(LifePlayer player, LabPiece p, string act, Pack pack, LifeChange change)
        {
            string answer = null;
            if (act.StartsWith("plant ", StringComparison.Ordinal) && p.drug == null)
            {
                Drug drug = DrugBook.Find(act.Substring(6));
                if (drug == null || !pack.Take(drug.Seeds, 1, change))
                {
                    return null;
                }
                p.drug = drug;
                p.grown = 0f;
                p.dry = 0f;
                p.wateredAt = life.Now();
                answer = "Planted and watered. It needs water again in " + BodyMinutes(Rules.water_minutes * 60f) + ".";
            }
            else if (act == "water" && p.drug != null)
            {
                p.grown = Grown(p, out float dry);
                p.dry = dry;
                p.wateredAt = life.Now();
                answer = "The plant has water again.";
            }
            else if (act == "pick" && Ripe(p))
            {
                int n = Harvest(p);
                ItemDef leaves = Items.Find(p.drug.Leaves);
                if (!pack.Put(leaves, n, change))
                {
                    return "Make room in your pockets first.";
                }
                p.drug = null;
                p.wateredAt = null;
                p.grown = 0f;
                p.dry = 0f;
                answer = "You have " + ItemService.Amount(leaves.id, n) + ". Cook them on a lab table.";
            }
            if (answer != null)
            {
                p.look = LookOf(p);
                Write(p, change);
                life.Items.Done(player.owner, change);
                life.Act(player);
            }
            return answer;
        }

        private string TableAct(LifePlayer player, LabPiece p, string act, Pack pack, LifeChange change)
        {
            cooks.TryGetValue(player.owner, out Cook cook);
            if (act.StartsWith("cook ", StringComparison.Ordinal))
            {
                Drug drug = DrugBook.Find(act.Substring(5));
                if (drug == null || pack.Count(drug.Leaves) < Rules.leaves_per_cook)
                {
                    return null;
                }
                float steady = Mathf.Clamp(1f - life.Medical.Shake(player.owner) * 0.08f, 0.5f, 1f);
                cooks[player.owner] = new Cook { piece = p.id, drug = drug, game = new SkillGame(life.random, Rules.cook_steps, Rules.cook_seconds, 0.1f, 0.24f, steady) };
                return null;
            }
            if (cook == null || cook.piece != p.id)
            {
                return null;
            }
            if (act == "bar")
            {
                cook.game.Start(life.Clock());
                return null;
            }
            string how = cook.game.Stop(SkillGame.BarOf(act), life.Clock());
            life.Act(player);
            if (!cook.game.Done)
            {
                return how;
            }
            cooks.Remove(player.owner);
            if (!pack.Take(cook.drug.Leaves, Rules.leaves_per_cook, change))
            {
                return "The leaves are gone.";
            }
            int stars = StarsOf(cook.game.Skill);
            if (stars == 0)
            {
                life.Items.Done(player.owner, change);
                return how + " It burned. The leaves are lost.";
            }
            ItemDef made = Items.WithStars(cook.drug.id, stars);
            if (!pack.Put(made, Rules.portions_per_cook, change))
            {
                // Nothing is lost: the leaves stay when there is no room.
                pack.Put(Items.Find(cook.drug.Leaves), Rules.leaves_per_cook, change);
                life.Items.Done(player.owner, change);
                return "Make room in your pockets first.";
            }
            life.Items.Done(player.owner, change);
            return how + " Ready: " + ItemService.Amount(made.id, Rules.portions_per_cook) + ".";
        }

        /// <summary>From how steady somebody was to stars; 0 = it burned.</summary>
        public static int StarsOf(float skill)
        {
            return skill >= 0.88f ? 3 : skill >= 0.55f ? 2 : skill >= 0.2f ? 1 : 0;
        }
    }
}
