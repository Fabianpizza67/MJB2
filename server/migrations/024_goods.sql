-- CityGame database, version 24: goods of companies know when they go off ("mark", minutes since the start of 2026; 0 = never, or from before this
-- version: the server gives those a fresh number). Adds two columns. No existing row changes or goes away, and an older server keeps working on a
-- database that has this. Every statement can run again.
--
-- Going back: start the old server. Items it does not know (new kinds of food, things with stars like "tomato.2") are not shown there and their places
-- can be used for something else, so they can be gone afterwards. If the columns must really go, by hand and after a backup:
--   ALTER TABLE company_stock DROP COLUMN mark;
--   ALTER TABLE company_boxes DROP COLUMN mark;

ALTER TABLE company_stock ADD COLUMN IF NOT EXISTS mark INT NOT NULL DEFAULT 0;
ALTER TABLE company_boxes ADD COLUMN IF NOT EXISTS mark INT NOT NULL DEFAULT 0;
