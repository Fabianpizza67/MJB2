-- CityGame database, version 16: player companies, their shops, stock, staff, orders and books. Only adds tables. No existing row, column or
-- table changes or goes away, so an older server keeps working on a database that has this. Every statement can run again.
-- The money of a company is in the table shops that is there already (shop_id "company-<id>"), the town has "government" there.
-- Pay for company work uses duty_days and pay_ledger with the job "co<id>".
--
-- Going back: start the old server. It does not touch these tables; companies and shops wait until a newer server runs again. Then, if they must
-- really go, by hand and after a backup:
--   DROP TABLE town_ledger, company_ledger, company_owed, company_days, company_bought, company_orders, company_boxes, company_stock,
--     company_fittings, company_premises, company_keys, company_staff, companies;

CREATE TABLE IF NOT EXISTS companies (
    id BIGINT NOT NULL,
    owner_id BIGINT UNSIGNED NOT NULL,
    name VARCHAR(40) NOT NULL,
    icon INT NOT NULL DEFAULT 0,
    colour INT NOT NULL DEFAULT 0,
    colour_b INT NOT NULL DEFAULT 0,
    founded_at DATETIME NOT NULL,
    frozen TINYINT(1) NOT NULL DEFAULT 0,
    listed TINYINT(1) NOT NULL DEFAULT 0,
    box_paid TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    KEY ix_companies_owner (owner_id),
    CONSTRAINT fk_companies_owner FOREIGN KEY (owner_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- state: 0 asked for work, 1 invited, 2 works here, 3 left but today's pay is still to come. rights: 1 restock, 2 prices, 4 register, 8 manager.
CREATE TABLE IF NOT EXISTS company_staff (
    company_id BIGINT NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    state INT NOT NULL,
    pay_cents BIGINT NOT NULL,
    rights INT NOT NULL DEFAULT 0,
    since DATETIME NOT NULL,
    PRIMARY KEY (company_id, account_id),
    CONSTRAINT fk_company_staff_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT fk_company_staff_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS company_keys (
    company_id BIGINT NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    amount INT NOT NULL,
    PRIMARY KEY (company_id, account_id),
    CONSTRAINT fk_company_keys_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT fk_company_keys_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- building = the number of the building in the map. rent_day = the last Dutch day whose rent was settled (paid, or counted as unpaid).
CREATE TABLE IF NOT EXISTS company_premises (
    building INT NOT NULL,
    company_id BIGINT NOT NULL,
    since DATETIME NOT NULL,
    rent_day VARCHAR(10) NOT NULL,
    unpaid_days INT NOT NULL DEFAULT 0,
    is_open TINYINT(1) NOT NULL DEFAULT 0,
    open_from INT NOT NULL DEFAULT 8,
    open_until INT NOT NULL DEFAULT 20,
    PRIMARY KEY (building),
    KEY ix_company_premises_company (company_id),
    CONSTRAINT fk_company_premises_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- kind: 0 shelf, 1 register, 2 storage crate, 3 sign. x, z and turn are in the space of the building.
CREATE TABLE IF NOT EXISTS company_fittings (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    kind INT NOT NULL,
    x DOUBLE NOT NULL DEFAULT 0,
    z DOUBLE NOT NULL DEFAULT 0,
    turn INT NOT NULL DEFAULT 0,
    placed TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    KEY ix_company_fittings_company (company_id),
    CONSTRAINT fk_company_fittings_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

CREATE TABLE IF NOT EXISTS company_stock (
    fitting_id BIGINT NOT NULL,
    place INT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    price_cents BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (fitting_id, place),
    CONSTRAINT fk_company_stock_fitting FOREIGN KEY (fitting_id) REFERENCES company_fittings (id) ON DELETE CASCADE,
    CONSTRAINT ck_company_stock_amount CHECK (amount >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Things that wait somewhere for the company. place: 0 the town hall (a shop that was given up), 1 the harbour office (wholesale).
CREATE TABLE IF NOT EXISTS company_boxes (
    company_id BIGINT NOT NULL,
    place INT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    PRIMARY KEY (company_id, place, item),
    CONSTRAINT fk_company_boxes_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT ck_company_boxes_amount CHECK (amount >= 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Deliveries that are on their way. The row goes when the goods arrive.
CREATE TABLE IF NOT EXISTS company_orders (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    paid_cents BIGINT NOT NULL,
    ordered_at DATETIME NOT NULL,
    due_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    CONSTRAINT fk_company_orders_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Crates of an item bought wholesale on the last day that some were bought: for the daily limit.
CREATE TABLE IF NOT EXISTS company_bought (
    company_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    day VARCHAR(10) NOT NULL,
    crates INT NOT NULL,
    PRIMARY KEY (company_id, item),
    CONSTRAINT fk_company_bought_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Totals per Dutch day. npc_cents is also what the daily limits of the town people count with. Stays after a company is gone.
CREATE TABLE IF NOT EXISTS company_days (
    company_id BIGINT NOT NULL,
    day VARCHAR(10) NOT NULL,
    npc_cents BIGINT NOT NULL DEFAULT 0,
    player_cents BIGINT NOT NULL DEFAULT 0,
    sales INT NOT NULL DEFAULT 0,
    tax_cents BIGINT NOT NULL DEFAULT 0,
    wages_cents BIGINT NOT NULL DEFAULT 0,
    wholesale_cents BIGINT NOT NULL DEFAULT 0,
    rent_cents BIGINT NOT NULL DEFAULT 0,
    PRIMARY KEY (company_id, day)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Pay that the company could not pay at midnight. The row goes when it is paid.
CREATE TABLE IF NOT EXISTS company_owed (
    company_id BIGINT NOT NULL,
    account_id BIGINT UNSIGNED NOT NULL,
    day VARCHAR(10) NOT NULL,
    amount_cents BIGINT NOT NULL,
    PRIMARY KEY (company_id, account_id, day),
    CONSTRAINT fk_company_owed_company FOREIGN KEY (company_id) REFERENCES companies (id) ON DELETE CASCADE,
    CONSTRAINT fk_company_owed_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- The books: one row per thing that happened with money, written once. Stays after a company is gone.
CREATE TABLE IF NOT EXISTS company_ledger (
    id BIGINT NOT NULL,
    company_id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(20) NOT NULL,
    amount_cents BIGINT NOT NULL,
    tax_cents BIGINT NOT NULL DEFAULT 0,
    account_id BIGINT NOT NULL DEFAULT 0,
    detail VARCHAR(160) NOT NULL DEFAULT '',
    PRIMARY KEY (id),
    KEY ix_company_ledger_company (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What the town got: sales tax, rent and fees.
CREATE TABLE IF NOT EXISTS town_ledger (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    kind VARCHAR(20) NOT NULL,
    amount_cents BIGINT NOT NULL,
    company_id BIGINT NOT NULL DEFAULT 0,
    detail VARCHAR(160) NOT NULL DEFAULT '',
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
