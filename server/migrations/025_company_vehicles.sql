-- CityGame database, version 25: vans, trucks and tractors of companies. Only a new table; no existing row changes or goes away, and an older server
-- keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. The vehicles stay in the table vehicles without an owner, and nobody has their key there. If the new part must
-- really go, by hand and after a backup:
--   DROP TABLE company_vehicles;

-- One row for a vehicle that a company has. paid_cents: what it was bought for, 0 when rented. rent_cents: for every day, 0 when bought. No foreign key
-- to vehicles: the two are written by different parts of the server, in the same transaction.
CREATE TABLE IF NOT EXISTS company_vehicles (
    vehicle_id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    paid_cents BIGINT NOT NULL DEFAULT 0,
    rent_cents BIGINT NOT NULL DEFAULT 0,
    since DATETIME NOT NULL,
    rent_day VARCHAR(10) NOT NULL,
    unpaid_days INT NOT NULL DEFAULT 0,
    PRIMARY KEY (vehicle_id),
    KEY ix_company_vehicles_company (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
