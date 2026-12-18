using System;
using System.Collections.Generic;
using System.IO;
using CityGame.Core.EditorTools;
using CityGame.Economy;
using CityGame.Network.Server;
using CityGame.Server;
using CityGame.Vehicles;
using UnityEngine;

namespace CityGame.Phones.EditorTools
{
    /// <summary>
    /// The server's phone rules: numbers, texts (also offline), groups, deleting, blocking, reports, calls, contacts, notes, apps, PIN,
    /// bank history and the admin tools. Runs on the -nodb store and, through <see cref="RunOn"/>, on a local MariaDB test database.
    /// </summary>
    public static class SelfTestsPhone
    {
        public static void Run()
        {
            Numbers();
            Config();
            Registry();
            Trackers();
            MemoryStore memory = new MemoryStore(() => DateTime.UtcNow);
            RunOn(memory, () => memory, "[-nodb] ");
            HostMode();
        }

        public static void RunOn(IGameStore store, Func<IGameStore> reopen, string mode)
        {
            PlayerConfig before = PlayerConfigStore.Current;
            PlayerConfigStore.Use(new PlayerConfig());
            try
            {
                using (PhoneRig rig = new PhoneRig(store, reopen))
                {
                    string unique = Guid.NewGuid().ToString("N").Substring(0, 6);
                    Texts(rig, unique, mode);
                    Groups(rig, unique, mode);
                    Blocking(rig, unique, mode);
                    Reports(rig, unique, mode);
                    Calls(rig, unique, mode);
                    SimpleApps(rig, unique, mode);
                    Pins(rig, unique, mode);
                    Bank(rig, unique, mode);
                }
            }
            finally
            {
                PlayerConfigStore.Use(before);
            }
        }

        private static void Check(bool good, string what)
        {
            SelfTests.Check(good, what);
        }

        private static void Numbers()
        {
            System.Random random = new System.Random(3);
            HashSet<string> used = new HashSet<string>();
            bool shape = true;
            for (int i = 0; i < 20000; i++)
            {
                string number = PhoneNumbers.Generate(random, used.Contains);
                shape &= number.Length == PhoneNumbers.Length && PhoneNumbers.Parse(number) == number;
                used.Add(number);
            }
            Check(shape && used.Count == 20000, "phone numbers: 20000 numbers are 06- and 8 digits and all different");
            Check(PhoneNumbers.Generate(random, n => true) == null, "phone numbers: none free gives none instead of hanging");
            int tries = 0;
            Check(PhoneNumbers.Generate(random, n => tries++ < 5) != null && tries == 6, "phone numbers: a used number is drawn again");
            Check(PhoneNumbers.Parse("0612345678") == "06-12345678" && PhoneNumbers.Parse("06 1234 5678") == "06-12345678", "phone numbers: typed with or without spaces and dash");
            Check(PhoneNumbers.Parse("0712345678") == null && PhoneNumbers.Parse("06-1234567") == null && PhoneNumbers.Parse("06-1234567a") == null
                && PhoneNumbers.Parse(null) == null, "phone numbers: anything else is refused");
            Check(PhoneText.Clean(" a\u0007b\tc\nd ", 50, false) == "ab c d" && PhoneText.Clean("a\nb", 50, true) == "a\nb" && PhoneText.Clean("abcdef", 3, true) == "abc",
                "phone texts: control characters go, lines only where allowed, cut to the limit");
            Check(PhoneText.Clean("ab\ud83d\ude00", 3, true) == "ab", "phone texts: an emoji is never cut in half");
        }

        private static void Config()
        {
            string example = File.ReadAllText("server/player.config.example.json");
            Check(JsonUtility.ToJson(PlayerConfig.Parse(example)) == JsonUtility.ToJson(new PlayerConfig()), "player config: the example file has the default numbers");
            PlayerConfig before = PlayerConfigStore.Current;
            Check(!PlayerConfigStore.Apply("{\"phone\":{\"max_text_length\":0}}", out string error) && error.Contains("max_text_length") && PlayerConfigStore.Current == before,
                "player config: an impossible number is refused with its name and the old numbers stay");
            Check(!PlayerConfigStore.Apply("{ nonsense", out _) && PlayerConfigStore.Current == before, "player config: a broken file is refused");
            Check(PlayerConfigStore.Apply("{\"phone\":{\"max_notes\":7}}", out _) && PlayerConfigStore.Current.phone.max_notes == 7 && PlayerConfigStore.Current.health.max_health == 100f,
                "player config: missing numbers keep their default");
            PlayerConfigStore.Use(before);
        }

