# Game updates

Players press **Update now** on the login screen. The game gets the new version from the releases of this GitHub project. Nothing is downloaded before that button is pressed, and never while playing.

## Publish a new update

1. In `Assets\_Game\Scripts\Shared\GameVersion.cs`, raise `PublishedBuild` by one.
2. Write in `release-notes.txt` what is new: a few short lines for players. The window in the game and the Discord message use this text.
3. Type in CMD, in the project folder:

       tools\publish-update.cmd -build

This builds the three clients, makes the archives, publishes the release, checks it from the outside and posts on Discord. It stops at the first error and never replaces a release that exists.

| Command | What it does |
|---|---|
| `tools\publish-update.cmd -build` | Everything |
| `tools\publish-update.cmd` | The same with the clients that are already in `Builds` (they must have the right build number) |
| `tools\publish-update.cmd -prepare` | Only makes everything ready in `Builds\release-ready`, publishes nothing |

`Builds\Client-Windows.zip`, `Client-Linux.tar.gz` and `Client-Mac.zip` are the same files as in the release. Send those to somebody who does not have the game yet. Older archives move to `Builds\OLD-do-not-send`.

**When `Protocol` changes as well: publish the client update first, then deploy the server** straight after it. Players with the old version then cannot log in and get the update window without "Later", and the update is already there. Between the two steps, who has updated cannot log in yet, so keep that time short.

## Needed once

- **Python 3**.
- **GitHub's tool:** `winget install --id GitHub.cli`, open a new CMD, then `gh auth login`. Choose GitHub.com, HTTPS and "Login with a web browser".
- **The server's domain** in `ServerEndpoint.cs`, see [SERVER.md](SERVER.md). The script refuses to publish clients without it.
- **Discord (if you want it):** in Discord: channel settings, Integrations, Webhooks, New Webhook, Copy URL. Put that address alone in `Assets\_Game\Settings\Local\discord-webhook.txt` (git ignores this folder), or in the environment variable `CITYGAME_DISCORD_WEBHOOK`. Keep it secret: anybody who has it can post in the channel. Without it the message is put in `Builds\discord-message.txt`.

## What is public

