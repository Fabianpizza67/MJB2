-- CityGame database, version 13: jobs, time on duty and daily pay. Only adds three tables. No existing row, column or table changes or goes away,
-- so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. The money that was paid is in wallets and money_log and stays. Then, if wanted, by hand:
--   DROP TABLE pay_ledger, duty_days, job_members;

-- Who has which job: at most one of police and port, any number of the others (the server keeps to that).
CREATE TABLE IF NOT EXISTS job_members (
    account_id BIGINT UNSIGNED NOT NULL,
    job VARCHAR(20) NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (account_id, job),
    CONSTRAINT fk_job_members_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Seconds on duty per person, job and Dutch day (YYYY-MM-DD). paid = the day was settled, also when it was too short for pay.
CREATE TABLE IF NOT EXISTS duty_days (
    account_id BIGINT UNSIGNED NOT NULL,
    job VARCHAR(20) NOT NULL,
    duty_day VARCHAR(10) NOT NULL,
    seconds INT NOT NULL DEFAULT 0,
    paid TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (account_id, job, duty_day),
    KEY ix_duty_days_paid (paid),
    CONSTRAINT fk_duty_days_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Every payment. The primary key is what makes paying twice impossible: the row and the money are one transaction.
CREATE TABLE IF NOT EXISTS pay_ledger (
    account_id BIGINT UNSIGNED NOT NULL,
    job VARCHAR(20) NOT NULL,
    duty_day VARCHAR(10) NOT NULL,
    amount_cents BIGINT NOT NULL,
    paid_at DATETIME NOT NULL,
    forced_by VARCHAR(40) NOT NULL DEFAULT '',
    PRIMARY KEY (account_id, job, duty_day),
    CONSTRAINT fk_pay_ledger_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
