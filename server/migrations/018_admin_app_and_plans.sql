-- CityGame database, version 18: the paired device of the private admin API and the plans of the town council. Only adds tables. No existing row,
-- column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server, it does not know these tables. If they must really go, by hand and after a backup:
--   DROP TABLE council_plans, admin_devices;

-- token_hash = SHA-256 of the key that only the device has. push_token = where notifications for it go. revoked_at empty = paired now (at most one row).
CREATE TABLE IF NOT EXISTS admin_devices (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    name VARCHAR(40) NOT NULL,
    token_hash BINARY(32) NOT NULL,
    push_token VARCHAR(512) NULL,
    paired_at DATETIME NOT NULL,
    last_seen_at DATETIME NOT NULL,
    revoked_at DATETIME NULL,
    CONSTRAINT fk_admin_devices_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- status: waiting, approved or rejected. price_cents is filled when a plan is approved.
CREATE TABLE IF NOT EXISTS council_plans (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    title VARCHAR(100) NOT NULL,
    description VARCHAR(1000) NOT NULL,
    plot VARCHAR(60) NOT NULL,
    status VARCHAR(10) NOT NULL DEFAULT 'waiting',
    price_cents BIGINT NULL,
    created_at DATETIME NOT NULL,
    decided_at DATETIME NULL,
    decided_by VARCHAR(32) NULL,
    KEY ix_council_plans_status (status, id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
