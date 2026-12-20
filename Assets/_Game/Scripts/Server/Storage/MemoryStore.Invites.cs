using System;
using System.Collections.Generic;

namespace CityGame.Server
{
    /// <summary>Invite codes of the -nodb store, with the same rules as the database.</summary>
    public sealed partial class MemoryStore
    {
        private readonly List<InviteRecord> invites = new List<InviteRecord>();

        public RegisterResult RegisterAccount(NewAccount account, string code, out long accountId, out string invitedBy)
        {
            Ping();
            accountId = 0;
            invitedBy = string.Empty;
            lock (gate)
            {
                InviteRecord invite = invites.Find(i => i.code == code && i.IsActive(clock()));
                if (invite == null)
                {
                    return RegisterResult.BadInvite;
                }
                if (!CreateAccount(account, out accountId))
                {
                    return RegisterResult.NameTaken;
                }
                invite.uses++;
                byId[accountId].usedCode = true;
                byId[accountId].invitedBy = invite.createdById;
                invitedBy = NameOf(invite.createdById);
                return RegisterResult.Ok;
            }
        }

        public bool IsInviteUsable(string code)
        {
            Ping();
            lock (gate)
            {
                return invites.Exists(i => i.code == code && i.IsActive(clock()));
            }
        }

        public bool CreateInvite(InviteRecord invite, int maxActive)
        {
            Ping();
            lock (gate)
            {
                if (maxActive >= 0 && invites.FindAll(i => i.createdById == invite.createdById && i.IsActive(clock())).Count >= maxActive)
                {
                    return false;
                }
                InviteRecord stored = Copy(invite);
                stored.id = invites.Count + 1;
                invites.Add(stored);
                return true;
            }
        }

        public List<InviteRecord> LoadInvites(long? onlyBy, bool onlyActive, int count)
        {
            Ping();
            lock (gate)
            {
                List<InviteRecord> found = new List<InviteRecord>();
                for (int i = invites.Count - 1; i >= 0 && found.Count < count; i--)
                {
                    if ((!onlyBy.HasValue || invites[i].createdById == onlyBy.Value) && (!onlyActive || invites[i].IsActive(clock())))
                    {
                        found.Add(Copy(invites[i]));
                    }
                }
                return found;
            }
        }

        public bool CancelInvite(string code, long? onlyBy)
        {
            Ping();
            lock (gate)
            {
                InviteRecord invite = invites.Find(i => i.code == code && !i.cancelled && (!onlyBy.HasValue || i.createdById == onlyBy.Value));
                if (invite == null)
                {
                    return false;
                }
                invite.cancelled = true;
                return true;
            }
        }

        public void SetInviter(long accountId, bool isInviter)
        {
            Ping();
            lock (gate)
            {
                byId[accountId].record.isInviter = isInviter;
            }
        }

        public List<string> LoadInviters()
        {
            Ping();
            lock (gate)
            {
                List<string> names = new List<string>();
                foreach (Account account in byId.Values)
                {
                    if (account.record.isInviter)
                    {
                        names.Add(account.record.username);
                    }
                }
                names.Sort(StringComparer.OrdinalIgnoreCase);
                return names;
            }
        }

        public InviteHistory LoadInviteHistory(long accountId)
        {
            Ping();
            lock (gate)
            {
                Account account = byId[accountId];
                InviteHistory history = new InviteHistory { usedCode = account.usedCode, invitedBy = NameOf(account.invitedBy) };
                foreach (Account other in byId.Values)
                {
                    if (other.invitedBy == accountId)
                    {
                        history.invited.Add(other.record.username);
                    }
                }
                return history;
            }
        }

        private string NameOf(long accountId)
        {
            return byId.TryGetValue(accountId, out Account account) ? account.record.username : string.Empty;
        }

        private InviteRecord Copy(InviteRecord i)
        {
            return new InviteRecord
            {
                id = i.id, code = i.code, createdById = i.createdById, createdByName = NameOf(i.createdById), createdAt = i.createdAt, expiresAt = i.expiresAt,
                maxUses = i.maxUses, uses = i.uses, cancelled = i.cancelled, note = i.note
            };
        }
    }
}