        private static void Registry()
        {
            Dictionary<string, bool> none = new Dictionary<string, bool>();
            bool unique = true;
            HashSet<string> ids = new HashSet<string>();
            int brands = 0;
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                PhoneAppInfo app = PhoneApps.All[i];
                unique &= ids.Add(app.id) && !string.IsNullOrEmpty(app.name) && !string.IsNullOrEmpty(app.icon);
                brands += app.Locked ? 1 : 0;
                Check(PhoneApps.IsInstalled(app, none) == !app.Locked, "apps: " + app.id + (app.Locked ? " is not installable yet" : " is on a new phone"));
            }
            HashSet<string> cars = new HashSet<string>();
            for (int i = 0; i < VehicleConfigStore.Current.models.Length; i++)
            {
                cars.Add(VehicleConfigStore.Current.models[i].brand);
            }
            cars.Remove("Police");
            int listed = 0;
            for (int i = 0; i < PhoneApps.All.Length; i++)
            {
                listed += PhoneApps.All[i].Locked && cars.Contains(PhoneApps.All[i].name) ? 1 : 0;
            }
            Check(unique, "apps: every app has its own id, a name and an icon");
            Check(brands == listed && brands >= 5, "apps: the car brand apps are brands of the game (" + listed + " of " + brands + ")");
        }

        private static void Trackers()
        {
            VehicleConfig config = VehicleConfigStore.Current;
            int with = 0;
            int without = 0;
            bool right = true;
            for (int i = 0; i < config.models.Length; i++)
            {
                bool tracker = PhoneCars.HasTracker(config.models[i]);
                right &= tracker == (config.models[i].Tier != VehicleTier.Cheap);
                with += tracker ? 1 : 0;
                without += tracker ? 0 : 1;
            }
            Check(right && with > 0 && without > 0, "maps: only cars of the cheapest tier have no tracker (" + without + " without, " + with + " with)");
        }

