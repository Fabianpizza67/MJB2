-- CityGame database, version 49 (update 35): what is left of the tyres of every car, in percent, front and rear apart. Only adds two columns to vehicles, and every
-- car that is there already starts with new tyres (100). No money and no other column is touched. Every statement can run again.
--
-- Going back: stop the new server, start the old one. Nothing has to be run first: an older server does not know the two columns and leaves them alone, and a car it
-- adds gets new tyres.

ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS tyre_front FLOAT NOT NULL DEFAULT 100;
ALTER TABLE vehicles ADD COLUMN IF NOT EXISTS tyre_rear FLOAT NOT NULL DEFAULT 100;
