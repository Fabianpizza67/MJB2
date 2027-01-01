-- CityGame database, version 47 (update 33). Adds tables, and one column with a fixed value to home_pieces: no money and no furniture that is there already is touched.
-- Every statement can run again.
--
-- Going back: stop the new server and start the old one. It does not know the new tables and the new column and leaves them alone. A television that showed a channel
-- shows the channel of the town on the old server, and the channel again when the new server starts.

-- 1: channels of players. play_kind 0 = nothing, 1 = a recording, 2 = a web video; play_id says which. cut 1 = an admin stopped this channel.
CREATE TABLE IF NOT EXISTS tv_channels (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    name VARCHAR(60) NOT NULL,
    picture_id BIGINT NOT NULL DEFAULT 0,
    made_at DATETIME NOT NULL,
    play_kind TINYINT NOT NULL DEFAULT 0,
    play_id BIGINT NOT NULL DEFAULT 0,
    play_again TINYINT(1) NOT NULL DEFAULT 0,
    play_since DATETIME NULL,
    cut TINYINT(1) NOT NULL DEFAULT 0,
    PRIMARY KEY (id),
    KEY tv_channels_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 2: recordings of shows: movements, actions and voices. The recording itself is the file recordings/<id>.show in the media folder of the server.
CREATE TABLE IF NOT EXISTS tv_recordings (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    channel_id BIGINT NOT NULL DEFAULT 0,
    name VARCHAR(60) NOT NULL DEFAULT '',
    seconds INT NOT NULL DEFAULT 0,
    bytes BIGINT NOT NULL DEFAULT 0,
    hash CHAR(64) NOT NULL DEFAULT '',
    made_at DATETIME NOT NULL,
    PRIMARY KEY (id),
    KEY tv_recordings_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 3: web videos. The link is only text until an admin fetches it. state 0 = sent in, 1 = being fetched, 2 = fetched and waiting to be looked at, 3 = approved,
-- 4 = rejected (the file is deleted), 5 = fetching did not work. An approved video is the file videos/<id>.<ending> in the media folder, with this hash.
CREATE TABLE IF NOT EXISTS tv_videos (
    id BIGINT NOT NULL,
    account_id BIGINT NOT NULL,
    name VARCHAR(60) NOT NULL DEFAULT '',
    link VARCHAR(600) NOT NULL DEFAULT '',
    state TINYINT NOT NULL DEFAULT 0,
    ending VARCHAR(8) NOT NULL DEFAULT '',
    seconds INT NOT NULL DEFAULT 0,
    bytes BIGINT NOT NULL DEFAULT 0,
    hash CHAR(64) NOT NULL DEFAULT '',
    note VARCHAR(200) NOT NULL DEFAULT '',
    sent_at DATETIME NOT NULL,
    decided_at DATETIME NULL,
    PRIMARY KEY (id),
    KEY tv_videos_account (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 4: reports. kind 0 = a channel, 1 = a recording, 2 = a web video. seen: what was on at that moment.
CREATE TABLE IF NOT EXISTS tv_reports (
    id BIGINT NOT NULL,
    at DATETIME NOT NULL,
    reporter_id BIGINT NOT NULL,
    kind TINYINT NOT NULL DEFAULT 0,
    about_id BIGINT NOT NULL,
    owner_id BIGINT NOT NULL DEFAULT 0,
    reason VARCHAR(200) NOT NULL DEFAULT '',
    seen VARCHAR(200) NOT NULL DEFAULT '',
    is_open TINYINT(1) NOT NULL DEFAULT 1,
    PRIMARY KEY (id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 5: who may not broadcast for a while, and how many reports somebody made on a day.
CREATE TABLE IF NOT EXISTS tv_people (
    account_id BIGINT NOT NULL,
    banned_until DATETIME NULL,
    day VARCHAR(10) NOT NULL DEFAULT '',
    reports INT NOT NULL DEFAULT 0,
    PRIMARY KEY (account_id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- 6: a television can show a channel. 0 = the channel of the town, or the camera in link_id.
ALTER TABLE home_pieces ADD COLUMN IF NOT EXISTS channel_id BIGINT NOT NULL DEFAULT 0;
