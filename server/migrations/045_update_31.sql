-- CityGame database, version 45 (update 31). Only adds tables: no money and nothing that is there already is touched. Every statement can run again.
--
-- Going back: stop the new server and start the old one. It does not know the new tables and leaves them alone, and everybody looks as before update 31: the
-- old clothes (top_id, bottom_id and shoes_id in the table characters) are never changed. Clothes and new shop fittings that were bought stay in these and
-- the older tables; the old server leaves out what it does not know, and they are back when the new server starts again.

-- 1: every piece of clothing in a wardrobe (worn 0) or on somebody (worn 1). "outfits" has one bit for every saved outfit that it belongs to; "mark" says how
-- worn out it is and, later, which own design is on it. The clothes that people have now become rows here when they next walk into the world.
CREATE TABLE IF NOT EXISTS clothes (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    mark INT NOT NULL DEFAULT 0,
    worn TINYINT(1) NOT NULL DEFAULT 0,
    outfits INT NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    KEY clothes_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Who got the clothes of the start already. They are given once: somebody whose clothes all fell apart gets no new ones.
CREATE TABLE IF NOT EXISTS clothes_people (
    account_id BIGINT NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS clothes_outfits (
    account_id BIGINT NOT NULL,
    number INT NOT NULL,
    name VARCHAR(40) NOT NULL,
    PRIMARY KEY (account_id, number)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
