-- CityGame database, version 48 (update 34). Adds two columns with a fixed value to crates: no money, no goods and no furniture that is there already is touched.
-- Every statement can run again.
--
-- The new server does the rest itself at its first start, in one stored change: what lay in the storage of the town, in the storage crates and boxes of companies and at
-- the gates of the fields becomes crates at the front door of its owner. That change empties the old places, so it can only happen once.
--
-- Going back: the old server does not know the two new columns and leaves them alone, but it also does not know that furniture can be in a crate. After the new server
-- ran, go back with the backup that was made just before the update, not with the old program on the new data.

-- 1: since when a crate stands outside (NULL = it does not, or it waits for its owner), and the piece of furniture that is packed in it (0 = none), with its colours and what is in it.
ALTER TABLE crates ADD COLUMN IF NOT EXISTS out_at DATETIME NULL;
ALTER TABLE crates ADD COLUMN IF NOT EXISTS piece_id BIGINT NOT NULL DEFAULT 0;
