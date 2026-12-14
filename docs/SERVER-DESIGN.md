# How logging in and saving work

Short note for whoever changes this code. Running the server is in SERVER.md, the choices are in DECISIONS.md.

## Logging in

1. The client sends username and password to `https://GAME-DOMAIN/login` (nginx, then the auth API on the VM).
2. `AuthApi` finds the real address: the last X-Forwarded-For / X-Real-IP entry, but only when the request comes from
   `trusted_proxy_ips`. `AuthService` checks version, IP ban, attempt limits, password (PBKDF2-SHA256, 600,000 rounds),
   account ban, rules version, "already logged in" and "server is full".
3. It answers with a random 256-bit token. The server keeps only its hash, with account and address, for 60 seconds.
4. The client opens the game connection (UDP) with the protocol version and the token, nothing else.
5. `ServerHost.Approve` uses up the token, reserves the account, waits until older changes are stored, loads the character
   and lets the player in. The address from step 2 stays with the session, for the log, `list` and bans.

## Where the code is

| Folder | What |
|---|---|
| `Scripts/Shared` | used by both sides: messages, versions, account rules, wallet interface |
| `Scripts/Server` | own assembly, only in server builds: auth, bans, storage, settings, log |
| `Scripts/Network/Server` | only in server builds: ties the above to the game (start, sessions, saving, admin, console) |
| `Scripts/Network`, `Scripts/UI` | client: `OnlineClient`, `LoginScreen`, `PauseMenu`, `AdminPanel` |

Server builds set the define `CITY_SERVER`. Raise `GameVersion.Protocol` when old clients cannot play any more, and
`GameVersion.Rules` when `Resources/Rules.txt` changes.

## Saving

The game thread never waits for the database. Changes go to `WriteQueue`; everything from one frame is one transaction, in
order, on one writer thread. If the database is away the changes wait and new logins are refused. Each batch leaves its id in
`write_marker`, so a batch whose answer got lost is not stored twice.

- at once: money, shop owner, box, shelves, prices
- every 60 seconds, when a player leaves and at shutdown: positions; also every 60 seconds and at shutdown: time and weather

## Tables

| Table | What |
|---|---|
| `accounts` | name (unique, capitals ignored), password hash and salt, email, accepted rules, admin |
| `account_identities` | empty for now: later logins through other services, linked to an account |
| `characters` | position and look direction; room for a character name and looks later |
| `wallets` | cash and bank in cents, per account |
| `shops`, `shop_slots` | owner, funds, carried box; per shelf slot the item, stock, price and cost |
| `world_state` | clock offset, day count, weather |
| `bans` | account and IP bans, with reason, end and who did it |
| `login_log`, `money_log`, `admin_log` | kept 30, 90 and 365 days |
| `schema_migrations`, `write_marker` | which migrations ran; last stored batch |

A new migration is a new file `server/migrations/002_name.sql`; never change one that has run. MariaDB commits every CREATE or
ALTER at once, so write statements that can run again (`IF NOT EXISTS`).
