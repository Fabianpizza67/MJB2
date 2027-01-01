# Build 32: how far it is

For whoever goes on with it. The request: player pictures (1), a clothing editor (2), about 150 new pieces of furniture (3), better decorating (4), cameras on TVs (5), then the finish.
Choices are in [DECISIONS.md](DECISIONS.md) under "Build 32". Live since 1 January 2027; migration 046 never changes any more.

- [x] 1 Player pictures (protocol 34 and migration 046 began here; later parts add to the same migration)
- [x] 2 Clothing editor, selling designs (seen in a running game in the finish)
- [x] 3 Furniture: 175 new pieces, the furniture store of the town, big things at the harbour, imports for furniture companies. Placing on walls, ceilings, tables and shelves
      was done here already, because otherwise half of the new things could not be used
- [x] 4 Decorating: colours and materials, posters and rugs, also in every building that a company rents (`HousingWorld.Work.cs`, `HousingWorld.Paint.cs`, rooms have numbers from 10000)
- [x] 5 Cameras on TVs (`HousingWorld.Cameras.cs`, `Pictures/Scene/CameraFeeds.cs`)
- [x] Finish: protocol 34, migration 046 on a scratch MariaDB, Help pages, client and Linux server compile, frame rate of a full room (PERF.md).
- [x] Published and deployed on 1 January 2027 ([UPDATES.md](UPDATES.md), "Build 32")
- [ ] Playing it by hand

## The plan

- **Pictures** go through the game connection in pieces (no new path in the web server). The client makes a PNG of at most 512 (designs 1024 x 512); the server reads it with its own code on another thread, and keeps
  only blocks of colour that it made itself (DXT5, packed). Every picture has a number; clients keep what they have seen on their own disk. Posters, rugs and designs only name the number.
- **Designs**: layers are files on the computer of the player, the finished cloth is a picture on the server. The number of the design is in the 20 free bits of `ClothesMark`. All cloth pictures are slices of one texture array
  in `CityCharacter.shader`, and the corner says which slice, so a person stays one draw call.
- **Furniture**: new designs stand in a second file and come after all other items, because what can be in a hand needs a number below 255. Numbers of designs are sent as two bytes.
- **Decorating**: a piece gets a height, what it hangs on, a colour, a material and a picture. Rooms of companies get a number of their own beside the homes, so both use the same code.
- **Cameras**: a small second camera draws to one little texture, only while somebody can see a screen that is on.
