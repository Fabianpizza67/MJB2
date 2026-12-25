-- CityGame database, version 35: room for the condition of every window of a car. Only wider text columns; what is stored stays the same, and an older
-- server keeps working on a database that has it (it reads the parts it knows and stores those again). Every statement can run again.
--
-- Going back needs nothing.

ALTER TABLE vehicles MODIFY damage VARCHAR(160) NOT NULL DEFAULT '';
