# Build 33: where it stands

Television of players. Protocol 35, migration 047. Nothing is published or deployed.

- [x] Part 1: channels and live shows. Tried with a real server and real clients: a camera at home, a video camera outside 400 m away, by day and by night, voices, title and text, the sign
- [x] Part 2: recordings and playing them again. Tried: recorded outside and inside, played again and again on a television
- [ ] Part 3: web videos that the admin approves. `Tv/TvWorld.Videos.cs` is empty and its buttons are hidden (`HasVideos`)
- [ ] Part 4: admin app (channels, recordings, reports, ban), terms line. Reports, cutting, deleting and banning already work in the console and F10
- [ ] Finish: migration 047 on a scratch database, backups of the media folder, 10 viewers, speed on Low, client, Linux server and admin app

Where things are: rules and tables `Shared/Life/TvRules.cs`; server `Tv/TvWorld.*.cs`; the picture `Tv/Scene/`; the sign `Tv/UI/`; network `Life/LifeNet.Tv.cs`; tests `Tv/Editor/` and `Housing/Editor/SelfTestsHousing.Cameras.cs`.
