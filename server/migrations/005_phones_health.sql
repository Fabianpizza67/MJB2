-- CityGame database, version 5: phones, bank history and health. Only adds tables and one column with a default that
-- matches today's behaviour (full health); nothing existing changes. Every statement can run again.

-- health: 0 to the maximum in player.config.json (100). Existing characters start healthy.
ALTER TABLE characters
    ADD COLUMN IF NOT EXISTS health FLOAT NOT NULL DEFAULT 100;

-- One phone per account, made at the next login. The number never changes. pin_* work like a password hash (NULL = no PIN).
CREATE TABLE IF NOT EXISTS phones (
    account_id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    number CHAR(11) NOT NULL,
    locked TINYINT(1) NOT NULL DEFAULT 0,
    silent TINYINT(1) NOT NULL DEFAULT 0,
    pin_hash VARBINARY(64) NULL,
    pin_salt VARBINARY(32) NULL,
    pin_iterations INT NOT NULL DEFAULT 0,
    texting_off_until DATETIME NULL,
    created_at DATETIME NOT NULL,
    UNIQUE KEY uq_phones_number (number),
    CONSTRAINT fk_phones_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS phone_contacts (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    number CHAR(11) NOT NULL,
    name VARCHAR(60) NOT NULL,
    KEY ix_phone_contacts_account (account_id),
    CONSTRAINT fk_phone_contacts_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Chats: between two people (is_group 0) or a group.
CREATE TABLE IF NOT EXISTS phone_conversations (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    is_group TINYINT(1) NOT NULL,
    title VARCHAR(60) NOT NULL DEFAULT '',
    created_at DATETIME NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Messages up to last_delivered / last_read were delivered to / read by this member; those up to joined_after
-- were sent before the member was added and are not shown.
CREATE TABLE IF NOT EXISTS phone_members (
    conversation_id BIGINT UNSIGNED NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    last_delivered BIGINT UNSIGNED NOT NULL DEFAULT 0,
    last_read BIGINT UNSIGNED NOT NULL DEFAULT 0,
    joined_after BIGINT UNSIGNED NOT NULL DEFAULT 0,
    PRIMARY KEY (conversation_id, account_id),
    KEY ix_phone_members_account (account_id),
    CONSTRAINT fk_phone_members_conversation FOREIGN KEY (conversation_id) REFERENCES phone_conversations (id) ON DELETE CASCADE,
    CONSTRAINT fk_phone_members_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- deleted 1: players only see "deleted message". The row is never removed and its text is kept for moderators.
CREATE TABLE IF NOT EXISTS phone_messages (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    conversation_id BIGINT UNSIGNED NOT NULL,
    sender_account_id BIGINT UNSIGNED NOT NULL,
    sent_at DATETIME NOT NULL,
    body VARCHAR(1000) NOT NULL,
    deleted TINYINT(1) NOT NULL DEFAULT 0,
    KEY ix_phone_messages_conversation (conversation_id, id),
    CONSTRAINT fk_phone_messages_conversation FOREIGN KEY (conversation_id) REFERENCES phone_conversations (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS phone_blocks (
    account_id BIGINT UNSIGNED NOT NULL,
    number CHAR(11) NOT NULL,
    PRIMARY KEY (account_id, number),
    CONSTRAINT fk_phone_blocks_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- outcome: 0 answered, 1 missed, 2 declined, 3 busy, 4 offline, 5 unreachable (blocked or locked; never shown to the person called).
CREATE TABLE IF NOT EXISTS phone_calls (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    caller_account_id BIGINT UNSIGNED NOT NULL,
    callee_account_id BIGINT UNSIGNED NOT NULL,
    started_at DATETIME NOT NULL,
    outcome TINYINT UNSIGNED NOT NULL,
    seconds INT NOT NULL DEFAULT 0,
    KEY ix_phone_calls_caller (caller_account_id, id),
    KEY ix_phone_calls_callee (callee_account_id, id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Only apps the owner installed or removed; the others follow the game's list.
CREATE TABLE IF NOT EXISTS phone_apps (
    account_id BIGINT UNSIGNED NOT NULL,
    app VARCHAR(40) NOT NULL,
    installed TINYINT(1) NOT NULL,
    PRIMARY KEY (account_id, app),
    CONSTRAINT fk_phone_apps_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS phone_notes (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    body VARCHAR(4000) NOT NULL,
    changed_at DATETIME NOT NULL,
    KEY ix_phone_notes_account (account_id),
    CONSTRAINT fk_phone_notes_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- used 1: already led to a texting pause. cleared 1: a moderator has dealt with it.
CREATE TABLE IF NOT EXISTS phone_reports (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    reporter_account_id BIGINT UNSIGNED NOT NULL,
    reported_account_id BIGINT UNSIGNED NOT NULL,
    conversation_id BIGINT UNSIGNED NOT NULL,
    reported_at DATETIME NOT NULL,
    context MEDIUMTEXT NOT NULL,
    used TINYINT(1) NOT NULL DEFAULT 0,
    cleared TINYINT(1) NOT NULL DEFAULT 0,
    KEY ix_phone_reports_open (cleared, id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Every change of a player's bank balance, written in the same transaction as the money move itself.
CREATE TABLE IF NOT EXISTS bank_transactions (
    id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY,
    account_id BIGINT UNSIGNED NOT NULL,
    at DATETIME NOT NULL,
    description VARCHAR(100) NOT NULL,
    amount_cents BIGINT NOT NULL,
    KEY ix_bank_transactions_account (account_id, id),
    CONSTRAINT fk_bank_transactions_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
