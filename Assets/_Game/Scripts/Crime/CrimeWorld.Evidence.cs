using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Life;
using CityGame.World.Island;
using CityGame.World.Roads;
using UnityEngine;

namespace CityGame.Crime
{
    /// <summary>What the police knows about who did something.</summary>
    public sealed class Proof
    {
        public long id;
        public DateTime at;
        public string kind;

        /// <summary>"camera", "witness", "fingerprints", "DNA" or "books".</summary>
        public string way;
        public long actor;
        public string place;
        public string detail;

        /// <summary>The officer who found it, 0 when it came by itself.</summary>
        public long officer;
    }

    /// <summary>
    /// Evidence. Cameras and witnesses recognise somebody at once, by chance; fingerprints (not with gloves) and DNA stay at the place for a while and have to be
    /// found by an officer. With evidence the police of the town knows whom to look for, and an officer can give the long sentences. An arrest closes the case.
    /// </summary>
    public sealed partial class CrimeWorld
    {
        private const float TraceMetres = 10f;
        private const float CameraMetres = 25f;

        private sealed class Trace
        {
            public string kind;
            public string way;
            public Vector3 at;
            public long actor;
            public double until;
        }

        private readonly List<Proof> proofs = new List<Proof>();
        private readonly List<Trace> traces = new List<Trace>();

        partial void LoadEvidence(LifeData data)
        {
            foreach (LifeRow r in data.Rows(CrimeTables.Evidence))
            {
                proofs.Add(new Proof
                {
                    id = Seen(r.Long(0)), at = r.Time(1) ?? DateTime.UtcNow, kind = r.Text(2), way = r.Text(3), actor = r.Long(4), place = r.Text(5), detail = r.Text(6), officer = r.Long(7)
                });
            }
        }

        private static bool Leaves(string kind)
        {
            switch (kind)
            {
                case "robbery":
                case "burglary":
                case "assault":
                case "murder":
                case "bank_robbery":
                case "captive":
                case "hijacking":
                case "car_theft":
                case "cargo_theft":
                case "crate_theft":
                case "vandalism": return true;
                default: return false;
            }
        }

        /// <summary>A line of the crime log was written: was there a camera, and what stays behind?</summary>
        public void Noted(string kind, Vector3 at, long actor)
        {
            LifePlayer player = life.Player(life.ClientOf(actor));
            if (!Leaves(kind) || player == null || player.duty == Jobs.Police || life.IsNewHere(actor))
            {
                return;
            }
            if (Chance(Rules.camera_percent) && HasCamera(at))
            {
                Prove(kind, "camera", actor, at, 0);
                life.Town?.Knows(player, kind, at);
            }
            if (kind != "assault" && Chance(Rules.prints_percent) && !life.Items.Has(actor, Items.Gloves))
            {
                Leave(kind, "fingerprints", at, actor);
            }
            if ((kind == "assault" || kind == "murder" || kind == "captive") && Chance(Rules.dna_percent))
            {
                Leave(kind, "DNA", at, actor);
            }
        }

        partial void Traces(LifePlayer player, string kind, Vector3 at, bool blood)
        {
            if (blood && Chance(Rules.dna_percent))
            {
                Leave(kind, "DNA", at, player.owner);
            }
        }

        private bool Chance(float percent)
        {
            return life.random.NextDouble() * 100d < percent;
        }

        private void Leave(string kind, string way, Vector3 at, long actor)
        {
            traces.RemoveAll(t => t.actor == actor && t.way == way && t.kind == kind && (t.at - at).sqrMagnitude < 25f);
            traces.Add(new Trace { kind = kind, way = way, at = at, actor = actor, until = life.Clock() + Rules.traces_minutes * 60d });
        }