        private static void Texts(PhoneRig rig, string unique, string mode)
        {
            long a = rig.Account("Pa_" + unique);
            long b = rig.Account("Pb_" + unique);
            PhoneEntry alice = rig.Login(a, "Pa_" + unique);
            PhoneEntry bob = rig.Login(b, "Pb_" + unique);
            Check(alice.record.number != bob.record.number && PhoneNumbers.Parse(alice.record.number) != null, mode + "numbers: two phones, two numbers");
            string numberA = alice.record.number;
            string numberB = bob.record.number;

            PhoneResultView sent = rig.Ask(alice, PhoneOp.SendText, numberB, "Hello Bob");
            long chat = sent.id;
            PhoneMessageView atBob = rig.Last<PhoneMessagesView>(bob)?.items[0];
            Check(sent.ok && atBob != null && atBob.text == "Hello Bob" && atBob.sender == numberA && atBob.at == PhoneService.Unix(rig.now),
                mode + "texts: an online phone gets the text with sender and time at once");
            Check(rig.Last<PhoneMessagesView>(alice).items[0].state == 1 && rig.Last<PhoneChatsView>(bob).items[0].unread == 1, mode + "texts: it is delivered and unread");
            rig.Ask(bob, PhoneOp.OpenChat, id: chat);
            Check(rig.Last<PhoneMessagesView>(alice)?.items[0].state == 2 && rig.Last<PhoneChatsView>(bob).items[0].unread == 0, mode + "texts: opening the chat makes it read");

            rig.service.Forget(bob.clientId);
            rig.Ask(alice, PhoneOp.SendText, numberB, "Are you there?", chat);
            PhoneMessageView waiting = rig.Last<PhoneMessagesView>(alice).items[0];
            Check(waiting.state == 0, mode + "texts: to an offline phone it is only sent");
            rig.Ask(alice, PhoneOp.SendText, numberB, "Second one", chat);
            // A restart in between: the waiting texts come from the store.
            rig.Restart(alice);
            alice = rig.Login(a, "Pa_" + unique);
            rig.sent.Clear();
            bob = rig.Login(b, "Pb_" + unique, false);
            Check(alice.record.number == numberA && bob.record.number == numberB, mode + "numbers: the same after a restart");
            PhoneMessagesView delivered = rig.Last<PhoneMessagesView>(alice);
            Check(delivered != null && delivered.items.Length == 2 && delivered.items[0].state == 1, mode + "texts: logging in delivers the waiting texts and tells the sender");
            rig.service.SendMe(bob);
            Check(rig.Last<PhoneMeView>(bob).unread == 2 && rig.Last<PhoneChatsView>(bob) == null, mode + "texts: 2 unread before the phone is opened, and no contents yet");
            rig.Ask(bob, PhoneOp.Open);
            rig.Ask(bob, PhoneOp.OpenChat, id: chat);
            PhoneMessagesView all = rig.Last<PhoneMessagesView>(bob);
            Check(all.fresh && all.items.Length == 3 && all.items[2].text == "Second one" && all.items[0].text == "Hello Bob", mode + "texts: the whole chat is there in order");

            long mine = all.items[2].id;
            Check(!rig.Ask(bob, PhoneOp.DeleteMessage, id: chat, id2: mine).ok, mode + "delete: not somebody else's message");
            Check(rig.Ask(alice, PhoneOp.DeleteMessage, id: chat, id2: mine).ok && rig.Last<PhoneMessagesView>(bob).items[0].deleted && rig.Last<PhoneMessagesView>(bob).items[0].text == string.Empty,
                mode + "delete: both sides see a deleted message without its text");
            rig.Restart(alice, bob);
            bob = rig.Login(b, "Pb_" + unique);
            rig.Ask(bob, PhoneOp.OpenChat, id: chat);
            all = rig.Last<PhoneMessagesView>(bob);
            Check(all.items.Length == 3 && all.items[2].deleted && all.items[2].id == mine && all.items[2].text == string.Empty, mode + "delete: the marker is still there after a restart");

            Check(!rig.Ask(bob, PhoneOp.SendText, "06-99", "x").ok && !rig.Ask(bob, PhoneOp.SendText, numberB, "x").ok && !rig.Ask(bob, PhoneOp.SendText, numberA, "  \n ").ok,
                mode + "texts: a wrong number, your own number and an empty text are refused");
            Check(!rig.Ask(bob, PhoneOp.SendText, "", "x", 987654321).ok, mode + "texts: a chat you are not in is refused");
            rig.now = rig.now.AddMinutes(5);
            int passed = 0;
            for (int i = 0; i < 15; i++)
            {
                passed += rig.Ask(bob, PhoneOp.SendText, numberA, "spam " + i).ok ? 1 : 0;
            }
            Check(passed == 10, mode + "texts: the send limit stops at 10 in 20 s (" + passed + ")");
            rig.now = rig.now.AddSeconds(21);
            Check(rig.Ask(bob, PhoneOp.SendText, numberA, new string('x', 5000)).ok && rig.Last<PhoneMessagesView>(bob).items[0].text.Length == 300, mode + "texts: cut to 300 characters");
            rig.service.Forget(bob.clientId);
        }

        private static void Groups(PhoneRig rig, string unique, string mode)
        {
            PhoneEntry[] p = new PhoneEntry[4];
            long[] ids = new long[4];
            for (int i = 0; i < 4; i++)
            {
                ids[i] = rig.Account("G" + i + "_" + unique);
                p[i] = rig.Login(ids[i], "G" + i + "_" + unique);
            }
            PhoneResultView made = rig.Ask(p[0], PhoneOp.CreateGroup, text: "Friends", numbers: new[] { p[1].record.number, p[2].record.number, "06-1" });
            long chat = made.id;
            Check(made.ok && made.text.Contains("1 number") && rig.Last<PhoneChatsView>(p[2]).items[0].title == "Friends", mode + "groups: made, the others see it, a wrong number is reported");
            rig.Ask(p[0], PhoneOp.SendText, text: "Before", id: chat);
            Check(rig.Last<PhoneMessagesView>(p[1]) != null && rig.Last<PhoneMessagesView>(p[2]) != null && !rig.Heard(p[3]), mode + "groups: every member gets the text, nobody else");
            Check(!rig.Ask(p[3], PhoneOp.AddMember, p[3].record.number, id: chat).ok, mode + "groups: an outsider cannot add people");
            Check(rig.Ask(p[2], PhoneOp.AddMember, p[3].record.number, id: chat).ok && rig.Last<PhoneChatsView>(p[3]).items.Length == 1, mode + "groups: any member can add somebody by number");
            Check(!rig.Ask(p[2], PhoneOp.AddMember, p[3].record.number, id: chat).ok, mode + "groups: nobody is added twice");
            rig.Ask(p[3], PhoneOp.OpenChat, id: chat);
            Check(rig.Last<PhoneMessagesView>(p[3]).items.Length == 0, mode + "groups: a new member does not see older texts");
            rig.Ask(p[1], PhoneOp.SendText, text: "After", id: chat);
            rig.Restart(p);
            p[3] = rig.Login(ids[3], "G3_" + unique);
            rig.Ask(p[3], PhoneOp.OpenChat, id: chat);
            PhoneMessagesView seen = rig.Last<PhoneMessagesView>(p[3]);
            Check(seen.items.Length == 1 && seen.items[0].text == "After", mode + "groups: after a restart the new member still only sees newer texts");
            Check(rig.Ask(p[3], PhoneOp.LeaveGroup, id: chat).ok && rig.Last<PhoneChatsView>(p[3]).items.Length == 0 && !rig.Ask(p[3], PhoneOp.SendText, text: "x", id: chat).ok,
                mode + "groups: leaving ends it");
            rig.Restart(p[3]);
            p[0] = rig.Login(ids[0], "G0_" + unique);
            Check(p[0].data.conversations.Count == 1 && p[0].data.conversations[0].members.Count == 3, mode + "groups: the members are stored");
            rig.service.Forget(p[0].clientId);
        }

