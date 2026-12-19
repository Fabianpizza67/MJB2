-- CityGame database, version 8: a car's engine can be broken after a rollover, until a garage repairs it. Only adds one column to
-- vehicles with a default that means "the engine works". No existing row or column changes. The statement can run again.

ALTER TABLE vehicles
    ADD COLUMN IF NOT EXISTS engine_broken BOOLEAN NOT NULL DEFAULT 0;
