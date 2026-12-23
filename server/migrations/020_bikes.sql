-- CityGame database, version 20: bikes of players. The bus line keeps nothing in the database. Only adds a table. No existing row, column or table changes or
-- goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server first, then run this line, because an older server does not know the job of bus driver and would stop at the daily pay
-- of a day that is not paid yet (pay those days by hand if there are any):
--   UPDATE duty_days SET paid = 1 WHERE job = 'bus' AND paid = 0;
-- Then start the old server. Bikes and buses are simply not there; nobody loses money. The old server skips the job "bus" in the table of jobs.
-- If the table must really go, by hand and after a backup:
--   DROP TABLE bikes;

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
