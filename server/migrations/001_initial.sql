-- CityGame database, version 1. Money is always whole euro cents. Times are UTC.

CREATE TABLE IF NOT EXISTS accounts (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    username VARCHAR(16) NOT NULL,
    username_lower VARCHAR(16) NOT NULL,
    email VARCHAR(254) NOT NULL,
    password_hash VARBINARY(64) NULL,
    password_salt VARBINARY(32) NULL,
    iterations INT NOT NULL DEFAULT 0,
    created_at DATETIME NOT NULL,
    last_login_at DATETIME NULL,
    rules_version INT NOT NULL DEFAULT 0,
    rules_accepted_at DATETIME NULL,
    is_admin TINYINT(1) NOT NULL DEFAULT 0,
    banned_until DATETIME NULL,
    ban_reason VARCHAR(200) NULL,
    UNIQUE KEY uq_accounts_username_lower (username_lower)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Empty for now: prepared for linking Discord and Google logins later.
CREATE TABLE IF NOT EXISTS account_identities (
    account_id BIGINT UNSIGNED NOT NULL,
    provider VARCHAR(20) NOT NULL,
    provider_user_id VARCHAR(100) NOT NULL,
    linked_at DATETIME NOT NULL,
    PRIMARY KEY (provider, provider_user_id),
    UNIQUE KEY uq_identities_account_provider (account_id, provider),
    CONSTRAINT fk_identities_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- One character per account for now (drop the unique key to allow more later).
CREATE TABLE IF NOT EXISTS characters (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    display_name VARCHAR(32) NOT NULL,
    pos_x FLOAT NOT NULL DEFAULT 0,
    pos_y FLOAT NOT NULL DEFAULT 0,
    pos_z FLOAT NOT NULL DEFAULT 0,
    rotation FLOAT NOT NULL DEFAULT 0,
    last_saved_at DATETIME NULL,
    UNIQUE KEY uq_characters_account (account_id),
    CONSTRAINT fk_characters_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS wallets (
    account_id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    cash_cents BIGINT NOT NULL DEFAULT 0,
    bank_cents BIGINT NOT NULL DEFAULT 0,
    CONSTRAINT fk_wallets_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE,
    CONSTRAINT ck_wallets_not_negative CHECK (cash_cents >= 0 AND bank_cents >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS shops (
    shop_id VARCHAR(40) NOT NULL PRIMARY KEY,
    owner_account_id BIGINT UNSIGNED NULL,
    funds_cents BIGINT NOT NULL DEFAULT 0,
    box_item VARCHAR(40) NOT NULL DEFAULT '',
    box_count INT NOT NULL DEFAULT 0,
    box_unit_cost_cents INT NOT NULL DEFAULT 0,
    last_changed DATETIME NOT NULL,
    CONSTRAINT fk_shops_owner FOREIGN KEY (owner_account_id) REFERENCES accounts (id) ON DELETE SET NULL,
    CONSTRAINT ck_shops_not_negative CHECK (funds_cents >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS shop_slots (
    shop_id VARCHAR(40) NOT NULL,
    slot INT NOT NULL,
    item VARCHAR(40) NOT NULL DEFAULT '',
    stock INT NOT NULL DEFAULT 0,
    price_cents INT NOT NULL DEFAULT 0,
    unit_cost_cents INT NOT NULL DEFAULT 0,
    last_changed DATETIME NOT NULL,
    PRIMARY KEY (shop_id, slot),
    CONSTRAINT fk_slots_shop FOREIGN KEY (shop_id) REFERENCES shops (shop_id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS world_state (
    id TINYINT NOT NULL PRIMARY KEY,
    time_of_day FLOAT NOT NULL,
    clock_offset_hours FLOAT NOT NULL,
    day_count INT NOT NULL,
    raining TINYINT(1) NOT NULL,
    wetness FLOAT NOT NULL,
    last_saved_at DATETIME NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS bans (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    account_id BIGINT UNSIGNED NULL,
    ip VARCHAR(45) NULL,
    reason VARCHAR(200) NOT NULL,
    created_by VARCHAR(32) NOT NULL,
    created_at DATETIME NOT NULL,
    expires_at DATETIME NULL,
    lifted_at DATETIME NULL,
    KEY ix_bans_ip (ip),
    CONSTRAINT fk_bans_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS money_log (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    at DATETIME NOT NULL,
    from_account VARCHAR(48) NOT NULL,
    from_kind VARCHAR(4) NOT NULL,
    to_account VARCHAR(48) NOT NULL,
    to_kind VARCHAR(4) NOT NULL,
    amount_cents BIGINT NOT NULL,
    reason VARCHAR(100) NOT NULL,
    KEY ix_money_log_at (at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS login_log (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    at DATETIME NOT NULL,
    account_name VARCHAR(32) NOT NULL,
    ip VARCHAR(45) NOT NULL,
    result VARCHAR(40) NOT NULL,
    KEY ix_login_log_at (at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS admin_log (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    at DATETIME NOT NULL,
    admin_name VARCHAR(32) NOT NULL,
    action VARCHAR(300) NOT NULL,
    KEY ix_admin_log_at (at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- One row with the id of the last group of changes that was stored. If the connection breaks exactly while
-- saving, the server can see whether the group made it and never moves the same money twice.
CREATE TABLE IF NOT EXISTS write_marker (
    id TINYINT NOT NULL PRIMARY KEY,
    batch CHAR(32) NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT IGNORE INTO write_marker (id, batch) VALUES (1, '');
