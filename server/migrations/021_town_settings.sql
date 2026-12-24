-- CityGame database, version 21: what admins change in the tab "Town" (people, traffic and police of the computer, and the pause). Only adds a table.
-- No existing row, column or table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server, it does not know this table. If it must really go, by hand and after a backup:
--   DROP TABLE town_settings;

-- At most one row (id 1), made at the first change. NULL = never changed by an admin, so the number in life.config.json counts.
-- To follow life.config.json again: stop the server, DELETE FROM town_settings; and start it.
CREATE TABLE IF NOT EXISTS town_settings (
    id TINYINT NOT NULL PRIMARY KEY,
    people_percent INT NULL,
    traffic_percent INT NULL,
    police_percent INT NULL,
    paused TINYINT(1) NULL,
    last_changed DATETIME NOT NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
