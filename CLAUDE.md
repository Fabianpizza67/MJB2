# Project rules (read first, every task)

Working name: CityGame (final name not decided, do not hard-code it in visible text).
A multiplayer city roleplay and economy game. Unity 6.3 LTS, URP, C#.

## Always

- Stay inside the scope of the current prompt. Do not touch unrelated files.
- Write complete files, no TODOs, no placeholders, no "rest stays the same".
- After changing code: wait for compile, read the Unity console, fix every error and warning you caused.
- End every step with: (1) a short list of what you made, (2) what I should test in Play mode, (3) a git commit.
- Keep scripts small, organized and in the right folder. If a file grows past about 500 lines, split it.

## Public repository (important)

- This repo is PUBLIC. Never write passwords, API keys, tokens, database logins, admin secrets or IP addresses into any file that gets committed.
- Secrets and local settings are read at runtime from `secrets.json` or environment variables; both are in .gitignore. Commit only a `secrets.example.json` with fake values.
- Downloaded or paid asset packs go in Assets/ThirdParty/ (git-ignored). Never copy their files into other folders.
- Pushing: every commit on `feature/online-server` goes to GitHub by itself, after a secret check (`tools/check_secrets.py`, started by the post-commit hook). So a commit is public at once. Never push another branch or a tag, never touch `main`, never force, never go around the check. This replaces the old rule "never push".
- When the check stops a push: tell the user the file and the commit, never the value. Do not rewrite commits without asking.
- Publishing a release and deploying the server are something else: only when the user asks for it.
- `Assets/_Game/Net/ServerEndpoint.cs` stays uncommitted: it has the real domain.
- Never trust the client: assume anyone can read the code, so all rules are enforced on the server.

## Folders

Assets/\_Game/Scripts/Core, Player, Network, World, UI, Settings
Assets/\_Game/Scenes (main scene is "Neighbourhood")
Assets/\_Game/Prefabs, Materials

## Networking

- Netcode for GameObjects. Server-authoritative: the server decides positions, money, items, damage. Clients only send input.
- Must work as: Host (for quick tests), Client, and dedicated Server build later.

## Performance (very important)

- Target 45 fps on a 10th gen Intel i3 laptop with integrated graphics at the lowest settings. Also must run on a MacBook Air M3 with 8 GB.
- No realtime global illumination. Few realtime lights (shadow-casting: only the sun). Use GPU instancing and shared materials. Avoid per-frame allocations (no new, no LINQ in Update).
- Everything must scale with quality settings (resolution scale, view distance, shadow distance, effects).
- Support ultrawide monitors (21:9 and wider): UI anchored properly, camera uses vertical FOV, nothing important cut off at the sides.

## Art

- Build from primitives and code first. Use shared materials. Realistic-leaning colours (Dutch brick, grey asphalt, red bike lanes).
- No real brand names or logos anywhere.

## Controls

- Use the Input System package. Keyboard and mouse, game controller and steering wheel must all work later, so every action goes through an Input Actions asset. Interact = E or left mouse button.
