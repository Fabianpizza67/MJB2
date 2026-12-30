using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.World.Interiors;
using UnityEngine;

namespace CityGame.Life
{
    /// <summary>Handcuffs, leading somebody along, booking, cells and letting go. The time in a cell runs on when somebody is not playing.</summary>
    public sealed partial class LifeWorld
    {
        private const float ForgottenSeconds = 180f;

        /// <summary>Server: stops being led on the player's body at once. Replaceable for the self-tests.</summary>
        public Action<ulong> FreeBody = DefaultFreeBody;

        private static void DefaultFreeBody(ulong clientId)
        {
            Unity.Netcode.NetworkObject body = CityGame.Player.PlayerRegistry.Get(clientId);
            body?.GetComponent<PlayerLife>()?.ServerFree();
        }

        public Detention DetentionOf(long owner)
        {
            for (int i = 0; i < detentions.Count; i++)
            {
                if (detentions[i].owner == owner && !detentions[i].released.HasValue)
                {
                    return detentions[i];
                }
            }
            return null;
        }

        public bool IsDetained(long owner)
        {
            return DetentionOf(owner) != null;
        }

        // ---------------------------------------------------------------- handcuffs

        public string Cuff(LifePlayer officer, LifePlayer target)
        {
            if (!Items.Has(officer.owner, Life.Items.Handcuffs))
            {
                return "You have no handcuffs with you.";
            }
            if (target.cuffed)
            {
                return "They are already handcuffed.";
            }
            if (!target.handsUp && !target.tied && target.downUntil <= Clock())
            {
                return "They have to put their hands up first, or lie on the ground.";
            }
            Crime.Untie(target, null);
            target.cuffed = true;
            target.handsUp = false;
            target.downUntil = 0d;
            target.heldSlot = -1;
            target.crate = false;
            target.parcel = false;
            target.doing = null;
            target.forgotten = 0f;
            ShowStatus(target);
            Act(officer);
            Tell(target.client, "You are handcuffed.");
            Log(Person(officer.owner).username + " handcuffed " + Person(target.owner).username + ".");
            return "Handcuffed.";
        }

        private void TakeCuffsOff(LifePlayer target, bool put)
        {
            if (target.Led)
            {
                StopLeading(target, put);
            }
            target.cuffed = false;
            ShowStatus(target);
        }

        private string Lead(LifePlayer officer, LifePlayer target)
        {
            if (!target.cuffed)
            {
                return "Handcuff them first.";
            }
            return TakeAlong(officer, target, false) ?? "They walk along with you.";
        }

