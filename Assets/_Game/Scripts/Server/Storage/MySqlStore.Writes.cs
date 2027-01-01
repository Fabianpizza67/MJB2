using System;
using System.Collections.Generic;
using CityGame.Economy;
using MySqlConnector;

namespace CityGame.Server
{
    public sealed partial class MySqlStore
    {
        public void Apply(string batchId, IReadOnlyList<WriteJob> jobs)
        {
            Run(connection =>
            {
                using (MySqlTransaction transaction = connection.BeginTransaction())
                {
                    using (MySqlCommand marker = Command(connection, transaction, "SELECT batch FROM write_marker WHERE id = 1 FOR UPDATE"))
                    {
                        if (marker.ExecuteScalar() as string == batchId)
                        {
                            // The connection broke after the commit last time: these changes are already in.
                            return 0;
                        }
                    }
                    for (int i = 0; i < jobs.Count; i++)
                    {
                        ApplyJob(connection, transaction, jobs[i]);
                    }
                    Execute(connection, transaction, "INSERT INTO write_marker (id, batch) VALUES (1, @0) ON DUPLICATE KEY UPDATE batch = @0", batchId);
                    transaction.Commit();
                    return 0;
                }
            });
        }

        private static void ApplyJob(MySqlConnection connection, MySqlTransaction transaction, WriteJob job)
        {
            switch (job)
            {
                case MoneyJob money:
                    Move(connection, transaction, money.from, money.fromKind, -money.amountCents);
                    Move(connection, transaction, money.to, money.toKind, money.amountCents);
                    Execute(connection, transaction,
                        "INSERT INTO money_log (at, from_account, from_kind, to_account, to_kind, amount_cents, reason) VALUES (@0, @1, @2, @3, @4, @5, @6)",
                        money.at, money.from, LogLines.KindName(money.fromKind), money.to, LogLines.KindName(money.toKind), money.amountCents, Cut(money.reason, 100));
                    WriteBankHistory(connection, transaction, money);
                    break;
                case PositionJob position:
                    Execute(connection, transaction,
                        "UPDATE characters SET pos_x = @1, pos_y = @2, pos_z = @3, rotation = @4, last_saved_at = @5 WHERE account_id = @0",
                        position.accountId, position.position.x, position.position.y, position.position.z, position.position.yaw, position.at);
                    if (position.health >= 0f)
                    {
                        Execute(connection, transaction, "UPDATE characters SET health = @1 WHERE account_id = @0", position.accountId, position.health);
                    }
                    break;
                case ShopCreateJob create:
                    Execute(connection, transaction, "INSERT IGNORE INTO shops (shop_id, last_changed) VALUES (@0, @1)", create.shopId, create.at);
                    break;
                case ShopOwnerJob owner:
                    Execute(connection, transaction, "UPDATE shops SET owner_account_id = @1, last_changed = @2 WHERE shop_id = @0",
                        owner.shopId, owner.ownerAccountId == 0 ? null : (object)owner.ownerAccountId, owner.at);
                    break;
                case ShopBoxJob box:
                    Execute(connection, transaction, "UPDATE shops SET box_item = @1, box_count = @2, box_unit_cost_cents = @3, last_changed = @4 WHERE shop_id = @0",
                        box.shopId, box.item ?? string.Empty, box.count, box.unitCost, box.at);
                    break;
                case ShopSlotJob slot:
                    Execute(connection, transaction,
                        "INSERT INTO shop_slots (shop_id, slot, item, stock, price_cents, unit_cost_cents, last_changed) VALUES (@0, @1, @2, @3, @4, @5, @6) "
                        + "ON DUPLICATE KEY UPDATE item = @2, stock = @3, price_cents = @4, unit_cost_cents = @5, last_changed = @6",
                        slot.shopId, slot.slot, slot.state.item ?? string.Empty, slot.state.stock, slot.state.price, slot.state.unitCost, slot.at);
                    break;
                case WorldJob world:
                    Execute(connection, transaction,
                        "INSERT INTO world_state (id, time_of_day, clock_offset_hours, day_count, raining, wetness, last_saved_at, storm, clock_frozen) "
                        + "VALUES (1, @0, @1, @2, @3, @4, @5, @6, @7) ON DUPLICATE KEY UPDATE time_of_day = @0, clock_offset_hours = @1, day_count = @2, "
                        + "raining = @3, wetness = @4, last_saved_at = @5, storm = @6, clock_frozen = @7",
                        world.world.timeOfDay, world.world.clockOffsetHours, world.world.dayCount, world.world.raining, world.world.wetness, world.world.savedAtUtc,
                        world.world.storm, world.world.clockFrozen);
                    break;
                case TownJob town:
                    Execute(connection, transaction,
                        "INSERT INTO town_settings (id, people_percent, traffic_percent, police_percent, paused, last_changed) VALUES (1, @0, @1, @2, @3, @4) "
                        + "ON DUPLICATE KEY UPDATE people_percent = @0, traffic_percent = @1, police_percent = @2, paused = @3, last_changed = @4",
                        town.town.people, town.town.traffic, town.town.police, town.town.paused, town.at);
                    break;
                case LoginLogJob login:
                    Execute(connection, transaction, "INSERT INTO login_log (at, account_name, ip, result) VALUES (@0, @1, @2, @3)",
                        login.at, Cut(login.name, 32), Cut(login.ip, 45), Cut(login.result, 40));
                    break;
                case AdminLogJob admin:
                    Execute(connection, transaction, "INSERT INTO admin_log (at, admin_name, action) VALUES (@0, @1, @2)",
                        admin.at, Cut(admin.admin, 32), Cut(admin.action, 300));
                    break;
                case CharacterJob character:
                    ApplyCharacter(connection, transaction, character);
                    break;
                case HomeJob home:
                    ApplyHome(connection, transaction, home);
                    break;
                case PictureDataJob picture:
                    ApplyPicture(connection, transaction, picture);
                    break;
                case LifeJob life:
                    ApplyLife(connection, transaction, life);
                    break;
                case PhoneJob phone:
                    ApplyPhone(connection, transaction, phone);
                    break;
                case VoiceMuteJob mute:
                    if (mute.delete)
                    {
                        Execute(connection, transaction, "DELETE FROM voice_mutes WHERE account_id = @0 AND muted_account_id = @1", mute.accountId, mute.mutedAccountId);
                    }
                    else
                    {
                        Execute(connection, transaction,
                            "INSERT INTO voice_mutes (account_id, muted_account_id, muted_name, created_at) VALUES (@0, @1, @2, @3) "
                            + "ON DUPLICATE KEY UPDATE muted_name = @2",
                            mute.accountId, mute.mutedAccountId, Cut(mute.name, 64), mute.at);
                    }
                    break;
                case VoiceServerMuteJob serverMute:
                    Execute(connection, transaction, "UPDATE accounts SET voice_muted_until = @1 WHERE id = @0", serverMute.accountId, serverMute.until);
                    break;
                default:
                    if (!ApplyVehicleJob(connection, transaction, job))
                    {
                        throw new InvalidOperationException("Unknown change " + job.GetType().Name + ".");
                    }
                    break;
            }
        }

