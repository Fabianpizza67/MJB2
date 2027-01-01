# Build 33: where it stands

Television of players. Protocol 35, migration 047. Nothing is published or deployed.

- [x] Part 1: channels and live shows. Tried with a real server and real clients: a camera at home, a video camera outside 400 m away, by day and by night, voices, title and text, the sign
- [x] Part 2: recordings and playing them again. Tried: recorded outside and inside, played again and again on a television
- [x] Part 3: web videos that the admin approves, in F10 and the console. Tried with a real server: approved MP4 on a television, WebM looked at in F10, rejected while it played. The admin app side came with part 4
- [x] Part 4: admin app 1.4 (reports, web videos, channels, recordings, ban), notification, terms line. Every call of the app tried against a real server over http; the app itself only built, not tried on a phone
- [x] Finish: migration 047 on a scratch database, backups of the recordings, 10 viewers, speed on Low, Help, client, Linux server and admin app built

Not done on purpose: publishing, deploying, the build number and release notes. Those belong to publishing

Where things are: rules and tables `Shared/Life/TvRules.cs`; server `Tv/TvWorld.*.cs`; the picture `Tv/Scene/`; web videos `Tv/Videos/` (link, fetching, what is in the file), `Tv/TvWorld.Videos.cs`, `Tv/Scene/TvCopies.cs`, `TvFilm.cs`; the sign `Tv/UI/`; network `Life/LifeNet.Tv.cs`, `LifeNet.Videos.cs`; tests `Tv/Editor/` and `Housing/Editor/SelfTestsHousing.Cameras.cs`.

**Not on GitHub yet.** The secret check stopped the commit of part 3, because a self-test had a made-up link with a name and a word before the address, which looks like a login. It is no real one. That line is different now, but the check also looks at the older commit, so this commit and the ones after it stay on this computer until the owner decides: join the two commits into one, or allow that one line.