        private static void Blocking(PhoneRig rig, string unique, string mode)
        {
            long a = rig.Account("Ba_" + unique);
            long b = rig.Account("Bb_" + unique);
            PhoneEntry alice = rig.Login(a, "Ba_" + unique);
            PhoneEntry bob = rig.Login(b, "Bb_" + unique);
            string numberA = alice.record.number;
            string numberB = bob.record.number;
            long group = rig.Ask(bob, PhoneOp.CreateGroup, text: "Both", numbers: new[] { numberA }).id;
            Check(rig.Ask(alice, PhoneOp.Block, numberB).ok && rig.service.IsBlocked(a, numberB), mode + "block: the number is blocked");
            PhoneResultView text = rig.Ask(bob, PhoneOp.SendText, numberA, "hi");
            Check(!text.ok && !rig.Heard(alice), mode + "block: no text comes through");
            rig.now = rig.now.AddSeconds(5);
            PhoneResultView call = rig.Ask(bob, PhoneOp.Call, numberA);
            Check(!call.ok && call.text == text.text && !rig.Heard(alice) && alice.data.calls.Count == 0, mode + "block: no call comes through, and the caller cannot tell why");
            Check(!rig.Ask(alice, PhoneOp.SendText, numberB, "hi").ok, mode + "block: you cannot text a number you blocked");
            rig.Ask(bob, PhoneOp.SendText, text: "in the group", id: group);
            Check(rig.Last<PhoneMessagesView>(alice) == null && rig.Last<PhoneChatsView>(alice).items[0].unread == 0, mode + "block: hidden in a group too");
            Check(!rig.Ask(bob, PhoneOp.CreateGroup, text: "Again", numbers: new[] { numberA }).ok, mode + "block: you cannot be pulled into a group by a blocked number");
            rig.Restart(alice, bob);
            bob = rig.Login(b, "Bb_" + unique);
            Check(!rig.Ask(bob, PhoneOp.SendText, numberA, "hi").ok, mode + "block: still there after a restart, also while the blocker is offline");
            alice = rig.Login(a, "Ba_" + unique);
            rig.Ask(alice, PhoneOp.Unblock, numberB);
            Check(rig.Ask(bob, PhoneOp.SendText, numberA, "hi").ok && rig.Last<PhoneMessagesView>(alice) != null, mode + "block: gone after unblocking");
            rig.service.Forget(alice.clientId);
            rig.service.Forget(bob.clientId);
        }

