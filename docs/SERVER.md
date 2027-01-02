# The online server

How the pieces fit:

```
player --> your router --> nginx host --> VM (game server + MariaDB)
           TCP 443          HTTPS  -> VM port 8080 TCP   (register and log in)
           UDP 7790         stream -> VM port 7790 UDP   (the game)
```

The VM has no HTTPS and no certificates; your nginx does that. Replace these words below:
`GAME-DOMAIN` (your subdomain), `VM-LAN-IP` and `NGINX-LAN-IP` (addresses in your home network).

## 1. Once: fill in your domain

Open `Assets/_Game/Net/ServerEndpoint.cs` and change `CHANGE-ME` in the `Domain` line to your subdomain. Then build:

- `City/Build/Linux Dedicated Server` makes `Builds/Server`
- `City/Build/Client Windows` (and Mac, Linux) makes the game for players

## 2. The VM

Debian 12 or newer, or Ubuntu 22.04 or newer. 1 core and 4 GB or more is fine. Give it a fixed LAN address.

Copy two folders to the VM, from the project folder on your PC:

```
scp -r server you@VM-LAN-IP:server
scp -r Builds/Server you@VM-LAN-IP:build
```

Then on the VM:

```
sudo bash server/setup-vm.sh
sudo bash server/update-server.sh build
```

`setup-vm.sh` asks for the LAN address of your nginx host. It installs MariaDB, makes the database, a random
database password (only in `/etc/cityserver/database.env`, readable by root), the service, the firewall and the
nightly backup. Running it again is safe, also to change the nginx address. The script `update-server.sh` ends with
"The new version is running".

The firewall only lets in: SSH, and from the nginx host the login port (8080 TCP) and the game port (7790 UDP).

## 3. nginx

Pick a or b.

### a. Nginx Proxy Manager

1. Hosts, Proxy Hosts, Add: domain `GAME-DOMAIN`, scheme `http`, forward to `VM-LAN-IP`, port `8080`.
   Leave "Websockets Support" and "Cache Assets" off.
2. Tab SSL: request a new Let's Encrypt certificate and turn on "Force SSL".
3. Hosts, Streams, Add: incoming port `7790`, forward to `VM-LAN-IP`, port `7790`, UDP on, TCP off.
4. If Nginx Proxy Manager runs in Docker, publish the port too: add `7790:7790/udp` to its ports and start it again.

### b. Plain nginx

In the `http { }` part (for example `/etc/nginx/conf.d/game.conf`):

```nginx
server {
    listen 443 ssl;
    server_name GAME-DOMAIN;

    ssl_certificate     /etc/letsencrypt/live/GAME-DOMAIN/fullchain.pem;
    ssl_certificate_key /etc/letsencrypt/live/GAME-DOMAIN/privkey.pem;

    client_max_body_size 8k;

    location / {
        proxy_pass http://VM-LAN-IP:8080;
        proxy_set_header Host $host;
        proxy_set_header X-Real-IP $remote_addr;
        proxy_set_header X-Forwarded-For $proxy_add_x_forwarded_for;
        proxy_read_timeout 30s;
    }
}
```

At the top level of `/etc/nginx/nginx.conf`, next to `http { }` and not inside it
(on Debian first: `sudo apt install libnginx-mod-stream`):

```nginx
stream {
    server {
        listen 7790 udp;
        proxy_pass VM-LAN-IP:7790;
        proxy_timeout 60s;
        # Do not set proxy_responses: the server keeps sending, so the number of answers has no limit.
    }
}
```

Then `sudo nginx -t` and `sudo systemctl reload nginx`.

## 4. Router and Cloudflare

- Router: forward UDP 7790 to the nginx host. TCP 443 also goes there (probably already done). Nothing goes to the VM.
- Cloudflare: an A record for `GAME-DOMAIN` to your public address, set to **DNS only** (grey cloud). Cloudflare's
  proxy does not carry the game's UDP traffic.

## 5. Check that it works

1. Open `https://GAME-DOMAIN/health` in a browser. You should see `{"ok":true}`.
2. Register and log in with the game.
3. The server log shows `First game connection arrived over UDP` and then `<name> joined`.

Make yourself admin: `sudo cityserver-console setadmin YourName true`

## 6. Daily use (on the VM)

| What | Command |
|---|---|
| Is it running | `systemctl status cityserver` |
| Read the log | `journalctl -u cityserver -f` |
| Older log files | `/var/log/cityserver` |
| Type server commands | `sudo cityserver-console` (Ctrl+C leaves, the server goes on) |
| One command | `sudo cityserver-console list` |
| Stop and start | `sudo systemctl stop cityserver` and `start` (stopping saves everything) |
| New version | on the VM `rm -rf build`, copy the new build like in step 2, then `sudo bash server/update-server.sh build` (makes a backup first) |
| Backup now | `sudo cityserver-backup` |
| Show backups | `sudo bash server/restore-backup.sh` |
| Put a backup back | `sudo bash server/restore-backup.sh <file>` |
| Change settings | `sudo nano /opt/cityserver/game/server.config.json`, then `sudo systemctl restart cityserver` |
| Change the game port | change `game_port` as above, then run `setup-vm.sh` again (it keeps your settings, opens the new port and restarts). Also change `ServerEndpoint.cs`, the nginx stream and the router |

Backups are made every night at 04:00 in `/var/backups/cityserver`; the newest 7 are kept. They are on the same VM, so
also copy them somewhere else now and then.

Console commands: `help`, `list`, `kick <name> [reason]`, `ban <name> <30m|12h|2d|perm> <reason>`,
`banip <ip> <time> <reason>`, `unban <name or ip>`, `setadmin <name> true|false`, `say <message>`, `save`, `stop`.
After `stop` the server stays off until `sudo systemctl start cityserver`.
Admins have the same in the game under F10 (without `banip`, `setadmin`, `say`, `save` and `stop`).

### Invites

A new account needs an invite code. Accounts that exist keep working and never need one.

| Command | What it does |
|---|---|
| `makeinvite [uses] [days or never] [note]` | makes a code; without numbers it has 1 use and 7 days (`makeinvite 5 14 football friends`) |
| `listinvites` / `listinvites all` | the codes that still work / also the old ones. Only the last 4 characters are shown, because the console is also written to the log |
| `cancelinvite <code or its last 4>` | nobody can use the code any more; accounts made with it stay |
| `setinviter <name>` / `removeinviter <name>` | this player may make codes in the game (F10) / not any more. Their codes keep working until you cancel them |
| `whoinvited <name>` | who invited this player and whom they invited |

In the game, admins have the tab "Invites" under F10, with the whole codes, a Copy button and the inviters. An inviter only gets that tab, with only
their own codes. A name can be a username or a character name.

The numbers are in `server.config.json` (a file without them uses the defaults), and `reloadconfig` reads them again without a restart:
`inviter_max_active_invites` (10), `inviter_max_uses_per_invite` (5) and `inviter_max_expiry_days` (30) for inviters, admins have no limits;
`invite_wrong_tries` (10), `invite_wrong_window_minutes` (10) and `invite_wrong_block_minutes` (15): after so many wrong codes in that time, an address has to wait.

Who made, cancelled and used a code is in the admin log, always with only the last 4 characters. Wrong codes are there too, with part of the address;
the whole address is in the login log.

This is game protocol 13 and migration `009_invites.sql` (run automatically at start): two new tables and two new columns in `accounts`. It changes no
existing data, and a protocol 12 server still runs on the database after it.

### Money

On the server console, and for admins in the game under F10, tab "Give / take money" (it asks you to confirm first):

| Command | What it does |
|---|---|
| `givemoney <name> <euros> [cash]` | puts money in the bank of a character, or with `cash` in their pocket |
| `takemoney <name> <euros> [cash]` | takes it away; a balance never goes below zero: when there is too little, nothing is taken and the answer says what they have |

`<name>` is the name of the character (`givemoney Jan de Vries 12.50`) or the username. It also works for players who are offline. When more
characters have the same name, the answer lists the usernames to choose from. Amounts are in euros and can have cents, with a point or a comma.
The most per command is `admin_money_max_euros` in `server.config.json` (default 1000000; a file without it uses that).
Every change is in the admin log (who, which character, how much, before and after) and the money log. Changes of the bank are also in the
player's bank app as "Admin". Players who are online see their new balance at once and the message "Admin adjusted your balance".

### Time of day and weather

| Command | What it does |
|---|---|
| `settime <HH:MM>` or `settime morning\|noon\|evening\|night` | moves the clock (09:00, 12:30, 17:30, 23:00); `settime` alone shows the time, the weather and the day |
| `freezetime` / `unfreezetime` | stops the clock where it is / lets it run on from there (a frozen clock stays frozen after `settime` and a restart) |
| `setweather clear\|rain\|storm` | changes the weather for everybody (a storm rains harder, darkens the sky, turns the streetlights on and flashes) |

In the game: F10, the "Time" and "Weather" rows of buttons (admins only). Every change is written to the admin log and saved
in `world_state` at once, so it survives a restart. Without commands the clock follows Amsterdam time. In development builds
F5 moves the clock 3 hours on and F8 switches rain on or off on the host.

Do not change money or shops in the database while the server runs: it keeps them in memory and would overwrite you. Use `givemoney` and `takemoney`.

### Cars

Car console commands (also in the game under F10, "Run car command"; every change is logged):

