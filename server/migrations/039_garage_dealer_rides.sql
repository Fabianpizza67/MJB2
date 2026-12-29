-- Build 24: tuning, garages, car dealers, rides and things in the boot of a car.
--
-- Only adds: one column and new tables. Nothing that exists is changed or removed, so the server of build 23 also runs on this database.
-- When the server goes back to build 23, money that waits in the account "furniture-orders" for garage work, tows and test drives stays there until build 24 runs again.
-- Let the new server start once and stop it normally before going back, so that nothing is half done.

ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS tuning VARCHAR(64) NOT NULL DEFAULT '';
