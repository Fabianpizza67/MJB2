-- CityGame database, version 12: things people carry, hunger and thirst. Only adds three tables. No existing row, column or table changes or goes
-- away, so a protocol 15 server keeps working on a database that has this (it simply does not look at the tables). Every statement can run again.
-- Repair kits stay in account_items until their owner logs in; the server then moves them to item_slots once (citizen_life.kits_moved).
--
-- Going back to protocol 15: just start the old server. Repair kits that were already moved are not in account_items any more; to give them back:
--   INSERT INTO account_items (account_id, item, count) SELECT account_id, 'repair_kit', SUM(amount) FROM item_slots WHERE item = 'repair_kit'
--   GROUP BY account_id ON DUPLICATE KEY UPDATE count = count + VALUES(count);
-- After that the three tables can be dropped by hand: DROP TABLE dropped_items, item_slots, citizen_life;

-- One row per account that was ever in the world. hunger and thirst run from 0 (empty) to 100 (full) and stand still while logged out.
CREATE TABLE IF NOT EXISTS citizen_life (
    account_id BIGINT UNSIGNED NOT NULL,
    hunger FLOAT NOT NULL DEFAULT 100,
    thirst FLOAT NOT NULL DEFAULT 100,
    online_seconds BIGINT NOT NULL DEFAULT 0,
    backpack TINYINT(1) NOT NULL DEFAULT 0,
    kits_moved TINYINT(1) NOT NULL DEFAULT 0,
    food_day VARCHAR(10) NOT NULL DEFAULT '',
    food_taken INT NOT NULL DEFAULT 0,
    PRIMARY KEY (account_id),
    CONSTRAINT fk_citizen_life_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What is in which place: 0 to 5 are the pockets, 6 to 17 the backpack. No row = an empty place, so one place can never hold two things.
CREATE TABLE IF NOT EXISTS item_slots (
    account_id BIGINT UNSIGNED NOT NULL,
    slot TINYINT UNSIGNED NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    PRIMARY KEY (account_id, slot),
    CONSTRAINT fk_item_slots_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Things that lie on the ground. They are gone after a while (items.drop_minutes in life.config.json).
CREATE TABLE IF NOT EXISTS dropped_items (
    id BIGINT UNSIGNED NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    x FLOAT NOT NULL,
    y FLOAT NOT NULL,
    z FLOAT NOT NULL,
    dropped_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
