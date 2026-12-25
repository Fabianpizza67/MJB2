-- CityGame database, version 31: pay that was owed before companies could close for it. Adds one column. No existing row changes or goes away, and an
-- older server keeps working on a database that has this. The statement can run again.
--
-- Going back: start the old server, it does not look at this column. If it must really go, by hand and after a backup:
--   ALTER TABLE companies DROP COLUMN owed_from;

-- owed_from: a day like 2026-12-25. Debts from before that day count from that day on. The server fills it in once, at the first start with roles, for a
-- company that owes pay at that moment; so its boss gets the same three days as everybody. Empty for all other companies.
ALTER TABLE companies
    ADD COLUMN IF NOT EXISTS owed_from VARCHAR(10) NOT NULL DEFAULT '';