        /// <summary>Shops, the bank and the public buildings have cameras, and there are the boxes along the road.</summary>
        public static bool HasCamera(Vector3 at)
        {
            foreach (IslandBuilding b in IslandData.Current.buildings)
            {
                if (b.kind != "bank" && b.kind != "market" && b.kind != "cafe" && b.kind != "post" && b.kind != "hall" && b.kind != "shop")
                {
                    continue;
                }
                Vector3 p = b.Local(at);
                if (Mathf.Abs(p.x) < b.width * 0.5f + 2f && p.z < 5f && p.z > -b.depth - 1f && p.y < 4f)
                {
                    return true;
                }
            }
            foreach (SpeedCameraLine line in SpeedZones.City.cameras)
            {
                float x = line.x - at.x;
                float z = line.z - at.z;
                if (x * x + z * z < CameraMetres * CameraMetres)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>Somebody of the town called the police: do they know the face again?</summary>
        public void Witnessed(string kind, Vector3 at, ulong client)
        {
            LifePlayer player = life.Player(client);
            if (player != null && Leaves(kind) && !life.IsNewHere(player.owner) && Chance(Rules.witness_percent))
            {
                Prove(kind, "witness", player.owner, at, 0);
                life.Town.Knows(player, kind, at);
            }
        }

        private void Prove(string kind, string way, long actor, Vector3 at, long officer, string detail = "")
        {
            string place = LifeWorld.PlaceName(at);
            // The same robbery is in the log more than once.
            if (proofs.Exists(p => p.actor == actor && p.kind == kind && p.way == way && p.place == place && (life.Now() - p.at).TotalMinutes < 5d))
            {
                return;
            }
            Proof proof = new Proof { id = nextId++, at = life.Now(), kind = kind, way = way, actor = actor, place = place, detail = detail, officer = officer };
            proofs.Add(proof);
            life.Store(new LifeChange().Write(CrimeTables.Evidence, proof.id, proof.at, kind, way, actor, place, detail, officer));
        }

        partial void EvidenceSecond()
        {
            double now = life.Clock();
            for (int i = traces.Count - 1; i >= 0; i--)
            {
                if (now > traces[i].until)
                {
                    traces.RemoveAt(i);
                }
            }
            if (proofs.Count > 0 && proofs[0].at.AddDays(Rules.evidence_days) < life.Now())
            {
                life.Store(new LifeChange().Delete(CrimeTables.Evidence, proofs[0].id));
                proofs.RemoveAt(0);
            }
        }

        public bool HasProof(long owner, string kind)
        {
            for (int i = 0; i < proofs.Count; i++)
            {
                if (proofs[i].actor == owner && proofs[i].kind == kind)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>They were arrested: what was known about them is settled.</summary>
        public void CloseCase(long owner, LifeChange change)
        {
            for (int i = proofs.Count - 1; i >= 0; i--)
            {
                if (proofs[i].actor == owner)
                {
                    change.Delete(CrimeTables.Evidence, proofs[i].id);
                    proofs.RemoveAt(i);
                }
            }
            traces.RemoveAll(t => t.actor == owner);
        }

        // ---------------------------------------------------------------- how long

        /// <summary>The long sentences: minutes in jail for the worst of these, or 0 when none of them is that bad.</summary>
        public float JailMinutes(string offence)
        {
            return offence == "murder" ? Rules.murder_minutes : offence == "bank_robbery" ? Rules.heist_minutes : offence == "captive" || offence == "hijacking" ? Rules.captive_minutes : 0f;
        }

        public float JailMinutes(List<string> offences)
        {
            float most = 0f;
            for (int i = 0; i < offences.Count; i++)
            {
                most = Mathf.Max(most, JailMinutes(offences[i]));
            }
            return most;
        }

        // ---------------------------------------------------------------- for officers

        /// <summary>On the file of a person.</summary>
        public void FileRows(long owner, MenuPage page)
        {
            for (int i = proofs.Count - 1; i >= 0; i--)
            {
                Proof p = proofs[i];
                if (p.actor == owner)
                {
                    page.Line("EVIDENCE: " + p.way + ", " + life.OffenceTitle(p.kind) + ", " + p.place + ", " + DutchTime.FromUtc(p.at).ToString("d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture)
                        + (p.detail.Length > 0 ? ". " + p.detail : string.Empty) + (p.officer != 0 ? ". Found by " + life.NameOf(p.officer) : string.Empty) + ".");
                }
            }
        }

        /// <summary>On the first page of the tablet: everybody there is evidence about.</summary>
        public void SuspectRows(MenuPage page)
        {
            HashSet<long> seen = new HashSet<long>();
            for (int i = proofs.Count - 1; i >= 0 && seen.Count < 15; i--)
            {
                if (seen.Add(proofs[i].actor))
                {
                    page.Button("SUSPECT: " + life.NameOf(proofs[i].actor) + ", " + life.OffenceTitle(proofs[i].kind).ToLowerInvariant(), "file " + proofs[i].actor);
                }
            }
        }

        private Trace TraceNear(LifePlayer officer)
        {
            Vector3? at = life.Where(officer.client);
            for (int i = 0; i < traces.Count && at.HasValue; i++)
            {
                if ((traces[i].at - at.Value).sqrMagnitude < TraceMetres * TraceMetres)
                {
                    return traces[i];
                }
            }
            return null;
        }

        private void OfficerRows(LifePlayer officer, MenuPage page)
        {
            if (TraceNear(officer) != null)
            {
                page.Button("Look for traces here", "crime traces", true);
            }
            LifePlayer near = life.Player(life.InFrontOf(officer.client));
            if (near != null && (near.cuffed || near.handsUp || near.tied))
            {
                page.Button("Search " + life.NameOf(near.owner) + " for weapons and stolen money", "crime frisk " + near.owner);
            }
        }

        private string FindTraces(LifePlayer officer)
        {
            Trace trace = TraceNear(officer);
            if (officer.duty != Jobs.Police || trace == null)
            {
                return "There is nothing here.";
            }
            Vector3 place = trace.at;
            return Start(officer, 6f, "You look for traces.", "You stopped looking.", () => life.Where(officer.client) is Vector3 now && (now - place).sqrMagnitude < TraceMetres * TraceMetres * 1.5f, () =>
            {
                if (!traces.Remove(trace))
                {
                    return "There is nothing left to find.";
                }
                Prove(trace.kind, trace.way, trace.actor, trace.at, officer.owner);
                LifePlayer actor = life.Player(life.ClientOf(trace.actor));
                if (actor != null)
                {
                    life.Town.Knows(actor, trace.kind, trace.at);
                }
                return "You found " + trace.way + " of " + life.NameOf(trace.actor) + ": " + life.OffenceTitle(trace.kind).ToLowerInvariant() + ". It is in their file.";
            });
        }

        /// <summary>Weapons that nobody may have, and stolen money.</summary>
        private string Frisk(LifePlayer officer, string owner)
        {
            LifePlayer target = Close(officer, owner, RobMetres);
            if (officer.duty != Jobs.Police || target == null || !target.cuffed && !target.handsUp && !target.tied)
            {
                return "Let them put their hands up first, or handcuff them.";
            }
            life.Act(officer);
            LifeChange change = new LifeChange();
            int things = Confiscate(target.owner, change, out long cents);
            if (things == 0 && cents == 0)
            {
                life.Tell(target.client, "An officer searched you and found nothing.");
                return "They have no weapons and no stolen money.";
            }
            life.Items.Done(target.owner, change);
            string place = LifeWorld.PlaceName(life.Where(officer.client));
            if (things > 0)
            {
                life.GiveFine(target.owner, "weapon", life.OffenceCents("weapon"), place, life.NameOf(officer.owner));
            }
            if (cents > 0)
            {
                life.GiveFine(target.owner, "dirty_money", life.OffenceCents("dirty_money"), place, life.NameOf(officer.owner));
            }
            string taken = (things > 0 ? things + " thing(s)" : string.Empty) + (things > 0 && cents > 0 ? " and " : string.Empty) + (cents > 0 ? Money.Format(cents) + " of stolen money" : string.Empty);
            life.Tell(target.client, "The police took " + taken + ".");
            return "Taken: " + taken + ". They got the fine for it.";
        }

        /// <summary>Everything that is not allowed out of the pockets, and the stolen part of the cash. How many things it was.</summary>
        public int Confiscate(long owner, LifeChange change, out long cents)
        {
            Pack pack = life.Items.PackOf(owner);
            int taken = 0;
            for (int slot = 0; slot < Pack.Most; slot++)
            {
                ItemDef def = Items.Find(pack.ItemAt(slot));
                if (def != null && def.contraband)
                {
                    taken += pack.CountAt(slot);
                    pack.TakeFrom(slot, pack.CountAt(slot), change);
                }
            }
            LifePlayer player = life.Player(life.ClientOf(owner));
            cents = player != null ? TakeDirty(player, change) : 0;
            return taken;
        }
    }
}