| Command | What it does |
|---|---|
| `spawncar <model> [paint 0-15] [owner name or -] [here or player name or x,y,z]` | a new car (4 m in front of a player, or at a point) |
| `removecar <plate>` | removes a car and its key (anyone inside is taken out first) |
| `settyres <plate> <0-100>` | what is left of the tyres, in percent (100 = new) |
| `repaircar <plate>` / `refuel <plate>` | repairs everything, also missing parts, worn tyres and a broken engine / fills the tank and battery |
| `detachpart <plate> <part>` | takes a part off: `front_bumper`, `rear_bumper`, `hood`, `boot`, `door_front_left`, `door_front_right`, `door_rear_left`, `door_rear_right`, `mirror_left`, `mirror_right` |
| `restoreparts <plate>` | puts all missing parts back; the damage stays |
| `listcars [owner name]` | plate, model, owner, place, fuel and condition |
| `setplate <plate> <new plate>` | a new plate (format `XX-999-X`, must be free) |
| `teleportcar <plate> <player name or x,y,z>` | moves a car (takes everybody out first); a car that lies on its roof comes back on its wheels |
| `lockcar <plate> true or false` | locks or unlocks |
| `setinterior <plate> <part> <value>` | changes the inside of a car; parts are `seat`, `seatcolour`, `trim`, `dash`, `ambient`, `brightness` and `light`. `setinterior <plate> standard` puts the normal interior back, `setinterior <plate>` shows it |
| `reloadconfig` | reads `vehicles.config.json` again and sends it to everybody |

Models: `zeppa_uno`, `orvik_e`, `lindro_familia`, `lindro_sedan`, `corvane_eq`, `astrel_terra`, `velcore_fulmine`, `politie`, `corvane_halden`.

Settings in `server.config.json`:
- `min_handling_level` (1-5, default 1): the lowest handling level drivers may use. 1 is the most help, 5 a raw simulation;
  players who chose a lower level drive at this one.
- `vehicle_warning_count` (default 150): a warning is written to the log when the server holds more cars than this.

The car numbers (speeds, prices of fuel, charging, repairs and kits, cars per player, damage) are in `vehicles.config.json`
next to `server.config.json`. `update-server.sh` makes it from `vehicles.config.example.json` (the same numbers as the
defaults) when it is missing, and keeps it at later updates. The server cannot write in its own folder, so without the file it
logs "could not be read" and uses the defaults. To change the numbers: edit `/opt/cityserver/game/vehicles.config.json` with sudo,
then type `reloadconfig` (no restart needed). A file with mistakes is refused and the log says why; the old numbers stay.

Since version 3 the file also has `brands` (each brand has a phone app), `loose_parts` (when parts come off and what they cost) and, per model,
`screen` (none, small, centre, big or wide), `driver_display` and `driver_map`. An older file keeps working: what it does not have yet comes from the
defaults. To change these, copy the new blocks from `vehicles.config.example.json` into your file and set `"version": 3`.
Version 4 adds `seatbelt_injury_factor` to `damage`: what is left of a crash injury when somebody wears a seatbelt (0.4 = 40 %, 1 = the belt does
nothing). A version 3 file keeps working and uses 0.4.

Version 5 (game protocol 11) changes how cars drive:
- per model: `stop_from_100_m` (stopping distance in metres from 100 km/h on dry asphalt) and the gearbox numbers (gear ratios, final drive, redline);
- `handling_levels`: how the brakes may lock (`lock_seconds`, `lock_grip`, `stop_factor`) and how easily a car rolls over (`tip_margin` for steering:
  lower tips sooner; `flip_side_kmh` for a hit from the side);
- `rollover`: from which speed a roll breaks the engine (`engine_breaks_kmh`, or `damaged_engine_breaks_kmh` when the engine is below
  `damaged_engine_below` %), the damage of a roll, and how long pushing back takes (`push_seconds` alone, never under `push_min_seconds`, at most `push_helpers` people count);
- `economy`: `engine_repair_cents` (extra for a broken engine at the garage) and `mechanic_cents` (extra when the mechanic comes to the car);
- `damage` and `loose_parts`: small bumps do nothing (`min_impact_kmh` 25).

A file from before version 5 keeps working: your prices and the numbers for people who are hit stay, and the driving, braking, gearbox and crash numbers
above come from the defaults. They are not written into your file. To change them, copy the new blocks from `vehicles.config.example.json` and set `"version": 5`.

Version 6 (game protocol 12) adds `boot_litres` per model, a `price_cents` for every model (shown nowhere and charged nowhere yet), the screen
kind `wide`, and the model `corvane_halden`. **You do not have to edit your file.** A model that is missing from your `vehicles.config.json` is used with
the numbers of `vehicles.config.example.json` (they are built into the server), and the log says so at the start and at `reloadconfig`. That also means
that a model cannot be taken out of the game by deleting it from the file. The file itself is never changed.
Protocol 12 has no database migration: the newest one is still 008. Clients of protocol 11 are refused, so server and clients have to be replaced together.

Cars are stored in the tables `vehicles`, `vehicle_keys` and `account_items` (migration `003_vehicles.sql`, run automatically
at start). Migration `006_car_parts.sql` adds two columns to `vehicles`: the missing parts and auto-unlock. It changes no existing data.
Migration `007_interiors.sql` adds the interior to `vehicles` and the body width to `characters` (100 % for everybody who exists). It also
changes no existing data. Migration `008_engine_broken.sql` adds one column to `vehicles`: whether the engine is broken (no for every existing car).
Like money, do not edit cars in the database while the server runs.

### Phones and health

These work from the console and, except `sethealth`, with buttons or the same line in the game under F10. Phone commands also work for players who are
offline; health commands only for players who are online. Everything is written to the admin log, also that a report was read.

| Command | What it does |
|---|---|
| `phone info <name>` | number, PIN on or off, lock, and whether texting is switched off |
| `resetphone <name>` | removes the PIN, the lock, silent mode, a texting pause and the app choices; texts, contacts and notes stay |
| `lockphone <name>` / `unlockphone <name>` | the phone cannot be used / works again |
| `reports` | the open chat reports, newest first |
| `report <id>` | one report with the last messages of that chat |
| `clearreport <id>` or `clearreport all` | a report is dealt with |
| `sethealth <name> <n>` | sets the health (0 = collapse) |
| `heal <name>` / `kill <name>` | full health / collapse at once (all cash carried is dropped) |

The numbers (text length and rate, notes, ringing time, when reports switch texting off, all damage, recovery, the time dropped cash stays) are in
`player.config.json` next to `server.config.json`. It works like `vehicles.config.json`: `update-server.sh` makes it from
`player.config.example.json` when it is missing and keeps it later, `reloadconfig` reads it again without a restart, and a file with a mistake
is refused with the reason in the log.

Phones are stored in `phones` and the `phone_*` tables, the bank history in `bank_transactions` (migration `005_phones_health.sql`, run automatically at start). The migration
only adds tables and columns. `characters.health` is saved together with the position. Do not edit these tables while the server runs.

Cash that lies on the ground is only in memory: when the server stops, it is gone.

### Voice chat

Voice goes over the normal game connection (its own small unreliable message). The server only passes packets on: it does not decode, store or
record anything. It works out for every listener which talkers they get: inside the range, the nearest ones first, not muted by that listener, not
muted by a moderator, and within the bandwidth limits. Phone calls are passed on only between the people in the call; a phone on speaker is also
heard by people within 4 metres of whoever holds it (counted in their nearest talkers).

The settings are in `server.config.json` (see `server.config.example.json`) and are read again by `reloadconfig`:

| Setting | Default | Meaning |
|---|---|---|
| `voice_enabled` | `true` | `false` switches all voice off, also in phone calls |
| `voice_range_m` | `25` | how far somebody can be heard (3 to 100 metres) |
| `voice_max_talkers_per_listener` | `8` | the most voices one player gets at once (1 to 16) |
| `voice_bitrate_cap` | `64000` | the most bits per second one talker may send; a listener gets this times the number of talkers |
| `group_call_max` | `8` | the most people in one phone call (2 to 32) |

Commands (console, or the F10 panel for admins; both are written to the admin log):

| Command | What it does |
|---|---|
| `voicemute <name> [minutes or perm]` | the player cannot be heard any more (default 60 minutes); stored in the database, so it holds after a restart and a new login |
| `voiceunmute <name>` | takes that away |
| `voicemarks <name>` | when an online player started and stopped talking (the last 12 marks) |

The log only has "started talking" and "stopped talking" lines. There is no recording and no sound clip anywhere. A report of a player's voice from
the player menu (key Y) goes into the same list as phone reports (`reports`, `report <id>`) with who, where, when and the last marks.

Migration `010_voice.sql` adds the table `voice_mutes`, the column `accounts.voice_muted_until` and the column `vehicles.handbrake`. It only adds, so an
older server keeps working on the same database. Players who muted somebody keep that after a restart.

### Apartments

Every account with a character gets one apartment by itself, at the first login on this version. Nothing has to be done after a deploy.

| Command | What it does |
|---|---|
| `apartments` | who lives where, and how many keys fit |
| `apartment give <name> [number]` | an apartment for an account: the first free one or this one |
| `apartment take <name or number>` | takes it away; the account gets a free one at its next login |
| `apartment reset <name or number>` | a new lock: all keys stop working and the owner gets a new one |
| `apartment open <number>` | opens the door, also when it is locked |

`<name>` is the username. The same is in the game under F10, tab "Apartments". All of it is in the admin log.

This is game protocol 15 and migration `011_apartments.sql` (run automatically at start). It only adds the tables `apartments` and `apartment_keys`.
**Going back:** put the old server program and the old clients back; a protocol 14 server keeps working on the same database and does not look at the
new tables. Nothing has to be removed. If you do want them gone: `DROP TABLE apartment_keys; DROP TABLE apartments;` and
`DELETE FROM schema_migrations WHERE number = 11;` (then everybody gets a new apartment when you go forward again, and copies are lost).

