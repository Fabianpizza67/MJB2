-- CityGame database, version 42: dirty money, ropes, broken things, evidence, waiting times of robberies and cleaned money. Only adds five tables. No existing
-- row, column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server and start the old one. The old server does not know the new things in pockets, homes and shops (knife, bat, crowbar, hammer,
-- rope, gloves, heavy drill, dock pistol, shotgun, rifle, carbine, shells, rifle rounds): it leaves those rows alone and shows an empty place, until something
-- else is put there. Money is not touched: dirty_cents only says which part of the normal cash was stolen. If the tables must really go, by hand and after a backup:
--   DROP TABLE crime_people;
--   DROP TABLE broken_things;
--   DROP TABLE crime_evidence;
--   DROP TABLE crime_waits;
--   DROP TABLE crime_washed;

-- dirty_cents: how much of the cash of this person was stolen. safe_until: left alone until then. tied_until: tied up until then, also after logging out.
-- wash_day and wash_cents: how much was cleaned on that day. guns_day and guns: how many guns were bought at the docks on that day.
CREATE TABLE IF NOT EXISTS crime_people (
    account_id BIGINT NOT NULL,
    dirty_cents BIGINT NOT NULL,
    safe_until DATETIME NULL,
    tied_until DATETIME NULL,
    tied_by BIGINT NOT NULL,
    kills INT NOT NULL,
    wash_day VARCHAR(10) NOT NULL,
    wash_cents BIGINT NOT NULL,
    guns_day VARCHAR(10) NOT NULL,
    guns INT NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Broken windows and doors of homes and shops of players, and broken furniture. The row goes away when somebody pays for the repair.
CREATE TABLE IF NOT EXISTS broken_things (
    id BIGINT NOT NULL,
    kind VARCHAR(12) NOT NULL,
    place BIGINT NOT NULL,
    part INT NOT NULL,
    owner_id BIGINT NOT NULL,
    by_id BIGINT NOT NULL,
    broken_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- way: camera, prints, dna or witness. officer_id 0: nobody looked for it yet.
CREATE TABLE IF NOT EXISTS crime_evidence (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(24) NOT NULL,
    way VARCHAR(12) NOT NULL,
    actor_id BIGINT NOT NULL,
    place VARCHAR(80) NOT NULL,
    detail VARCHAR(160) NOT NULL,
    officer_id BIGINT NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What cannot be done again before a moment: a register, a safe, the vault, a robber.
CREATE TABLE IF NOT EXISTS crime_waits (
    name VARCHAR(48) NOT NULL,
    until_at DATETIME NOT NULL,
    PRIMARY KEY (name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Dirty money that went through the register of a company, as an officer finds it in the books.
CREATE TABLE IF NOT EXISTS crime_washed (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    company_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    cents BIGINT NOT NULL,
    noticed TINYINT(1) NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
