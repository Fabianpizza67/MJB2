-- CityGame database, version 19: boats of players, their keys, running boat rentals, and the money and records of races. Only adds tables. No existing
-- row, column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: first let every race end (races and bets hold money of players in the account shop:racing until a race is over), then start the old
-- server. It does not know these tables; boats are simply not there. If the tables must really go, by hand and after a backup:
--   DROP TABLE race_log, race_records, race_stakes, boat_rentals, boat_keys, boats;

-- price_cents = what was paid, for selling it back. sunk = 1: on the bottom until its owner pays to get it back.
CREATE TABLE IF NOT EXISTS boats (
    id BIGINT NOT NULL,
    owner_id BIGINT UNSIGNED NOT NULL,
    model VARCHAR(40) NOT NULL,
    paint INT NOT NULL,
    fuel FLOAT NOT NULL,
    x FLOAT NOT NULL,
    z FLOAT NOT NULL,
    yaw FLOAT NOT NULL,
    locked TINYINT(1) NOT NULL,
    sunk TINYINT(1) NOT NULL,
    price_cents BIGINT NOT NULL,
    bought_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_boats_owner (owner_id),
    CONSTRAINT fk_boats_owner FOREIGN KEY (owner_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS boat_keys (
    boat_id BIGINT NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    PRIMARY KEY (boat_id, account_id),
    CONSTRAINT fk_boat_keys_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- One row while somebody rents a boat. Found at the start of the server: the time that was paid and not used goes back.
CREATE TABLE IF NOT EXISTS boat_rentals (
    account_id BIGINT UNSIGNED NOT NULL,
    model VARCHAR(40) NOT NULL,
    minute_cents BIGINT NOT NULL,
    paid_until DATETIME NOT NULL,
    PRIMARY KEY (account_id),
    CONSTRAINT fk_boat_rentals_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Entry fees and bets of races that are not over. kind: fee or bet; on_id = who the bet is on. Found at the start of the server: all of it goes back.
CREATE TABLE IF NOT EXISTS race_stakes (
    race_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    kind VARCHAR(8) NOT NULL,
    on_id BIGINT NOT NULL,
    amount_cents BIGINT NOT NULL,
    placed_at DATETIME NOT NULL,
    PRIMARY KEY (race_id, account_id, kind)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The best time of everybody. board: lap or drag.
CREATE TABLE IF NOT EXISTS race_records (
    board VARCHAR(8) NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    time_ms BIGINT NOT NULL,
    car VARCHAR(80) NOT NULL,
    set_at DATETIME NOT NULL,
    PRIMARY KEY (board, account_id),
    CONSTRAINT fk_race_records_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Every cent that went in or out of the pot. A row is written once and stays. kind: fee, bet, prize, payout, refund.
CREATE TABLE IF NOT EXISTS race_log (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    race_id BIGINT NOT NULL,
    kind VARCHAR(8) NOT NULL,
    account_id BIGINT NOT NULL,
    amount_cents BIGINT NOT NULL,
    detail VARCHAR(120) NOT NULL,
    PRIMARY KEY (id),
    KEY ix_race_log_race (race_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
