-- CityGame database, version 38: the chief of police, the income tax, and what people put in their own company. Only adds three tables. No existing row,
-- column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server, start the old one. Nothing has to be run first. An older server has no chief of police (the chief is an ordinary officer
-- there, with the pay of one) and no income tax.
-- If the tables must really go, by hand and after a backup:
--   DROP TABLE police_papers;
--   DROP TABLE income_days;
--   DROP TABLE company_own;

-- days: paid days as an officer. last_day: the last of them. chief_since: NULL for an ordinary officer. chief_days: paid days as chief, for the pay.
CREATE TABLE IF NOT EXISTS police_papers (
    account_id BIGINT NOT NULL,
    days INT NOT NULL,
    last_day VARCHAR(10) NOT NULL,
    chief_since DATETIME NULL,
    chief_days INT NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What somebody earned on a day before tax, and the income tax that was taken. The last seven days of everybody.
CREATE TABLE IF NOT EXISTS income_days (
    account_id BIGINT NOT NULL,
    day VARCHAR(10) NOT NULL,
    cents BIGINT NOT NULL,
    tax_cents BIGINT NOT NULL,
    PRIMARY KEY (account_id, day)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The money that people put in a company themselves and did not take out yet. A company without a row starts with what is in its account.
CREATE TABLE IF NOT EXISTS company_own (
    company_id BIGINT NOT NULL,
    cents BIGINT NOT NULL,
    PRIMARY KEY (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
