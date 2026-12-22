using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace CityGame.Phones
{
    /// <summary>The request switch and the simple apps: PIN, contacts, notes, the app store, bank and the car positions.</summary>
    public sealed partial class PhoneService
    {
        private const double ShareSeconds = 3d;
        private const double CarsSeconds = 1.5d;

        private static PhoneResultView Yes(string text, long id = 0)
        {
            return new PhoneResultView { ok = true, text = text, id = id };
        }

        private static PhoneResultView No(string text)
        {
            return new PhoneResultView { ok = false, text = text };
        }

        private void Tell(PhoneEntry entry, PhoneOp op, bool ok, string text)
        {
            Send(entry.clientId, PhoneSection.Result, new PhoneResultView { op = (int)op, ok = ok, text = text });
        }

        /// <summary>Everything a client asks. False = nonsense that the game never sends.</summary>
        public bool Request(ulong clientId, PhoneOp op, PhoneRequest request)
        {
            PhoneEntry entry = Find(clientId);
            if (entry == null || request == null || !Enum.IsDefined(typeof(PhoneOp), op))
            {
                return entry == null;
            }
            PhoneResultView result = Handle(entry, op, request);
            if (result != null)
            {
                result.op = (int)op;
                Send(clientId, PhoneSection.Result, result);
            }
            return true;
        }

        /// <summary>Why somebody cannot use the phone for this now (handcuffs, a cell), or null. Set by the daily life service.</summary>
        public static Func<ulong, PhoneOp, string> HandsRule { get; set; }

        private PhoneResultView Handle(PhoneEntry entry, PhoneOp op, PhoneRequest request)
        {
            if (op == PhoneOp.Open)
            {
                return Open(entry);
            }
            if (entry.record.locked)
            {
                return No("This phone is locked.");
            }
            string hands = HandsRule?.Invoke(entry.clientId, op);
            if (hands != null)
            {
                return No(hands);
            }
            // A ringing phone can be answered before the PIN, like a real one.
            if (op == PhoneOp.Answer)
            {
                return AnswerCall(entry);
            }
            if (op == PhoneOp.HangUp)
            {
                return HangUp(entry);
            }
            if (op == PhoneOp.EnterPin)
            {
                return EnterPin(entry, request.text);
            }
            if (!entry.unlocked)
            {
                return No("Enter your PIN first.");
            }
            switch (op)
            {
                case PhoneOp.SetPin: return SetPin(entry, request.text, request.text2);
                case PhoneOp.ClearPin: return ClearPin(entry, request.text2);
                case PhoneOp.SetSilent:
                    entry.record.silent = request.on;
                    SaveRecord(entry.record);
                    SendMe(entry);
                    return null;
                case PhoneOp.AddContact: return AddContact(entry, request);
                case PhoneOp.RemoveContact: return RemoveContact(entry, request.id);
                case PhoneOp.ShareNumber: return ShareNumber(entry);
                case PhoneOp.SendText: return SendText(entry, request);
                case PhoneOp.OpenChat: return OpenChat(entry, request);
                case PhoneOp.CreateGroup: return CreateGroup(entry, request);
                case PhoneOp.AddMember: return AddMember(entry, request);
                case PhoneOp.LeaveGroup: return LeaveGroup(entry, request);
                case PhoneOp.DeleteMessage: return DeleteMessage(entry, request);
                case PhoneOp.Block: return Block(entry, request, true);
                case PhoneOp.Unblock: return Block(entry, request, false);
                case PhoneOp.Report: return Report(entry, request);
                case PhoneOp.Call: return StartCall(entry, request);
                case PhoneOp.AddToCall: return AddToCall(entry, request);
                case PhoneOp.CallSpeaker: return CallOption(entry, request, true);
                case PhoneOp.CallMic: return CallOption(entry, request, false);
                case PhoneOp.SaveNote: return SaveNote(entry, request);
                case PhoneOp.DeleteNote: return DeleteNote(entry, request.id);
                case PhoneOp.InstallApp: return Install(entry, request.text, true);
                case PhoneOp.RemoveApp: return Install(entry, request.text, false);
                case PhoneOp.Bank:
                    SendBank(entry);
                    return null;
                case PhoneOp.Cars:
                    DateTime now = UtcNow();
                    if (now >= entry.nextCars)
                    {
                        entry.nextCars = now.AddSeconds(CarsSeconds);
                        Send(entry.clientId, PhoneSection.Cars, CarsOf(entry));
                    }
                    return null;
                case PhoneOp.BrandCars: return BrandCars(entry, request.text);
                case PhoneOp.CarCommand: return Command(entry, request);
                default: return No("Unknown request.");
            }
        }

        private PhoneResultView Open(PhoneEntry entry)
        {
            entry.watching = entry.unlocked && !entry.record.locked;
            SendMe(entry);
            if (entry.watching)
            {
                SendAll(entry);
            }
            return null;
        }

        // ---------------------------------------------------------------- PIN

        private PhoneResultView EnterPin(PhoneEntry entry, string pin)
        {
            if (entry.unlocked)
            {
                return Open(entry);
            }
            string problem = CheckTries(entry);
            if (problem != null)
            {
                return No(problem);
            }
            Verify(entry, pin, right =>
            {
                if (right)
                {
                    entry.unlocked = true;
                    Open(entry);
                }
                Tell(entry, PhoneOp.EnterPin, right, right ? string.Empty : WrongPin(entry));
            });
            return null;
        }

        private PhoneResultView SetPin(PhoneEntry entry, string pin, string old)
        {
            if (!PhoneText.IsPin(pin))
            {
                return No("A PIN has 4 digits.");
            }
            string problem = CheckTries(entry);
            if (problem != null)
            {
                return No(problem);
            }
            Verify(entry, old, right =>
            {
                if (!right)
                {
                    Tell(entry, PhoneOp.SetPin, false, WrongPin(entry));
                    return;
                }
                entry.pinBusy = true;
                InBackground(entry, () => PhonePin.Make(pin), made =>
                {
                    entry.pinBusy = false;
                    StorePin(entry.record, made);
                    SendMe(entry);
                    Tell(entry, PhoneOp.SetPin, true, "Your PIN is set.");
                });
            });
            return null;
        }

        private PhoneResultView ClearPin(PhoneEntry entry, string old)
        {
            string problem = CheckTries(entry);
            if (problem != null)
            {
                return No(problem);
            }
            Verify(entry, old, right =>
            {
                if (right)
                {
                    StorePin(entry.record, null);
                    SendMe(entry);
                }
                Tell(entry, PhoneOp.ClearPin, right, right ? "Your phone has no PIN now." : WrongPin(entry));
            });
            return null;
        }

        private void StorePin(PhoneRecord record, PhonePin pin)
        {
            record.pinHash = pin?.hash;
            record.pinSalt = pin?.salt;
            record.pinIterations = pin != null ? pin.iterations : 0;
            SaveRecord(record);
        }

        private string CheckTries(PhoneEntry entry)
        {
            if (entry.pinBusy)
            {
                return "One moment...";
            }
            DateTime now = UtcNow();
            return now < entry.pinWaitUntil ? "Too many wrong PINs. Wait " + (int)Math.Ceiling((entry.pinWaitUntil - now).TotalSeconds) + " s." : null;
        }

        private string WrongPin(PhoneEntry entry)
        {
            entry.wrongPins++;
            if (entry.wrongPins >= Config.pin_attempts)
            {
                entry.wrongPins = 0;
                entry.pinWaitUntil = UtcNow().AddSeconds(Config.pin_wait_seconds);
            }
            return "That PIN is wrong.";
        }

        /// <summary>Compares a PIN on a worker thread (hashing is slow on purpose). Without a PIN everything is right.</summary>
        private void Verify(PhoneEntry entry, string pin, Action<bool> then)
        {
            if (!entry.record.HasPin)
            {
                then(true);
                return;
            }
            if (!PhoneText.IsPin(pin))
            {
                then(false);
                return;
            }
            PhonePin stored = new PhonePin { hash = entry.record.pinHash, salt = entry.record.pinSalt, iterations = entry.record.pinIterations };
            entry.pinBusy = true;
            InBackground(entry, () => stored.Matches(pin), right =>
            {
                entry.pinBusy = false;
                if (right)
                {
                    entry.wrongPins = 0;
                }
                then(right);
            });
        }

        private async void InBackground<T>(PhoneEntry entry, Func<T> work, Action<T> then)
        {
            if (HashInline)
            {
                then(work());
                return;
            }
            T result;
            try
            {
                result = await Task.Run(work);
            }
            catch (Exception e)
            {
                entry.pinBusy = false;
                Log("A PIN could not be checked: " + e.Message);
                return;
            }
            // The player can be gone by now.
            if (Find(entry.clientId) == entry)
            {
                then(result);
            }
        }

        // ---------------------------------------------------------------- contacts

        private PhoneResultView AddContact(PhoneEntry entry, PhoneRequest request)
        {
            string number = PhoneNumbers.Parse(request.number);
            if (number == null)
            {
                return No("That is not a phone number (06 and 8 digits).");
            }
            if (number == entry.record.number)
            {
                return No("That is your own number.");
            }
            string name = PhoneText.Clean(request.text, PhoneText.MaxName, false);
            if (name.Length == 0)
            {
                return No("Type a name for this number.");
            }
            PhoneContact contact = entry.data.contacts.Find(c => c.number == number);
            if (contact == null)
            {
                if (entry.data.contacts.Count >= Config.max_contacts)
                {
                    return No("Your contacts are full (" + Config.max_contacts + ").");
                }
                contact = new PhoneContact { id = NextId(), accountId = entry.key, number = number };
                entry.data.contacts.Add(contact);
            }
            contact.name = name;
            Store(new ContactSaved { contact = new PhoneContact { id = contact.id, accountId = entry.key, number = number, name = name } });
            SendContacts(entry);
            return Yes(name + " is in your contacts.", contact.id);
        }

        private PhoneResultView RemoveContact(PhoneEntry entry, long id)
        {
            PhoneContact contact = entry.data.contacts.Find(c => c.id == id);
            if (contact == null)
            {
                return No("That contact is gone.");
            }
            entry.data.contacts.Remove(contact);
            Store(new ContactSaved { contact = contact, delete = true });
            SendContacts(entry);
            return Yes(contact.name + " was removed.");
        }

        /// <summary>Sends your number and name to the closest player within a few metres.</summary>
        private PhoneResultView ShareNumber(PhoneEntry entry)
        {
            DateTime now = UtcNow();
            if (now < entry.nextShare)
            {
                return No("Wait a moment before you share again.");
            }
            Vector3? here = Locate(entry.clientId);
            PhoneEntry closest = null;
            float best = Config.share_distance_m * Config.share_distance_m;
            foreach (PhoneEntry other in entries.Values)
            {
                Vector3? there = other != entry ? Locate(other.clientId) : null;
                if (here.HasValue && there.HasValue && (there.Value - here.Value).sqrMagnitude <= best)
                {
                    best = (there.Value - here.Value).sqrMagnitude;
                    closest = other;
                }
            }
            if (closest == null)
            {
                return No("Nobody is close enough.");
            }
            entry.nextShare = now.AddSeconds(ShareSeconds);
            if (!IsBlocked(closest.key, entry.record.number) && !closest.record.locked)
            {
                Send(closest.clientId, PhoneSection.Card, new PhoneCardView { number = entry.record.number, name = CharacterName(entry.clientId) });
            }
            return Yes("Your number was sent to the person next to you.");
        }

        // ---------------------------------------------------------------- notes and apps

        private PhoneResultView SaveNote(PhoneEntry entry, PhoneRequest request)
        {
            string text = PhoneText.Clean(request.text, Config.max_note_length, true);
            if (text.Length == 0)
            {
                return No("The note is empty.");
            }
            List<PhoneNote> notes = entry.data.notes;
            PhoneNote note = request.id != 0 ? notes.Find(n => n.id == request.id) : null;
            if (note == null)
            {
                if (request.id != 0)
                {
                    return No("That note is gone.");
                }
                if (notes.Count >= Config.max_notes)
                {
                    return No("You have the most notes possible (" + Config.max_notes + "). Delete one first.");
                }
                note = new PhoneNote { id = NextId(), accountId = entry.key };
                notes.Add(note);
            }
            note.text = text;
            note.changedAtUtc = UtcNow();
            Store(new NoteSaved { note = new PhoneNote { id = note.id, accountId = entry.key, text = text, changedAtUtc = note.changedAtUtc } });
            SendNotes(entry);
            return Yes("Saved.", note.id);
        }

        private PhoneResultView DeleteNote(PhoneEntry entry, long id)
        {
            PhoneNote note = entry.data.notes.Find(n => n.id == id);
            if (note == null)
            {
                return No("That note is gone.");
            }
            entry.data.notes.Remove(note);
            Store(new NoteSaved { note = note, delete = true });
            SendNotes(entry);
            return Yes("The note is deleted.");
        }

        private PhoneResultView Install(PhoneEntry entry, string id, bool install)
        {
            PhoneAppInfo app = PhoneApps.Find(id);
            if (app == null || app.hidden)
            {
                return No("That app does not exist.");
            }
            if (app.needsCar && install && !BrandAppsOf(entry).Contains(app.id))
            {
                return No(PhoneApps.NeedsCarText + ".");
            }
            if (app.fixedApp)
            {
                return No(app.name + " cannot be removed.");
            }
            entry.data.apps[app.id] = install;
            Store(new AppSaved { accountId = entry.key, app = app.id, installed = install });
            if (app.needsCar && !install)
            {
                PhoneCars.AppRemoved(entry, app.id);
            }
            SendApps(entry);
            return Yes(app.name + (install ? " is installed." : " is removed."));
        }
    }
}
