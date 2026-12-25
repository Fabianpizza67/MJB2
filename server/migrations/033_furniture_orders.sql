-- CityGame database, version 33: furniture that customers ordered from a furniture company. Only a new table; no existing row changes or goes away, and an
-- older server keeps working on a database that has it. Every statement can run again.
--
-- The price of an open order waits in the account "shop:escrow". Going back: first let the companies finish their orders or cancel them (an order goes
-- back by itself after furniture.order_hours), because an older server does not know them. If the table must really go, by hand and after a backup:
--   DROP TABLE IF EXISTS furniture_orders;

-- number: the home it is brought to, 0 = the customer fetches it. state: 0 waits for the company, 1 ready to be fetched. until_at: when an open order goes
-- back, or when a finished one goes to the storage of the town.
CREATE TABLE IF NOT EXISTS furniture_orders (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    price_cents BIGINT NOT NULL,
    fee_cents BIGINT NOT NULL DEFAULT 0,
    number INT NOT NULL DEFAULT 0,
    state TINYINT NOT NULL DEFAULT 0,
    until_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY ix_furniture_orders_company (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