        private static void Reports(PhoneRig rig, string unique, string mode)
        {
            long bad = rig.Account("Rx_" + unique);
            PhoneEntry rude = rig.Login(bad, "Rx_" + unique);
            PhoneEntry[] p = new PhoneEntry[4];
            long[] chats = new long[4];
            rig.service.ClearReports(0);
            for (int i = 0; i < 4; i++)
            {
                long id = rig.Account("R" + i + "_" + unique);
                p[i] = rig.Login(id, "R" + i + "_" + unique);
                rig.now = rig.now.AddSeconds(30);
                for (int m = 0; m < (i == 0 ? 9 : 1); m++)
                {
                    chats[i] = rig.Ask(rude, PhoneOp.SendText, p[i].record.number, "rude " + m).id;
                }
            }
            rig.now = rig.now.AddSeconds(30);
            PhoneMessage last = rude.data.conversations.Find(c => c.id == chats[0]).messages[8];
            rig.Ask(rude, PhoneOp.DeleteMessage, id: chats[0], id2: last.id);
            Check(rig.Ask(p[0], PhoneOp.Report, id: chats[0]).ok && rig.service.ListReports().Contains("Rx_" + unique), mode + "reports: a chat is reported");
            long first = long.Parse(rig.service.ListReports().Split('\n')[1].Trim().Split(' ')[0]);
            string shown = rig.service.ShowReport(first);
            Check(shown.Contains("rude 0") && shown.Contains("[deleted] rude 8") && shown.Split('\n').Length == 10, mode + "reports: the last messages are kept, deleted ones too");
            rig.Ask(p[0], PhoneOp.Report, id: chats[0]);
            rig.Ask(p[0], PhoneOp.Report, id: chats[0]);
            Check(rude.record.textingOffUntil == null, mode + "reports: one player reporting three times counts once");
            rig.Ask(p[1], PhoneOp.Report, id: chats[1]);
            Check(rig.Ask(rude, PhoneOp.SendText, p[0].record.number, "still here").ok, mode + "reports: two reporters are not enough");
            rig.now = rig.now.AddHours(24.1);
            rig.Ask(p[2], PhoneOp.Report, id: chats[2]);
            Check(rude.record.textingOffUntil == null, mode + "reports: reports older than 24 hours do not count");
            rig.Ask(p[0], PhoneOp.Report, id: chats[0]);
            rig.Ask(p[3], PhoneOp.Report, id: chats[3]);
            PhoneResultView refused = rig.Ask(rude, PhoneOp.SendText, p[0].record.number, "x");
            Check(!refused.ok && refused.text.Contains("30"), mode + "reports: three different players in 24 hours switch texting off for 30 minutes");
            rig.now = rig.now.AddMinutes(29);
            Check(!rig.Ask(rude, PhoneOp.SendText, p[0].record.number, "x").ok, mode + "reports: still off after 29 minutes");
            rig.Restart(rude, p[0], p[1], p[2], p[3]);
            rude = rig.Login(bad, "Rx_" + unique);
            Check(!rig.Ask(rude, PhoneOp.SendText, p[0].record.number, "x").ok, mode + "reports: a restart does not lift it");
            rig.now = rig.now.AddMinutes(2);
            Check(rig.Ask(rude, PhoneOp.SendText, p[0].record.number, "x").ok, mode + "reports: texting works again after 30 minutes");
            p[1] = rig.Login(p[1].key, "R1_" + unique);
            rig.Ask(p[1], PhoneOp.Report, id: chats[1]);
            Check(rig.Ask(rude, PhoneOp.SendText, p[0].record.number, "x").ok, mode + "reports: used reports do not count for a second pause");
            Check(rig.service.ClearReports(first) == 1 && rig.service.ShowReport(first).StartsWith("There is no"), mode + "reports: a moderator clears one");
            rig.service.ClearReports(0);
            rig.Store();
            Check(rig.reopen().LoadPhoneDirectory().reports.Count == 0, mode + "reports: cleared reports stay cleared");
            rig.service.Forget(rude.clientId);
            rig.service.Forget(p[1].clientId);
        }

