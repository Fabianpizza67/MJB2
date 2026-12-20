using System;
using System.Collections.Generic;
using CityGame.Characters;
using MySqlConnector;

namespace CityGame.Server
{
    /// <summary>Characters, the name history (police record), ID cards and the one-time starting money.</summary>
    public sealed partial class MySqlStore
    {
        private const string CharacterColumns =
            "c.first_name, c.last_name, c.citizen_number, c.gender, c.body_type, c.skin_tone, c.face_shape, c.hair_style, c.hair_color, "
            + "c.eye_color, c.facial_hair, c.height, c.body_width, c.outfit, c.accessories, c.finished, c.must_rename, c.arrival_done, c.created_at";

        private static CharacterRecord ReadCharacter(MySqlDataReader reader)
        {
            CharacterLooks looks = new CharacterLooks
            {
                gender = reader.GetByte("gender"), bodyType = reader.GetByte("body_type"), skinTone = reader.GetByte("skin_tone"),
                faceShape = reader.GetByte("face_shape"), hairStyle = reader.GetByte("hair_style"), hairColor = reader.GetByte("hair_color"),
                eyeColor = reader.GetByte("eye_color"), facialHair = reader.GetByte("facial_hair"), height = reader.GetByte("height"), width = reader.GetByte("body_width")
            };
            looks.ReadSlots(reader["outfit"] as string, reader["accessories"] as string);
            return new CharacterRecord
            {
                firstName = reader["first_name"] as string ?? string.Empty,
                lastName = reader["last_name"] as string ?? string.Empty,
                citizenNumber = reader["citizen_number"] as string ?? string.Empty,
                looks = looks,
                finished = reader.GetBoolean("finished"),
                mustRename = reader.GetBoolean("must_rename"),
                arrivalDone = reader.GetBoolean("arrival_done"),
                createdAtUtc = ReadTime(reader, "created_at")
            };
        }

        private static IdCardRecord ReadNewestCard(MySqlConnection connection, long accountId)
        {
            using (MySqlCommand command = Command(connection, null,
                "SELECT version, citizen_number, first_name, last_name, gender, pose, issued_at, status FROM id_cards "
                + "WHERE account_id = @0 ORDER BY version DESC LIMIT 1", accountId))
            using (MySqlDataReader reader = command.ExecuteReader())
            {
                if (!reader.Read())
                {
                    return null;
                }
                return new IdCardRecord
                {
                    version = reader.GetInt32("version"), citizenNumber = reader.GetString("citizen_number"), firstName = reader.GetString("first_name"),
                    lastName = reader.GetString("last_name"), gender = reader.GetByte("gender"), pose = reader.GetByte("pose"),
                    issuedAtUtc = reader.GetDateTime("issued_at"), status = (IdCardStatus)reader.GetByte("status")
                };
            }
        }

