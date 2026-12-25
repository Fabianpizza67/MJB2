using System;
using CityGame.Economy;

namespace CityGame.Characters
{
    /// <summary>What the town hall counter offers.</summary>
    public enum TownHallService : byte
    {
        CollectId = 0,
        ReplaceLostId = 1,
        ChangeName = 2,
        ChangeGender = 3
    }

    /// <summary>The town hall, the barber and the ID card in the hand.</summary>
    public sealed partial class CharacterService
    {
        /// <summary>The town hall counter. Returns null when done, otherwise the reason. Fees are charged only when everything else is right.</summary>
        public string TownHall(ulong clientId, TownHallService service, byte pose, byte gender, string firstName, string lastName)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || entry.Mode != CharacterMode.Playing || !entry.inWorld)
            {
                return "You cannot do that now.";
            }
            if (!CanReach(clientId, CivicStation.TownHallCounter))
            {
                return "Walk up to the town hall counter first.";
            }
            if (pose >= IdCardRules.Poses.Length)
            {
                return "Unknown pose.";
            }
            CharacterRecord next = entry.record.Copy();
            CharacterChange change = new CharacterChange();
            long fee;
            string reason;
            string done;
            switch (service)
            {
                case TownHallService.CollectId:
                    if (next.HasValidCard)
                    {
                        return "You already have your ID card.";
                    }
                    if (next.card != null && next.card.status == IdCardStatus.Lost)
                    {
                        return "Your ID card is lost. Ask for a replacement.";
                    }
                    fee = 0;
                    reason = null;
                    change.newCard = NewCard(next, pose);
                    done = "Here is your ID card.";
                    break;
                case TownHallService.ReplaceLostId:
                    if (next.card == null || next.card.status != IdCardStatus.Lost)
                    {
                        return next.HasValidCard ? "You still have a valid ID card." : "You have no lost ID card. Collect your first card for free.";
                    }
                    fee = settings.fee_lost_id_cents;
                    reason = "fee: lost ID replacement";
                    change.newCard = NewCard(next, pose);
                    done = "Here is your new ID card. The lost one is no longer valid.";
                    break;
                case TownHallService.ChangeName:
                {
                    string problem = NameRules.CheckFull(firstName, lastName, filter);
                    if (problem != null)
                    {
                        return problem;
                    }
                    if (firstName == next.firstName && lastName == next.lastName)
                    {
                        return "That is already your name.";
                    }
                    next.firstName = firstName;
                    next.lastName = lastName;
                    fee = settings.fee_name_change_cents;
                    reason = "fee: name change";
                    change.history = History(next, "name change", entry.username);
                    if (next.HasValidCard)
                    {
                        change.newCard = NewCard(next, next.card.pose);
                    }
                    done = "Your name is now " + next.FullName + "." + (change.newCard != null ? " Here is your new ID card." : string.Empty);
                    break;
                }
                case TownHallService.ChangeGender:
                    if (gender >= CharacterCatalog.Genders.Length)
                    {
                        return "Unknown gender.";
                    }
                    if (gender == next.looks.gender)
                    {
                        return "That is already the gender on your ID.";
                    }
                    next.looks.gender = gender;
                    fee = settings.fee_gender_change_cents;
                    reason = "fee: gender change on ID";
                    change.newCard = NewCard(next, pose);
                    done = "The gender on your ID is now " + CharacterCatalog.Genders[gender] + ". Here is your new ID card; the old one is no longer valid.";
                    break;
                default:
                    return "Unknown service.";
            }
            if (fee > 0 && !PayFee(entry, fee, reason, change))
            {
                return "You do not have " + Money.Format(fee) + " in your bank account or as cash.";
            }
            if (change.newCard != null)
            {
                next.card = change.newCard.Copy();
            }
            change.state = next;
            Commit(entry, next, change);
            Log(entry.username + " at the town hall: " + service + (fee > 0 ? " (" + Money.Format(fee) + ")" : string.Empty)
                + (service == TownHallService.ChangeName ? ", new name " + next.FullName : string.Empty)
                + (service == TownHallService.ChangeGender ? ", gender " + CharacterCatalog.GenderLetters[gender] : string.Empty) + ".");
            Tell(clientId, done);
            return null;
        }

        /// <summary>The barber: body, face and hair change for the look-change fee, charged only on confirm.</summary>
        public string Barber(ulong clientId, CharacterLooks sent)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || entry.Mode != CharacterMode.Playing || !entry.inWorld)
            {
                return "You cannot do that now.";
            }
            bool atDesk = CanReach(clientId, CivicStation.TownHallCounter);
            if (!atDesk && !CanReach(clientId, CivicStation.BarberChair))
            {
                return "Sit down in the barber's chair first, or go to the ID desk of the town hall.";
            }
            string problem = AppearanceRules.Check(sent);
            if (problem != null)
            {
                return problem;
            }
            CharacterLooks chosen = AppearanceRules.TakeChoices(entry.record.looks, sent);
            // The gender on the ID is changed at the town hall, not at the barber.
            chosen.gender = entry.record.looks.gender;
            if (chosen.SameBody(entry.record.looks))
            {
                return "Nothing was changed.";
            }
            CharacterRecord next = entry.record.Copy();
            next.looks = chosen;
            CharacterChange change = new CharacterChange();
            long fee = settings.fee_look_change_cents;
            if (fee > 0 && !PayFee(entry, fee, atDesk ? "fee: look change (town hall)" : "fee: look change (barber)", change))
            {
                return "You do not have " + Money.Format(fee) + " in your bank account or as cash.";
            }
            change.state = next;
            Commit(entry, next, change);
            Log(entry.username + " changed their look at the " + (atDesk ? "town hall" : "barber") + " (" + Money.Format(fee) + ").");
            Tell(clientId, "Looking good! " + Money.Format(fee) + " paid.");
            return null;
        }

        /// <summary>What somebody looks like now, or null without a character.</summary>
        public CharacterLooks? LooksOf(ulong clientId)
        {
            CharacterEntry entry = Find(clientId);
            return entry != null && entry.inWorld ? entry.record.looks : (CharacterLooks?)null;
        }

        /// <summary>Other clothes from the closet at home; the caller has checked that. Below zero: keep what it is. Null when it was done.</summary>
        public string ChangeClothes(ulong clientId, int top, int bottom)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || entry.Mode != CharacterMode.Playing || !entry.inWorld || top >= CharacterCatalog.TopNames.Length || bottom >= CharacterCatalog.BottomNames.Length)
            {
                return "You cannot do that now.";
            }
            CharacterRecord next = entry.record.Copy();
            next.looks.top = top >= 0 ? (byte)top : next.looks.top;
            next.looks.bottom = bottom >= 0 ? (byte)bottom : next.looks.bottom;
            Commit(entry, next, new CharacterChange { state = next });
            return null;
        }

        /// <summary>Takes the card out of the pocket or puts it away. Only a valid card can be held.</summary>
        public bool Hold(ulong clientId, bool hold)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || !entry.inWorld || (hold && !entry.record.HasValidCard))
            {
                return false;
            }
            if (entry.holdingCard == hold)
            {
                return true;
            }
            entry.holdingCard = hold;
            Changed?.Invoke(clientId);
            return true;
        }

        /// <summary>The held card falls and is gone: it becomes lost (a replacement costs the lost-ID fee).</summary>
        public string DropCard(ulong clientId)
        {
            CharacterEntry entry = Find(clientId);
            if (entry == null || !entry.holdingCard || !entry.record.HasValidCard)
            {
                return "You are not holding your ID card.";
            }
            CharacterRecord next = entry.record.Copy();
            next.card.status = IdCardStatus.Lost;
            Commit(entry, next, new CharacterChange { cardLost = true });
            Log(entry.username + " lost their ID card (version " + next.card.version + ").");
            Tell(clientId, "You dropped your ID card and lost it. A new one costs " + Money.Format(settings.fee_lost_id_cents) + " at the town hall.");
            return null;
        }

        /// <summary>True when this player holds a valid card that can be shown.</summary>
        public bool CanShowCard(ulong clientId)
        {
            CharacterEntry entry = Find(clientId);
            return entry != null && entry.inWorld && entry.holdingCard && entry.record.HasValidCard;
        }

        private IdCardRecord NewCard(CharacterRecord record, byte pose)
        {
            return new IdCardRecord
            {
                version = (record.card != null ? record.card.version : 0) + 1,
                citizenNumber = record.citizenNumber, firstName = record.firstName, lastName = record.lastName, gender = record.looks.gender,
                pose = pose, issuedAtUtc = DateTime.UtcNow, status = IdCardStatus.Valid
            };
        }

        /// <summary>Pays a fee to the outside world, from the bank when it has enough, otherwise in cash. The move goes into the change.</summary>
        private static bool PayFee(CharacterEntry entry, long fee, string reason, CharacterChange change)
        {
            return Fees.TryPay(entry.wallet, fee, reason, move => change.money = move);
        }
    }
}
