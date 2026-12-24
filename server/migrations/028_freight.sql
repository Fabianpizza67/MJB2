-- CityGame database, version 28: crates with goods, orders between companies, deliveries and what the harbour bought. Only new tables: no existing
-- row changes or goes away, and an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: first let all orders end or cancel them (admin command endfreight), because their money waits in the account "shop:escrow" and an older
-- server does not know them. Then start the old server. If the new parts must really go, by hand and after a backup:
--   DROP TABLE crates, supply_offers, supply_deals, freights, carrier_prices, harbour_bought;

-- place: 0 on the ground, 1 in a vehicle (holder is its number), 2 carried by a player (holder is the account).
CREATE TABLE IF NOT EXISTS crates (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL DEFAULT 0,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    mark INT NOT NULL DEFAULT 0,
    place INT NOT NULL DEFAULT 0,
    holder BIGINT NOT NULL DEFAULT 0,
    x FLOAT NOT NULL DEFAULT 0,
    y FLOAT NOT NULL DEFAULT 0,
    z FLOAT NOT NULL DEFAULT 0,
    yaw FLOAT NOT NULL DEFAULT 0,
    freight_id BIGINT NOT NULL DEFAULT 0,
    made_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS supply_offers (
    company_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    price_cents BIGINT NOT NULL,
    PRIMARY KEY (company_id, item)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Two companies whose people met: the lower number comes first.
CREATE TABLE IF NOT EXISTS supply_deals (
    company_a BIGINT NOT NULL,
    company_b BIGINT NOT NULL,
    since DATETIME NOT NULL,
    PRIMARY KEY (company_a, company_b)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- An order that is not finished. state: 0 asked, 1 accepted, 2 somebody drives. way: 0 fetched by the buyer, 1 a delivery company, 2 posted for everybody,
-- 3 the courier of the town. In "shop:escrow" wait: unit_cents for everything that is not packed, fee_cents and guarantee_cents.
CREATE TABLE IF NOT EXISTS freights (
    id BIGINT NOT NULL,
    seller_id BIGINT NOT NULL,
    buyer_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    unit_cents BIGINT NOT NULL,
    state INT NOT NULL DEFAULT 0,
    way INT NOT NULL DEFAULT 0,
    carrier_id BIGINT NOT NULL DEFAULT 0,
    driver_id BIGINT NOT NULL DEFAULT 0,
    fee_cents BIGINT NOT NULL DEFAULT 0,
    guarantee_cents BIGINT NOT NULL DEFAULT 0,
    packed INT NOT NULL DEFAULT 0,
    arrived INT NOT NULL DEFAULT 0,
    lost INT NOT NULL DEFAULT 0,
    mark INT NOT NULL DEFAULT 0,
    made_at DATETIME NOT NULL,
    due_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS carrier_prices (
    company_id BIGINT NOT NULL,
    start_cents BIGINT NOT NULL,
    km_cents BIGINT NOT NULL,
    PRIMARY KEY (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS harbour_bought (
    item VARCHAR(40) NOT NULL,
    day VARCHAR(10) NOT NULL,
    amount INT NOT NULL,
    PRIMARY KEY (item)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
