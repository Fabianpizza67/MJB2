-- CityGame database, version 29: town people who work for a company by a switch of the boss. Adds one table. No existing row changes or goes away, and an
-- older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. It has no town workers: nothing is made without players, and what they still had to get is not taken. If the new part
-- must really go, by hand and after a backup:
--   DROP TABLE company_workers;

-- work_day, worked_seconds, cost_cents and made are of the day that is not settled yet; owed_cents is pay that could not be paid when they left.
CREATE TABLE IF NOT EXISTS company_workers (
    company_id BIGINT NOT NULL,
    hired TINYINT(1) NOT NULL DEFAULT 0,
    work_day CHAR(10) NOT NULL DEFAULT '',
    worked_seconds INT NOT NULL DEFAULT 0,
    cost_cents BIGINT NOT NULL DEFAULT 0,
    made INT NOT NULL DEFAULT 0,
    owed_cents BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (company_id),
    CONSTRAINT fk_company_workers_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
