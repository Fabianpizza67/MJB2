-- CityGame database, version 41: the store, the money, the duty roster and the patient files of the hospital. Only adds seven tables. No existing row, column
-- or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server and start the old one. The old server knows three new kinds of sickness (flu, pneumonia, an infected wound) as a cold; that
-- goes away by itself. Nothing has to be changed by hand. If the tables must really go, by hand and after a backup:
--   DROP TABLE hospital_stock;
--   DROP TABLE hospital_orders;
--   DROP TABLE hospital_state;
--   DROP TABLE hospital_money;
--   DROP TABLE hospital_staff;
--   DROP TABLE hospital_requests;
--   DROP TABLE patient_files;

CREATE TABLE IF NOT EXISTS hospital_stock (
    item VARCHAR(32) NOT NULL,
    amount INT NOT NULL,
    PRIMARY KEY (item)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- On its way to the hospital. The row goes away when it arrives.
CREATE TABLE IF NOT EXISTS hospital_orders (
    id BIGINT NOT NULL,
    item VARCHAR(32) NOT NULL,
    amount INT NOT NULL,
    cents BIGINT NOT NULL,
    fast TINYINT(1) NOT NULL,
    by_id BIGINT NOT NULL,
    ordered_at DATETIME NOT NULL,
    due_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- cents: the money of the hospital. budget_day: the last day (days since the year 1) that the town paid for.
CREATE TABLE IF NOT EXISTS hospital_state (
    name VARCHAR(32) NOT NULL,
    value BIGINT NOT NULL,
    PRIMARY KEY (name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What came in and went out on a day, for every kind.
CREATE TABLE IF NOT EXISTS hospital_money (
    day VARCHAR(10) NOT NULL,
    kind VARCHAR(24) NOT NULL,
    cents BIGINT NOT NULL,
    PRIMARY KEY (day, kind)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- rights: 1 operate, 2 X-ray and scan, 4 strong medicine, 8 order supplies. roster: seven digits, monday first (0 free, 1 morning, 2 evening, 3 night).
CREATE TABLE IF NOT EXISTS hospital_staff (
    account_id BIGINT NOT NULL,
    rights INT NOT NULL,
    roster VARCHAR(7) NOT NULL,
    treated INT NOT NULL,
    mistakes INT NOT NULL,
    page_text VARCHAR(160) NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The chief asks the town for money. state: open, yes or no.
CREATE TABLE IF NOT EXISTS hospital_requests (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    account_id BIGINT NOT NULL,
    cents BIGINT NOT NULL,
    reason VARCHAR(160) NOT NULL,
    state VARCHAR(8) NOT NULL,
    answered_by VARCHAR(64) NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- account_id 0 is somebody of the town.
CREATE TABLE IF NOT EXISTS patient_files (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    account_id BIGINT NOT NULL,
    name VARCHAR(64) NOT NULL,
    doctor_id BIGINT NOT NULL,
    about VARCHAR(200) NOT NULL,
    notes TEXT NOT NULL,
    mistakes VARCHAR(600) NOT NULL,
    outcome VARCHAR(16) NOT NULL,
    cents BIGINT NOT NULL,
    PRIMARY KEY (id),
    KEY ix_patient_files_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