        /// <summary>Adds (or with a negative amount takes) money. The balance is checked again in the same statement.</summary>
        private static void Move(MySqlConnection connection, MySqlTransaction transaction, string account, MoneyKind kind, long amount)
        {
            if (account == WalletAccounts.External)
            {
                return;
            }
            int rows;
            if (WalletAccounts.TryGetAccountId(account, out long accountId))
            {
                rows = kind == MoneyKind.Cash
                    ? Execute(connection, transaction, "UPDATE wallets SET cash_cents = cash_cents + @1 WHERE account_id = @0 AND cash_cents + @1 >= 0", accountId, amount)
                    : Execute(connection, transaction, "UPDATE wallets SET bank_cents = bank_cents + @1 WHERE account_id = @0 AND bank_cents + @1 >= 0", accountId, amount);
            }
            else if (WalletAccounts.TryGetShopId(account, out string shopId))
            {
                rows = Execute(connection, transaction, "UPDATE shops SET funds_cents = funds_cents + @1 WHERE shop_id = @0 AND funds_cents + @1 >= 0", shopId, amount);
            }
            else
            {
                throw new InvalidOperationException("Money can only move between registered accounts, shops and the outside world.");
            }
            if (rows != 1)
            {
                throw new InvalidOperationException("A stored balance does not allow a money move of " + Math.Abs(amount) + " cents (" + account + ").");
            }
        }

        private static string Cut(string text, int length)
        {
            text = text ?? string.Empty;
            return text.Length > length ? text.Substring(0, length) : text;
        }
    }
}
