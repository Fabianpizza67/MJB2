-- CityGame database, version 20: bikes of players, and bus rides that are not paid yet. Only adds tables. No existing row, column or table changes or
-- goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. It does not know these tables; bikes and buses are simply not there, and nobody loses money. Players with the job
-- of bus driver keep their row in the table of jobs; the old server ignores it. If the tables must really go, by hand and after a backup:
--   DROP TABLE bus_rides, bikes;

-- place: 0 = in the world, 1 = in a shed, 2 = in the water until its owner pays to get it back. price_cents = what was paid, for selling it back.
-- stolen_at: reported stolen by the owner, or NULL. The frame number that players see is CG and 10000 + id.
CREATE TABLE IF NOT EXISTS bikes (
    id BIGINT NOT NULL,
    owner_id BIGINT UNSIGNED NOT NULL,
    model VARCHAR(40) NOT NULL,
    paint INT NOT NULL,
    x FLOAT NOT NULL,
    y FLOAT NOT NULL,
    z FLOAT NOT NULL,
    yaw FLOAT NOT NULL,
    locked TINYINT(1) NOT NULL,
    place INT NOT NULL,
    price_cents BIGINT NOT NULL,
    bought_at DATETIME NOT NULL,
    stolen_at DATETIME NULL,
    PRIMARY KEY (id),
    KEY ix_bikes_owner (owner_id),
    CONSTRAINT fk_bikes_owner FOREIGN KEY (owner_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- One row while somebody is on a bus. Written at every stop with the fare up to there. Found at the start of the server: that fare is taken then.
CREATE TABLE IF NOT EXISTS bus_rides (
    account_id BIGINT UNSIGNED NOT NULL,
    started_at DATETIME NOT NULL,
    metres FLOAT NOT NULL,
    fare_cents BIGINT NOT NULL,
    PRIMARY KEY (account_id),
    CONSTRAINT fk_bus_rides_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
