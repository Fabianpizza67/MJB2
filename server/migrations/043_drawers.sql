-- CityGame database, version 43: stolen notes in the drawer of a shop with a player as cashier. Only adds one table. No existing row, column or table changes
-- or goes away, so an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server and start the old one. It does not know the notes in the drawer and leaves them alone. They are not in any account, so no
-- balance changes. If the table must really go, by hand and after a backup:
--   DROP TABLE crime_drawers;

-- One row for each shop and each person who paid there with stolen notes. company_id 0: the supermarket that players can own, which is no company.
CREATE TABLE IF NOT EXISTS crime_drawers (
    company_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    cents BIGINT NOT NULL,
    PRIMARY KEY (company_id, account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
