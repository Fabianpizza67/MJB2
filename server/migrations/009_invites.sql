-- CityGame database, version 9: invite codes for new accounts. Only adds two tables, and two columns to accounts with defaults that
-- mean "nobody invited this account" and "may not invite others". No existing row or column changes, and protocol 11 and 12 servers
-- keep working on a database that has this. Every statement can run again.

-- created_by_account_id: empty = made on the server console. expires_at: empty = never. code: 12 characters without dashes.
CREATE TABLE IF NOT EXISTS invites (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    code VARCHAR(12) CHARACTER SET ascii COLLATE ascii_bin NOT NULL,
    created_by_account_id BIGINT UNSIGNED NULL,
    created_at DATETIME NOT NULL,
    expires_at DATETIME NULL,
    max_uses INT NOT NULL DEFAULT 1,
    uses INT NOT NULL DEFAULT 0,
    cancelled TINYINT(1) NOT NULL DEFAULT 0,
    note VARCHAR(100) NOT NULL DEFAULT '',
    UNIQUE KEY uq_invites_code (code),
    KEY ix_invites_creator (created_by_account_id),
    CONSTRAINT fk_invites_creator FOREIGN KEY (created_by_account_id) REFERENCES accounts (id) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Which account was made with which code. An account is made once, so it is in here at most once.
CREATE TABLE IF NOT EXISTS invite_uses (
    account_id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    invite_id BIGINT UNSIGNED NOT NULL,
    used_at DATETIME NOT NULL,
    KEY ix_invite_uses_invite (invite_id),
    CONSTRAINT fk_invite_uses_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE,
    CONSTRAINT fk_invite_uses_invite FOREIGN KEY (invite_id) REFERENCES invites (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

ALTER TABLE accounts
    ADD COLUMN IF NOT EXISTS invited_by_account_id BIGINT UNSIGNED NULL,
    ADD COLUMN IF NOT EXISTS is_inviter TINYINT(1) NOT NULL DEFAULT 0;
