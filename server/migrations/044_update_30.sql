-- CityGame database, version 44 (update 30). Adds columns and tables, and does one thing with what is there: part 3 gives the first supermarket back and pays
-- its owner. Every statement can run again: the row in shop_releases says what was paid, so nothing is ever paid twice.
--
-- Going back: stop the new server and start the old one; it does not know the new columns and tables and leaves them alone. To the old server the first
-- supermarket is empty and belongs to nobody. The money that was paid out stays with the owner; shop_releases says how much it was.

-- 1: drew a weapon or committed a crime, so not left alone any more, however new. Everybody who is here already keeps what the minutes say.
ALTER TABLE citizen_life ADD COLUMN IF NOT EXISTS unprotected TINYINT(1) NOT NULL DEFAULT 0;

-- 2: what the dealer at the docks has (rounds by the box), and how much was sold with less weight the longer ago it was.
CREATE TABLE IF NOT EXISTS dock_stock (
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    demand DOUBLE NOT NULL,
    restocked_at DATETIME NOT NULL,
    PRIMARY KEY (item)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- What he gets for somebody who asked for it and paid. Gone when they took it.
CREATE TABLE IF NOT EXISTS dock_requests (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    item VARCHAR(40) NOT NULL,
    amount INT NOT NULL,
    paid_cents BIGINT NOT NULL,
    ready_at DATETIME NOT NULL,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 3: the first supermarket of the game (Noordergracht 35), which was claimed with a sign for testing. It becomes a shop for rent like the others. The owner gets
-- the money of the shop and what the goods in it cost on the bank account. Stolen notes in the drawer (crime_drawers, company_id 0) are in no account; the owner
-- gets them in cash, and as much of that cash is stolen as before. A shop without an owner pays to the town, and its drawer stays as it is.
CREATE TABLE IF NOT EXISTS shop_releases (
    shop_id VARCHAR(40) NOT NULL,
    owner_account_id BIGINT NULL,
    funds_cents BIGINT NOT NULL,
    stock_cents BIGINT NOT NULL,
    stolen_cents BIGINT NOT NULL,
    released_at DATETIME NOT NULL,
    paid TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (shop_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

INSERT INTO shop_releases (shop_id, owner_account_id, funds_cents, stock_cents, stolen_cents, released_at, paid)
SELECT s.shop_id, s.owner_account_id, s.funds_cents,
    CAST(s.box_count AS SIGNED) * s.box_unit_cost_cents + COALESCE((SELECT SUM(CAST(p.stock AS SIGNED) * p.unit_cost_cents) FROM shop_slots p WHERE p.shop_id = s.shop_id), 0),
    IF(s.owner_account_id IS NULL, 0, COALESCE((SELECT SUM(d.cents) FROM crime_drawers d WHERE d.company_id = 0), 0)), UTC_TIMESTAMP(), 0
FROM shops s WHERE s.shop_id = 'supermarket'
ON DUPLICATE KEY UPDATE owner_account_id = IF(paid = 1, shop_releases.owner_account_id, VALUES(owner_account_id)), funds_cents = IF(paid = 1, shop_releases.funds_cents, VALUES(funds_cents)),
    stock_cents = IF(paid = 1, shop_releases.stock_cents, VALUES(stock_cents)), stolen_cents = IF(paid = 1, shop_releases.stolen_cents, VALUES(stolen_cents));

-- The rows that the payment needs, when they are not there yet.
INSERT IGNORE INTO wallets (account_id) SELECT owner_account_id FROM shop_releases WHERE paid = 0 AND owner_account_id IS NOT NULL;
INSERT IGNORE INTO crime_people (account_id, dirty_cents, safe_until, tied_until, tied_by, kills, wash_day, wash_cents, guns_day, guns)
SELECT owner_account_id, 0, NULL, NULL, 0, 0, '', 0, '', 0 FROM shop_releases WHERE paid = 0 AND owner_account_id IS NOT NULL AND stolen_cents > 0;
INSERT IGNORE INTO shops (shop_id, last_changed) SELECT 'government', UTC_TIMESTAMP() FROM shop_releases WHERE paid = 0 AND owner_account_id IS NULL;

-- The payment, the empty shop and the mark that it was paid are one statement each, so they happen together or not at all.
UPDATE shop_releases r
JOIN shops s ON s.shop_id = r.shop_id
JOIN wallets w ON w.account_id = r.owner_account_id
LEFT JOIN crime_people c ON c.account_id = r.owner_account_id
SET w.bank_cents = w.bank_cents + r.funds_cents + r.stock_cents, w.cash_cents = w.cash_cents + r.stolen_cents, c.dirty_cents = c.dirty_cents + r.stolen_cents,
    s.funds_cents = 0, s.owner_account_id = NULL, s.box_item = '', s.box_count = 0, s.box_unit_cost_cents = 0, s.last_changed = UTC_TIMESTAMP(), r.paid = 1
WHERE r.shop_id = 'supermarket' AND r.paid = 0;

UPDATE shop_releases r
JOIN shops s ON s.shop_id = r.shop_id
JOIN shops g ON g.shop_id = 'government'
SET g.funds_cents = g.funds_cents + r.funds_cents + r.stock_cents, g.last_changed = UTC_TIMESTAMP(),
    s.funds_cents = 0, s.box_item = '', s.box_count = 0, s.box_unit_cost_cents = 0, s.last_changed = UTC_TIMESTAMP(), r.paid = 1
WHERE r.shop_id = 'supermarket' AND r.paid = 0 AND r.owner_account_id IS NULL;

-- What was paid for is gone now: the goods, and the notes in the drawer that went to the owner.
UPDATE shop_slots p JOIN shop_releases r ON r.shop_id = p.shop_id AND r.paid = 1 SET p.item = '', p.stock = 0, p.price_cents = 0, p.unit_cost_cents = 0, p.last_changed = UTC_TIMESTAMP();
DELETE d FROM crime_drawers d JOIN shop_releases r ON r.shop_id = 'supermarket' AND r.paid = 1 AND r.owner_account_id IS NOT NULL WHERE d.company_id = 0;

-- In the money log, once.
INSERT INTO money_log (at, from_account, from_kind, to_account, to_kind, amount_cents, reason)
SELECT r.released_at, 'shop:supermarket', 'bank', IF(r.owner_account_id IS NULL, 'shop:government', CONCAT('account:', r.owner_account_id)), 'bank', r.funds_cents, 'Noordergracht 35 given back: money of the shop'
FROM shop_releases r WHERE r.paid = 1 AND r.funds_cents > 0 AND NOT EXISTS (SELECT 1 FROM money_log m WHERE m.reason = 'Noordergracht 35 given back: money of the shop');
INSERT INTO money_log (at, from_account, from_kind, to_account, to_kind, amount_cents, reason)
SELECT r.released_at, 'external', 'bank', IF(r.owner_account_id IS NULL, 'shop:government', CONCAT('account:', r.owner_account_id)), 'bank', r.stock_cents, 'Noordergracht 35 given back: value of the goods'
FROM shop_releases r WHERE r.paid = 1 AND r.stock_cents > 0 AND NOT EXISTS (SELECT 1 FROM money_log m WHERE m.reason = 'Noordergracht 35 given back: value of the goods');
INSERT INTO money_log (at, from_account, from_kind, to_account, to_kind, amount_cents, reason)
SELECT r.released_at, 'external', 'cash', CONCAT('account:', r.owner_account_id), 'cash', r.stolen_cents, 'Noordergracht 35 given back: stolen notes'
FROM shop_releases r WHERE r.paid = 1 AND r.stolen_cents > 0 AND NOT EXISTS (SELECT 1 FROM money_log m WHERE m.reason = 'Noordergracht 35 given back: stolen notes');