Live from 22 December 2026 until protocol 16 replaced it the same day. Rollback copies: see "Going back" under "Buying cars, stations and driving licences".

#### More apartments

There are 72. When they are all taken, the log says `WARNING: all 72 apartments are taken`; the player can play, but has no home. To make more: raise `floors`
of the building with kind `flats` in `tools/make_island.py`, run it (it writes `Resources/World/Island.json`), check `MaxDoors` in `DoorPlan.cs` (192
doors in all; every floor adds 24 apartments and its stairs doors), raise the protocol, and send out a new client and server together. Existing numbers stay the same, because
a new floor only adds numbers. `apartment take` on an account that never comes back also frees one.

### Things, food and the numbers of daily life

All numbers are in `life.config.json` next to the server (`/opt/cityserver/game/life.config.json`; `life.config.example.json` has the defaults): prices of the
cafe and the supermarket, hunger and thirst, the food bank, pay, fines and times. Change it, then restart the service. Amounts are in cents.

| Command | What it does |
|---|---|
| `items` | every kind of item, with the names for the commands below |
| `inventory <name>` | what somebody carries |
| `giveitem <name> <item> [number]`, `takeitem <name> <item> [number]` | give or take |
| `feed <name>` | not hungry and not thirsty any more |

### Jobs and daily pay

| Command | What it does |
|---|---|
| `jobs [name]` | who works where, or the jobs and hours of one player |
| `setjob <name> <job>` | `police`, `port`, `cafe`, `market` or `courier` |
| `clearjob <name> [job]` | takes one job away, or all |
| `forcepay <name>` | pays the work of today now; that day is then not paid again at midnight |
| `policechief [name or none]` | who is the chief of police, makes an officer the chief, or takes the title away |

All prices and pay are in [ECONOMY.md](ECONOMY.md). The pay goes to the bank at midnight Dutch time. A server that was off then pays the missed days at its next start, once.

### Police and law

| Command | What it does |
|---|---|
| `fines [name]` | unpaid fines, or all fines of one player |
| `refundfine <number>` | takes a fine back; a paid one is paid back |
| `records <name>`, `clearrecord <name>` | read or wipe a criminal record |
| `detentions` | who is in a cell |
| `sentence <name> <minutes> <reason>`, `release <name>` | prison, and out again |
| `crimes [name]` | the last crimes |

The same is in the game under F10, tabs "Items", "Jobs" and "Police and law". All of it is in the admin log.

This is game protocol 16 with migrations `012_items.sql`, `013_jobs.sql`, `014_law.sql` and `015_first_hour.sql` (run automatically at start). They only add
tables. **Going back:** put the old server program and the old clients back; a protocol 15 server keeps working on the same database. Repair kits that
were already moved to the pockets are not seen by the old server; the top of `012_items.sql` has the line that gives them back, and every file has the
`DROP TABLE` line for when you want the tables gone. Tried on a copy of the real database: the protocol 15 server runs on it.

Live from 22 December 2026 until protocol 17 replaced it on 23 December. Rollback copies: see "Going back" under "Buying cars, stations and driving licences".

`update-server.sh` throws its own `/opt/cityserver/game.old` away at every update. Move it to another name first when it has to stay.

### Companies and shops

| Command | What it does |
|---|---|
| `companies` | every company: owner, building, open or closed, money |
| `company <number or name>` | everything of one company, with its last bookings |
| `freezecompany`, `unfreezecompany <number or name>` | stops all trade and money of a company, or starts it again |
| `deletecompany <number or name>` | takes it away for good; the money goes to the owner, the building is free |
| `givecompany`, `takecompany <number or name> <euros>` | money in or out of its account |
| `closecompany <number or name>` | closes it now: building and people gone, its goods go to the auction for what it owes |
| `auctions` | the lots at the auction with the highest bids |
| `companyworkers <number or name>` | the town workers of a company: what they do, cost and still have to get |
| `stalls`, `freestall <number>` | the stalls of the market; takes one back, its goods go to the storage at the town hall |
| `townmoney [YYYY-MM-DD]` | one day in numbers: money from town people, wages, wholesale, rent and tax |
| `townrules` | the numbers that the town can change while the server runs |
| `townrule <name> <number or file>` | changes one, now and after a restart; `file` follows `life.config.json` again |
| `salestax <percent>` | the same for the sales tax (0 to 60) |

The same things are in F10: tabs "Companies", "Town rules", "Contracts", "Fields" and "Freight". The town rules are:

| Rule | What it is |
|---|---|
| `sales_tax_percent` | sales tax in every sale |
| `town_spend_euros`, `town_spend_shop_euros`, `town_spend_owner_euros` | the most that town people spend in a day: in all shops, in one, in all of one owner |
| `offline_customers_percent` | customers while the owner and all staff are offline (10) |
| `town_workers`, `town_worker_euros` | whether companies can hire town workers (1 or 0), and what a full day of them costs at least |
| `food_inspections` | visits of the food inspector to a kitchen per day |
| `courier_start` | what the courier of the town asks to start with, in cents |
| `harbour_buys` | how much the harbour buys a day, in percent of the normal number |

Rent and wages are paid at midnight Dutch time, also for the days a server was off (at most 31). Numbers in the block `company` of `life.config.json`:

| Setting | Default | What it is |
|---|---|---|
| `founding_cents`, `most_per_player` | 5000, 0 | price and number of companies of one player; 0 = as many as they like |
| `tax_percent` | 5 | sales tax in every sale; it goes to the account of the town. `salestax` and F10 "Town rules" change it for good |
| `rent_per_day_cents`, `rent_unpaid_days` | 2000, 3 | rent, days until a shop is closed; the goods then stand in crates at the door of the owner |
| `shelf_cents`, `register_cents`, `crate_cents`, `sign_cents`, `key_copy_cents` | 4000, 6000, 2500, 3000, 1000 | prices at the locksmith and hardware shop |
| `shelf_place_amount`, `crate_place_amount`, `max_price_cents` | 40, 100, 100000 | things in one place, highest price |
| `wholesale_percent` | 50 | part of the supermarket price |
| `wholesale_crate_items`, `wholesale_crates_per_day` | 20, 10 | size of a crate, crates per kind per company per day |
| `delivery_percent`, `delivery_minutes` | 5, 10 | delivery to the back of the shop |
| `npc_city_cents_per_day`, `npc_shop_cents_per_day` | 3000000, 60000 | the most that town people spend in a day: in all shops, in one new shop |
| `npc_shop_known_cents_per_day`, `npc_known_after_days` | 150000, 7 | the same for a shop that people know, and after how many days with customers that is |
| `npc_full_hours` | 1.5 | hours with somebody online in which a good shop sells all of that |
| `wage_cents`, `max_wage_cents`, `most_roles` | 6000, 50000, 8 | daily pay: the first proposal and the highest; roles per company |
| `wage_unpaid_days` | 3 | days that pay may stay owed before the company closes |
| `auction_hours`, `auction_lot_items` | 24, 60 | how long a lot can be bid on, things in one lot |
| `auction_start_percent`, `auction_step_percent` | 25, 5 | first price as part of the shop price, least step of a next bid |
| `npc_owner_cents_per_day`, `npc_star_percent` | 250000, 30 | the most that town people spend in all companies of one owner; how many more of them come for each extra star |
| `offline_customers_percent`, `offline_after_minutes` | 10, 5 | customers in percent of normal when nobody of the company is online, and after how many minutes that starts |
| `vehicles`, `most_vehicles` | see the file, 10 | tractor, van and truck with their price and their rent per day; vehicles per company |
| `vehicle_loss_percent_per_day`, `vehicle_least_percent`, `vehicle_trade_percent` | 1, 30, 60 | value that a bought vehicle loses a day, the least it keeps, and the part of it that the dealer pays |
| `workers` | see below | the town workers |

**Town workers** (block `company.workers`) are people of the town who work for a company without a player: `day_cents` (9000, a full day costs at least this) and `over_best_role_percent` (125: always this much
dearer than the best paid role), `day_hours` (8), `offline_speed_percent` (50), `most_stock` (40, then they stop making it), `minutes_per_shelf`, `minutes_per_square`, `minutes_per_tree`, `minutes_per_feeding`,
`field_from_hour` and `field_until_hour`, and `recipes`: what they can make, from what, and in how many minutes. Only time in which there was something to do is paid.

The names `max_per_player` and `sales_tax_percent` of before build 15 do not count any more, so an old file does not keep the old limit of 3 and the old 9 %.
What `townrule` and `salestax` change is in the table `town_rules` and goes before the file.

### Contracts

| Command | What it does |
|---|---|
| `contracts [name]` | the last 50 contracts, of everybody or of one player |
| `contract <number>` | who signed it, and the whole text. Who looked is in the admin log |
| `deletecontract <number>` | takes it away for good; the paper copies cannot be read any more |

Numbers in the block `papers` of `life.config.json`: `most_drafts` (10, contracts one player is writing or that wait), `most_letters` (2000), `most_signers` (4), `archive_fee_cents` (1500, another
paper copy at the town hall), `open_days` (7, then a contract that not everybody signed is a draft again).

### Goods: what they are worth and when they go off

The block `goods` in `life.config.json` has one line per thing: `cents` (the most that town people pay for one star), `town` (they buy it in a shop), `import_percent` (what the harbour asks), `export_percent` and
`export_per_day` (what it pays, and for how many). A thing that is not in your file has the number from the game, so an older file keeps working. `star2_percent` and `star3_percent` say how much more better food is worth, and
`fridge_factor` how much longer food lasts in a fridge. The hours that food stays good are in `Resources/Life/Items.json` (`keeps`) and belong to the game, not to the server.

### Farms

