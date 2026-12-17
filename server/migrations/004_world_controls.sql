-- CityGame database, version 4: admin control of the clock and the weather. Only adds two columns to world_state with
-- defaults that keep today's behaviour (no storm, the clock runs). Every statement can run again.

-- storm: 1 while an admin has set a storm (it also rains then). clock_frozen: 1 while the clock stands still at time_of_day.
ALTER TABLE world_state
    ADD COLUMN IF NOT EXISTS storm TINYINT(1) NOT NULL DEFAULT 0,
    ADD COLUMN IF NOT EXISTS clock_frozen TINYINT(1) NOT NULL DEFAULT 0;
