-- CityGame database, version 44 (update 30). Only adds columns and tables; nothing that is there changes or goes away in this file, so an older server
-- keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server and start the old one; it does not know the new columns and tables and leaves them alone.

-- 1: drew a weapon or committed a crime, so not left alone any more, however new. Everybody who is here already keeps what the minutes say.
ALTER TABLE citizen_life ADD COLUMN IF NOT EXISTS unprotected TINYINT(1) NOT NULL DEFAULT 0;

-- 2: what the dealer at the docks has (rounds by the box), and how much was sold with less weight the longer ago it was.
CREATE TABLE IF NOT EXISTS dock_stock (
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    demand DOUBLE NOT NULL,
    restocked_at DATETIME NOT NULL,
    PRIMARY KEY (item)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What he gets for somebody who asked for it and paid. Gone when they took it.
CREATE TABLE IF NOT EXISTS dock_requests (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    paid_cents BIGINT NOT NULL,
    ready_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
