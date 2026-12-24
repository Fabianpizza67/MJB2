-- CityGame database, version 27: kitchens of companies: how dirty they are, how they sell, and who knows which recipe. Only new tables. No existing row
-- changes or goes away, and an older server keeps working on a database that has this. Every statement can run again.
--
-- Going back: start the old server. It does not know the new fittings (oven, fridge and so on): they stay in the table and are not shown. If the new
-- tables must really go, by hand and after a backup:
--   DROP TABLE company_kitchens, company_recipes, person_recipes;

-- dirt: 0 to 100. ways: 1 tables with waiters, 2 orders by phone. inspected_at: the last visit of the food inspector.
CREATE TABLE IF NOT EXISTS company_kitchens (
    company_id BIGINT NOT NULL,
    dirt INT NOT NULL DEFAULT 0,
    ways INT NOT NULL DEFAULT 0,
    inspected_at DATETIME NULL,
    PRIMARY KEY (company_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Recipes that the boss shares with everybody who works there.
CREATE TABLE IF NOT EXISTS company_recipes (
    company_id BIGINT NOT NULL,
    recipe VARCHAR(40) NOT NULL,
    PRIMARY KEY (company_id, recipe)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Recipes that somebody found or bought.
CREATE TABLE IF NOT EXISTS person_recipes (
    account_id BIGINT NOT NULL,
    recipe VARCHAR(40) NOT NULL,
    found_at DATETIME NOT NULL,
    PRIMARY KEY (account_id, recipe)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