        /// <summary>From now on this person comes along: on their feet, in somebody's arms, or on a stretcher. Null when it worked.</summary>
        public string TakeAlong(LifePlayer officer, LifePlayer target, bool stretcher)
        {
            if (target.Riding)
            {
                return "The town takes care of them already.";
            }
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].escortedBy == officer.client)
                {
                    return "You already have somebody with you.";
                }
            }
            target.escortedBy = officer.client;
            target.stretcher = stretcher;
            ShowStatus(target);
            ShowStatus(officer);
            return null;
        }

        public void StopLeading(LifePlayer target, bool put)
        {
            LifePlayer officer = Player(target.escortedBy);
            Vector3? at = officer != null ? Where(officer.client) : null;
            target.escortedBy = ulong.MaxValue;
            target.stretcher = false;
            ShowStatus(target);
            if (officer != null)
            {
                ShowStatus(officer);
            }
            FreeBody(target.client);
            if (put && at.HasValue)
            {
                Place(target.client, at.Value + Vector3.up * 0.05f, 0f);
            }
        }

        /// <summary>An officer goes away: whoever they led stays where they are.</summary>
        public void LetGoAll(LifePlayer officer)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].escortedBy == officer.client)
                {
                    StopLeading(list[i], true);
                }
            }
        }

        // ---------------------------------------------------------------- cells

        private int FreeStationCell()
        {
            for (int cell = 11; cell <= 12; cell++)
            {
                if (!detentions.Exists(d => !d.released.HasValue && d.place == Detention.AtStation && d.cell == cell))
                {
                    return cell;
                }
            }
            return 0;
        }

        private int EmptiestPrisonCell()
        {
            int best = 1;
            int least = int.MaxValue;
            for (int cell = 1; cell <= 4; cell++)
            {
                int n = detentions.FindAll(d => !d.released.HasValue && d.place == Detention.InPrison && d.cell == cell).Count;
                if (n < least)
                {
                    least = n;
                    best = cell;
                }
            }
            return best;
        }

        /// <param name="direct">For admins: in the cell at once, without a ride.</param>
        public Detention Detain(long owner, string reason, float minutes, string officer, bool alwaysPrison, bool direct = false)
        {
            Detention old = DetentionOf(owner);
            if (old != null)
            {
                Close(old);
            }
            Town.EndRide(ClientOf(owner));
            int station = alwaysPrison || minutes > 10f ? 0 : FreeStationCell();
            Detention d = new Detention
            {
                id = nextLawId++, owner = owner, reason = Cut(reason, 120), officer = Cut(officer, 90), place = station > 0 ? Detention.AtStation : Detention.InPrison,
                cell = station > 0 ? station : EmptiestPrisonCell(), from = Now(), until = Now().AddMinutes(minutes)
            };
            LifePlayer player = Player(ClientOf(owner));
            if (player != null)
            {
                Crime.Untie(player, null);
                EndDuty(player);
                TakeCuffsOff(player, false);
                player.handsUp = false;
                player.heldSlot = -1;
                player.doing = null;
            }
            detentions.Add(d);
            LifeChange change = new LifeChange();
            Write(change, d);
            TakePoliceThings(owner, change);
            Drugs.TakeIllegal(owner, change);
            Crime.Confiscate(owner, change, out _);
            Crime.CloseCase(owner, change);
            // Somebody who sits for unpaid fines has settled the ones that were too late.
            for (int i = 0; i < fines.Count; i++)
            {
                if (fines[i].owner == owner && fines[i].status == 0 && fines[i].secondsLeft <= 0f)
                {
                    fines[i].status = 2;
                    fines[i].closed = Now();
                    Write(change, fines[i]);
                }
            }
            Items.Done(owner, change);
            if (player != null)
            {
                if (direct || !Transport(player, d))
                {
                    IntoCell(player, d);
                }
                Tell(player.client, "You are detained for " + Mathf.CeilToInt(minutes) + " minutes: " + d.reason + ". The time also runs when you are not playing.");
                Notify(owner, LifeView.Task);
                Notify(owner, LifeView.Phone);
            }
            Log(Person(owner).username + " is detained for " + minutes + " minutes in cell " + d.cell + " by " + officer + ": " + reason);
            return d;
        }

        private static void Write(LifeChange change, Detention d)
        {
            change.Write(LifeTables.Detentions, d.id, d.owner, d.reason, d.officer, d.place, d.cell, d.from, d.until, d.released);
        }

        private void Close(Detention d)
        {
            d.released = Now();
            LifeChange change = new LifeChange();
            Write(change, d);
            Store(change);
        }

        public bool Release(long owner, string text)
        {
            Detention d = DetentionOf(owner);
            if (d == null)
            {
                return false;
            }
            Close(d);
            LifePlayer player = Player(ClientOf(owner));
            if (player != null)
            {
                SetFree(player, d);
                Tell(player.client, text);
                Notify(owner, LifeView.Task);
                Notify(owner, LifeView.Phone);
            }
            Log(Person(owner).username + " is released from cell " + d.cell + ".");
            return true;
        }

        /// <summary>Police equipment that somebody carries goes back to the police.</summary>
        private int TakePoliceThings(long owner, LifeChange change)
        {
            Pack pack = Items.PackOf(owner);
            int taken = 0;
            for (int slot = 0; slot < Pack.Most; slot++)
            {
                ItemDef def = Life.Items.Find(pack.ItemAt(slot));
                if (def != null && def.police)
                {
                    taken += pack.CountAt(slot);
                    pack.TakeFrom(slot, pack.CountAt(slot), change);
                }
            }
            return taken;
        }

        private static bool InCell(Detention d, Vector3 here)
        {
            return d.place == Detention.InPrison ? LawRooms.InPrisonBlock(here) : LawRooms.StationCellAt(here) == d.cell;
        }

        private void LawJoin(LifePlayer player)
        {
            Detention d = DetentionOf(player.owner);
            if (d != null && d.until > Now())
            {
                Place(player.client, LawRooms.Cell(d.cell), 0f);
                Tell(player.client, "You are still detained for " + Mathf.CeilToInt((float)(d.until - Now()).TotalMinutes) + " minutes.");
            }
            else if (d != null)
            {
                Release(player.owner, "Your time is over. You are free to go.");
            }
            else
            {
                // Released while away, or a saved place that ended up behind a door that only opens for the police.
                Vector3? here = Where(player.client);
                if (here.HasValue && (LawRooms.InPrisonBlock(here.Value) || LawRooms.StationCellAt(here.Value) > 0))
                {
                    Place(player.client, LawRooms.InPrisonBlock(here.Value) ? LawRooms.PrisonGate : LawRooms.StationFront, 0f);
                }
            }
            int open = OpenFines(player.owner).Count;
            if (open > 0)
            {
                Tell(player.client, "You have " + open + (open == 1 ? " fine" : " fines") + " to pay. See the Fines app.");
            }
        }

        private void LawLeave(LifePlayer player)
        {
            LetGoAll(player);
            Town.EndRide(player.client);
            if (IsDetained(player.owner))
            {
                // The time runs on, and they are in the cell when they come back.
                player.cuffed = false;
            }
            if (player.cuffed)
            {
                // Pulling the plug is no way out of an arrest.
                OffenceEntry offence = config.Offence("disobeying");
                AddRecord(player.owner, "disobeying", "left during an arrest", "Police");
                if (offence != null)
                {
                    GiveFine(player.owner, offence.id, offence.cents, PlaceName(Where(player.client)), "Police", 0.1f);
                }
                player.cuffed = false;
                player.escortedBy = ulong.MaxValue;
            }
        }

        private void ArrestSecond()
        {
            for (int i = detentions.Count - 1; i >= 0; i--)
            {
                Detention d = detentions[i];
                if (!d.released.HasValue && d.until <= Now())
                {
                    Release(d.owner, "Your time is over. You are free to go.");
                }
            }
            for (int i = 0; i < list.Count; i++)
            {
                LifePlayer player = list[i];
                Detention d = DetentionOf(player.owner);
                Vector3? here = Where(player.client);
                if (Collapsed(player.client))
                {
                    if (player.cuffed || player.Led)
                    {
                        TakeCuffsOff(player, false);
                    }
                }
                else if (d != null && here.HasValue)
                {
                    PrisonerSecond(player, d, here.Value);
                    // There is food in a cell.
                    Citizen c = Of(player.owner);
                    c.hunger = Mathf.Max(c.hunger, 30f);
                    c.thirst = Mathf.Max(c.thirst, 30f);
                    if ((int)(d.until - Now()).TotalSeconds % 30 == 0)
                    {
                        Notify(player.owner, LifeView.Task);
                    }
                }
                else if (player.cuffed && here.HasValue)
                {
                    player.forgotten = OfficerNear(here.Value, 60f) ? 0f : player.forgotten + 1f;
                    if (player.forgotten > ForgottenSeconds)
                    {
                        player.forgotten = 0f;
                        TakeCuffsOff(player, true);
                        Tell(player.client, "The handcuffs came loose.");
                    }
                }
                if (player.downUntil > 0d && player.downUntil <= Clock())
                {
                    player.downUntil = 0d;
                    ShowStatus(player);
                }
            }
        }

        private bool OfficerNear(Vector3 place, float metres)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Vector3? at = list[i].duty == Jobs.Police ? Where(list[i].client) : null;
                if (at.HasValue && (at.Value - place).sqrMagnitude < metres * metres)
                {
                    return true;
                }
            }
            return false;
        }

        // ---------------------------------------------------------------- doors

        /// <summary>Staff doors and cells: the police at work; prisoners may walk between the cells of the prison and the yard.</summary>
        public string WhyShut(ulong clientId, DoorSpec door)
        {
            LifePlayer player = Player(clientId);
            Vector3? here = Where(clientId);
            if (player == null || !here.HasValue)
            {
                return "This door is locked.";
            }
            if (player.duty == Jobs.Police && !player.cuffed)
            {
                return null;
            }
            if (door.building.kind == HospitalPlaces.Kind)
            {
                return HospitalRooms.BehindDoor(door, here.Value) || HasJob(player.owner, Jobs.Doctor) || HasJob(player.owner, Jobs.Chief) ? null : "Only for the staff of the hospital.";
            }
            Detention d = DetentionOf(player.owner);
            if (door.kind == DoorKind.Cell)
            {
                return d != null && d.place == Detention.InPrison && LawRooms.InPrisonBlock(here.Value) ? null : "This cell is locked.";
            }
            return d == null && LawRooms.BehindStaffDoor(door, here.Value) ? null : "Only for staff.";
        }
    }
}
