using System;
using CityGame.Voice;
using System.Collections.Generic;
using CityGame.Economy;
using CityGame.Net;

namespace CityGame.Server
{
    public sealed partial class MemoryStore
    {
        public void Apply(string batchId, IReadOnlyList<WriteJob> jobs)
        {
            Ping();
            lock (gate)
            {
                if (batchId == lastBatch)
                {
                    return;
                }
                // Like a transaction: on any failure everything done so far in this batch is undone. Money moves and
                // character changes are reversed exactly; the other kinds only overwrite, so they may simply repeat.
                List<Action> undo = new List<Action>();
                try
                {
                    for (int i = 0; i < jobs.Count; i++)
                    {
                        if (jobs[i] is CharacterJob character)
                        {
                            undo.Add(ApplyCharacter(character));
                            continue;
                        }
                        if (jobs[i] is HomeJob home)
                        {
                            undo.Add(ApplyHome(home));
                            continue;
                        }
                        if (jobs[i] is LifeJob daily)
                        {
                            undo.Add(ApplyLife(daily));
                            continue;
                        }
                        Action vehicleUndo = ApplyVehicleJob(jobs[i]);
                        if (vehicleUndo != null)
                        {
                            undo.Add(vehicleUndo);
                            continue;
                        }
                        ApplyJob(jobs[i]);
                        if (jobs[i] is MoneyJob money)
                        {
                            undo.Add(() => UndoMoney(money));
                        }
                    }
                }
                catch (Exception)
                {
                    for (int i = undo.Count - 1; i >= 0; i--)
                    {
                        undo[i]();
                    }
                    throw;
                }
                lastBatch = batchId;
            }
        }

        private void ApplyJob(WriteJob job)
        {
            switch (job)
            {
                case MoneyJob money:
                    if (Balance(money.from, money.fromKind) < money.amountCents)
                    {
                        throw new InvalidOperationException("Not enough money stored for this move.");
                    }
                    Change(money.from, money.fromKind, -money.amountCents);
                    Change(money.to, money.toKind, money.amountCents);
                    Log(LogKind.Money, money.at, LogLines.Money(money.at, money.from, LogLines.KindName(money.fromKind),
                        money.to, LogLines.KindName(money.toKind), money.amountCents, money.reason));
                    moneyMoves.Add(money);
                    WriteBankHistory(money);
                    break;
                case PositionJob position:
                    byId[position.accountId].player.position = position.position;
                    byId[position.accountId].player.lastSavedAt = position.at;
                    if (position.health >= 0f)
                    {
                        byId[position.accountId].player.health = position.health;
                    }
                    break;
                case ShopCreateJob create:
                    Shop(create.shopId);
                    break;
                case ShopOwnerJob owner:
                    Shop(owner.shopId).ownerAccountId = owner.ownerAccountId;
                    Shop(owner.shopId).ownerName = owner.ownerName ?? string.Empty;
                    break;
                case ShopBoxJob box:
                    Shop(box.shopId).boxItem = box.item ?? string.Empty;
                    Shop(box.shopId).boxCount = box.count;
                    Shop(box.shopId).boxUnitCost = box.unitCost;
                    break;
                case ShopSlotJob slot:
                    SavedShop target = Shop(slot.shopId);
                    if (target.slots.Length <= slot.slot)
                    {
                        Array.Resize(ref target.slots, slot.slot + 1);
                    }
                    target.slots[slot.slot] = slot.state;
                    break;
                case WorldJob state:
                    world = state.world;
                    world.exists = true;
                    break;
                case TownJob settings:
                    town = settings.town;
                    break;
                case LoginLogJob login:
                    Log(LogKind.Login, login.at, LogLines.Login(login.at, login.name, login.ip, login.result));
                    break;
                case AdminLogJob admin:
                    Log(LogKind.Admin, admin.at, LogLines.Admin(admin.at, admin.admin, admin.action));
                    KeepWarning(admin);
                    break;
                case PictureDataJob picture:
                    KeepPicture(picture);
                    break;
                case CharacterJob character:
                    ApplyCharacter(character);
                    break;
                case PhoneJob phone:
                    ApplyPhone(phone.change);
                    break;
                case VoiceMuteJob mute:
                    List<VoiceMuteRow> rows = byId[mute.accountId].voiceMutes;
                    rows.RemoveAll(r => r.mutedAccountId == mute.mutedAccountId);
                    if (!mute.delete)
                    {
                        rows.Add(new VoiceMuteRow { mutedAccountId = mute.mutedAccountId, name = mute.name ?? string.Empty });
                    }
                    break;
                case VoiceServerMuteJob serverMute:
                    byId[serverMute.accountId].voiceMutedUntil = serverMute.until;
                    break;
            }
        }

        private void UndoMoney(MoneyJob money)
        {
            UndoBankHistory(money);
            Change(money.to, money.toKind, -money.amountCents);
            Change(money.from, money.fromKind, money.amountCents);
            List<Row> rows = logs[(int)LogKind.Money];
            rows.RemoveAt(rows.Count - 1);
            moneyMoves.Remove(money);
        }

        private SavedShop Shop(string shopId)
        {
            if (!shops.TryGetValue(shopId, out SavedShop shop))
            {
                shop = new SavedShop { shopId = shopId };
                shops.Add(shopId, shop);
            }
            return shop;
        }

        private long Balance(string account, MoneyKind kind)
        {
            if (WalletAccounts.TryGetAccountId(account, out long id))
            {
                return kind == MoneyKind.Cash ? byId[id].player.cashCents : byId[id].player.bankCents;
            }
            return WalletAccounts.TryGetShopId(account, out string shopId) ? Shop(shopId).fundsCents : long.MaxValue;
        }

        private void Change(string account, MoneyKind kind, long amount)
        {
            if (WalletAccounts.TryGetAccountId(account, out long id))
            {
                StoredPlayer player = byId[id].player;
                if (kind == MoneyKind.Cash)
                {
                    player.cashCents += amount;
                }
                else
                {
                    player.bankCents += amount;
                }
            }
            else if (WalletAccounts.TryGetShopId(account, out string shopId))
            {
                Shop(shopId).fundsCents += amount;
            }
        }

        private void Log(LogKind kind, DateTime at, string line)
        {
            logs[(int)kind].Add(new Row { at = at, line = line });
        }
    }
}