| Command | What it does |
|---|---|
| `fields`, `field <number>` | all fifteen fields; one field with what lies at its gate |
| `growfield <number>` | makes what grows there ripe now |
| `freefield <number>` | gives it back to the town; the harvest goes to the storage of the company |

Numbers in the block `farm` of `life.config.json`:

| Setting | Default | What it is |
|---|---|---|
| `rent_per_day_cents`, `rent_unpaid_days`, `most_fields` | 500, 3, 6 | rent of a field, days until it goes back, fields per farm |
| `crops` | see the file | one line per crop, tree and animal: price, hours until it is ripe, how much it gives, hours until it rots (`ripe_hours`) and how well it grows in each month (100 = normal) |
| `rain_percent`, `storm_percent` | 125, 70 | how fast everything grows in the rain and in a storm |
| `fresh_part`, `good_growth_percent` | 0.5, 85 | one star more when it is harvested in this first part of the ripe hours, and one more when it grew at least this well |
| `work_slowest_kmh`, `work_fastest_kmh` | 0.5, 20 | a tool behind the tractor only works between these speeds |
| `most_cows`, `most_chickens`, `cow_feed_cents`, `chicken_feed_cents`, `feed_hours` | 4, 12, 300, 25, 24 | animals on one field, and their feed for so many hours |
| `mill_fee_cents` | 3 | what the windmill asks to make one flour |

### Kitchens

The block `kitchen`: prices of `worktop`, `oven`, `stove`, `fridge`, `table` and `mixer` (`..._cents`), the seconds of a step (`cut`, `mix`, `bake` and `cook_seconds`) and how close to the middle of the bar is perfect or
good (`perfect_seconds` 0.45, `good_seconds` 1.2), `recipe_cents` (7500, a recipe at the kitchen), dirt (`dirt_per_cooking`, `dirt_per_guest`, `clean_per_turn`), the inspector (`dirty_from` 60, `inspections_per_day` 1,
`fine_dirty_cents`, `fine_spoiled_cents`), guests (`table_extra_percent` 20, `guest_every_seconds`, `guest_waits_seconds`, `guest_eats_seconds`) and orders by phone (`phone_every_seconds`, `phone_waits_seconds`). Recipes
are in `Resources/Kitchen/Recipes.json` and belong to the game.

### Orders, crates and the harbour

| Command | What it does |
|---|---|
| `freights` | orders between companies that are not finished |
| `endfreight <number>` | ends one: all money goes back to where it belongs |
| `crates` | crates with goods, and where they are |

The money of an order and the guarantee of a driver wait in the account `shop:escrow` until the order is finished. Numbers in the block `freight`:

| Setting | Default | What it is |
|---|---|---|
| `crate_items`, `car_litres_per_crate` | 40, 220 | things in a crate; an ordinary car takes one crate for every so many litres of boot |
| `owner_hours`, `free_hours` | 1, 72 | how long only the owner may take a crate outside, and after how long it is for everybody; in between taking it is theft |
| `waste_hours` | 24 | spoiled goods that are for everybody are swept up after this long. Nothing else is ever cleared away |
| `hand_truck_cents`, `pallet_cart_cents` | 4500, 14000 | carts that move 4 and 10 crates at once |
| `buyer_percent` | 45 | what the yard pays for a crate, of what the things in it are worth |
| `break_damage`, `break_percent` | 14, 35 | damage in one hit from which crates break, and the chance for each crate |
| `most_offers`, `most_orders`, `most_order_items` | 30, 12, 400 | goods a company offers, orders that wait, things in one order |
| `answer_hours`, `fetch_hours`, `ride_minutes` | 24, 72, 45 | time to answer an order, to fetch it yourself, and for a driver |
| `unknown_worth_cents` | 1000 | the most of the guarantee for one thing without a known worth |
| `most_start_cents`, `most_km_cents`, `most_posted_cents` | 20000, 20000, 50000 | the most that a delivery company can ask, and that a posted delivery can pay |
| `courier_start_cents`, `courier_km_cents`, `courier_minutes`, `courier_minutes_per_km` | 3000, 1500, 30, 10 | price and time of the courier of the town |
| `export_most_percent` | 70 | the harbour never pays more than this part of what the same thing costs by the crate |

### The market

Seven stalls on the Marktplein, in the block `market`: `rent_per_day_cents` (400), `most_per_company` (1), `most_per_owner` (2), `place_amount` (30 things in one place), `from_hour` and `until_hour` (8 and 18; the same number
twice is all day), `seller_metres` (8, how near somebody of the company has to be) and `pull_percent` (80, how many customers come compared with a shop).

### Homes

| Command | What it does |
|---|---|
| `homes [name]`, `homeinfo <number>` | homes that are owned or rented; everything about one |
| `homemoney <name>` | score, loans, what is owed and what is in the storage |
| `pausecosts <name>`, `resumecosts <name>` | stops the rent and loans of somebody, and lets them go on. The days in between are free |
| `setscore <name> <300-850>` | the credit score |
| `takehome <number>` | ends the rent, or gives an owned home back to the town; everything goes to the storage |

The same is in F10 (tab "Homes") and, for looking, pausing and going on, under "Players" in the admin app from version 1.2. Numbers in the block `housing`:

| Setting | Default | What it is |
|---|---|---|
| `flat`, `row_house`, `detached` | see the file | `rent_cents` per day (500, 1000, 2500), `price_cents` (150000, 350000, 900000) and `most_pieces` of furniture (25, 40, 60) |
| `deposit_days`, `good_shape_dirt`, `dirt_deposit_percent`, `dirt_per_day` | 7, 35, 60, 6 | the deposit in days of rent; up to how dirty (0 to 100) all of it comes back; what a very dirty home costs; dirt per day |
| `sale_fee_percent`, `buy_back_percent` | 5, 70 | for the town at a sale between players; what the town pays for a home |
| `most_owned`, `most_rented_out`, `most_mates`, `most_price_percent` | 4, 3, 3, 1000 | limits per player and per home; the highest price in percent of what the town asks |
| `notice_days`, `viewing_minutes`, `visit_after_minutes`, `visit_minutes` | 3, 5, 60, 30 | ending a rent, viewings and visits of the landlord |
| `starter_hours` | 24 | when the starter apartment goes back |
| `loan_down_percent`, `loan_interest_percent`, `loan_days`, `loan_base_cents`, `loan_income_days` | 10, 5, 180, 150000, 60 | home loans |
| `score_start`, `score_day`, `score_late`, `score_seized` | 600, 2, 25, 120 | the credit score |
| `unpaid_days` | 2 | a home is lost at the midnight after this many unpaid days |
| `paint_cents`, `paper_cents`, `floor_cents`, `lock2_cents`, `lock3_cents`, `alarm_cents` | see the file | prices |
| `home_cook_stars`, `shower_percent`, `shower_minutes`, `fridge_times` | 1, 25, 45, 3 | living |
| `burglary_...` | see the file | waiting time after a burglary, the chance for a home whose owner is away, and the most things |

### Furniture companies

Numbers in the block `furniture`: `workbench_cents` (18000), `showroom_cents` (8000), the seconds of a step (`saw`, `weld` and `assemble_seconds`), `star2_points` and `star3_points` (2 and 2.7, the average of the steps, 3 is perfect), `showroom_amount` (3 on one place),
`material_items` (20 pieces of wood or metal in one crate), `most_orders_company` and `most_orders_customer` (20, 5), `order_hours` (72, then the money goes back), `pickup_hours` (168, then it is brought to the front door of the customer),
`harbour_percent` (160), `delivery_cents` (1500) and `delivery_minutes` (10). What wood and metal cost is in the block `goods`. The designs are in `Resources/Furniture/Designs.json` and belong to the game.

### Police of the town: how long a chase lasts

`town.escape_seconds` (25) and `town.hunt_seconds` (50) in `life.config.json`: somebody has escaped when no officer has seen them for the two together, 75 seconds. For serious crimes the second one counts one and a half times, so 100 seconds. Lower `hunt_seconds` for shorter chases; 0 is about as short as in build 15.

### Garages, car dealers, rides, 112 and boots

Blocks in `life.config.json`: `garage`, `dealers`, `rides`, `emergency` and `boot`. An older file without them uses the numbers of the game. All of them are in F10 too, tab "Money numbers". The town rules `loud_exhausts_allowed` and `dark_windows_allowed` are 0 (forbidden) or 1. `tunecar <plate> <part> <step>` changes a car for free; `closecompany` closes a garage or a car dealer.

### Trucks and freight

The block `haul` in `life.config.json` has every number: loads, pay, hire, time, theft, scales and the truck test. An older file without it uses the numbers of the game. All of them are in F10 too, tab "Money numbers".

- `haul` shows the jobs that are going on and what is hired out.
- `endhaul <player>` ends a job and gives the deposit back.
- `trucklicence <player> <give|take>` gives or takes a truck licence.
- `haulday <player> [euros]` shows or sets what somebody earned with freight today.

### The hospital and rides

The blocks `care` and `transport` in `life.config.json` are new, and `medical` has new numbers. An older file without them uses the numbers of the game. All of them are in F10 too: `townrules medical_` and `townrules transport_`.

- `hospitalbudget` shows the money of the hospital and what the chief asked for; `hospitalbudget yes <number>` and `hospitalbudget no <number>` answer.
- `sentence <player> ...` puts somebody in the cell at once, without a ride.
- The log says for every ride how long it took. "put there because ..." means that the car did not make it.

### Clothes, clothing shops and grocery shops

Clothes are in the block `clothes` of `life.config.json`: how fast they wear out (`wear_speed`, 0 is never), the price and the hours of every kind (`kinds`), what a crate at the harbour costs, and the prices of racks, mannequins and fitting rooms. An older file without it uses the numbers of the game, and new goods and foods come into an older list by themselves.

