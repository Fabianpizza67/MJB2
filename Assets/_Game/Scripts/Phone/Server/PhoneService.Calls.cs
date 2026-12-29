using System;
using System.Collections.Generic;
using CityGame.Voice;

namespace CityGame.Phones
{
    /// <summary>One person in a call: ringing or connected.</summary>
    public sealed class CallMember
    {
        public PhoneEntry entry;
        public bool connected;
        public DateTime ringingSince;
        public DateTime joinedAt;
        public PhoneEntry invitedBy;
    }

    /// <summary>A call that rings or is connected right now. Two people, or more when somebody was added.</summary>
    public sealed class CallSession
    {
        public int id;
        public PhoneEntry caller;
        public readonly List<CallMember> members = new List<CallMember>();
        public DateTime startedAt;
        public DateTime answeredAt;

        /// <summary>Somebody answered (the call was ever connected).</summary>
        public bool connected;

        /// <summary>The first person that was called (kept for the logs and tests).</summary>
        public PhoneEntry callee => members.Count > 1 ? members[1].entry : null;

        public CallMember MemberOf(PhoneEntry entry)
        {
            for (int i = 0; i < members.Count; i++)
            {
                if (members[i].entry == entry)
                {
                    return members[i];
                }
            }
            return null;
        }

        public int ConnectedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < members.Count; i++)
                {
                    count += members[i].connected ? 1 : 0;
                }
                return count;
            }
        }
    }

    /// <summary>
    /// Calls between online players with real voice (the voice itself goes through <see cref="VoiceService"/>, which only passes packets on to the
    /// people in the same call): ringing, connected, declined, missed, busy and offline. A connected person can add others, up to
    /// <see cref="VoiceService.GroupCallMax"/> people. The speaker button lets people near the phone hear the other side.
    /// </summary>
    public sealed partial class PhoneService
    {
        private const double CallPauseSeconds = 1.5d;

        private readonly List<CallSession> calls = new List<CallSession>();
        private int lastCallId;

        private PhoneResultView StartCall(PhoneEntry entry, PhoneRequest request)
        {
            if (entry.call != null)
            {
                return No("You are already in a call.");
            }
            if (EmergencyNumbers.Is(request.number))
            {
                return CallForHelp(entry);
            }
            string problem = FindOther(entry, request.number, out PhoneRecord record);
            if (problem != null)
            {
                return No(problem);
            }
            DateTime now = UtcNow();
            if (now < entry.nextCall)
            {
                return No("Wait a moment before you call again.");
            }
            entry.nextCall = now.AddSeconds(CallPauseSeconds);
            if (IsBlocked(entry.key, record.number))
            {
                return No("You blocked this number. Unblock it first.");
            }
            if (IsBlocked(record.accountId, entry.record.number) || record.locked)
            {
                LogCall(entry, record, now, CallOutcome.Unreachable, 0);
                return No(Unreachable);
            }
            PhoneEntry callee = Online(record.accountId);
            if (callee == null)
            {
                LogCall(entry, record, now, CallOutcome.Offline, 0);
                return No("This phone is not online right now.");
            }
            if (callee.call != null)
            {
                LogCall(entry, record, now, CallOutcome.Busy, 0);
                return No("The line is busy.");
            }
            Ring(entry, callee, now);
            return null;
        }

        private void Ring(PhoneEntry entry, PhoneEntry callee, DateTime now)
        {
            CallSession call = new CallSession { id = ++lastCallId, caller = entry, startedAt = now };
            call.members.Add(new CallMember { entry = entry, connected = true, joinedAt = now });
            call.members.Add(new CallMember { entry = callee, ringingSince = now, invitedBy = entry });
            calls.Add(call);
            entry.call = call;
            callee.call = call;
            ResetCallOptions(entry);
            ResetCallOptions(callee);
            SendCall(entry, CallPhase.Outgoing, callee.record.number, string.Empty);
            SendCall(callee, CallPhase.Incoming, entry.record.number, string.Empty);
        }

        /// <summary>Who answers 112 for somebody now, or null: then the caller chooses police or ambulance on the page. Set by the daily life service.</summary>
        public static Func<ulong, ulong?> HelpRule { get; set; }

        /// <summary>112 and 911: a real call with the dispatcher when one is at work. Blocked numbers do not count here.</summary>
        private PhoneResultView CallForHelp(PhoneEntry entry)
        {
            DateTime now = UtcNow();
            if (now < entry.nextCall)
            {
                return No("Wait a moment before you call again.");
            }
            entry.nextCall = now.AddSeconds(CallPauseSeconds);
            ulong? dispatcher = HelpRule?.Invoke(entry.clientId);
            PhoneEntry other = dispatcher.HasValue ? Find(dispatcher.Value) : null;
            if (other == null || other == entry)
            {
                return Yes("Police or ambulance?");
            }
            if (other.call != null)
            {
                return Yes("The dispatcher is on another call, but sees where you are.");
            }
            Ring(entry, other, now);
            return null;
        }

        private static void ResetCallOptions(PhoneEntry entry)
        {
            entry.callSpeaker = false;
            entry.callMicOff = false;
        }

        private PhoneResultView AnswerCall(PhoneEntry entry)
        {
            CallSession call = entry.call;
            CallMember me = call?.MemberOf(entry);
            if (me == null || me.connected)
            {
                return No("Nobody is calling.");
            }
            DateTime now = UtcNow();
            me.connected = true;
            me.joinedAt = now;
            if (!call.connected)
            {
                call.connected = true;
                call.answeredAt = now;
            }
            SetVoice(entry);
            SetVoice(call.caller);
            SendCallStates(call);
            return null;
        }

        private PhoneResultView HangUp(PhoneEntry entry)
        {
            if (entry.call != null)
            {
                Leave(entry.call, entry, null);
            }
            return null;
        }

        /// <summary>The mic or the speaker of a call: id 0 is the mic (on = off), 1 is the speaker.</summary>
        private PhoneResultView CallOption(PhoneEntry entry, PhoneRequest request, bool speaker)
        {
            CallMember me = entry.call?.MemberOf(entry);
            if (me == null || !me.connected)
            {
                return No("You are not in a call.");
            }
            if (speaker)
            {
                entry.callSpeaker = request.on;
            }
            else
            {
                entry.callMicOff = request.on;
            }
            SetVoice(entry);
            SendCallState(entry.call, me);
            return null;
        }

        /// <summary>Tells the voice relay who is in which call, so it passes voice on to them and only them.</summary>
        private void SetVoice(PhoneEntry entry)
        {
            CallMember me = entry.call?.MemberOf(entry);
            bool inCall = me != null && me.connected;
            VoiceService.Current.SetCall(entry.clientId, inCall ? entry.call.id : 0, inCall && entry.callSpeaker, inCall && entry.callMicOff);
        }

        private PhoneResultView AddToCall(PhoneEntry entry, PhoneRequest request)
        {
            CallSession call = entry.call;
            CallMember me = call?.MemberOf(entry);
            if (me == null || !me.connected)
            {
                return No("You can only add people while you are in a call.");
            }
            if (call.members.Count >= VoiceService.GroupCallMax)
            {
                return No("This call is full (" + VoiceService.GroupCallMax + " people).");
            }
            string problem = FindOther(entry, request.number, out PhoneRecord record);
            if (problem != null)
            {
                return No(problem);
            }
            DateTime now = UtcNow();
            if (now < entry.nextCall)
            {
                return No("Wait a moment.");
            }
            entry.nextCall = now.AddSeconds(CallPauseSeconds);
            PhoneEntry other = Online(record.accountId);
            if (other != null && call.MemberOf(other) != null)
            {
                return No("This person is already in the call.");
            }
            if (IsBlocked(entry.key, record.number))
            {
                return No("You blocked this number. Unblock it first.");
            }
            for (int i = 0; i < call.members.Count; i++)
            {
                PhoneEntry member = call.members[i].entry;
                if (IsBlocked(record.accountId, member.record.number) || IsBlocked(member.key, record.number))
                {
                    return No(Unreachable);
                }
            }
            if (IsBlocked(record.accountId, entry.record.number) || record.locked)
            {
                return No(Unreachable);
            }
            if (other == null)
            {
                return No("This phone is not online right now.");
            }
            if (other.call != null)
            {
                return No("The line is busy.");
            }
            call.members.Add(new CallMember { entry = other, ringingSince = now, invitedBy = entry });
            other.call = call;
            ResetCallOptions(other);
            SendCall(other, CallPhase.Incoming, entry.record.number, string.Empty);
            SendCallStates(call);
            return null;
        }

        private void TickCalls(DateTime now)
        {
            for (int i = calls.Count - 1; i >= 0; i--)
            {
                CallSession call = calls[i];
                for (int m = call.members.Count - 1; m >= 0; m--)
                {
                    CallMember member = call.members[m];
                    if (member.connected || (now - member.ringingSince).TotalSeconds < Config.call_ring_seconds)
                    {
                        continue;
                    }
                    if (call.ConnectedCount < 2 && !call.connected)
                    {
                        EndCall(call, null, "No answer.");
                        break;
                    }
                    RemoveMember(call, member, CallOutcome.Missed, "Missed call.", "No answer.");
                }
                if (calls.Contains(call) && call.connected && call.ConnectedCount < 2)
                {
                    EndCall(call, null, null);
                }
            }
        }

        /// <summary>One person leaves (hangs up, declines, is blocked). The call goes on while two or more are connected.</summary>
        private void Leave(CallSession call, PhoneEntry who, string text)
        {
            CallMember me = call.MemberOf(who);
            if (me == null)
            {
                return;
            }
            int connectedAfter = call.ConnectedCount - (me.connected ? 1 : 0);
            if (connectedAfter < 2 && (me.connected || !call.connected))
            {
                EndCall(call, who, text);
                return;
            }
            RemoveMember(call, me, me.connected ? CallOutcome.Answered : CallOutcome.Declined,
                text ?? (me.connected ? "The call has ended." : "The call was declined."), me.connected ? null : "declined.");
        }

        /// <summary>Takes one person out of a call that goes on without them.</summary>
        private void RemoveMember(CallSession call, CallMember member, CallOutcome outcome, string forThem, string forInviter)
        {
            call.members.Remove(member);
            PhoneEntry entry = member.entry;
            entry.call = null;
            VoiceService.Current.SetCall(entry.clientId, 0, false, false);
            DateTime now = UtcNow();
            if (member.invitedBy != null)
            {
                int seconds = member.connected ? (int)(now - member.joinedAt).TotalSeconds : 0;
                LogCall(member.invitedBy, entry.record, member.connected ? member.joinedAt : member.ringingSince, member.connected ? CallOutcome.Answered : outcome, seconds);
            }
            SendCall(entry, CallPhase.Ended, member.invitedBy != null ? member.invitedBy.record.number : string.Empty, forThem);
            if (forInviter != null && member.invitedBy != null && member.invitedBy.call == call)
            {
                Tell(member.invitedBy, PhoneOp.AddToCall, false, entry.record.number + ": " + forInviter);
            }
            SendCallStates(call);
        }

        /// <summary>Ends a call for everybody. <paramref name="by"/> is who ended it (null = nobody answered in time).</summary>
        private void EndCall(CallSession call, PhoneEntry by, string text)
        {
            calls.Remove(call);
            DateTime now = UtcNow();
            CallMember first = call.members.Count > 1 ? call.members[1] : null;
            bool declinedByCallee = by != null && first != null && by == first.entry && !first.connected && text == null;
            CallOutcome outcome = call.connected ? CallOutcome.Answered : declinedByCallee ? CallOutcome.Declined : CallOutcome.Missed;
            string callerNumber = call.caller.record.number;
            string firstNumber = first != null ? first.entry.record.number : callerNumber;
            for (int i = 0; i < call.members.Count; i++)
            {
                CallMember member = call.members[i];
                PhoneEntry entry = member.entry;
                entry.call = null;
                VoiceService.Current.SetCall(entry.clientId, 0, false, false);
                string forThem = entry == call.caller
                    ? text ?? (outcome == CallOutcome.Declined ? "The call was declined." : "The call has ended.")
                    : !member.connected && outcome == CallOutcome.Missed ? "Missed call." : text ?? "The call has ended.";
                SendCall(entry, CallPhase.Ended, entry == call.caller ? firstNumber : callerNumber, forThem);
            }
            for (int i = 1; i < call.members.Count; i++)
            {
                CallMember member = call.members[i];
                bool isFirst = member == first;
                CallOutcome row = member.connected ? CallOutcome.Answered : isFirst ? outcome : CallOutcome.Missed;
                int seconds = member.connected ? (int)(now - (isFirst ? call.answeredAt : member.joinedAt)).TotalSeconds : 0;
                DateTime at = isFirst ? call.startedAt : member.connected ? member.joinedAt : member.ringingSince;
                LogCall(isFirst || member.invitedBy == null ? call.caller : member.invitedBy, member.entry.record, at, row, seconds);
            }
        }

        private void LogCall(PhoneEntry caller, PhoneRecord callee, DateTime at, CallOutcome outcome, int seconds)
        {
            PhoneCall row = new PhoneCall { id = NextId(), callerId = caller.key, calleeId = callee.accountId, atUtc = at, outcome = outcome, seconds = seconds };
            Store(new CallSaved { call = row });
            AddCall(caller, row);
            PhoneEntry other = Online(callee.accountId);
            if (other != null && outcome != CallOutcome.Unreachable)
            {
                AddCall(other, row);
            }
        }

        private void AddCall(PhoneEntry entry, PhoneCall row)
        {
            entry.data.calls.Insert(0, row);
            if (entry.data.calls.Count > StoredPhone.KeepCalls)
            {
                entry.data.calls.RemoveAt(entry.data.calls.Count - 1);
            }
            SendCalls(entry);
        }
    }
}