        private static void Calls(PhoneRig rig, string unique, string mode)
        {
            long a = rig.Account("Ca_" + unique);
            long b = rig.Account("Cb_" + unique);
            PhoneEntry alice = rig.Login(a, "Ca_" + unique);
            PhoneEntry bob = rig.Login(b, "Cb_" + unique, false);
            PhoneEntry carol = rig.Login(rig.Account("Cc_" + unique), "Cc_" + unique);
            Check(Phase(rig, alice, PhoneOp.Call, bob.record.number, alice) == CallPhase.Outgoing && rig.Last<PhoneCallStateView>(bob).phase == (int)CallPhase.Incoming
                && rig.Last<PhoneCallStateView>(bob).number == alice.record.number, mode + "calls: it rings at the other side, also before the phone was opened");
            Check(!rig.Ask(carol, PhoneOp.Call, bob.record.number).ok && carol.data.calls[0].outcome == CallOutcome.Busy, mode + "calls: busy for somebody else");
            Check(!rig.Ask(alice, PhoneOp.Answer).ok, mode + "calls: the caller cannot answer their own call");
            Check(Phase(rig, bob, PhoneOp.Answer, "", alice) == CallPhase.Connected && rig.Last<PhoneCallStateView>(bob).phase == (int)CallPhase.Connected, mode + "calls: accepted, both are connected");
            rig.now = rig.now.AddSeconds(95);
            Check(Phase(rig, alice, PhoneOp.HangUp, "", bob) == CallPhase.Ended && alice.call == null && bob.call == null, mode + "calls: hanging up ends it for both");
            Check(alice.data.calls[0].outcome == CallOutcome.Answered && alice.data.calls[0].seconds == 95 && bob.data.calls[0] == alice.data.calls[0], mode + "calls: logged with its length");
            rig.Ask(alice, PhoneOp.Call, bob.record.number);
            Check(Phase(rig, bob, PhoneOp.HangUp, "", alice) == CallPhase.Ended && alice.data.calls[0].outcome == CallOutcome.Declined, mode + "calls: declined");
            rig.now = rig.now.AddSeconds(5);
            rig.Ask(alice, PhoneOp.Call, bob.record.number);
            rig.now = rig.now.AddSeconds(24);
            rig.service.Tick();
            Check(alice.call != null, mode + "calls: still ringing after 24 s");
            rig.now = rig.now.AddSeconds(2);
            rig.service.Tick();
            Check(alice.call == null && bob.data.calls[0].outcome == CallOutcome.Missed, mode + "calls: nobody answers, it stops after 25 s as a missed call");
            rig.now = rig.now.AddSeconds(5);
            rig.Ask(alice, PhoneOp.Call, bob.record.number);
            rig.Ask(bob, PhoneOp.Answer);
            rig.service.Forget(bob.clientId);
            Check(alice.call == null && rig.Last<PhoneCallStateView>(alice).phase == (int)CallPhase.Ended, mode + "calls: the other player leaving ends it");
            rig.now = rig.now.AddSeconds(5);
            Check(!rig.Ask(alice, PhoneOp.Call, bob.record.number).ok && alice.data.calls[0].outcome == CallOutcome.Offline, mode + "calls: an offline phone cannot be called");
            rig.Restart(alice, carol);
            bob = rig.Login(b, "Cb_" + unique);
            rig.Ask(bob, PhoneOp.Open);
            PhoneCallView[] recents = rig.Last<PhoneCallsView>(bob).items;
            Check(recents.Length == 6 && recents[0].incoming && recents[0].outcome == (int)CallOutcome.Missed && recents[4].seconds == 95, mode + "calls: the recents are stored, an offline call is a missed call");
            rig.service.Forget(bob.clientId);
        }

        private static CallPhase Phase(PhoneRig rig, PhoneEntry by, PhoneOp op, string number, PhoneEntry at)
        {
            rig.Ask(by, op, number);
            PhoneCallStateView view = rig.Last<PhoneCallStateView>(at);
            return view != null ? (CallPhase)view.phase : CallPhase.None;
        }

