-- CityGame database, version 30: stalls on the market square that companies rent by the day. Adds one table. No existing row changes or goes away, and
-- an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. It has no market: a stall is not rented any more and costs nothing, and what lies on it stays in company_stock on a
-- fitting of kind 10 that stands nowhere. It is there again when the new server comes back. If the new part must really go, by hand and after a backup:
--   DROP TABLE market_stalls;

-- stall: its place on the square (MarketPlan.cs). fitting_id: the row in company_fittings (kind 10) that holds what lies on it. rent_day: the last day
-- that was paid.
CREATE TABLE IF NOT EXISTS market_stalls (
    stall INT NOT NULL,
    company_id BIGINT NOT NULL,
    fitting_id BIGINT NOT NULL,
    rent_day CHAR(10) NOT NULL,
    PRIMARY KEY (stall),
    CONSTRAINT fk_market_stalls_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
