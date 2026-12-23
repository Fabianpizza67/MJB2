using System;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Net;

namespace CityGame.Server
{
    /// <summary>The same as MySqlStore.AdminApp.cs, for the -nodb store.</summary>
    public sealed partial class MemoryStore
    {
        private readonly List<AdminDevice> adminDevices = new List<AdminDevice>();
        private readonly List<CouncilPlan> councilPlans = new List<CouncilPlan>();
        private readonly List<MoneyJob> moneyMoves = new List<MoneyJob>();
        private readonly List<WarningRow> warnings = new List<WarningRow>();
        private long lastAdminRow;

        public AdminDevice LoadAdminDevice()
        {
            Ping();
            lock (gate)
            {
                AdminDevice found = adminDevices.Find(d => !d.revokedAt.HasValue);
                return found != null ? CopyOf(found) : null;
            }
        }

        public List<AdminDevice> LoadAdminDevices(int count)
        {
            Ping();
            lock (gate)
            {
                List<AdminDevice> copy = new List<AdminDevice>();
                for (int i = adminDevices.Count - 1; i >= 0 && copy.Count < count; i--)
                {
                    copy.Add(CopyOf(adminDevices[i]));
                }
                return copy;
            }
        }

        public bool AddAdminDevice(AdminDevice device)
        {
            Ping();
            lock (gate)
            {
                if (adminDevices.Exists(d => !d.revokedAt.HasValue))
                {
                    return false;
                }
                device.id = adminDevices.Count + 1;
                device.lastSeenAt = device.pairedAt;
                adminDevices.Add(CopyOf(device));
                return true;
            }
        }

        public int RevokeAdminDevices()
        {
            Ping();
            lock (gate)
            {
                int revoked = 0;
                for (int i = 0; i < adminDevices.Count; i++)
                {
                    if (!adminDevices[i].revokedAt.HasValue)
                    {
                        adminDevices[i].revokedAt = clock();
                        adminDevices[i].pushToken = null;
                        revoked++;
                    }
                }
                return revoked;
            }
        }

        public void SetAdminDevicePush(long deviceId, string pushToken)
        {
            Ping();
            lock (gate)
            {
                AdminDevice device = adminDevices.Find(d => d.id == deviceId && !d.revokedAt.HasValue);
                if (device != null)
                {
                    device.pushToken = pushToken;
                }
            }
        }

        public void TouchAdminDevice(long deviceId)
        {
            Ping();
            lock (gate)
            {
                AdminDevice device = adminDevices.Find(d => d.id == deviceId);
                if (device != null)
                {
                    device.lastSeenAt = clock();
                }
            }
        }

        private static AdminDevice CopyOf(AdminDevice d)
        {
            return new AdminDevice
            {
                id = d.id, accountId = d.accountId, name = d.name, tokenHash = d.tokenHash, pushToken = d.pushToken, pairedAt = d.pairedAt, lastSeenAt = d.lastSeenAt, revokedAt = d.revokedAt
            };
        }

        public long AddCouncilPlan(CouncilPlan plan)
        {
            Ping();
            lock (gate)
            {
                councilPlans.Add(new CouncilPlan
                {
                    id = councilPlans.Count + 1, title = plan.title, description = plan.description, plot = plan.plot, createdAt = clock()
                });
                return councilPlans.Count;
            }
        }

        public List<CouncilPlan> LoadCouncilPlans(int count)
        {
            Ping();
            lock (gate)
            {
                List<CouncilPlan> copy = new List<CouncilPlan>();
                for (int pass = 0; pass < 2; pass++)
                {
                    for (int i = councilPlans.Count - 1; i >= 0 && copy.Count < count; i--)
                    {
                        CouncilPlan p = councilPlans[i];
                        if ((p.status == CouncilPlan.Waiting) == (pass == 0))
                        {
                            copy.Add(new CouncilPlan
                            {
                                id = p.id, title = p.title, description = p.description, plot = p.plot, status = p.status, priceCents = p.priceCents, createdAt = p.createdAt,
                                decidedAt = p.decidedAt, decidedBy = p.decidedBy
                            });
                        }
                    }
                }
                return copy;
            }
        }

