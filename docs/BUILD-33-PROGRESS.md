# Build 33: where it stands

Television of players. Protocol 35, migration 047. Live since 1 January 2027; migration 047 never changes any more.

- [x] Part 1: channels and live shows. Tried with a real server and real clients: a camera at home, a video camera outside 400 m away, by day and by night, voices, title and text, the sign
- [x] Part 2: recordings and playing them again. Tried: recorded outside and inside, played again and again on a television
- [x] Part 3: web videos that the admin approves, in F10 and the console. Tried with a real server: approved MP4 on a television, WebM looked at in F10, rejected while it played. The admin app side came with part 4
- [x] Part 4: admin app 1.4 (reports, web videos, channels, recordings, ban), notification, terms line. Every call of the app tried against a real server over http; the app itself only built, not tried on a phone
- [x] Finish: migration 047 on a scratch database, backups of the recordings, 10 viewers, speed on Low, Help, client, Linux server and admin app built
- [x] Published and deployed on 1 January 2027 ([UPDATES.md](UPDATES.md), "Build 33")
- [ ] Playing it by hand, and the admin app on a phone


Where things are: rules and tables `Shared/Life/TvRules.cs`; server `Tv/TvWorld.*.cs`; the picture `Tv/Scene/`; web videos `Tv/Videos/` (link, fetching, what is in the file), `Tv/TvWorld.Videos.cs`, `Tv/Scene/TvCopies.cs`, `TvFilm.cs`; the sign `Tv/UI/`; network `Life/LifeNet.Tv.cs`, `LifeNet.Videos.cs`; tests `Tv/Editor/` and `Housing/Editor/SelfTestsHousing.Cameras.cs`.
