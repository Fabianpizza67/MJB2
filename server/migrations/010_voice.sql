-- CityGame database, version 10: voice chat and the handbrake that stays set. Only adds one table and two columns. No existing row, column or table changes or
-- goes away, so a protocol 13 server keeps working on a database that has this. Every statement can run again.

-- The players an account muted for voice. muted_name is the character name known when it was muted, for the list in the settings.
CREATE TABLE IF NOT EXISTS voice_mutes (
    account_id BIGINT UNSIGNED NOT NULL,
    muted_account_id BIGINT UNSIGNED NOT NULL,
    muted_name VARCHAR(64) NOT NULL DEFAULT '',
    created_at DATETIME NOT NULL,
    PRIMARY KEY (account_id, muted_account_id),
    KEY ix_voice_mutes_muted (muted_account_id),
    CONSTRAINT fk_voice_mutes_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE,
    CONSTRAINT fk_voice_mutes_muted FOREIGN KEY (muted_account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- A moderator switched this account's voice off until this time. Empty = not muted.
ALTER TABLE accounts
    ADD COLUMN IF NOT EXISTS voice_muted_until DATETIME NULL;

-- The handbrake of a car is a switch that stays set when the driver gets out (and after a restart). 0 = released.
ALTER TABLE vehicles
    ADD COLUMN IF NOT EXISTS handbrake TINYINT(1) NOT NULL DEFAULT 0;
