-- CityGame database, version 3: cars, car keys and simple items (repair kits). Only adds tables; nothing existing
-- changes. Every statement can run again.

-- Every car in the world. Cars never despawn: the server spawns all of them again where they were parked. The plate is
-- unique and the owner's citizen number is kept with the car (the account link can be empty for cars an admin made).
CREATE TABLE IF NOT EXISTS vehicles (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    owner_account_id BIGINT UNSIGNED NULL,
    owner_citizen CHAR(9) NULL,
    model VARCHAR(40) NOT NULL,
    plate CHAR(8) NOT NULL,
    paint TINYINT UNSIGNED NOT NULL DEFAULT 0,
    pos_x FLOAT NOT NULL,
    pos_y FLOAT NOT NULL,
    pos_z FLOAT NOT NULL,
    yaw FLOAT NOT NULL,
    fuel_litres FLOAT NOT NULL DEFAULT 0,
    charge_kwh FLOAT NOT NULL DEFAULT 0,
    locked TINYINT(1) NOT NULL DEFAULT 1,
    damage VARCHAR(64) NOT NULL DEFAULT '',
    created_at DATETIME NOT NULL,
    last_saved_at DATETIME NOT NULL,
    UNIQUE KEY uq_vehicles_plate (plate),
    KEY ix_vehicles_owner (owner_account_id),
    KEY ix_vehicles_citizen (owner_citizen),
    CONSTRAINT fk_vehicles_owner FOREIGN KEY (owner_account_id) REFERENCES accounts (id) ON DELETE SET NULL
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Car keys: whoever holds the key may lock, unlock and drive the car. One key per car for now.
CREATE TABLE IF NOT EXISTS vehicle_keys (
    id BIGINT UNSIGNED NOT NULL PRIMARY KEY,
    vehicle_id BIGINT UNSIGNED NOT NULL,
    holder_account_id BIGINT UNSIGNED NOT NULL,
    UNIQUE KEY uq_vehicle_keys_vehicle (vehicle_id),
    KEY ix_vehicle_keys_holder (holder_account_id),
    CONSTRAINT fk_vehicle_keys_vehicle FOREIGN KEY (vehicle_id) REFERENCES vehicles (id) ON DELETE CASCADE,
    CONSTRAINT fk_vehicle_keys_holder FOREIGN KEY (holder_account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;

-- Simple counted items an account owns (for now only repair kits).
CREATE TABLE IF NOT EXISTS account_items (
    account_id BIGINT UNSIGNED NOT NULL,
    item VARCHAR(40) NOT NULL,
    count INT NOT NULL,
    PRIMARY KEY (account_id, item),
    CONSTRAINT fk_account_items_account FOREIGN KEY (account_id) REFERENCES accounts (id) ON DELETE CASCADE
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4;
