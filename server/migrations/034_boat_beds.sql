-- CityGame database, version 34: who logged out in the cabin of a yacht and wakes up there. Only a new table; no existing row changes or goes away, and an
-- older server keeps working on a database that has it (people then come back beside the boat or at home). Every statement can run again.
--
-- Going back needs nothing. If the table must really go, by hand and after a backup:
--   DROP TABLE IF EXISTS boat_beds;

CREATE TABLE IF NOT EXISTS boat_beds (
    account_id BIGINT NOT NULL,
    boat_id BIGINT NOT NULL,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
