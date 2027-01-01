-- CityGame database, version 46 (update 32). Adds tables, and columns with a fixed value to home_pieces: no money and no furniture that is there already is touched.
-- Every statement can run again.
--
-- Going back: stop the new server and start the old one. It does not know the new tables and columns and leaves them alone. Furniture that is new in update 32 stays
-- in the database; the old server leaves out what it does not know, and it is back when the new server starts again.

-- 1: pictures of players. kind 0 = a picture, 1 = the finished cloth of a clothing design. state 0 = shown, 1 = reported and hidden until an admin has looked,
-- 2 = an admin kept it, 3 = an admin took it away (only the hash stays, so the same picture cannot come back).
CREATE TABLE IF NOT EXISTS pictures (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    kind TINYINT NOT NULL DEFAULT 0,
    name VARCHAR(60) NOT NULL DEFAULT '',
    width INT NOT NULL,
    height INT NOT NULL,
    bytes INT NOT NULL,
    hash CHAR(64) NOT NULL,
    state TINYINT NOT NULL DEFAULT 0,
    made_at DATETIME NOT NULL,
    reporter_id BIGINT NOT NULL DEFAULT 0,
    reported_at DATETIME NULL,
    PRIMARY KEY (id),
    KEY pictures_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The pictures themselves, made by the server out of what the player sent. Read one by one, never as a whole.
CREATE TABLE IF NOT EXISTS picture_data (
    picture_id BIGINT NOT NULL,
    data MEDIUMBLOB NOT NULL,
    PRIMARY KEY (picture_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Who reported pictures, and how often that was wrong.
CREATE TABLE IF NOT EXISTS picture_reporters (
    account_id BIGINT NOT NULL,
    day VARCHAR(10) NOT NULL DEFAULT '',
    reports INT NOT NULL DEFAULT 0,
    wrong INT NOT NULL DEFAULT 0,
    wrong_since DATETIME NULL,
    banned_until DATETIME NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 2: furniture can hang higher, have a colour and a material of the owner's choice, show a picture, belong to another piece (a screen to its camera) and be on or off.
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS y DOUBLE NOT NULL DEFAULT 0;
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS colour INT NOT NULL DEFAULT 0;
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS cloth INT NOT NULL DEFAULT 0;
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS picture_id BIGINT NOT NULL DEFAULT 0;
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS link_id BIGINT NOT NULL DEFAULT 0;
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS is_on TINYINT(1) NOT NULL DEFAULT 1;

-- 3: clothes that players drew. The number is the one of the picture with the cloth. right_cents: what another shop owner pays once to use it, 0 = not for sale.
CREATE TABLE IF NOT EXISTS clothing_designs (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    name VARCHAR(60) NOT NULL DEFAULT '',
    right_cents BIGINT NOT NULL DEFAULT 0,
    made INT NOT NULL DEFAULT 0,
    hidden TINYINT(1) NOT NULL DEFAULT 0,
    made_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY clothing_designs_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Who bought the right to use the design of somebody else.
CREATE TABLE IF NOT EXISTS design_rights (
    design_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    paid_cents BIGINT NOT NULL DEFAULT 0,
    bought_at DATETIME NOT NULL,
    PRIMARY KEY (design_id, account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
