-- CityGame database, version 11: starter apartments and their keys. Only adds two tables. No existing row, column or table changes or goes
-- away, so a protocol 14 server keeps working on a database that has this (it simply does not look at the tables). Every statement can run again.
-- Nobody gets an apartment here: the server hands one out the first time an account with a character logs in, one per account.

-- One row per apartment that was ever handed out. door_number is what is on the door (101...). key_serial goes up when the lock is changed; only
-- keys with that number fit. An account has at most one apartment, and a door at most one owner.
CREATE TABLE IF NOT EXISTS apartments (
    id BIGINT UNSIGNED NOT NULL,
    door_number INT NOT NULL,
    owner_account_id BIGINT UNSIGNED NULL,
    key_serial INT NOT NULL DEFAULT 1,
    locked TINYINT(1) NOT NULL DEFAULT 1,
    assigned_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    UNIQUE KEY ux_apartments_door (door_number),
    UNIQUE KEY ux_apartments_owner (owner_account_id),
    CONSTRAINT fk_apartments_owner FOREIGN KEY (owner_account_id) REFERENCES accounts (id) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Every key that somebody has: the first key of the owner and all copies.
CREATE TABLE IF NOT EXISTS apartment_keys (
    id BIGINT UNSIGNED NOT NULL,
    apartment_id BIGINT UNSIGNED NOT NULL,
    holder_account_id BIGINT UNSIGNED NOT NULL,
    key_serial INT NOT NULL,
    made_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_apartment_keys_holder (holder_account_id),
    CONSTRAINT fk_apartment_keys_apartment FOREIGN KEY (apartment_id) REFERENCES apartments (id) ON DELETE CASCADE,
    CONSTRAINT fk_apartment_keys_holder FOREIGN KEY (holder_account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