- `shops.supermarket_food_percent` (300) is what food costs in the supermarket of the town, in percent of the normal price. In F10: `townrules shops_`.
- `company.self_checkout_cents` and `company.scan_seconds` are the self-checkout; `company.workers.minutes_per_customer` is the paid time of a town worker for one customer.
- Everybody gets the clothes they have on now as things, once, when they come into the world with build 31 for the first time.

### Television of players

Numbers are in the block `tv` of `life.config.json` (an older file without it uses the numbers of the game): how many channels, recordings and web videos one player may have, how long and large they are, how many shows at a time, from how close a microphone hears, and how fast videos go to players.

- **Files.** Recordings and web videos are files in `/var/lib/cityserver/media`, or in `media_dir` of `server.config.json`. Use a full path there, outside the game folder, because an update replaces that folder. `recordings` and `videos` are each at most 2000 MB, and nothing is recorded or fetched with less than 3000 MB free (`least_free_disk_mb`).
- **Commands** (console, app and F10): `channels`, `recordings`, `videos` and `tvreports` show lists, the first three also of one player. `cutchannel <id>` stops a channel at once and `openchannel <id>` lets it go on. `deletechannel <id>`, `deleterecording <id>`, `closetvreport <id>`, and `tvban <name> <days>`, with 0 to end it.
- **Web videos.** `fetchvideo <id>` lets the server get the file, then watch it in F10 (tab TV videos) or in the admin app, then `approvevideo <id>` or `rejectvideo <id> [why]`. Look into it before approving: you see exactly the bytes that players get. The server needs to reach port 443 of the internet for this, as it does for the radio.
- **Connection.** A busy show with four people, a car and somebody who talks costs 7 KB a second for each viewer, so 73 KB a second for ten. An approved video is sent once to everybody near a television that plays it: 400 KB a second for one player, 2000 KB a second for all together (16 Mbit). Lower `video_all_kb_per_second` when the upload of the VM is small.
- **Backups.** The nightly backup also has `recordings`: one copy of each, not seven. A recording that is deleted in the game goes from there after 7 days. Web videos are not in it, because a rejected one has to be gone at once; after losing the disk an admin fetches them again. `restore-backup.sh` puts recordings back that are missing. The VM has this script since build 33; the one before is `/var/backups/cityserver/cityserver-backup.before-build33`.
- **Terms.** The rules text says that broadcasts and recordings include voices (`GameVersion.Rules` 2), so everybody has to accept it once more at the next login.

### Going back to before build 35

Build 35 (protocol 37) is live since 2 January 2027. `/opt/cityserver.previous` and `/opt/cityserver/game.old` are the server of build 34. The backup from just before it is `predeploy-build35-20270102-163919.sql.gz`.

Only the old program has to go back, **not the database**. Migration 049 only adds two columns with a fixed value to `vehicles` (`tyre_front` and `tyre_rear`, 100 = new). Build 34 does not know them and leaves them alone. Nothing that happened in the game is lost, and tyres are as worn as they were when build 35 comes back.

Tried on a copy of the live database on 2 January 2027: build 34 starts on the changed database, all 28 vehicles, the furniture, the crates and the money are the same, a new account can be made, a car that is added gets new tyres, the admin app works, and after going to build 35 again a worn car was still just as worn.

The steps, on the VM:

1. Stop the server, so everything is saved: `sudo systemctl stop cityserver`
2. Make a backup of how it is now: `sudo cityserver-backup`
3. Put build 35 aside: `sudo mv /opt/cityserver/game /opt/cityserver.kept-build35-stopped`
4. Put build 34 back, as a copy: `sudo cp -a /opt/cityserver.previous /opt/cityserver/game`. Check it: `sudo ls /opt/cityserver/game/migrations | tail -1` says `048_update_34.sql`.
5. Only when `vehicles.config.json` was changed to `"version": 11` in the meantime: nothing extra to do, the copy of step 4 has its own older file. Do not copy the newer file over it, because older servers do not know that version.
6. Start it: `sudo systemctl start cityserver`
7. Look: `sudo journalctl -u cityserver -n 30 -o cat` says "Protocol 36" and "Ready".
8. Players need build 34 again: delete release v35 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"). Who already has build 35 needs the archive from `Builds\Build-34-kept`. Publishing a repaired build 36 is easier for players.

Only when the database itself is broken: put the backup from just before the update back, `sudo bash restore-backup.sh predeploy-build35-20270102-163919.sql.gz`, after step 5 and instead of step 6. Everything that happened in the game after it is lost, also money. That was tried on a copy too, with build 34.

`vehicles.config.json` needs no change, neither forward nor back: build 35 uses its own numbers for what is missing in an older file and does not write in it. With the file of the live server every car drives exactly like in the tests.

### Going back to before build 34

Build 34 (protocol 36) was live on 2 January 2027 until build 35 replaced it the same day. `/opt/cityserver.previous2` is the server of build 33. The backup from just before it is `predeploy-build34-20270102-112154.sql.gz`.

Going back needs the old program **and** the database backup from just before the update. At its first start build 34 turned everything in storage into crates (see "Storage became crates" in the log).

The server of build 33 does start on the changed database, and changes nothing in it (tried on a copy of the live database on 2 January 2027). But it does not know furniture and shop shelves in crates, so players would miss those things. Use it that way only for a few minutes in an emergency.

Everything that happened in the game after the backup is lost, also money. So decide quickly, and look first if a repaired newer build is not better. The steps, on the VM:

1. Stop the server: `sudo systemctl stop cityserver`
2. Put the server of now aside: `sudo mv /opt/cityserver/game /opt/cityserver.kept-stopped`
3. Put build 33 back, as a copy: `sudo cp -a /opt/cityserver.previous2 /opt/cityserver/game`. Check it: `sudo ls /opt/cityserver/game/migrations | tail -1` says `047_update_33.sql`.
4. Find the backup: `sudo ls -l /var/backups/cityserver | grep predeploy-build34` and take the **newest** one. It is never cleaned up. The newest `city-` file from before the update is the same.
5. Put it back: `sudo bash restore-backup.sh predeploy-build34-<date>-<time>.sql.gz` (the script is in the folder `server` of the project; copy it to the VM first when it is not there). Type `YES`. It makes a backup of how it is now, puts the old one back and starts the server.
6. Look: `sudo journalctl -u cityserver -n 30 -o cat` says "Protocol 35" and "Ready".
7. Players need build 33 again: delete the releases v35 and v34 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"). Who already has a newer build needs the archive from `Builds\Build-33-kept`.

Tried on a copy: the backup in an empty database with the server of build 33 gives the same money, furniture, shelves and goods as before.

### Going back to before build 33

Build 33 (protocol 35) was live from 1 January 2027 until build 34 replaced it on 2 January. `/opt/cityserver.previous3` is the server of build 32. Migration 047 only adds the tables `tv_channels`, `tv_recordings`, `tv_videos`, `tv_reports` and `tv_people`, and the column `channel_id` with a fixed value to `home_pieces`. Nothing has to be run first: stop the new server normally, put the old one back and start it. That was tried on a copy of the live database, also with a channel, a recording and a video in it; they wait until build 33 starts again. The media folder can stay. Players need build 32 again, because of the protocol: delete release v33 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"), and who already has build 33 needs the archive from `Builds\Build-32-kept`. Publishing a repaired build 34 is easier for players.

### Going back to before build 32

Build 32 (protocol 34) was live on 1 January 2027 until build 33 replaced it the same day. `/opt/cityserver.previous4` is the server of build 31. It has migration 046, which only adds tables (`pictures`, `picture_data`, `picture_reporters`, `clothing_designs`, `design_rights`) and columns with a fixed value to `home_pieces`. Nothing has to be run first: stop the new server normally, put the old one back and start it. It leaves out furniture that it does not know, and that is back when build 32 starts again. Tried on a copy of the live database, on Linux, also with pictures, a design and new furniture in it: the server of build 31 starts, no balance changes, it leaves all of that alone, and it is there again with build 32. Nobody rented Loods G when build 32 went live. Players need build 31 again, because of the protocol: delete release v32 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"), and who already has build 32 needs the archive from `Builds\Build-31-kept`. Publishing a repaired newer build is easier for players.

### Going back to before build 31

Build 31 (protocol 33) was live from 31 December 2026 until build 32 replaced it on 1 January 2027. `/opt/cityserver.previous5` is the server of build 30. It has migration 045, which only adds the tables `clothes`, `clothes_people` and `clothes_outfits`. Nothing has to be run first: stop the new server normally, put the old one back and start it. Tried on a copy of the live database, on Linux, also with a clothing shop, a grocery shop, a filled rack and clothes in a pocket and a wardrobe: the server of build 30 starts, no balance changes, it leaves all of that alone, and it is there again with build 31. That server knows no clothing shops, grocery shops or clothes: it takes such a company for an ordinary shop and leaves out clothes and the new foods. People look as they did before build 31. Not tried: a player who logs in there with new things in a pocket; those may be lost when that player is saved. Players need build 30 again, because of the protocol: delete release v31 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"), and who already has build 31 needs the archive from `Builds\Build-30-kept`. Publishing a repaired newer build is easier for players.

### Going back to before build 30

Build 30 (protocol 32) was live on 31 December 2026 until build 31 replaced it the same day. `/opt/cityserver.kept-protocol31-build29` is the server of build 29. It has migration 044: one column (`citizen_life.unprotected`), the tables `dock_stock`, `dock_requests` and `shop_releases`, and **one thing that changes data**: the first supermarket (Noordergracht 35) loses its owner, and the money of the shop, what its goods cost and the stolen notes in its drawer go to that owner. `SELECT * FROM shop_releases;` shows how much, and the money log has the same amounts under "Noordergracht 35 given back".

