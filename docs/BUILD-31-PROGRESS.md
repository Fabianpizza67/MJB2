# Build 31: how far it is

For whoever goes on with it. The request: clothes (1), wear (2), player clothing shops (3), player grocery shops (4), an expensive supermarket (5), then the finish.
Choices are in [DECISIONS.md](DECISIONS.md) under "Build 31".

- [x] 1 Clothes as things, wardrobe, outfits: `Shared/Characters/ClothesCatalog.cs`, `WornClothes.cs`, `Clothing/ClothingWorld*.cs`, art in `Characters/Body`. Tests: group `Clothes`.
- [x] 2 Wear: `ClothingWorld.Wear.cs`, numbers in `Shared/Life/ClothesRules.cs`.
- [x] 3 Clothing shops: `Companies/CompanyWorld.Clothes.cs` (harbour, mannequins, fitting room), `.Counter.cs` (cashier, self-checkout), `Clothing/ClothingWorld.Trying.cs`, `World/Interiors/WorkRooms.Clothes.cs`, `Companies/Scene/ShopMannequins.cs`, `Life/UI/MirrorPane.cs`.
  Tests: group `Shops`. Pictures without the game: menu City/Take Shop Pictures.
- [x] 4 Grocery shops: type in `Companies/CompanyTypes.cs`, goods with `grocer` in `Shared/Life/GoodsRules.cs`, new items and recipes in `Resources`, better home cooking in `Housing/HousingWorld.Kitchen.cs`. Tests: groups `Shops`, `Freight`, `Housing`.
- [x] 5 The supermarket of the town is expensive: `shops.supermarket_food_percent` in `life.config.json`, `LifeWorld.Shops.cs`. Tests: group `Economy` (`SelfTestsEconomy.Food.cs`).
- [x] Finish: Help pages (`Life/LifeWorld.Help.Shops.cs`), migration 045 on a scratch MariaDB (`SelfTestsMigration045.cs`), frame rate with a dressed crowd on Low ([PERF.md](PERF.md)), Linux server and Windows client compile.
- [ ] Not part of the request: playing it by hand, publishing and deploying ([UPDATES.md](UPDATES.md), "Build 31")

Protocol is 33 already (the look of people is sent in another way). Migration 045 holds everything of this build; it may still grow until build 31 is live.