        public HashSet<string> LoadCitizenNumbers()
        {
            return Run(connection =>
            {
                HashSet<string> numbers = new HashSet<string>(StringComparer.Ordinal);
                using (MySqlCommand command = Command(connection, null,
                    "SELECT citizen_number FROM characters WHERE citizen_number IS NOT NULL UNION SELECT citizen_number FROM character_name_history"))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        numbers.Add(reader.GetString(0));
                    }
                }
                return numbers;
            });
        }

        public CharacterInfo LoadCharacterInfo(string username)
        {
            return Run(connection =>
            {
                CharacterInfo info;
                using (MySqlCommand command = Command(connection, null,
                    "SELECT a.id, a.username, w.cash_cents, w.bank_cents, " + CharacterColumns + ", (g.account_id IS NOT NULL) AS start_given "
                    + "FROM accounts a JOIN characters c ON c.account_id = a.id JOIN wallets w ON w.account_id = a.id "
                    + "LEFT JOIN starting_grants g ON g.account_id = a.id WHERE a.username_lower = @0", username.ToLowerInvariant()))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    if (!reader.Read())
                    {
                        return null;
                    }
                    info = new CharacterInfo
                    {
                        accountId = Convert.ToInt64(reader["id"]), username = reader.GetString("username"),
                        cashCents = reader.GetInt64("cash_cents"), bankCents = reader.GetInt64("bank_cents"), character = ReadCharacter(reader)
                    };
                    info.character.startingMoneyGiven = Convert.ToInt32(reader["start_given"]) != 0;
                }
                info.character.card = ReadNewestCard(connection, info.accountId);
                using (MySqlCommand command = Command(connection, null,
                    "SELECT citizen_number, first_name, last_name, changed_at, reason, changed_by FROM character_name_history "
                    + "WHERE account_id = @0 ORDER BY id", info.accountId))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        info.history.Add(new NameHistoryEntry
                        {
                            citizenNumber = reader.GetString("citizen_number"), firstName = reader.GetString("first_name"), lastName = reader.GetString("last_name"),
                            atUtc = reader.GetDateTime("changed_at"), reason = reader.GetString("reason"), changedBy = reader.GetString("changed_by")
                        });
                    }
                }
                return info;
            });
        }

        public List<CharacterInfo> FindCharacters(string name)
        {
            return Run(connection =>
            {
                List<CharacterInfo> found = new List<CharacterInfo>();
                using (MySqlCommand command = Command(connection, null,
                    "SELECT a.id, a.username, w.cash_cents, w.bank_cents, " + CharacterColumns + " "
                    + "FROM accounts a JOIN characters c ON c.account_id = a.id JOIN wallets w ON w.account_id = a.id "
                    + "WHERE a.username_lower = @0 OR (c.finished = 1 AND CONCAT(c.first_name, ' ', c.last_name) = @1) ORDER BY a.id", name.ToLowerInvariant(), name))
                using (MySqlDataReader reader = command.ExecuteReader())
                {
                    while (reader.Read())
                    {
                        CharacterInfo info = new CharacterInfo
                        {
                            accountId = Convert.ToInt64(reader["id"]), username = reader.GetString("username"),
                            cashCents = reader.GetInt64("cash_cents"), bankCents = reader.GetInt64("bank_cents"), character = ReadCharacter(reader)
                        };
                        // The database also finds names with other accents.
                        if (CharacterInfo.IsCalled(info.username, info.character, name))
                        {
                            found.Add(info);
                        }
                    }
                }
                return found;
            });
        }

        /// <summary>One CharacterJob: every part in the surrounding transaction, so all of it is stored or none of it.</summary>
        private static void ApplyCharacter(MySqlConnection connection, MySqlTransaction transaction, CharacterJob job)
        {
            if (job.startingGrant)
            {
                // The primary key refuses a second row: the whole job (and its money) fails then.
                Execute(connection, transaction, "INSERT INTO starting_grants (account_id, amount_cents, granted_at) VALUES (@0, @1, @2)",
                    job.accountId, job.money != null ? job.money.amountCents : 0L, job.at);
            }
            if (job.delete)
            {
                Execute(connection, transaction,
                    "UPDATE characters SET finished = 0, must_rename = 0, arrival_done = 0, first_name = NULL, last_name = NULL, citizen_number = NULL, "
                    + "created_at = NULL, updated_at = @1 WHERE account_id = @0", job.accountId, job.at);
                Execute(connection, transaction, "UPDATE id_cards SET status = @1 WHERE account_id = @0 AND status = @2",
                    job.accountId, (byte)IdCardStatus.Replaced, (byte)IdCardStatus.Valid);
            }
            if (job.state != null)
            {
                CharacterRecord c = job.state;
                CharacterLooks l = c.looks;
                int rows = Execute(connection, transaction,
                    "UPDATE characters SET first_name = @1, last_name = @2, citizen_number = @3, gender = @4, body_type = @5, skin_tone = @6, face_shape = @7, "
                    + "hair_style = @8, hair_color = @9, eye_color = @10, facial_hair = @11, height = @12, outfit = @13, accessories = @14, finished = @15, "
                    + "must_rename = @16, arrival_done = @17, body_width = @19, created_at = COALESCE(created_at, @18), updated_at = @18 WHERE account_id = @0",
                    job.accountId, Empty(c.firstName), Empty(c.lastName), Empty(c.citizenNumber), l.gender, l.bodyType, l.skinTone, l.faceShape,
                    l.hairStyle, l.hairColor, l.eyeColor, l.facialHair, l.height, l.OutfitJson(), l.AccessoriesJson(), c.finished, c.mustRename,
                    c.arrivalDone, job.at, l.width);
                if (rows != 1)
                {
                    throw new InvalidOperationException("Account " + job.accountId + " has no character row.");
                }
            }
            if (job.history != null)
            {
                NameHistoryEntry h = job.history;
                Execute(connection, transaction,
                    "INSERT INTO character_name_history (account_id, citizen_number, first_name, last_name, changed_at, reason, changed_by) "
                    + "VALUES (@0, @1, @2, @3, @4, @5, @6)",
                    job.accountId, h.citizenNumber, h.firstName, h.lastName, job.at, Cut(h.reason, 40), Cut(h.changedBy, 32));
            }
            if (job.newCard != null)
            {
                IdCardRecord card = job.newCard;
                Execute(connection, transaction, "UPDATE id_cards SET status = @1 WHERE account_id = @0 AND status = @2",
                    job.accountId, (byte)IdCardStatus.Replaced, (byte)IdCardStatus.Valid);
                Execute(connection, transaction,
                    "INSERT INTO id_cards (account_id, version, citizen_number, first_name, last_name, gender, pose, issued_at, status) "
                    + "VALUES (@0, @1, @2, @3, @4, @5, @6, @7, @8)",
                    job.accountId, card.version, card.citizenNumber, card.firstName, card.lastName, card.gender, card.pose, card.issuedAtUtc,
                    (byte)IdCardStatus.Valid);
            }
            else if (job.invalidateCard)
            {
                Execute(connection, transaction, "UPDATE id_cards SET status = @1 WHERE account_id = @0 AND status = @2",
                    job.accountId, (byte)IdCardStatus.Replaced, (byte)IdCardStatus.Valid);
            }
            else if (job.cardLost)
            {
                Execute(connection, transaction, "UPDATE id_cards SET status = @1 WHERE account_id = @0 AND status = @2",
                    job.accountId, (byte)IdCardStatus.Lost, (byte)IdCardStatus.Valid);
            }
            if (job.money != null)
            {
                ApplyJob(connection, transaction, job.money);
            }
        }

        private static object Empty(string text)
        {
            return string.IsNullOrEmpty(text) ? null : (object)text;
        }
    }
}
