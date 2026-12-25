-- CityGame database, version 32: homes that players rent and buy, home loans, furniture and what is kept in it. Only new tables; no existing row changes
-- or goes away, and an older server keeps working on a database that has them. Every statement can run again.
--
-- The locks and keys of these homes are in apartments and apartment_keys (011), with a door number of 1000 or more and no owner there: an older server
-- does not know those doors and leaves them alone.
--
-- Going back: start the old server, it does not look at these tables. People keep their homes for when the new one comes back; the rent of the days in
-- between is then asked at once, but nobody loses a home for it (see housing.unpaid_days). If the tables must really go, by hand and after a backup:
--   DROP TABLE IF EXISTS home_log, home_deals, home_things, home_pieces, home_income, home_people, home_loans, home_mates, home_lets, homes;

-- One row for a home that somebody owns, rents or changed. owner_id 0 is the town. sale_cents and rent_cents: what the owner asks, 0 = not offered.
-- floor_kind, wall_kind and paper_kind: 0 = as the house was. access: 0 never, 1 announced, 2 always (what the landlord may do).
CREATE TABLE IF NOT EXISTS homes (
    number INT NOT NULL,
    owner_id BIGINT NOT NULL DEFAULT 0,
    sale_cents BIGINT NOT NULL DEFAULT 0,
    rent_cents BIGINT NOT NULL DEFAULT 0,
    paint_ok TINYINT(1) NOT NULL DEFAULT 0,
    access TINYINT NOT NULL DEFAULT 1,
    agent_id BIGINT NOT NULL DEFAULT 0,
    floor_kind TINYINT UNSIGNED NOT NULL DEFAULT 0,
    wall_kind TINYINT UNSIGNED NOT NULL DEFAULT 0,
    paper_kind TINYINT UNSIGNED NOT NULL DEFAULT 0,
    lock_level TINYINT NOT NULL DEFAULT 1,
    alarm TINYINT(1) NOT NULL DEFAULT 0,
    dirt DOUBLE NOT NULL DEFAULT 0,
    since DATETIME NOT NULL,
    PRIMARY KEY (number),
    KEY ix_homes_owner (owner_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Who rents a home. paid_day: the last day that was asked. owed_cents: asked and not paid yet; late_days: how many midnights that is so.
-- end_day: the last day after the landlord ended it, or empty.
CREATE TABLE IF NOT EXISTS home_lets (
    number INT NOT NULL,
    tenant_id BIGINT NOT NULL,
    rent_cents BIGINT NOT NULL,
    deposit_cents BIGINT NOT NULL,
    paint_ok TINYINT(1) NOT NULL DEFAULT 0,
    access TINYINT NOT NULL DEFAULT 1,
    contract_id BIGINT NOT NULL DEFAULT 0,
    since DATETIME NOT NULL,
    paid_day VARCHAR(10) NOT NULL,
    owed_cents BIGINT NOT NULL DEFAULT 0,
    late_days INT NOT NULL DEFAULT 0,
    end_day VARCHAR(10) NOT NULL DEFAULT '',
    PRIMARY KEY (number),
    KEY ix_home_lets_tenant (tenant_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Roommates.
CREATE TABLE IF NOT EXISTS home_mates (
    number INT NOT NULL,
    account_id BIGINT NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (number, account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Home loans of the bank of the town. left_cents has the interest in it.
CREATE TABLE IF NOT EXISTS home_loans (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    number INT NOT NULL,
    borrowed_cents BIGINT NOT NULL,
    left_cents BIGINT NOT NULL,
    day_cents BIGINT NOT NULL,
    paid_day VARCHAR(10) NOT NULL,
    owed_cents BIGINT NOT NULL DEFAULT 0,
    late_days INT NOT NULL DEFAULT 0,
    since DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_home_loans_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- starter_until: when the starter apartment is taken back. paused: an admin stopped the rent and loans of this person. store_owed: the fee for what is
-- in the storage of the town was not paid yet.
CREATE TABLE IF NOT EXISTS home_people (
    account_id BIGINT NOT NULL,
    score INT NOT NULL,
    starter_until DATETIME NULL,
    paused TINYINT(1) NOT NULL DEFAULT 0,
    store_owed TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What somebody earned on a day, for the most that they can borrow.
CREATE TABLE IF NOT EXISTS home_income (
    account_id BIGINT NOT NULL,
    day VARCHAR(10) NOT NULL,
    cents BIGINT NOT NULL,
    PRIMARY KEY (account_id, day)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Furniture. number 0 is the storage of the town. state: 0 still in its box, 1 stands at x and z (in the space of the building), 2 on its way until due_at.
-- private_id: only this person opens it.
CREATE TABLE IF NOT EXISTS home_pieces (
    id BIGINT NOT NULL,
    number INT NOT NULL,
    owner_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    x DOUBLE NOT NULL DEFAULT 0,
    z DOUBLE NOT NULL DEFAULT 0,
    turn INT NOT NULL DEFAULT 0,
    state TINYINT NOT NULL DEFAULT 0,
    private_id BIGINT NOT NULL DEFAULT 0,
    due_at DATETIME NULL,
    PRIMARY KEY (id),
    KEY ix_home_pieces_number (number),
    KEY ix_home_pieces_owner (owner_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What lies in a closet, a fridge, a safe or on a table. It goes with the piece, wherever that goes.
CREATE TABLE IF NOT EXISTS home_things (
    piece_id BIGINT NOT NULL,
    place INT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    mark INT NOT NULL DEFAULT 0,
    PRIMARY KEY (piece_id, place)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What a contract about a home does at its last signature. kind: 1 rent, 2 sale. The row goes when that happened or when the paper was thrown away.
CREATE TABLE IF NOT EXISTS home_deals (
    contract_id BIGINT NOT NULL,
    kind TINYINT NOT NULL,
    number INT NOT NULL,
    asker_id BIGINT NOT NULL,
    owner_id BIGINT NOT NULL,
    price_cents BIGINT NOT NULL,
    loan_cents BIGINT NOT NULL DEFAULT 0,
    paint_ok TINYINT(1) NOT NULL DEFAULT 0,
    access TINYINT NOT NULL DEFAULT 1,
    PRIMARY KEY (contract_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What happened with homes and loans. Rows are only added.
CREATE TABLE IF NOT EXISTS home_log (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    number INT NOT NULL,
    kind VARCHAR(20) NOT NULL,
    account_id BIGINT NOT NULL,
    cents BIGINT NOT NULL DEFAULT 0,
    detail VARCHAR(200) NOT NULL DEFAULT '',
    PRIMARY KEY (id),
    KEY ix_home_log_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
