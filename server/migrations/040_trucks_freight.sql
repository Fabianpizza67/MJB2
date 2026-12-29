-- CityGame database, version 40: freight jobs of the harbour, hired trucks, the truck licence and the bunk. Only adds: seven tables. No existing row, column
-- or table changes or goes away, so the server of build 24 also runs on a database that has this. Every statement can run again.
--
-- Going back to build 24: with the new server still running, end every freight job (admin commands "haul" and "endhaul <player>"), so that every deposit goes
-- back, and wait five minutes, so that the harbour fetches what it hired out. Then stop the new server normally. Deposits wait in the account "shop:escrow",
-- the same one as those of deliveries; what is still there stays there until build 25 runs again.
-- The old server does not know the new vehicles. Rows of them in vehicles (astrel_titan, trailer_box, trailer_fridge, trailer_flat, trailer_tank, yard_lifter)
-- would be loaded as another model, so set them aside first, as docs/SERVER.md says.
-- If the tables must really go, by hand and after a backup:
--   DROP TABLE haul_jobs, haul_rents, haul_days, haul_log, truck_beds, truck_licences, truck_tests;

-- A job somebody took. company_id 0 = for the driver. loaded and delivered count pallets, or hundredths of a tank. seconds_left below 0 = too late.
CREATE TABLE IF NOT EXISTS haul_jobs (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    cargo VARCHAR(32) NOT NULL,
    place VARCHAR(32) NOT NULL,
    km DOUBLE NOT NULL,
    units INT NOT NULL,
    unit_kg DOUBLE NOT NULL,
    overload TINYINT(1) NOT NULL,
    pay_cents BIGINT NOT NULL,
    deposit_cents BIGINT NOT NULL,
    loaded INT NOT NULL,
    delivered INT NOT NULL,
    quality DOUBLE NOT NULL,
    seconds_left DOUBLE NOT NULL,
    trailer_id BIGINT NOT NULL,
    cooling TINYINT(1) NOT NULL,
    warm_seconds DOUBLE NOT NULL,
    weighed TINYINT(1) NOT NULL,
    thief_id BIGINT NOT NULL,
    stolen_at DATETIME NULL,
    seen_at DATETIME NOT NULL,
    taken_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_haul_jobs_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Trucks and trailers the harbour hired out. job_id 0 = the job is over and it will be fetched. account_id 0 = the forklift of the yard.
CREATE TABLE IF NOT EXISTS haul_rents (
    vehicle_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    job_id BIGINT NOT NULL,
    paid_cents BIGINT NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What was earned on a day. who: an account, or a company below zero.
CREATE TABLE IF NOT EXISTS haul_days (
    who BIGINT NOT NULL,
    day VARCHAR(10) NOT NULL,
    earned_cents BIGINT NOT NULL,
    jobs INT NOT NULL,
    PRIMARY KEY (who, day)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS haul_log (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(16) NOT NULL,
    job_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    other_id BIGINT NOT NULL,
    amount_cents BIGINT NOT NULL,
    detail VARCHAR(160) NOT NULL,
    PRIMARY KEY (id),
    KEY ix_haul_log_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Who logged out in the bunk of which truck. The row goes away when they wake up.
CREATE TABLE IF NOT EXISTS truck_beds (
    account_id BIGINT NOT NULL,
    vehicle_id BIGINT NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS truck_licences (
    account_id BIGINT NOT NULL,
    course_at DATETIME NULL,
    issued_at DATETIME NULL,
    revoked_at DATETIME NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- A driving test that is going on. After a restart the fee goes back and the truck and trailer go.
CREATE TABLE IF NOT EXISTS truck_tests (
    vehicle_id BIGINT NOT NULL,
    trailer_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    paid_cents BIGINT NOT NULL,
    started_at DATETIME NOT NULL,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
