-- CityGame database, version 23: contracts between players with drawn signatures, and a number that stays with things ("mark": which contract a paper
-- is; later also when food goes off). Adds columns and tables. No existing row changes or goes away, and an older server keeps working on a database
-- that has this. Every statement can run again.
--
-- Going back: start the old server. It does not know the item "contract": a paper copy in a pocket is not shown there and its place can be used for
-- something else, so that copy can be gone afterwards. The contracts themselves stay. If the new parts must really go, by hand and after a backup:
--   DROP TABLE contract_signers, contracts, signatures;
--   ALTER TABLE item_slots DROP COLUMN mark;
--   ALTER TABLE dropped_items DROP COLUMN mark;

ALTER TABLE item_slots ADD COLUMN IF NOT EXISTS mark INT NOT NULL DEFAULT 0;
ALTER TABLE dropped_items ADD COLUMN IF NOT EXISTS mark INT NOT NULL DEFAULT 0;

-- state: 0 a draft of its author, 1 waits for signatures, 2 signed by everybody (nothing of it changes any more). version goes up every time it is put
-- before somebody, so nobody signs another text than the one they read. No foreign keys to accounts: a contract stays when somebody is gone.
CREATE TABLE IF NOT EXISTS contracts (
    id BIGINT NOT NULL,
    kind VARCHAR(16) NOT NULL,
    title VARCHAR(80) NOT NULL,
    body TEXT NOT NULL,
    author_id BIGINT NOT NULL,
    state INT NOT NULL DEFAULT 0,
    version INT NOT NULL DEFAULT 1,
    made_at DATETIME NOT NULL,
    changed_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_contracts_author (author_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- name: how it was signed, also when somebody has another name later. strokes: the drawn lines (Strokes.cs). copied: got the first paper copy already.
CREATE TABLE IF NOT EXISTS contract_signers (
    contract_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    place INT NOT NULL,
    company_id BIGINT NOT NULL DEFAULT 0,
    name VARCHAR(160) NOT NULL DEFAULT '',
    strokes VARCHAR(1200) NOT NULL DEFAULT '',
    signed_at DATETIME NULL,
    copied TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (contract_id, account_id),
    KEY ix_contract_signers_account (account_id),
    CONSTRAINT fk_contract_signers_contract FOREIGN KEY (contract_id) REFERENCES contracts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The signature that somebody drew last. It is also on their ID card.
CREATE TABLE IF NOT EXISTS signatures (
    account_id BIGINT NOT NULL,
    strokes VARCHAR(1200) NOT NULL,
    drawn_at DATETIME NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
