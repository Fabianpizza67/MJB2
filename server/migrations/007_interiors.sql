-- CityGame database, version 7: what the inside of a car is made of, and how wide a character is. Only adds one column to vehicles
-- and one to characters, with defaults that mean "the standard interior of this model" and "100 %". No existing row or column changes.
-- Every statement can run again.

-- interior: "seat,seat colour,trim,dashboard colour,ambient colour,ambient brightness,ambient on" (see CarInterior). Empty = standard.
ALTER TABLE vehicles
    ADD COLUMN IF NOT EXISTS interior VARCHAR(64) NOT NULL DEFAULT '';

-- body_width: percent, 80 to 125.
ALTER TABLE characters
    ADD COLUMN IF NOT EXISTS body_width TINYINT UNSIGNED NOT NULL DEFAULT 100;