Everything in a release: the three game archives (with the server's domain in them), the notes and `latest.json`. Anybody can download them without logging in. The script never uploads your settings, logins or the Discord address. The release's tag is made on the main branch on GitHub, so the source code next to a release is older than the game. The newest code is in the branch `feature/online-server`, see "The code on GitHub" below.

`latest.json` has the build number, the protocol, the notes, and for each kind of computer the file name, address, size and sha256. The game always reads it from the newest release and refuses a download that does not match.

## The code on GitHub

Since 29 December 2026 every commit on `feature/online-server` is pushed to this public project by itself. Other branches, `main` and tags are never pushed, and nothing is ever forced.

- **How:** `.git\hooks\post-commit` starts `tools\auto_push.py`. That first runs `tools\check_secrets.py` over everything that is not on GitHub yet, and pushes only when it finds nothing.
- **What the check looks for:** the real values of this computer (`server.config.json`, `Assets\_Game\Settings\Local`, the domain in `ServerEndpoint.cs`), files that must stay here, and everything that looks like a key, token, webhook, login, password, IP address or mail address. It tells the file and the commit, never the value. It cannot know a secret that is only on the server and looks like ordinary text.
- **"NOT PUSHED":** the commit is made and safe. After a failed connection the next commit tries again (details in `.git\auto-push.log`). When something was found, a new commit that takes it out is not enough, because the old commit would still show it: the commit itself has to be made again.
- **By hand:** `python tools\check_secrets.py`, and `python tools\auto_push.py` to check and push.
- **Harmless but found:** add it to the exceptions at the top of `check_secrets.py`.
- **Switching it off:** remove the last lines of `.git\hooks\post-commit`. Git does not keep hooks in the project: after a new clone, add these lines to that file again (after the lines of Git LFS):

```sh
if [ -f tools/auto_push.py ]; then
    if command -v py >/dev/null 2>&1; then py -3 tools/auto_push.py; else python tools/auto_push.py; fi || true
fi
exit 0
```

## Something is wrong with an update

- **Best: publish a newer one.** Put the old code back, raise `PublishedBuild` again and publish. The game only ever goes to a higher number, so players who already have the bad build only get away from it this way.
- **Stop more players from getting it:** delete the release with `gh release delete v5 --cleanup-tag` (with the right number). The release before it becomes the newest again. Players who already have the bad one keep it.
- Do not use the number of a deleted release again.

## How the game installs it

The download goes to the folder `update-work` next to the game. Size and sha256 are checked, it is unpacked, the game closes and a small script replaces the files: a `.cmd` on Windows, a shell script on Linux and Mac. If that fails, the old files are put back and the old game starts with a message. Settings and the remembered login name are not in the game folder and stay as they are.

- The game must be in a folder it may write in, so not in `C:\Program Files`.
- On a Mac the app must be moved to Applications once; straight from Downloads, macOS does not let it replace itself.
- Start the game with `-noupdate` to switch the check off. It is always off in the Unity editor and on servers.

Tests: group "Update" in `City/Run Self-Tests`. `tools\update-test-server.cmd` is for trying an update by hand without publishing.

## Add a radio station

Add a line to `Assets\_Game\Resources\RadioStations.txt`:

    Name | https://address-of-the-stream.mp3

It must be an mp3 stream (not AAC or HLS). `City/Check All Radio Stations` in Unity listens to every station for ten seconds and tells which ones work. Players get it with the next update.

## Build 6 (protocol 15)

Protocol 15 needs a new client **and** a new server: publish the clients first, then deploy the server straight after it (see above). Migration 011
runs by itself at the start of the server. New in the messages: doors of buildings, bank machines, apartments and keys, accessory mode.

## Build 7 (protocol 16)

Protocol 16 needs a new client **and** a new server: publish the clients first, then deploy the server straight after it (see above). Players with build 6
get the Update button. Migrations 012 to 015 run by themselves at the start of the server; they only add tables, and each file says at the top how to go
back. New next to the server: `life.config.json` (food, prices, pay, fines, times). `update-server.sh` makes it from the example the first time and keeps
yours after that. New in the messages: things people carry, menus of counters and desks, jobs, police, radio and the ferry ride.

## Build 8 (protocol 17)

Protocol 17 needs a new client **and** a new server: publish the clients first, then deploy the server straight after it (see above). Players with build 7
get the Update button. Migrations 016 and 017 run by themselves at the start of the server; they only add tables, and each file says at the top how to go
back. New in `life.config.json`: the blocks `company` and `cars` (see SERVER.md); a file without them works with the defaults. New in the messages: shops of
companies, a page of a company, stations, the examiner in the school car and the driving licence on the ID card.

## Build 13 (protocol 20)

Protocol 20 needs a new client **and** a new server: publish the clients first, then deploy the server straight after it (see above). Players with build 12
get the Update button. Migration 020 runs by itself at the start of the server and only adds the table `bikes`; the file says at the top how to go back. New in
`life.config.json`: the blocks `bikes` and `transit` (see SERVER.md); a file without them works with the defaults. New in the messages: bikes and buses.

## Build 14 (protocol 21)

Protocol 21 needs a new client **and** a new server: publish the clients first, then deploy the server straight after it (see above). Players with build 13
get the Update button. There is no migration, so going back is only putting the old server and the old clients back. New in `life.config.json`: the block
`town` (see SERVER.md); a file without it works with the defaults. New in the messages: the people, traffic and police of the town.

## Build 15 (protocol 22)

New client and new server: publish the clients first, then the server straight after it. The server runs migrations 021 to 031 by itself at its first start; they only add tables and columns.

- Player companies: farm, bakery, restaurant, delivery and shop, with roles, daily pay, a job board, sales tax and an auction when a company stops.
- From now on a company closes when its pay stays owed for 3 days. Debts from before this build count from the first start of the new server, and the owner gets a message about it.
- Contracts that players write and sign, with a paper copy for everybody and one in the town hall.
- Fields, animals and a windmill in the polder; tractors, vans and trucks for companies; kitchens, guests and a food inspector; orders between companies, crates, couriers and the harbour; stalls on the market.
- New blocks in `life.config.json`: `papers`, `goods`, `kitchen`, `farm`, `freight`, `market`, and more in `company`. Without them the server uses the numbers of the game; `life.config.example.json` has them all.
- Tractor, van and truck are new car models. A server that keeps its own `vehicles.config.json` gets them by itself.

What to know when going back is in [SERVER.md](SERVER.md), "Going back to before build 15".

## Build 16 (protocol 23)

New client and new server: publish the clients first, then the server straight after it. The server runs migrations 032 and 033 by itself at its first start; they only add tables.

- Homes to rent and buy, with contracts, deposits, home loans, roommates and viewings; furniture to place; cooking, showering and clothes at home; burglary.
- Furniture companies, flat-pack boxes, orders and deliveries.
- New blocks in `life.config.json`: `housing` and `furniture`. Without them the server uses the numbers of the game; `life.config.example.json` has them all.
- The starter apartment is only taken back from people who get another home. Nobody loses anything by the update itself.
- **The row houses that were open to look at are locked now.** A player who logged out inside one stands there again at the next login and can walk out.
- The admin app has version 1.2 with buttons for pausing rent and loans. The old one keeps working.

What to know when going back is in [SERVER.md](SERVER.md), "Going back to before build 16".

## Build 17 (protocol 23)

Build 17 is build 16 with repairs. Build 16 was never published, so this goes straight over build 15: publish the clients first, then the server straight after it. Everything under "Build 16" above counts for it too. There are no new migrations.

- Chases by the police of the town last longer. `town.escape_seconds` is still 25; new is `town.hunt_seconds` (50), the search after that. A server without it in `life.config.json` uses 50.
- Farms: an order for plain goods can be filled with goods that have stars.

Do not run clients of build 16 against this server for long: they can log in (same protocol), but have not been tried with it.

## Build 18 (protocol 24)

Buses, delivery vans and boats that one can walk in. The protocol went from 23 to 24, so **publish the clients first and deploy the server straight after it**. Players with build 17 then get the update window without "Later".

- One new migration, `034_boat_beds.sql`: a table for who sleeps on board of which boat. It runs by itself at the start of the server and changes nothing that exists.
- No settings have to change. The fine for riding in the back of a van is `cargo_ride`; a server without it in `life.config.json` uses 75 euros.
- Going back: see "Going back to before build 18" in [SERVER.md](SERVER.md).

## Build 19 (protocol 25)

Police chases, glass, car theft, a lighter city on Low, and simpler deliveries with repairs. The protocol went from 24 to 25, so **publish the clients first and deploy the server straight after it**. Players with build 18 then get the update window without "Later".

- Two new migrations, both by themselves at the start of the server: `035_car_glass.sql` makes the column with the damage of a car wider, `036_car_theft.sql` adds the tables `car_guards` and `car_thefts`. Nothing that exists changes.
- The deliveries need no migration. At its first start the server gives every rented building without storage a storage crate, and puts orders that were stuck on their way again. The log says how many buildings got one.
- No settings have to change. New ones are in `life.config.example.json` under `town` and `theft`; a server without them uses the same numbers.
- Going back: see "Going back to before build 19" in [SERVER.md](SERVER.md).

## Build 20 (protocol 25)

New graphics with the level Ultra, better people, windows one can look through, and small fixes. The protocol stays 25, so build 19 and build 20 can play together: players with build 19 get the update window with "Later". Publish the clients first and deploy the server straight after it, as always.

- There is no migration and no setting has to change.
- The server only has two new rules: people step aside for a horn also when they stand chatting, and cars can be reached from every side. With an older client people only look different there.
- The frame rate test (`CITY_FRAME_TEST`) is never in these builds; it has its own menu item and its own folder.
- Going back: see "Going back to before build 20" in [SERVER.md](SERVER.md).

## Build 21 (protocol 25)

Only a client update: the server stays build 20 and build 20 clients can still log in.

- H-shifter: taking the stick out of reverse is neutral, like the other gears.
- A gear that was refused (clutch up, too fast) goes in as soon as it can, while the stick is still there.

## Build 22 (protocol 26)

Injuries, the hospital and drugs. Published and deployed on 28 December 2026. New messages and a new vehicle, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after it.

- One migration, by itself at the start of the server: `037_hospital_drugs.sql` adds six tables. Nothing that exists changes.
- No settings have to change. New ones are in `life.config.example.json` under `medical` and `drugs`; a server without them uses the same numbers. New offences are added to an older list by themselves.
- `vehicles.config.example.json` has the ambulance. A server with its own older file gets it from the built-in list.
- Going back: see "Going back to before build 22" in [SERVER.md](SERVER.md). One line has to be run first.

## Build 23 (protocol 26)

Rain on every car window, dry buildings, and a new economy (see [ECONOMY.md](ECONOMY.md)). Published and deployed on 29 December 2026. No network message changed, so build 22 and build 23 can play together; with an older game somebody only misses the new rain and the tab "Money numbers" in F10.

- One migration, by itself at the start of the server: `038_pay_and_tax.sql` adds three tables. Nothing that exists changes: everybody keeps their money, cars and homes.
- **Look at `life.config.json` on the server first:** blocks that are in it keep their old numbers. Take out `jobs`, `cars`, `company`, `housing` and the others that should follow the new prices, or copy them from `life.config.example.json`. Then look with `townrules` for numbers that were changed in F10 before.
- New blocks: `start`, `income_tax` and `services`. Without them the server uses the numbers of the game.
- Going back: see "Going back to before build 23" in [SERVER.md](SERVER.md). Nothing has to be run first.

## Build 24 (protocol 27)

Garages, car dealers, tuning, rides, 112 and things in the boot. Live since 29 December 2026. New messages, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after it.

- One migration, by itself at the start of the server: `039_garage_dealer_rides.sql` adds one column and eight tables. Nothing that exists changes.
- No settings have to change. New blocks are in `life.config.example.json`: `garage`, `dealers`, `rides`, `emergency` and `boot`. New offences and tuning prices are added to an older file by themselves.
- Going back: see "Going back to before build 24" in [SERVER.md](SERVER.md). Garages and car dealers have to be closed first.

## Build 25 (protocol 28)

Trucks with trailers, freight jobs and the truck licence. New messages, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after it. Live since 29 December 2026; the vehicle settings below were replaced in the same step.

- One migration, by itself at the start of the server: `040_trucks_freight.sql` adds seven tables. Nothing that exists changes.
- `life.config.json` needs no change. The new block is `haul`; new offences and the prices of the trucks are added to an older file by themselves.
- **Replace the old `vehicles.config.json`,** once, while the server is stopped for this update. The live file is version 1, and with such an old file many edits are ignored. `server/vehicles.config.build25.json` has the same numbers that the server uses now, in full. On the VM, after copying that file next to the build:

```bash
cd /opt/cityserver/game
sudo cp -p vehicles.config.json /opt/cityserver/vehicles.config.before-build25.json      # the backup: keep it
sudo install -o root -g cityserver -m 640 ~/build/vehicles.config.build25.json vehicles.config.json
```

  Start the server and look in its log: the line "is from an older version" is gone. Was the live file edited after 29 December 2026? Then make the new one again with "City/Vehicles/Write an Old vehicles.config.json as a Current One" in Unity.
- To undo only this step: `sudo cp -p /opt/cityserver/vehicles.config.before-build25.json /opt/cityserver/game/vehicles.config.json` and restart. Build 24 cannot read the new file.
- Going back: see "Going back to before build 25" in [SERVER.md](SERVER.md).

## Build 26 (protocol 29)

The hospital of three floors, detailed medicine, the desk of the chief, and rides with the police and the ambulance. New messages, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after it. Live since 29 December 2026.

- One migration, by itself at the start of the server: `041_hospital_care.sql` adds seven tables. Nothing that exists changes.
- `life.config.json` needs no change. New are the blocks `care` and `transport` and more numbers in `medical`; a file without them uses the numbers of the game.

What to know when going back is in [SERVER.md](SERVER.md), "Going back to before build 26".

## Build 27 (protocol 30)

Tractors and a few complete semis in the traffic, no trailers without a truck, heads that follow the look in every seat, and real people at the wheel of town cars, police cars, ambulances and buses. One new message (where somebody in a seat looks), so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after. Live since 30 December 2026.

- New numbers in `life.config.json`, part `town`: `semis_percent`, `semis_most`, `tractors_percent`. A file without them uses the numbers of the game.
- No migration, and no needed change in `life.config.json`, `vehicles.config.json` or `server.config.json`.
- Going back: see "Going back to before build 27" in [SERVER.md](SERVER.md). The server of build 26 can be put back as it is, players then need the client of build 26 again.

## Build 28 (protocol 31)

Fighting, weapons, robberies, safes, the bank, evidence, soldiers and stolen money. New messages and new things in the pockets, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after. Release v28 and the server are live since 30 December 2026.

- One migration, by itself at the start of the server: `042_crime.sql` adds five tables. Nothing that exists changes.
- `life.config.json` needs no change. New are the blocks `combat`, `guns` and `crime`; a file without them uses the numbers of the game. A file with its own list for the supermarket gets the five new tools by itself; a price of 0 takes one off the shelf.
- Going back: see "Going back to before build 28" in [SERVER.md](SERVER.md).

## Build 29 (protocol 31)

Stolen cash that is paid to a player cashier stays stolen. Release v29 and the server are live since 30 December 2026. The messages did not change, so build 28 can play on the new server and gets the update offered. Only the text at the sign of the shop needs a new client.

- One migration, by itself at the start of the server: `043_drawers.sql` adds one table. Nothing that exists changes.
- `life.config.json` needs no change.
- Going back: see "Going back to before build 29" in [SERVER.md](SERVER.md).

## Build 30 (protocol 32)

Release v30 and the server are live since 31 December 2026. A clutch that behaves like a real one, the ID card as a thing in the pockets, the Help app instead of tasks on the screen, a dealer with stock and requests, protection of new players that ends with a weapon or a crime, the first supermarket as a shop for rent, and repairs of Ultra on wide screens, roofs and the police station. The clutch is worked out by the client and the server, the scene changed and there are new messages, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after.

- One migration, by itself at the start of the server: `044_update_30.sql`. It adds one column and three tables, and gives the first supermarket back: its owner is paid. **Make a backup first**, like always.
- `life.config.json` needs no change. New are the block `docks` and `law.protected_minutes`; a file without them uses the numbers of the game.
- Going back: see "Going back to before build 30" in [SERVER.md](SERVER.md).

## Build 31 (protocol 33)

Release v31 and the server are live since 31 December 2026. Clothes as things that wear out, clothing shops and grocery shops of players, and an expensive supermarket. The look of people is sent in another way, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after.

- One migration, by itself at the start of the server: `045_update_31.sql` adds three tables. Nothing that exists changes. **Make a backup first**, like always.
- `life.config.json` needs no change. New are the block `clothes`, `shops.supermarket_food_percent` and a few numbers in `company`; a file without them uses the numbers of the game.
- Clothes wear out and only player shops sell new ones. There were no such shops yet when build 31 went live: tell the players, so that somebody starts one.
- Going back: see "Going back to before build 31" in [SERVER.md](SERVER.md).

## Build 32 (protocol 34)

Release v32 and the server are live since 1 January 2027. Pictures of players, a clothes designer, 175 new pieces of furniture with a furniture store in the town, better decorating and cameras on televisions. There are new messages and new furniture, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after.

- One migration, by itself at the start of the server: `046_update_32.sql` adds five tables and six columns with a fixed value to `home_pieces`. No money and no furniture changes. **Make a backup first**, like always.
- `life.config.json` needs no change: a file without the new numbers uses those of the game. All of them are in the example file.
- The warehouse Loods G (Loodskade 1) became the furniture store. Nobody rented it when build 32 went live.
- Reported pictures wait in the F10 panel and in the admin app. The app needs version 1.3 for that; 1.2 keeps working, without the pictures.
- Going back: see "Going back to before build 32" in [SERVER.md](SERVER.md).

## Build 33 (protocol 35)

Release v33 and the server are live since 1 January 2027. Television of players: channels, live shows, recordings and web videos that an admin approves. There are new messages, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after.

- One migration, by itself at the start of the server: `047_update_33.sql` adds five tables and one column with a fixed value to `home_pieces`. No money and no furniture changes. **Make a backup first**, like always.
- `life.config.json` needs no change: a file without the block `tv` uses the numbers of the game. All of them are in the example file.
- New on the disk of the server: `/var/lib/cityserver/media`, at most about 4 GB, and a copy of the recordings beside the backups. `update-server.sh` also installs the new backup script, when `backup.sh` is beside it.
- Everybody is asked once to accept the rules again: there is a line about voices in it.
- Web videos and reports about television wait in the F10 panel and in the admin app. The app needs version 1.4 for that; 1.3 keeps working, without television.
- Going back: see "Going back to before build 33" in [SERVER.md](SERVER.md).

## Build 34 (protocol 36)

Release v34 and the server were live on 2 January 2027, until build 35 the same day. Real crates without an end to them, deliveries outside the front door, a clock and theft for crates on the street, a crate buyer, loading your vehicle at the furniture store, and build mode. There are new messages, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after.

- One migration, by itself at the start of the server: `048_update_34.sql` adds two columns with a fixed value to `crates`.
- **The first start changes data, once**: everything in storage (companies, racks, farm gates, packed furniture, shop things that stand nowhere) becomes crates at the door of its owner. The log says "Storage became crates" with the numbers: 14 things in 14 crates on the live server. No money changed.
- **Make a backup first.** Going back is only possible with that backup: see "Going back to before build 34" in [SERVER.md](SERVER.md).
- `life.config.json` needs no change: a file without the new numbers in the block `freight` uses those of the game.

## Build 35 (protocol 37)

Release v35 and the server are live since 2 January 2027. Driving: engines with their own torque, a clutch, tyres that spin, lock and slide, a wet road that matters, ABS and traction control per car, tyres that wear, and keyboard and controller at the same time. There are new messages and the calculation of a car is different, so everybody needs the new client **and** the server has to be new: publish the clients first and deploy the server straight after.

- One migration, by itself at the start of the server: `049_update_35.sql` adds two columns with a fixed value to `vehicles`. Every car starts with new tyres. No money and nothing else changes.
- `vehicles.config.json` needs no change: a file with an older version uses the new numbers of the game for everything about engines, tyres and aids. To change them, take the new fields from `vehicles.config.example.json` and set `"version": 11`. Prices and wear of tyres are in the block `tyres`.
- Worth telling players: in full manual a high gear now stalls, worn tyres are replaced at a garage, on a controller RB only hits on foot, LB blocks and LT locks the car next to you.
- The measured numbers are in [DRIVING.md](DRIVING.md). Going back: see "Going back to before build 35" in [SERVER.md](SERVER.md).

## After build 35 (protocol 38, not published yet)

Shifting down by hand always goes in, also when the car is too fast for that gear. No migration, no new messages and no change in the config files. Client and server calculate a car differently than in build 35, so both have to be new: publish the clients first and deploy the server straight after. `PublishedBuild` is still 35 and goes up when this is published.
