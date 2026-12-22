-- CityGame database, version 14: fines, criminal records, detentions, the crime log, stolen cars and police gear that is out. Only adds six tables.
-- No existing row, column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. Nobody is locked up there and nobody has fines. Then, if wanted, by hand:
--   DROP TABLE gear_out, stolen_vehicles, crime_log, detentions, criminal_records, fines;

-- status: 0 open, 1 paid, 2 taken back. seconds_left counts down while the person plays; at 0 they are wanted for not paying.
CREATE TABLE IF NOT EXISTS fines (
    id BIGINT UNSIGNED NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    offence VARCHAR(30) NOT NULL,
    amount_cents BIGINT NOT NULL,
    place VARCHAR(80) NOT NULL DEFAULT '',
    officer VARCHAR(90) NOT NULL DEFAULT '',
    issued_at DATETIME NOT NULL,
    seconds_left INT NOT NULL,
    status TINYINT NOT NULL DEFAULT 0,
    closed_at DATETIME NULL,
    PRIMARY KEY (id),
    KEY ix_fines_account (account_id, status),
    CONSTRAINT fk_fines_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS criminal_records (
    id BIGINT UNSIGNED NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    offence VARCHAR(30) NOT NULL,
    note VARCHAR(120) NOT NULL DEFAULT '',
    officer VARCHAR(90) NOT NULL DEFAULT '',
    at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_criminal_records_account (account_id),
    CONSTRAINT fk_criminal_records_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- until_at is a time on the clock (UTC), so a detention also runs while the person or the server is away.
CREATE TABLE IF NOT EXISTS detentions (
    id BIGINT UNSIGNED NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    reason VARCHAR(120) NOT NULL,
    officer VARCHAR(90) NOT NULL DEFAULT '',
    place VARCHAR(20) NOT NULL,
    cell INT NOT NULL,
    started_at DATETIME NOT NULL,
    until_at DATETIME NOT NULL,
    released_at DATETIME NULL,
    PRIMARY KEY (id),
    KEY ix_detentions_account (account_id),
    CONSTRAINT fk_detentions_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What happened where, for the police and the admins. The ids are account ids; no foreign key, so the log stays complete.
CREATE TABLE IF NOT EXISTS crime_log (
    id BIGINT UNSIGNED NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(30) NOT NULL,
    x FLOAT NOT NULL,
    z FLOAT NOT NULL,
    actor_id BIGINT NOT NULL,
    victim_id BIGINT NOT NULL DEFAULT 0,
    detail VARCHAR(160) NOT NULL DEFAULT '',
    PRIMARY KEY (id),
    KEY ix_crime_log_at (at)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- A row = this car is reported stolen now.
CREATE TABLE IF NOT EXISTS stolen_vehicles (
    vehicle_id BIGINT UNSIGNED NOT NULL,
    since DATETIME NOT NULL,
    thief_id BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (vehicle_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Police gear that an officer has from the locker. After a crash or a broken connection the server takes it back from here.
CREATE TABLE IF NOT EXISTS gear_out (
    account_id BIGINT UNSIGNED NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    PRIMARY KEY (account_id, item),
    CONSTRAINT fk_gear_out_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
