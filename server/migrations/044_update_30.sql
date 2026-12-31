-- CityGame database, version 44 (update 30). Only adds columns and tables; nothing that is there changes or goes away in this file, so an older server
-- keeps working on a database that has this. Every statement can run again.
--
-- Going back: stop the new server and start the old one; it does not know the new columns and tables and leaves them alone.

-- 1: drew a weapon or committed a crime, so not left alone any more, however new. Everybody who is here already keeps what the minutes say.
ALTER TABLE citizen_life ADD COLUMN IF NOT EXISTS unprotected TINYINT(1) NOT NULL DEFAULT 0;
