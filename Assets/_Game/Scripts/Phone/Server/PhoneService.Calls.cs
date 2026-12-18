using System;
using System.Collections.Generic;

namespace CityGame.Phones
{
    /// <summary>A call that rings or is connected right now.</summary>
    public sealed class CallSession
    {
        public PhoneEntry caller;
        public PhoneEntry callee;
        public DateTime startedAt;
        public DateTime answeredAt;
        public bool connected;
    }

    /// <summary>Calls between online players: ringing, connected (no voice yet), declined, missed, busy and offline.</summary>
    public sealed partial class PhoneService
    {
        private const double CallPauseSeconds = 1.5d;

        private readonly List<CallSession> calls = new List<CallSession>();

        private PhoneResultView StartCall(PhoneEntry entry, PhoneRequest request)
        {
            if (entry.call != null)
            {
                return No("You are already in a call.");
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
            CallSession call = new CallSession { caller = entry, callee = callee, startedAt = now };
            calls.Add(call);
            entry.call = call;
            callee.call = call;
            SendCall(entry, CallPhase.Outgoing, record.number, string.Empty);
            SendCall(callee, CallPhase.Incoming, entry.record.number, string.Empty);
            return null;
        }

        private PhoneResultView AnswerCall(PhoneEntry entry)
        {
            CallSession call = entry.call;
            if (call == null || call.callee != entry || call.connected)
            {
                return No("Nobody is calling.");
            }
            call.connected = true;
            call.answeredAt = UtcNow();
            SendCall(call.caller, CallPhase.Connected, entry.record.number, string.Empty);
            SendCall(entry, CallPhase.Connected, call.caller.record.number, string.Empty);
            return null;
        }

        private PhoneResultView HangUp(PhoneEntry entry)
        {
            if (entry.call != null)
            {
                EndCall(entry.call, entry, null);
            }
            return null;
        }

        private void TickCalls(DateTime now)
        {
            for (int i = calls.Count - 1; i >= 0; i--)
            {
                if (!calls[i].connected && (now - calls[i].startedAt).TotalSeconds >= Config.call_ring_seconds)
                {
                    EndCall(calls[i], null, "No answer.");
                }
            }
        }

        /// <summary>Ends a call. <paramref name="by"/> is who ended it (null = nobody answered in time).</summary>
        private void EndCall(CallSession call, PhoneEntry by, string text)
        {
            calls.Remove(call);
            call.caller.call = null;
            call.callee.call = null;
            DateTime now = UtcNow();
            CallOutcome outcome = call.connected ? CallOutcome.Answered : by == call.callee && text == null ? CallOutcome.Declined : CallOutcome.Missed;
            int seconds = call.connected ? (int)(now - call.answeredAt).TotalSeconds : 0;
            string forCaller = text ?? (outcome == CallOutcome.Declined ? "The call was declined." : "The call has ended.");
            string forCallee = outcome == CallOutcome.Missed ? "Missed call." : text ?? "The call has ended.";
            LogCall(call.caller, call.callee.record, call.startedAt, outcome, seconds);
            SendCall(call.caller, CallPhase.Ended, call.callee.record.number, forCaller);
            SendCall(call.callee, CallPhase.Ended, call.caller.record.number, forCallee);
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
