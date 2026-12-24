-- CityGame database, version 22: kinds of companies, roles with their own rights and pay, the auction of companies that could not pay their people,
-- and the numbers that the town can change (sales tax). Adds columns and tables. No existing row, column or table changes or goes away: every company
-- that is there already becomes a "shop", and an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. It reads and writes the pay and the rights of each person as before (they are kept next to the role) and does not
-- know the rest. If the new parts must really go, by hand and after a backup:
--   DROP TABLE auction_lots, town_rules, company_roles;
--   ALTER TABLE company_staff DROP COLUMN role_id, DROP COLUMN day_cents;
--   ALTER TABLE companies DROP COLUMN kind, DROP COLUMN newcomer_role, DROP COLUMN closed;

-- kind: shop, farm, bakery, restaurant, delivery (CompanyTypes.cs). newcomer_role: what somebody who is hired starts as. closed: lost its building and
-- its goods because pay stayed owed; ends when everything is paid.
ALTER TABLE companies
    ADD COLUMN IF NOT EXISTS kind VARCHAR(16) NOT NULL DEFAULT 'shop',
    ADD COLUMN IF NOT EXISTS newcomer_role BIGINT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS closed TINYINT(1) NOT NULL DEFAULT 0;

-- role_id 0 = from before there were roles; the server makes roles for these people at the next start. day_cents: the best pay that counted on a day that
-- is still being worked, so lowering the pay in the evening does not take away what was earned.
ALTER TABLE company_staff
    ADD COLUMN IF NOT EXISTS role_id BIGINT NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS day_cents BIGINT NOT NULL DEFAULT 0;

-- rights: 1 stock, 2 prices, 4 till, 8 manager, 16 ordering, 32 cooking, 64 farming, 128 driving, 256 hiring, 512 money.
CREATE TABLE IF NOT EXISTS company_roles (
    company_id BIGINT NOT NULL,
    role_id BIGINT NOT NULL,
    name VARCHAR(40) NOT NULL,
    rights INT NOT NULL DEFAULT 0,
    pay_cents BIGINT NOT NULL,
    PRIMARY KEY (company_id, role_id),
    CONSTRAINT fk_company_roles_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Goods of a company that is closed. The highest bid is set aside in the account "escrow" of the table shops until the lot is over. ended: 0 people can
-- bid, 1 it was won and waits at the town hall for the bidder. mark: how good and how old the goods are.
CREATE TABLE IF NOT EXISTS auction_lots (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    mark INT NOT NULL DEFAULT 0,
    start_cents BIGINT NOT NULL,
    bid_cents BIGINT NOT NULL DEFAULT 0,
    bidder_id BIGINT NOT NULL DEFAULT 0,
    ends_at DATETIME NOT NULL,
    ended TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    KEY ix_auction_lots_company (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Only what was changed while the server ran; everything else comes from life.config.json. To follow that file again: delete the row while the server is off.
CREATE TABLE IF NOT EXISTS town_rules (
    name VARCHAR(40) NOT NULL,
    value DOUBLE NOT NULL,
    changed_by VARCHAR(64) NOT NULL DEFAULT '',
    changed_at DATETIME NOT NULL,
    PRIMARY KEY (name)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
