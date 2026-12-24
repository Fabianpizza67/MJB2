-- CityGame database, version 26: fields in the polder that companies rent from the town. Adds two tables. No existing row changes or goes away, and an
-- older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. It does not know the fields: nothing grows and no rent is taken until the new server runs again. If they must
-- really go, by hand and after a backup:
--   DROP TABLE farm_store, farm_fields;

-- cells: one figure per square, 0 rough, 1 ploughed, 2 sown, 3 harvested. grown: 0 to 1. care: the growing hours times how good they were.
CREATE TABLE IF NOT EXISTS farm_fields (
    field INT NOT NULL,
    company_id BIGINT NOT NULL,
    rent_day VARCHAR(10) NOT NULL DEFAULT '',
    unpaid_days INT NOT NULL DEFAULT 0,
    crop VARCHAR(40) NOT NULL DEFAULT '',
    seeds INT NOT NULL DEFAULT 0,
    cells VARCHAR(60) NOT NULL DEFAULT '',
    grown DOUBLE NOT NULL DEFAULT 0,
    hours DOUBLE NOT NULL DEFAULT 0,
    care DOUBLE NOT NULL DEFAULT 0,
    counted_at DATETIME NOT NULL,
    ripe_at DATETIME NULL,
    animals INT NOT NULL DEFAULT 0,
    fed_until DATETIME NULL,
    made DOUBLE NOT NULL DEFAULT 0,
    PRIMARY KEY (field)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The harvest that waits at the gate of a field. mark: when it goes off.
CREATE TABLE IF NOT EXISTS farm_store (
    field INT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    mark INT NOT NULL DEFAULT 0,
    PRIMARY KEY (field, item)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
