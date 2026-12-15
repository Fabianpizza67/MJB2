-- CityGame database, version 2: character creation, name history (police record), ID cards and the one-time
-- starting money. Only adds columns and tables; nothing is removed or changed for existing accounts. Every
-- statement can run again (MariaDB commits CREATE/ALTER by itself).

-- The character row of every account (made at registration) gets the looks and the citizen number. finished = 0
-- for every existing character, so their players go through the character creator at the next login and keep
-- their money, position and shops.
ALTER TABLE characters
    ADD COLUMN IF NOT EXISTS first_name VARCHAR(80) NULL,
    ADD COLUMN IF NOT EXISTS last_name VARCHAR(80) NULL,
    ADD COLUMN IF NOT EXISTS citizen_number CHAR(9) NULL,
    ADD COLUMN IF NOT EXISTS gender TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS body_type TINYINT UNSIGNED NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS skin_tone TINYINT UNSIGNED NOT NULL DEFAULT 2,
    ADD COLUMN IF NOT EXISTS face_shape TINYINT UNSIGNED NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS hair_style TINYINT UNSIGNED NOT NULL DEFAULT 2,
    ADD COLUMN IF NOT EXISTS hair_color TINYINT UNSIGNED NOT NULL DEFAULT 1,
    ADD COLUMN IF NOT EXISTS eye_color TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS facial_hair TINYINT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS height TINYINT UNSIGNED NOT NULL DEFAULT 10,
    ADD COLUMN IF NOT EXISTS outfit JSON NULL,
    ADD COLUMN IF NOT EXISTS accessories JSON NULL,
    ADD COLUMN IF NOT EXISTS finished TINYINT(1) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS must_rename TINYINT(1) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS arrival_done TINYINT(1) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS created_at DATETIME NULL,
    ADD COLUMN IF NOT EXISTS updated_at DATETIME NULL;

ALTER TABLE characters ADD UNIQUE KEY IF NOT EXISTS uq_characters_citizen (citizen_number);

-- Every name a character ever had, kept forever as the police record (no foreign key on purpose: rows stay even if
-- an account would ever be removed). Read by the admin console only; players have no screen for it.
CREATE TABLE IF NOT EXISTS character_name_history (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    citizen_number CHAR(9) NOT NULL,
    first_name VARCHAR(80) NOT NULL,
    last_name VARCHAR(80) NOT NULL,
    changed_at DATETIME NOT NULL,
    reason VARCHAR(40) NOT NULL,
    changed_by VARCHAR(32) NOT NULL,
    KEY ix_name_history_account (account_id),
    KEY ix_name_history_citizen (citizen_number)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Issued ID cards. The details are printed at issue time; a newer card makes the older one invalid.
CREATE TABLE IF NOT EXISTS id_cards (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    version INT NOT NULL,
    citizen_number CHAR(9) NOT NULL,
    first_name VARCHAR(80) NOT NULL,
    last_name VARCHAR(80) NOT NULL,
    gender TINYINT UNSIGNED NOT NULL,
    pose TINYINT UNSIGNED NOT NULL DEFAULT 0,
    issued_at DATETIME NOT NULL,
    status TINYINT UNSIGNED NOT NULL DEFAULT 0,
    UNIQUE KEY uq_id_cards_version (account_id, version),
    KEY ix_id_cards_citizen (citizen_number),
    CONSTRAINT fk_id_cards_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The one-time starting money. The primary key makes paying it twice impossible: the second insert fails and with
-- it the whole money move.
CREATE TABLE IF NOT EXISTS starting_grants (
    account_id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    amount_cents BIGINT NOT NULL,
    granted_at DATETIME NOT NULL,
    CONSTRAINT fk_starting_grants_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Accounts that exist now already got their money at registration: they never get the starting money.
INSERT IGNORE INTO starting_grants (account_id, amount_cents, granted_at) SELECT id, 0, UTC_TIMESTAMP() FROM accounts;
