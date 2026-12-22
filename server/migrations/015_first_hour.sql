-- CityGame database, version 15: the arrival by ferry and the first-hour list of new people. Only adds one table. No existing row, column or table
-- changes or goes away, so an older server keeps working on a database that has this. The statement can run again.
-- Accounts from before this version have no row and get none: they keep their place and never see the ferry or the list by themselves.
--
-- Going back: start the old server. Then, if wanted, by hand: DROP TABLE first_hour;

-- steps has one bit per finished task; bit 30 = the list was put away. arrived = the ferry trip is over (or was skipped).
CREATE TABLE IF NOT EXISTS first_hour (
    account_id BIGINT UNSIGNED NOT NULL,
    steps INT NOT NULL DEFAULT 0,
    arrived TINYINT(1) NOT NULL DEFAULT 0,
    started_at DATETIME NOT NULL,
    PRIMARY KEY (account_id),
    CONSTRAINT fk_first_hour_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
