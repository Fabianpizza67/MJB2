-- CityGame database, version 17: what bought cars are worth, used cars for sale, driving licences and the stations. Only adds tables. No existing
-- row, column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
-- Cars, plates, keys and owners stay in the tables of version 3. A car without a row in car_papers is lent by the test lot (all cars from before).
--
-- Going back: start the old server. It does not touch these tables. One thing to know: on an old server "Return my cars" at the test lot also takes
-- cars that were bought. Then, if the tables must really go, by hand and after a backup:
--   DROP TABLE driving_tests, filling_stations, driving_licences, car_sales, car_adverts, car_papers;

-- new_cents = the price when it was new, bought_at = when it was first registered: the value is worked out from these and the damage.
CREATE TABLE IF NOT EXISTS car_papers (
    vehicle_id BIGINT NOT NULL,
    new_cents BIGINT NOT NULL,
    bought_at DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS car_adverts (
    vehicle_id BIGINT NOT NULL,
    seller_id BIGINT UNSIGNED NOT NULL,
    price_cents BIGINT NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id),
    CONSTRAINT fk_car_adverts_seller FOREIGN KEY (seller_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- kind: new, tradein or used. A row is written once and stays, also when the car or the people are gone. seller_id or buyer_id 0 = the dealer.
CREATE TABLE IF NOT EXISTS car_sales (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(16) NOT NULL,
    plate VARCHAR(16) NOT NULL,
    model VARCHAR(40) NOT NULL,
    seller_id BIGINT NOT NULL,
    buyer_id BIGINT NOT NULL,
    price_cents BIGINT NOT NULL,
    fee_cents BIGINT NOT NULL,
    PRIMARY KEY (id),
    KEY ix_car_sales_at (at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- issued_at is filled when the driving test was passed. revoked_at: taken away by an admin; the course has to be done again.
CREATE TABLE IF NOT EXISTS driving_licences (
    account_id BIGINT UNSIGNED NOT NULL,
    course_at DATETIME NULL,
    theory_at DATETIME NULL,
    issued_at DATETIME NULL,
    revoked_at DATETIME NULL,
    PRIMARY KEY (account_id),
    CONSTRAINT fk_driving_licences_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- station_id = the number of the station in the map. owner_id is empty: the stations are of the town. Kept for later.
CREATE TABLE IF NOT EXISTS filling_stations (
    station_id INT NOT NULL,
    owner_id BIGINT NULL,
    litres DOUBLE NOT NULL DEFAULT 0,
    kwh DOUBLE NOT NULL DEFAULT 0,
    earned_cents BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (station_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Driving tests that are going on. After a restart the car of the school is taken away and the fee is paid back.
CREATE TABLE IF NOT EXISTS driving_tests (
    vehicle_id BIGINT NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    paid_cents BIGINT NOT NULL,
    started_at DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id),
    CONSTRAINT fk_driving_tests_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