        public int CountWaitingPlans()
        {
            Ping();
            lock (gate)
            {
                return councilPlans.FindAll(p => p.status == CouncilPlan.Waiting).Count;
            }
        }

        public bool DecideCouncilPlan(long id, bool approved, long? priceCents, string by)
        {
            Ping();
            lock (gate)
            {
                CouncilPlan plan = councilPlans.Find(p => p.id == id && p.status == CouncilPlan.Waiting);
                if (plan == null)
                {
                    return false;
                }
                plan.status = approved ? CouncilPlan.Approved : CouncilPlan.Rejected;
                plan.priceCents = approved ? priceCents : null;
                plan.decidedAt = clock();
                plan.decidedBy = by;
                return true;
            }
        }

        public EconomyOverview LoadEconomy()
        {
            Ping();
            lock (gate)
            {
                EconomyOverview overview = new EconomyOverview();
                foreach (Account account in byId.Values)
                {
                    overview.cashCents += account.player.cashCents;
                    overview.bankCents += account.player.bankCents;
                }
                foreach (SavedShop shop in shops.Values)
                {
                    AdminMoneyRules.AddShop(overview, shop.shopId, shop.fundsCents);
                }
                DateTime day = clock().AddDays(-1);
                overview.inCents = Groups(moneyMoves.FindAll(m => m.at >= day && m.from == WalletAccounts.External), overview.moneyIn);
                overview.outCents = Groups(moneyMoves.FindAll(m => m.at >= day && m.to == WalletAccounts.External), overview.moneyOut);
                DateTime week = clock().AddDays(-EconomyOverview.MoveDays);
                List<MoneyJob> big = moneyMoves.FindAll(m => m.at >= week && m.from != m.to);
                big.Sort((a, b) => b.amountCents.CompareTo(a.amountCents));
                for (int i = 0; i < big.Count && i < EconomyOverview.MovesShown; i++)
                {
                    overview.biggest.Add(new MoneyMoveRow { at = big[i].at, from = PersonOf(big[i].from), to = PersonOf(big[i].to), cents = big[i].amountCents, reason = big[i].reason });
                }
                return overview;
            }
        }

        private string PersonOf(string wallet)
        {
            return WalletAccounts.TryGetAccountId(wallet, out long id) && byId.TryGetValue(id, out Account account) ? account.record.username : AdminMoneyRules.NameOf(wallet);
        }

        private static long Groups(List<MoneyJob> moves, List<MoneyGroup> groups)
        {
            long total = 0;
            for (int i = 0; i < moves.Count; i++)
            {
                MoneyGroup group = groups.Find(g => g.reason == moves[i].reason);
                if (group == null)
                {
                    group = new MoneyGroup { reason = moves[i].reason };
                    groups.Add(group);
                }
                group.cents += moves[i].amountCents;
                group.count++;
                total += moves[i].amountCents;
            }
            groups.Sort((a, b) => b.cents.CompareTo(a.cents));
            if (groups.Count > EconomyOverview.GroupsShown)
            {
                groups.RemoveRange(EconomyOverview.GroupsShown, groups.Count - EconomyOverview.GroupsShown);
            }
            return total;
        }

        public List<WarningRow> LoadWarnings(int count)
        {
            Ping();
            lock (gate)
            {
                List<WarningRow> copy = new List<WarningRow>();
                for (int i = warnings.Count - 1; i >= 0 && copy.Count < count; i--)
                {
                    copy.Add(warnings[i]);
                }
                return copy;
            }
        }

        private void KeepWarning(AdminLogJob job)
        {
            lastAdminRow++;
            if (job.admin == WarningRow.LogName)
            {
                warnings.Add(new WarningRow { id = lastAdminRow, at = job.at, text = job.action });
            }
        }
    }
}