An older server does not know the new column and tables and leaves them alone. To it the first supermarket is empty and belongs to nobody, so it can be claimed there again; the owner keeps the money. To have the shop back as it was, put back the backup from before the update. Who rents Noordergracht 35 with build 30 has a building that an older server does not know: end that rent first. The ID card in the pockets is not known there either; the card itself is in the character and stays. Tried on a copy of the live database, on Linux: the server of build 29 starts on it and no balance changes. Not tried: a player who logs in there with the card in a pocket. Players need build 29 again, because of the protocol: delete release v30 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"), and who already has build 30 needs the archive from `Builds\Build-29-kept`. Publishing a repaired newer build is easier for players.

### Going back to before build 29

Build 29 (protocol 31) was live from 30 December 2026 until build 30 replaced it on 31 December. `/opt/cityserver.kept-protocol31-build28` is the server of build 28. It has migration 043, which only adds the table `crime_drawers`: stolen notes in the drawer of the supermarket with a player as cashier. Nothing has to be run first. An older server does not know the table and leaves it alone, and no balance changes: stop the new server normally, put the old one back and start it. That was tried on a copy of the live database, on Linux, with no notes in the drawer yet. Players can keep build 29, because the protocol is the same.

### Going back to before build 28

Build 28 (protocol 31) was live on 30 December 2026 until build 29 replaced it the same day. `/opt/cityserver.kept-protocol30-build27` is the server of build 27. It has migration 042, which only adds five tables: `crime_people`, `broken_things`, `crime_evidence`, `crime_waits` and `crime_washed`. Nothing has to be run first: stop the new server normally, put the old one back and start it. That was tried on a copy of the live database, on Linux, also with new weapons in a pocket, a home, a car and on the street. The server of build 27 starts, does not know them and leaves the rows alone, and they are there again with build 28. A player who logs in to build 27 with such a thing in a pocket was not tried. Players need build 27 again, because of the protocol: delete release v28 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"), and who already has build 28 needs the archive from `Builds\Build-27-kept`. Publishing a repaired newer build is easier for players. Stolen cash is ordinary cash there.

### Going back to before build 27

Build 27 (protocol 30) was live on 30 December 2026 until build 28 replaced it the same day. It has no migration and no changed settings. `/opt/cityserver.kept-protocol29-build26` is the server of build 26. Nothing has to be run first: stop the new server normally, put the old one back and start it. That was tried on a copy of the live database. Players need build 26 again, because of the protocol: delete release v27 (see [UPDATES.md](UPDATES.md), "Something is wrong with an update"), and who already has build 27 needs the archive from `Builds\Build-26-kept`. Publishing a repaired build 28 is easier for players.

### Going back to before build 26

Build 26 (protocol 29) was live from 29 December 2026 until build 27 replaced it on 30 December. It has migration 041, which only adds seven tables. `/opt/cityserver.kept-protocol28-build25` is the server of build 25. Nothing has to be run first: stop the new server normally, put the old one back and start it. That was tried on a copy of the live database. Players need build 25 again, because of the protocol. Flu, pneumonia and an infected wound are shown as a cold there and go away by themselves. The store and the money of the hospital stay in the database, but are not used.

### Going back to before build 25

Build 25 (protocol 28) was live on 29 December 2026 until build 26 replaced it the same day. It has migration 040, which only adds seven tables. `/opt/cityserver.kept-protocol27-build24` is the server of build 24, with the old `vehicles.config.json` in it. The old server does not know the trucks and trailers and would load them as a small car, so they are set aside first.

1. While build 25 still runs: end every job (`haul`, then `endhaul <player>`), wait five minutes so that the harbour fetches what it hired out, and stop the server normally. Make a backup.
2. Set the new vehicles aside (their keys and papers stay where they are):

```sql
SET foreign_key_checks = 0;
CREATE TABLE IF NOT EXISTS vehicles_build25 LIKE vehicles;
REPLACE INTO vehicles_build25 SELECT * FROM vehicles WHERE model IN ('astrel_titan','trailer_box','trailer_fridge','trailer_flat','trailer_tank','yard_lifter');
DELETE FROM vehicles WHERE id IN (SELECT id FROM vehicles_build25);
SET foreign_key_checks = 1;
```

3. Put the old server back, **and the backup of `vehicles.config.json`** (`/opt/cityserver/vehicles.config.before-build25.json`; the copies of build 24 have it already). Players need build 24 again.
4. Going forward again: stop the server, `INSERT INTO vehicles SELECT * FROM vehicles_build25;` and `DROP TABLE vehicles_build25;`, then start build 25.

### Going back to before build 24

Build 24 (protocol 27) is live since 29 December 2026. It has migration 039, which adds one column (`vehicles.tuning`) and eight tables. Close all garages and car dealers first (`closecompany`), wait a minute so that waiting payments go back, and stop the server normally. Then put the old server back. Players need build 23 again, because of the protocol. Tuning and things in a boot stay in the database, but are not shown.

### Going back to before build 23

Build 23 (protocol 26, like build 22) is live since 29 December 2026. `/opt/cityserver.previous` and `/opt/cityserver/game.old` are the server of build 22. It has migration 038, which only adds three tables: `police_papers`, `income_days` and `company_own`. Nothing has to be run first: stop the new server, put the old one back and
start it. Players can keep build 23. The chief of police is an ordinary officer there, there is no income tax, and all old prices are back. Homes and cars that were bought stay; a loan that was made with
build 23 keeps its terms.

### Going back to before build 22

Build 22 (protocol 26) was live from 28 December 2026 until build 23 replaced it the next day. It has migration 037, which only adds six tables. Players need build 21 again after going back. Make a backup first. Stop the new server, then run this line, because an older server does not know the jobs of the hospital and gets an error in the daily pay when such a day is not paid yet (pay those days by hand if there are any). Both were tried on a copy of the live database: without the line the error comes, with it the server of build 20 runs:

    UPDATE duty_days SET paid = 1 WHERE job IN ('doctor', 'chief') AND paid = 0;

Then put the old server back as described under "Rollback copies on the VM" further down (`/opt/cityserver.kept-protocol25-build20` is build 20) and start it. Everybody is simply healthy there. First aid kits, seeds and drugs wait in the database, and ambulances are not there.

### Going back to before build 20

Build 20 (protocol 25) was live on 28 December 2026 until build 22 replaced it the same day. Build 21 was only a client.
Build 20 is protocol 25 like build 19 and has no migration. The server of build 19 runs on the same database, and players can keep build 20.

### Going back to before build 19

Build 19 (protocol 25) was live from 27 December 2026 until build 20 replaced it on 28 December.
Build 19 is protocol 25, so players need build 18 again after going back. The server of build 18 runs on the same database: migration 035 only makes a column wider and 036 only adds two tables. Make a backup first. What to know:

- A car that is at the chop shop is simply back where it was sold.
- Deliveries that are on their way stay, and can be finished the way build 18 does it. Crates that a supplier packed ahead for an order are not known there: they are ordinary crates that build 18 does not count, so let people finish or cancel their orders first when there is time.
- The storage crates that buildings got stay.

### Going back to before build 18

Build 18 (protocol 24) was live from 25 December 2026 until build 19 replaced it on 27 December.
Build 18 is protocol 24, so players need build 17 again after going back. Migration 034 only adds the table `boat_beds`, and the server of build 17 runs on the same database. Who logged out in the cabin of a yacht stands next to where the boat was, or at the nearest safe
place. When the server of build 18 returns, they wake up on board again if they did not log in meanwhile. Make a backup first.

### Going back to before build 16

Build 17 (protocol 23) was live on 25 December 2026, until build 18; build 16 itself was never published.
Migrations 032 and 033 only add tables, so the server of build 15 runs on the same database; the clients then have to be build 15 again. Homes, furniture and orders wait until the new server is back, and a furniture company looks like a shop in the meantime. Nobody loses a
home for those days: they are asked at once, but count as one late day. **Wood, metal and furniture in crates or in storage stay in their tables, but the old game does not know them: do not touch them there.** Make a backup first. To keep people from paying for the days
in between, use `pausecosts` before going back.

### Going back to before build 15

Build 15 (protocol 22) was live on 25 December 2026, until build 17. Players then also need build 14 again, because the server refuses clients of another protocol.

Migrations 021 to 031 only add tables and columns, so the server of build 14 runs on the same database. Every file says at its top how to take its tables away. Before you do that with `028_freight.sql`, let the open orders end or use
`endfreight` for each: otherwise their money stays in `shop:escrow`. Fields, crates, stalls and recipes wait in the tables until the new server is back. Things in pockets and on shelves that the old server does not know (food
with stars, new kinds of food, paper contracts) are not shown there and their place can be used for something else, so those can be gone afterwards. Make a backup first.

### Buying cars, stations and driving licences

| Command | What it does |
|---|---|
| `licences` | who has a driving licence |
| `givelicence <name>`, `takelicence <name>` | give or take one |
| `boughtcars` | every bought car: plate, owner, value |
| `carvalue <plate> <euros>` | makes a car a bought car with this new price, so that it can be sold; 0 = lent by the test lot again |
| `caradverts`, `endadvert <plate>` | used cars for sale; take one off |
| `carsales` | the last sales |
| `stations` | what every petrol station and charger sold |