        private static void SimpleApps(PhoneRig rig, string unique, string mode)
        {
            long a = rig.Account("Sa_" + unique);
            PhoneEntry alice = rig.Login(a, "Sa_" + unique);
            PhoneEntry near = rig.Login(rig.Account("Sb_" + unique), "Sb_" + unique);
            PhoneEntry far = rig.Login(rig.Account("Sc_" + unique), "Sc_" + unique);
            rig.where[alice.clientId] = Vector3.zero;
            rig.where[near.clientId] = new Vector3(2f, 0f, 0f);
            rig.where[far.clientId] = new Vector3(3f, 0f, 0f);
            Check(rig.Ask(alice, PhoneOp.ShareNumber).ok && rig.Last<PhoneCardView>(near)?.number == alice.record.number && rig.Last<PhoneCardView>(far) == null,
                mode + "contacts: your number goes to the closest player only");
            rig.now = rig.now.AddSeconds(5);
            rig.where[near.clientId] = new Vector3(5f, 0f, 0f);
            rig.where[far.clientId] = new Vector3(0f, 0f, 50f);
            Check(!rig.Ask(alice, PhoneOp.ShareNumber).ok, mode + "contacts: nobody close enough");
            PhoneResultView added = rig.Ask(alice, PhoneOp.AddContact, near.record.number, "Near");
            rig.Ask(alice, PhoneOp.AddContact, near.record.number, "Nearby");
            Check(added.ok && alice.data.contacts.Count == 1 && !rig.Ask(alice, PhoneOp.AddContact, "123", "x").ok && !rig.Ask(alice, PhoneOp.AddContact, near.record.number, " ").ok,
                mode + "contacts: added once, renamed, and nonsense refused");

            PhoneConfig config = PlayerConfigStore.Current.phone;
            config.max_notes = 3;
            long note = rig.Ask(alice, PhoneOp.SaveNote, text: "one\ntwo").id;
            rig.Ask(alice, PhoneOp.SaveNote, text: "b");
            rig.Ask(alice, PhoneOp.SaveNote, text: new string('n', 5000));
            Check(!rig.Ask(alice, PhoneOp.SaveNote, text: "too many").ok && alice.data.notes.Count == 3 && alice.data.notes[2].text.Length == 1000, mode + "notes: the number and length limits hold");
            Check(rig.Ask(alice, PhoneOp.SaveNote, text: "changed", id: note).ok && !rig.Ask(near, PhoneOp.SaveNote, text: "steal", id: note).ok && !rig.Ask(near, PhoneOp.DeleteNote, id: note).ok,
                mode + "notes: your own can be changed at the limit, somebody else's never");
            Check(rig.Ask(alice, PhoneOp.DeleteNote, id: alice.data.notes[1].id).ok && alice.data.notes.Count == 2, mode + "notes: deleted");
            config.max_notes = 50;

            Check(rig.Ask(alice, PhoneOp.RemoveApp, text: PhoneApps.Radio).ok && Array.IndexOf(rig.Last<PhoneAppsView>(alice).installed, PhoneApps.Radio) < 0, mode + "apps: an app is removed");
            Check(!rig.Ask(alice, PhoneOp.RemoveApp, text: PhoneApps.Store).ok && !rig.Ask(alice, PhoneOp.InstallApp, text: "car_zeppa").ok && !rig.Ask(alice, PhoneOp.InstallApp, text: "x").ok,
                mode + "apps: the store stays, brand apps and unknown apps cannot be installed");
            rig.Ask(alice, PhoneOp.SetSilent, on: true);
            rig.Restart(alice, near, far);
            alice = rig.Login(a, "Sa_" + unique);
            Check(alice.record.silent && alice.data.contacts[0].name == "Nearby" && alice.data.notes[0].text == "changed" && alice.data.notes.Count == 2
                && !PhoneApps.IsInstalled(PhoneApps.Find(PhoneApps.Radio), alice.data.apps), mode + "phone: contacts, notes, apps and silent mode are stored");
            Check(rig.Ask(alice, PhoneOp.InstallApp, text: PhoneApps.Radio).ok && PhoneApps.IsInstalled(PhoneApps.Find(PhoneApps.Radio), alice.data.apps), mode + "apps: installed again");

            rig.service.SetLocked(alice.record, true);
            Check(!rig.Ask(alice, PhoneOp.SaveNote, text: "x").ok && rig.service.Info(alice.record).Contains("LOCKED"), mode + "admin: a locked phone does nothing");
            rig.Restart(alice);
            Check(rig.service.FindOwner("sa_" + unique).locked, mode + "admin: the lock is stored and found by name while offline");
            rig.service.Reset(rig.service.FindOwner("Sa_" + unique));
            alice = rig.Login(a, "Sa_" + unique);
            Check(!alice.record.locked && !alice.record.silent && alice.data.apps.Count == 0 && alice.data.notes.Count == 2, mode + "admin: reset unlocks and keeps the notes");
            rig.service.Forget(alice.clientId);
        }

        private static void Pins(PhoneRig rig, string unique, string mode)
        {
            long a = rig.Account("Na_" + unique);
            PhoneEntry alice = rig.Login(a, "Na_" + unique);
            Check(!rig.Ask(alice, PhoneOp.SetPin, text: "12a4").ok && rig.Ask(alice, PhoneOp.SetPin, text: "1234").ok && alice.record.HasPin
                && alice.record.pinSalt.Length == PasswordHasher.SaltLength && alice.record.pinIterations == PasswordHasher.Iterations, mode + "PIN: 4 digits, stored as a salted hash like a password");
            Check(rig.Ask(alice, PhoneOp.SaveNote, text: "x").ok, mode + "PIN: not asked again in the same session");
            rig.Restart(alice);
            rig.sent.Clear();
            alice = rig.Login(a, "Na_" + unique);
            Check(rig.Last<PhoneMeView>(alice).needPin && rig.Last<PhoneNotesView>(alice) == null && !rig.Ask(alice, PhoneOp.SaveNote, text: "y").ok,
                mode + "PIN: after logging in nothing private is sent before the PIN");
            for (int i = 0; i < 5; i++)
            {
                rig.Ask(alice, PhoneOp.EnterPin, text: "0000");
            }
            Check(!rig.Ask(alice, PhoneOp.EnterPin, text: "1234").ok, mode + "PIN: five wrong tries make you wait, even with the right one");
            rig.now = rig.now.AddSeconds(61);
            Check(rig.Ask(alice, PhoneOp.EnterPin, text: "1234").ok && rig.Last<PhoneNotesView>(alice) != null, mode + "PIN: the right one opens the phone");
            Check(!rig.Ask(alice, PhoneOp.SetPin, text: "5555", text2: "9999").ok && !rig.Ask(alice, PhoneOp.ClearPin, text2: "9999").ok
                && rig.Ask(alice, PhoneOp.ClearPin, text2: "1234").ok && !alice.record.HasPin, mode + "PIN: changing or clearing needs the old one");
            rig.service.Forget(alice.clientId);
        }

