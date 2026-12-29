-- CityGame database, version 39: tuning, garages, car dealers, rides and things in the boot of a car. Only adds: one column and eight tables. No existing row,
-- column or table changes or goes away, so the server of build 23 also runs on a database that has this. Every statement can run again.
--
-- Going back to build 23: close all garages and car dealers first (admin command "closecompany", or their owners stop them), wait a minute so that every
-- payment that waits went back, and stop the new server normally. Money for garage work, tows and test drives waits in the account "shop:escrow", the same
-- one that the auction of build 14 uses; what is still there stays there until build 24 runs again. The old server treats a garage or a dealer as a shop.
-- Things in the boot of a car and the tuning are kept, but the old server does not show them.
-- If the tables must really go, by hand and after a backup:
--   DROP TABLE garage_jobs, garage_prices, garage_tows, dealer_cars, dealer_orders, dealer_test_drives, rides, vehicle_items;
--   ALTER TABLE vehicles DROP COLUMN tuning;

-- What was changed about a car: seven small numbers with commas (spoiler, splitter, skirts, engine, exhaust, windows, interior). Empty = as it came.
ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS tuning VARCHAR(64) NOT NULL DEFAULT '';

-- Work that was paid and is not done yet. company_id 0 = the garage of the town.
CREATE TABLE IF NOT EXISTS garage_jobs (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    vehicle_id BIGINT NOT NULL,
    customer_id BIGINT NOT NULL,
    kind VARCHAR(16) NOT NULL,
    value INT NOT NULL,
    price_cents BIGINT NOT NULL,
    due_at DATETIME NOT NULL,
    until_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS garage_prices (
    company_id BIGINT NOT NULL,
    labour_cents BIGINT NOT NULL,
    repair_percent DOUBLE NOT NULL,
    tuning_percent DOUBLE NOT NULL,
    tow_cents BIGINT NOT NULL,
    PRIMARY KEY (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Cars that are waiting to be towed. by_company 0 = the town brings it, to_company 0 = to the garage of the town.
CREATE TABLE IF NOT EXISTS garage_tows (
    id BIGINT NOT NULL,
    by_company BIGINT NOT NULL,
    to_company BIGINT NOT NULL,
    vehicle_id BIGINT NOT NULL,
    customer_id BIGINT NOT NULL,
    price_cents BIGINT NOT NULL,
    due_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Cars of a dealer company. The row in vehicles has no owner as long as the car is here.
CREATE TABLE IF NOT EXISTS dealer_cars (
    vehicle_id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    price_cents BIGINT NOT NULL,
    cost_cents BIGINT NOT NULL,
    test_drive TINYINT(1) NOT NULL,
    shown TINYINT(1) NOT NULL,
    used TINYINT(1) NOT NULL,
    x DOUBLE NOT NULL,
    y DOUBLE NOT NULL,
    z DOUBLE NOT NULL,
    yaw DOUBLE NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS dealer_orders (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    model VARCHAR(40) NOT NULL,
    paint INT NOT NULL,
    paid_cents BIGINT NOT NULL,
    due_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS dealer_test_drives (
    vehicle_id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    deposit_cents BIGINT NOT NULL,
    until_at DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Paid rides, the newest thousand.
CREATE TABLE IF NOT EXISTS rides (
    id BIGINT NOT NULL,
    driver_id BIGINT NOT NULL,
    customer_id BIGINT NOT NULL,
    vehicle_id BIGINT NOT NULL,
    metres INT NOT NULL,
    price_cents BIGINT NOT NULL,
    ended_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Things in the boot of a car.
CREATE TABLE IF NOT EXISTS vehicle_items (
    vehicle_id BIGINT NOT NULL,
    slot INT NOT NULL,
    item VARCHAR(32) NOT NULL,
    amount INT NOT NULL,
    mark INT NOT NULL,
    PRIMARY KEY (vehicle_id, slot)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