Numbers in the block `cars` of `life.config.json`: `models` (new price of every model; a model that is not in the list is not for sale), `used` (old cars that the dealer sells) with `used_condition` (80, the health of their parts), `registration_cents` (2500),
`transfer_cents` (1500), `max_bought` (5), `value_loss_percent_per_day` (1), `least_value_percent` (30), `trade_in_percent` (60), `max_advert_cents` (10000000),
`garage_callout_cents` (1250), `pump_litres_per_second` (2.5), `charger_kwh_per_second` (1.5), `course_cents` (10000), `test_cents` (5000), `theory_questions` (15),
`theory_pass_percent` (80), `test_minor_faults` (4) and `police_requires_licence` (true). The price of a litre and a kWh stays where it was, with the other settings of cars.

**Police officers need a driving licence from this version on,** also who has the job already. Give them one with `givelicence`, or set `police_requires_licence` to false.

Companies and cars are also in the game under F10, tabs "Companies" and "Cars", with the same rights and the same admin log.

This is game protocol 17 (build 8) with migrations `016_companies.sql` and `017_cars_and_licences.sql` (run automatically at start). They only add tables. A
`life.config.json` from before keeps working: without the new blocks the defaults above count, and the offence `no_licence` is added by the server itself.
**Going back:** put the old server program and the old clients back; companies, shops and licences then wait in the database. On the old server "Return my cars" at the
test lot also takes cars that were bought. Every file has the `DROP TABLE` line for when you want the tables gone, after a backup. Tried on a copy of the real database: the protocol 16 server runs on it.

Live from 23 December 2026 until protocol 19 replaced it the same day. Rollback copies on the VM, since build 35:
`/opt/cityserver.previous` is protocol 36 (build 34), `previous2` protocol 35 (build 33), `previous3` protocol 34 (build 32), `previous4` protocol 33 (build 31), `previous5` protocol 32 (build 30). Older ones: `/opt/cityserver.kept-protocol31-build29` (build 29), `/opt/cityserver.kept-protocol31-build28` (build 28), `/opt/cityserver.kept-protocol30-build27` (build 27), `/opt/cityserver.kept-protocol29-build26` (build 26), `/opt/cityserver.kept-protocol28-build25` (build 25), `/opt/cityserver.kept-protocol27-build24` (build 24), `/opt/cityserver.kept-protocol26-build23` (build 23), `/opt/cityserver.kept-protocol26-build22` (build 22),
`/opt/cityserver.kept-protocol25-build20` (build 20),
`/opt/cityserver.kept-protocol25-build19` (build 19), `kept-protocol24` (build 18), `kept-protocol23` (build 17), `kept-protocol22` (build 15), `kept-protocol21` (build 14), `kept-protocol20` (build 13), `kept-protocol19`, `kept-protocol17-admin` (with the admin API), `kept-protocol17` (without it), `kept-protocol16`, `kept-protocol15`, `kept-protocol14`, `kept-protocol13`, `kept-protocol12`, `kept-protocol11`, `kept-protocol10`, `kept-protocol8` and `kept-protocol7`. The names with
`-gameold` are second copies of the version in their name. The backup from just before build 33 is `predeploy-build33-20270101-204622.sql.gz` (with the settings in `config.predeploy-build33-20270101-204622`), the one of the moment of the update `city-20270101-205135.sql.gz`, from just before build 32 `predeploy-build32-20270101-171239.sql.gz` (with the settings in `config.predeploy-build32-20270101-171239`), the one of the moment of the update `kept-city-20270101-171451.sql.gz`, from just before build 31 `predeploy-build31-20261231-171619.sql.gz` (with the settings in `config.predeploy-build31-20261231-171619`), the one of the moment of the update `city-20261231-171632.sql.gz`, from just before build 30 `predeploy-build30-20261231-142021.sql.gz` (with the settings in `config.predeploy-build30-20261231-142021`), the one of the moment of the update `city-20261231-142034.sql.gz`, from just before build 29 `predeploy-build29-20261230-162205.sql.gz` (with the settings in `config.predeploy-build29-20261230-162205`), the one of the moment of the update `city-20261230-162218.sql.gz`, from just before build 28 `predeploy-build28-20261230-150541.sql.gz` (with the settings in `config.predeploy-build28-20261230-150541`), the one of the moment of the update `city-20261230-150554.sql.gz`, from just before build 27 `predeploy-build27-20261230-113635.sql.gz` (with the settings in `config.predeploy-build27-20261230-113635`), the one of the moment of the update `city-20261230-113648.sql.gz`, from just before build 26 `predeploy-build26-20261229-220655.sql.gz` (with the settings in `config.predeploy-build26-20261229-220655`), the one of the moment of the update `kept-city-20261229-220707.sql.gz`, from just before build 25 `predeploy-build25-20261229-190428.sql.gz` (with the settings in `config.predeploy-build25-20261229-190428`), the one of the moment of the update `city-20261229-190440.sql.gz`, from just before build 24 `predeploy-build24-20261229-135646.sql.gz` (with the settings in `config.predeploy-build24-20261229-135646`), the one of the moment of the update `city-20261229-135655.sql.gz`, from just before build 23 `predeploy-build23-20261229-114459.sql.gz` (with the settings in `config.predeploy-build23-20261229-114459`), the one of the moment of the update
`city-20261229-114511.sql.gz`, from just before build 22 `predeploy-build22-20261228-193058.sql.gz`, all in `/var/backups/cityserver`. **Before every update:** `update-server.sh` throws `/opt/cityserver/game.old` away, so move that folder first if it has to stay.
To go back: stop the service, move `/opt/cityserver/game` aside, copy `/opt/cityserver.previous` to `/opt/cityserver/game` with `cp -a`,
and start the service. The database can stay as it is, but from build 22 to an older one run the line under "Going back to before build 22" first. Players then also need the old client.

The live `life.config.json` does not have the blocks `company` and `cars` or the offence `no_licence`: the defaults above count. The server never writes in that file. To change a number,
copy the block from `life.config.example.json` into it and restart the service.

### Boats, water and the racetrack

| Command | What it does |
|---|---|
| `boats` | every boat: number, owner, kind, place |
| `giveboat <username> <kind>` | a new boat in the marina, for free (`rowboat`, `motorboat`, `yacht`); the dealer gives nothing for it |
| `returnboat <number>` | brings a boat back to the marina, also a sunk one |
| `removeboat <number>` | takes a boat away for good |
| `endrental <username>` | ends a boat rental and pays the unused minutes back |
| `races` | the race of now, the money in the pot and the records |
| `cancelrace` | stops the race; everybody gets fees and bets back |
| `clearlap <username> [lap or drag]` | takes the records of somebody off the boards |

They are also under F10, tab "Boats, races", with the same rights and the same admin log.

| Boat | `cents` (to buy) | `rent_cents_per_minute` |
|---|---|---|
| `rowboat` | 25000 | 25 |
| `motorboat` | 150000 | 75 |
| `yacht` | 1500000 | 300 |

Entry fees and bets go back when a driver leaves before the green light, when a race is cancelled or nobody finishes, and when the server stops or restarts. Who quits or disconnects after the green light did not finish: the fee stays in the pot.

New numbers, all with a default, so the live files do not have to change. In `life.config.json`: block `water` (tow service, prices and rent of boats, petrol, recovery, storms) and block `races` (limits for
entry fees and bets, times, prizes, pit crew). In `player.config.json`, block `health`: `swim_seconds`, `dive_seconds`, `drown_per_second`, `swim_rest_seconds`. The example files have them all.

This is game protocol 19 (build 11) with migration `019_boats_and_races.sql` (runs by itself at the start). It only adds six tables. Protocol 18 (build 9) was never published, so players go from 17 to 19:
publish the client first, then deploy the server.

**Going back:** let a running race end or type `cancelrace` first (fees and bets wait in the account `shop:racing`; an old server does not know how to give them back), stop the server, and put the old program and
the old clients back. Boats then wait in the database. People and cars that were stored on the new coast are then outside the old map; what the old server does with them was not tried.
The file has the `DROP TABLE` line for when you want the tables gone, after a backup. Make a backup first, as always.

Live since 23 December 2026. Tried on a copy of the live database first: 019 can run twice, changes no old table, and the protocol 17 server runs on it. After going back to protocol 17 the players
need build 8 again, because the server refuses clients of another protocol. **Do not use the server of build 10** (`Server-build10` in `Builds\OLD-do-not-send`): it does not store copied boat keys.

### Bikes and buses

| Command | What it does |
|---|---|
| `bikes` | every bike of a player: frame number, owner, kind, place, locked or stolen; and how many rental bikes are out |
| `givebike <username> <kind>` | a new bike in the rack at the bike shop, for free (`granny`, `city`, `sport`, `electric`); the shop gives nothing for it |
| `returnbike <frame>` | brings a bike back to a rack, locked, also a stolen or sunk one |
| `removebike <frame>` | takes a bike away for good |
| `returnrentals` | puts all rental bikes back in their racks |
| `buses` | every bus: who drives, where, next stop, early or late, passengers |
| `resetbus <number>` | passengers get out, the computer drives again, on its timetable |
| `setjob <name> bus` | makes somebody a bus driver (this needs a driving licence, unless licences are switched off) |

They are also under F10, tab "Bikes, buses", with the same rights and the same admin log.

New numbers, all with a default, so the live file does not have to change. In `life.config.json`: block `bikes` (prices, rental fee, fetching a lost bike, how many a player may have) and block `transit`
(`base_cents` to get on, `cents_per_km`, `most_cents`, and `buses`, how many drive: 4 is one every 3 to 4 minutes). The pay of a bus driver is with the other jobs. The example file has them all.

Rental bikes and buses are not stored: after a restart the bikes stand in their racks and the buses drive by the timetable. Passengers who are on a bus when the server stops have not paid; that ride was free.

This is game protocol 20 (build 13) with migration `020_bikes.sql` (runs by itself at the start). It only adds the table `bikes`. Publish the client first, then deploy the server.

