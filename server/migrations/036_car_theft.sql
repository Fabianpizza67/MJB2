-- CityGame database, version 36: what protects a car against thieves, and what happened to stolen ones. Only adds two tables. No existing row, column or
-- table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server, start the old one. Nothing has to be run first. An older server does not know that a chop shop has a car (held = 1): it
-- puts that car back in the world, locked, where it was sold, so its owner has it back for nothing. Alarms, immobilisers and trackers do nothing there and
-- work again with the new server.
-- If the tables must really go, by hand and after a backup:
--   DROP TABLE car_thefts;
--   DROP TABLE car_guards;

-- One row per car that has something. last_at, last_by: the last time somebody went for it. taken_by: who drives it without its key, 0 = nobody.
-- held: a chop shop has it, and it is not in the world until the owner pays fee_cents.
CREATE TABLE IF NOT EXISTS car_guards (
    vehicle_id BIGINT NOT NULL,
    alarm TINYINT(1) NOT NULL,
    immobiliser TINYINT(1) NOT NULL,
    tracker TINYINT(1) NOT NULL,
    last_at DATETIME NULL,
    last_by BIGINT NOT NULL,
    taken_by BIGINT NOT NULL,
    taken_at DATETIME NULL,
    held TINYINT(1) NOT NULL,
    fee_cents BIGINT NOT NULL,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- kind: tried, taken, chopped (amount_cents = what the thief got), back (what the owner paid), found.
CREATE TABLE IF NOT EXISTS car_thefts (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(20) NOT NULL,
    vehicle_id BIGINT NOT NULL,
    owner_id BIGINT NOT NULL,
    thief_id BIGINT NOT NULL,
    amount_cents BIGINT NOT NULL,
    PRIMARY KEY (id),
    KEY ix_car_thefts_owner (owner_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
