-- CityGame database, version 6: parts that came off a car and the brand app's auto-unlock. Only adds two columns to vehicles
-- with defaults that mean "nothing missing" and "off". No existing row or column changes. Every statement can run again.

-- missing_parts: one bit per part that fell off (see VehicleLooseParts). auto_unlock: 1 while the owner switched it on in the app.
ALTER TABLE vehicles
    ADD COLUMN IF NOT EXISTS missing_parts INT UNSIGNED NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS auto_unlock TINYINT(1) NOT NULL DEFAULT 0;