**Going back:** stop the server, then run the one line at the top of `020_bikes.sql` (it marks the unpaid days of bus drivers as paid; an older server does not know that job), and put the old program and the old
clients back. Bikes then wait in the database. Make a backup first, as always.

Live since 24 December 2026. Tried on a copy of the live database first: 020 can run twice, changes no old table, and the protocol 19 server starts on it. After going back to protocol 19 the players
need build 11 or 12 again, because the server refuses clients of another protocol.

### People, traffic and police of the town

| Command | What it does |
|---|---|
| `town` | how many people, cars and police there are now, how long the server works on them per frame and how much it sends |
| `townpeople <percent>` | people on the street: 100 is normal, 0 is none, 300 is the most |
| `towntraffic <percent>` | cars and bikes |
| `townpolice <percent>` | police of the town |
| `townpause`, `towngo` | everything stands still, and goes on |
| `townclear` | takes all of them away now; they come back slowly, unless it is paused |

They are also under F10, tab "Town", with the same rights and the same admin log. What is changed there is kept in the database (table `town_settings`, migration 021). The other numbers are in the block `town` of `life.config.json`;
a file without it works with the defaults. When the server or the players cannot keep up, lower `townpeople` and `towntraffic` first.

This is game protocol 21 (build 14). There is no migration. Publish the client first, then deploy the server.

Live since 24 December 2026. **In that first version the settings of the tab "Town" only count until the server restarts:** it kept them in a file in its own folder, where the service may not write.
From migration 021 on they are in the database. The block `town` of `life.config.json` is the default: a number counts until that same setting is changed in F10, on the console or in the admin app, also when
the file is edited later. To follow the file again: stop the server, `DELETE FROM town_settings;` and start it. The migration runs by itself and only adds a table; the server of build 14 still starts on it.

### The dealer at the docks

Block `docks` in `life.config.json`, in F10 under `townrules docks_`. A file without it uses the numbers of the game. The list `goods` in it (what he begins with, the least and the most of each thing) is only in the file.

| Command | What it does |
|---|---|
| `docks` | what he has, what sells, and what was asked for |
| `docks ready` | everything that was asked for is there now |
| `docks hour` | lets an hour of filling up pass |

How long new players are left alone is `law.protected_minutes` (30). `new_player_minutes` in an older file is not read any more.

### Hospital and drugs

| Command | What it does |
|---|---|
| `hospital` | who works there, who is hurt, and which beds are taken |
| `injure <name> [part] [kind] [1-3]` | an injury to try things out: `head`, `chest`, `leftarm`, `rightarm`, `leftleg`, `rightleg`; `bruise`, `cut`, `break`, `concussion` |
| `treat <name>` | takes all injuries and sickness away |
| `makedoctor <name>`, `makechief <name>` | gives the job without a course; a new chief makes the old one a doctor |
| `townpatient [street]` | somebody of the town needs a doctor now |
| `drugs` | all plant tents and lab tables, and who is addicted |
| `sober <name>` | ends what somebody took, and the addiction |
| `townrules medical_`, `townrules drugs_` | all numbers; `townrule <name> <number>` changes one, `townrule <name> file` puts it back |

They are also under F10: "Hospital", "Hospital numbers", "Drugs" and "Drug numbers". The numbers are in the blocks `medical` and `drugs` of `life.config.json`; a file without them works with the defaults.

### The private admin API

A separate Android app (`android-admin/`) can manage the server through `/admin/...` on the same HTTPS address as the login. No port, firewall or proxy
change is needed. It is off until `admin_owner` in `server.config.json` has the username of the owner. Only that account can pair a device, with its
email address and password, and only one device at a time. The server keeps a hash of the device's key, never the key.

Once per VM, after a server with this has been installed with `update-server.sh`:

1. Copy the key file of the Firebase service account to the VM, for example to your home folder. It is a secret: never put it in the repository.
2. `sudo bash server/setup-admin-app.sh <your username> <that file>`. It puts the key in `/opt/cityserver/keys` (only the server can read it), fills in the
   two settings, installs the watcher and restarts the server. Then remove the copy in your home folder. Without a key file everything works except notifications.
3. Pair the app, and look with `sudo cityserver-console adminapp list`.

| Command | What it does |
|---|---|
| `adminapp list` | the paired device and earlier ones |
| `adminapp revoke` | removes the device: its key stops working at once and another one can be paired. Do this when a phone is lost. Also lifts the block after too many wrong tries |
| `testplan [title]` | makes a council plan to try approving and rejecting with. Nothing is built: the council itself comes later |

- Wrong pairings: 5 per address and 20 in total within 15 minutes, then an hour of waiting. Every failure has the same answer, whatever was wrong; the
  admin log has the reason. The paired device is told.
- **Restart** in the app tells the players, waits 30 seconds (1 when nobody is online), saves and ends with code 75, after which systemd starts the server
  again. The command `stop`, also when sent from the app, still means that the server stays off.
- Everything the app does is in the admin log as `(admin app)`. Private words (`say`, invite codes, addresses) are left out of it. Requests that only look are in the server log.
- Warnings are rows of the admin log with the name `(warning)`: impossible data or a flood from a client, one money move of at least `warn_move_euros`
  (100000) and a player who gets at least `warn_hour_euros` (250000) within an hour. Money given by an admin does not count.
- Notifications never have names, amounts or addresses in them. The same kind comes at most once a minute.
- `cityserver-watch.timer` checks `/health` every minute from outside the server and tells the device once that it is down and once that it is back.
  `systemctl list-timers cityserver-watch.timer` shows it, `journalctl -u cityserver-watch` what it saw. Switch it off during long maintenance with
  `sudo systemctl stop cityserver-watch.timer`. **It runs on the VM, so it cannot tell anything when the whole VM or its internet is down;** the app
  itself also looks about every 15 minutes, which does cover that.

**The widget.** "Server status" on the home screen asks `/admin/status` about every 15 minutes and after a tap on its button, so the server log has
a line for each time. It shows no numbers when the server did not answer. CPU load and the last backup are not in that answer.

**Building the app.** It needs the Android SDK and JDK 17 or newer. In `Assets/_Game/Settings/Local/` (ignored by git) it reads `cityadmin.properties`
(`server_url`, `key_alias`, `key_password`, `store_password`), the signing key `cityadmin.jks` and `google-services.json`. Then, in `android-admin`:
`gradlew :app:assembleRelease`, and copy `app/build/outputs/apk/release/app-release.apk` to `Builds/Admin/CityAdmin.apk`. Raise `versionCode` in
`app/build.gradle.kts` for every new version. Keep a backup of the signing key: with another key the app has to be removed from the phone and paired again.

Live since 23 December 2026, with notifications and the watcher on; no device was paired at that moment. The owner is the only account that is an admin.
To go back to the server without it: `sudo systemctl disable --now cityserver-watch.timer`, then put `/opt/cityserver.previous` back as described under
"Buying cars, stations and driving licences". The database can stay as it is, and players notice nothing.

Migration `018_admin_app_and_plans.sql` runs by itself at the start and only adds two tables; an older server still runs on the database after it.

### Players who drop out

In `server.config.json` (restart needed): `dead_connection_seconds` (10): a player whose computer says nothing for so long is out of the game.
`takeover_silence_seconds` (3): somebody who logs in again takes the place of their own dead connection after so much silence. An account that is really in
the game is refused: "This account is already in the game on another computer". Without these lines in the file the defaults count.

## 7. Something is wrong

- **"Cannot reach the server" at login**: `https://GAME-DOMAIN/health` does not work either? Check the A record, port 443
  on the router, the proxy host, and `systemctl status cityserver`. A 502 page means nginx cannot reach VM port 8080:
  the nginx address in `setup-vm.sh` was wrong, run it again.
- **Login works, then "Cannot reach the server"**: the UDP part. No line `First game connection arrived over UDP` in the log?
  Check UDP 7790 on the router, the nginx stream (UDP, not TCP), and the grey cloud in Cloudflare.
  Playing from inside your own home may need "NAT loopback" on the router, so test from another network first.
- **Everybody has the same address in `list`**: `trusted_proxy_ips` is not the address nginx really uses. The log has a
  warning about it. Run `setup-vm.sh` again with the right address. Fix this before banning an address.
- **Certificate errors**: the certificate in nginx is not for `GAME-DOMAIN` or has expired. The game refuses wrong certificates.
- **"Update the game"**: client and server builds are of different versions. Build and install both.

## 8. Limits to know

- Game traffic goes through nginx, so the game server only sees nginx's address there. The real address of a player is the one
  from logging in, and is kept with the session. An IP ban therefore works on login and register, and kicks players who
  logged in from that address. It cannot block raw game packets; those are useless without a fresh login anyway.
- The passwords travel over HTTPS up to nginx, and over your own network from nginx to the VM without encryption.
- Email addresses are stored but not checked, and there is no "forgot password" yet.
- IP addresses are kept for 30 days, the money log for 90 days, admin actions for a year.

## 9. Try it on your own PC

`City/Server/Play As Online Server (no database)` plays the server in the editor with a console window. To let a test client find
it, put this in `Assets/_Game/Settings/Local/server-endpoint.json` (ignored by git):

```json
{ "auth_url": "http://127.0.0.1:8080", "game_host": "127.0.0.1", "game_port": 7790 }
```

That file is for the editor. A development build takes `-cityauth http://127.0.0.1:8080 -citygame 127.0.0.1:7790`.
`City/Run Self-Tests` and `City/Run Online Play Test` also use a MariaDB on this computer if `server.config.json` in the
project folder (ignored by git) names a database that ends with `_test`.