        private static void Bank(PhoneRig rig, string unique, string mode)
        {
            long a = rig.Account("Ma_" + unique);
            string account = WalletAccounts.ForAccount(a);
            PhoneEntry alice = rig.Login(a, "Ma_" + unique);
            rig.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Bank, account, MoneyKind.Bank, 100000, "starting money");
            rig.wallet.TryTransfer(WalletAccounts.External, MoneyKind.Cash, account, MoneyKind.Cash, 500, "cash does not count");
            for (int i = 0; i < 104; i++)
            {
                rig.wallet.TryTransfer(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 100 + i, "fuel " + i);
            }
            Check(!rig.wallet.TryTransfer(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 99999999, "too much"), mode + "bank: too much is refused");
            rig.Ask(alice, PhoneOp.Bank);
            PhoneBankView live = rig.Last<PhoneBankView>(alice);
            Check(live.balance == rig.wallet.GetBank(account) && live.rows.Length == 100 && live.rows[0].text == "fuel 103" && live.rows[0].cents == -203,
                mode + "bank: the balance and the last 100 changes, newest first, without refused ones");
            rig.Restart(alice);
            alice = rig.Login(a, "Ma_" + unique);
            rig.Ask(alice, PhoneOp.Bank);
            PhoneBankView stored = rig.Last<PhoneBankView>(alice);
            Check(stored.balance == live.balance && stored.rows.Length == 100 && stored.rows[0].text == "fuel 103" && stored.rows[99].text == live.rows[99].text,
                mode + "bank: the same rows come from the store");
            rig.service.Forget(alice.clientId);

            // A bundled purchase writes its row in the same unit.
            MoneyMove move = null;
            rig.wallet.TryTransferBundled(account, MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 250, "repair kit", m => move = m);
            rig.queue.Add(new ItemJob { item = new SavedItem { accountId = a, item = "kit_" + unique, count = 1 }, money = new MoneyJob
            {
                from = move.from, fromKind = move.fromKind, to = move.to, toKind = move.toKind, amountCents = move.amountCents, reason = move.reason
            } });
            rig.Store();
            Check(rig.reopen().LoadPhone(a).bank[0].description == "repair kit" && rig.reopen().LoadPhone(a).bank[0].amountCents == -250, mode + "bank: a payment stored with a purchase gets its row too");
        }

        /// <summary>Development host mode: no store, test wallet.</summary>
        private static void HostMode()
        {
            TestWalletService wallet = new TestWalletService();
            wallet.Open("player:0", 100, 1000);
            PhoneService service = new PhoneService(null, null, 1) { HashInline = true };
            service.Listen(wallet);
            PhoneEntry host = service.Admit(0, -1, "Player 0", "player:0", null);
            service.Admit(1, -2, "Player 1", "player:1", null);
            wallet.TryTransfer("player:0", MoneyKind.Bank, WalletAccounts.External, MoneyKind.Bank, 300, "fuel");
            service.Request(0, PhoneOp.Open, new PhoneRequest());
            service.Request(0, PhoneOp.SendText, new PhoneRequest { number = service.Find(1).record.number, text = "hi" });
            Check(service.Find(1).data.conversations.Count == 1 && host.data.bank.Count == 1 && host.data.bank[0].amountCents == -300, "host mode: texts and bank history work without a store");
            Check(!service.Request(0, (PhoneOp)200, new PhoneRequest()) && !service.Request(0, PhoneOp.Open, null) && service.Request(77, PhoneOp.Open, new PhoneRequest()),
                "requests: unknown kinds and broken data are noticed; a client that just left is ignored");
            service.Listen(null);
        }
    }
}
