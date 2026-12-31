# Text map of the city

North is up. One character is 5 m east-west; rows are picked z positions (in metres, from the code in
`World/MapLayout.cs`). The old city is x -150.6 .. 150.6, z -93.4 .. 93.4, closed by hedges and
invisible walls inside the outer canal. Two road bridges at x 149 .. 163 (z 13 and -13) go to the new island, Lindeneiland.

```
       -150  -120  -90   -60   -30   0     30    60    90    120   150   
       |     |     |     |     |     |     |     |     |     |     |
   95 |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~| outer canal (boundary, not playable)
   85 |HHHHHHHHHHHHHHHHHHTTTTTTTTTTTssssssssssssssssssHHHHHHHHHHHHHH| north district houses, town hall (T), shopping street shops (s)
   75 |HHHHHHHHHHHHHHHHHHSSSSSfSSSSSssssssssssssssssssHHHHHHHHHHHHHH| town hall square (S) with fountain (f)
   67 |==================SSSSSSSSSSS================================| north road and quay street (square interrupts the road)
   56 |~~~~~~~~~~~~~~~~~~~~~~~#~~~~~~#~~~~~~~~~~~#~~~~~~~~~~~~~~~~~~| north canal, bridges at x -35 (bike), 0 (road), 60 (bike)
   45 |..............HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHH..............| original neighbourhood (x -80..80) and alleys to the new canals
   21 |HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHMHHHHHHHHHHHHHHHHHHHHHHHHHHH| house rows at z 21, shop for rent (M)
   13 |=============================X===============================| main street north: bike lane, road, bike lane; spawn (X) near x -7
    0 |~~~~~~~#~~~~~~~~~~~~~~~~~~~~~~#~~~~~~~#~~~~~~~~~~~~~~#~~~~~~~| main canal, bridges at x -115 (road), 0 (road), 40 (bike), 115 (road)
  -13 |=============================================================| main street south
  -21 |HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHH| house rows at z -21
  -45 |..............HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHH..............| original neighbourhood, alleys at x -115, -62, 0, 50, 115
  -56 |~~~~~~~~~~~~~~~~~~~~#~~~~~~~~~#~~~~~~~~~#~~~~~~~~~~~~~~~~~~~~| south canal, bridges at x -50 (bike), 0 (road), 50 (bike)
  -66 |=============================================================| south quay street
  -76 |HHHHHHHHHHH.......................................HHHHHHHHHHH| park main path (z -76.5); south district houses beyond the park
  -85 |HHHHHHHHHHHPPPPPPP.PPPPoooPPPP.PPPPPBPPPPP.PPPPPPPHHHHHHHHHHH| park (P): pond (o) at x -30, bandstand (B) at x 30, cross paths at x -60, 0, 60
  -95 |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~| outer canal (boundary)
```

Legend: `~` water, `#` bridge, `=` street (road and red bike lanes), `.` pavement or path, `H` canal houses,
`T` town hall, `S` town hall square, `f` fountain, `s` shops, `M` shop for rent, `X` spawn, `P` park,
`o` pond, `B` bandstand.

## Places

| Place | Where | Notes |
|---|---|---|
| Spawn | (-7, 1, 7) | north main street, facing east |
| Shop for rent, Noordergracht 35 | around (14, 0, 21) | north side of the main street; the first supermarket until build 30 |
| Original bridges | x 0 (road), x 40 (bike) over the main canal | |
| New canals | z 55.6 and z -55.6, x -150 .. 150 | quay streets on the outer sides |
| New bridges | north x -35 / 0 / 60, south x -50 / 0 / 50, main canal x -115 / 115 | road bridges at x 0 and +-115 |
| Town hall square | x -58 .. -12, z 61.2 .. 80.6 | fountain at (-35, 71), lanterns |
| Town hall | x -35, front at z 83.4 | steps up from the square, clock tower |
| Shopping street | x -6 .. 84, fronts at z 73 | 10 empty shop shells with awnings |
| North district | x -148 .. -60 and 86 .. 148, z 73 and up | canal houses |
| East / west districts | x 82 .. 148 and -148 .. -82 along the main canal (z +-21) | gap for the x +-115 alleys |
| Park | x -100 .. 100, z -73 .. -92 | main path z -76.5, pond (-30, -85.5), bandstand (30, -85) |
| South district | x -148 .. -102 and 102 .. 148 beside the park | canal houses |
| Boundary | hedge + invisible walls at the play-area edge | outer canal and far backdrop beyond |

## Streets, speed limits and lights

All names are invented. They are in `Assets/_Game/Resources/World/Island.json` (made by `tools/make_island.py`) and
are used by the street signs, the phone, and the car navigation.

| Street | Where | Limit (km/h) |
|---|---|---|
| Noordergracht and Zuidergracht | z 13 and z -13, x -150 .. 149 | 50 |
| Westerbrug, Middenbrug, Oosterbrug | x -115, 0 and 115 over the main canal | 50 |
| Stadslaan / Parklaan | x 0, from z 17.5 to 60 and from -17.5 to -60 | 30 |
| Poortweg | z 67, x -150 .. -60 | 80 up to x -84, then 50 |
| Stadhuisplein | z 77 north of the fountain, x -58 .. -12, one car at a time | 30 |
| Winkelstraat | z 67, x -10 .. 150 | 30 up to x 92, then 50 |
| Parkweg | z -67, x -150 .. 150 | 50 |
| Lindeneiland, all streets | x 156 .. 362 | 30 |
| New town and harbour, main streets with cycle paths | see below | 50 |
| New town and harbour, other streets | see below | 30 |
| Farmland roads | z below -160 | 80 |

Traffic lights stand at (x -115, 0, 115) on both canal streets. Zebra crossings without lights: x 20 on the Shopping Street and on the
Park Road. The data is in `Assets/_Game/Resources/World` (`RoadGraph.json`, `SpeedZones.json`, `RoadSigns.json`).

## Districts and all streets

123 streets, bridges and paths in 12 districts.

| District | Streets, bridges and paths |
|---|---|
| Oude Stad | Noordergracht, Zuidergracht, Westerbrug, Middenbrug, Oosterbrug, Kattenbrug, Stadslaan, Parklaan, Molensteeg, Bakkerssteeg, Vissteeg, Touwslagerssteeg, Kuiperssteeg, Wolsteeg, Zeilmakerssteeg, Turfsteeg, Raamkade, Tuinkade |
| Stadhuiskwartier | Poortweg, Stadhuisplein, Winkelstraat |
| Parkbuurt | Parkweg, Vijverpad |
| Lindeneiland | Eilandbrug, Zuider Eilandbrug, Lindenkade, Wilgenkade, Lindenbrug, Reigersbrug, Eendenbrug, Kastanjelaan, Beukenlaan, Lindenlaan, Wilgenlaan, Torenstraat, Havenstraat, Kerkstraat, Bloemstraat, Kerkpad, Weidepad |
| Zonnehaven | Zonnebrug, Zonnekade, Oosterkade, Tulpenstraat, Narcisstraat, Bollenlaan, Grensbrug, Hyacintlaan, Vissersbrug, Tulpenpad, Bloemenpad, Dahliapad, Kustpad |
| Havendistrict | Havenweg, Kraanweg, Loodskade, Containerweg, Veerstraat, Pakhuisstraat, Containerkade, Veerplein, Meeuwenpad |
| Schipperswijk | Maanbrug, Maankade, Sterrenkade, Schippersstraat, Stuurmansstraat, Loodslaan, Kompaslaan, Ankerlaan, Zeilmakerslaan, Touwpad, Netpad |
| Marktkwartier | Marktstraat, Kaasmarkt, Zuidsingel, Oostsingel, Botermarkt, Vismarkt, Kruidenpad, Honingpad, Marktplein, Singelpad |
| Bestuurswijk | Raadhuislaan, Postlaan, Dijkstraat, Vuurtorenweg, Zeelaan, Stationslaan, Griffielaan, Kustweg, Raadspad, Bestuurspark, Zegelpad, Dossierpad, Wachtpad, Zeepad |
| Polderland | Polderweg, Molenweg, Veldweg, Grensweg, Zuiderdijk, Zanddijk, Hoge Dijk, Oosterdijk, Polderlaan, Weidelaan, Duinweg, Westdijk, Boerenweg, Duinzoom, Korenpad, Haverpad, Klaverpad, Ganzenpad, Kievitpad, Reigerpad, Zuidstrandpad |
| Vestingeiland | Vestingweg, Slotpad |
| Strandbuurt | Strandlaan, Strandpad, Schelpenpad |

## Places on the phone map

The phone and the cars show one map of the whole world (`Phone/UI/PhoneMap.cs`, painted by `IslandPlan`). Its places, streets and addresses come from `Island.json` and the road file (`Phone/UI/MapPlaces.cs`), so a new building or place is found by the search without extra work.

| Place | Address | Entrance |
|---|---|---|
| Town hall | Stadhuisplein 1 | (-35, 83), reception, ID desk, council chamber (20 seats, two storeys) with a public balcony |
| Bank | Zuidergracht 33 | (13, -21), counter room and cash machines |
| Cafe De Linde | Lindenkade 13 | (231.5, 21) |
| Locksmith and hardware | Lindenkade 15 | (255.5, 21) |
| Apartment block (Wilgenhof) | Wilgenkade 17 | (276, -21), 72 apartments on 3 storeys, 24 on each |
| Church (Lindenkerk) | Kerkstraat 100 | (336, 66), a landmark, cannot be entered |

## Lindeneiland

An island of x 162 .. 362, with one canal (z -5.5 .. 5.5) in the middle. North and south of it: a quay with a road and red cycle paths
(z 13 and -13), canal houses (fronts at z 21 and -21), a back street with row houses (z 58 and -58) and a footpath along the hedge (z 84 and
-84). Side streets at x 178, 245 and 325. A road bridge at x 245 and foot and cycle bridges at x 210 and 292. At the east end are two car parks
and the bridges to the new town. Every home has a number; only the places in the table above can be entered.

## Homes to rent and buy (build 16)

| Kind | Streets |
|---|---|
| 242 row houses | Zonnekade, Oosterkade, Maankade, Sterrenkade, Tulpenstraat, Narcisstraat, Schippersstraat, Stuurmansstraat, Oostsingel, Zuidsingel, Dijkstraat, Postlaan, Vuurtorenweg |
| 16 flats | Schippersstraat 2 to 8 and Stuurmansstraat 2 to 8, A and B |
| 10 detached houses with a garden and a garage | Veldweg, from number 1 (made with `tools/island_villas.py`) |

## The big part (new town, harbour, farmland, prison island)

Made from `tools/island_east.py` (ground, roads, parking) and `tools/island_east_things.py` (buildings, trees, signs). The land goes from x -162
to 1020 and from z -365 to 105; the sea is all around it.

```
 z 105  |~~~old city~~~|~Lindeneiland~| rows of houses, paths     | beach | ferry terminal | cargo quay |~
 z  60  |              |              | Tulpenstraat, Narcisstraat |       | Loodskade, warehouses       |~
 z  13  |              |              = Zonnekade, Oosterkade ===== Havenweg ====== Kraanweg ===========|~
 z -13  |              |              = Maankade, Sterrenkade =====|  offices, warehouses               |~
 z -58  |              |              | Schippersstraat (blocks)   |  police, post office, food bank    |~
 z -118 |~~~~~~~~~~~~~~|~~~~~~~~~~~~~~| Marktstraat: shops, supermarket | Raadhuislaan z -75            |~~ bridge to the prison island (z -130)
 z -160 |==== Polderweg == Molenweg == Veldweg == Zuidsingel == Dijkstraat == Vuurtorenweg =============|~
 z -250 | farms, fields   | airport west (empty) | fields           | airport east (empty)              |~
 z -330 |==== Zuiderdijk === Zanddijk === Hoge Dijk === Oosterdijk ======================================|~
```

| Place | Address | Where |
|---|---|---|
| Supermarket | Marktstraat 14 | (471, -124) |
| Shopping street | - | (520, -118) |
| Police station | Raadhuislaan 1 | (698, -67) |
| Post office | Raadhuislaan 3 | (760, -67) |
| Food bank | Postlaan 1 | (828, -67) |
| Hospital | Postlaan 25 | (870, -56), front to the south; ambulances on the west side |
| Harbour office | Containerweg 2 | (906, 65) |
| Ferry terminal | Loodskade 2 | (826, 65) |
| Cargo quay | - | (1004, 60) |
| Warehouse | Containerkade 1 | (981, 38) |
| Beach | - | (700, 80) |
| Prison island | - | (1092, -124) |
| Driving school | Havenweg 6 | (710, 5) |
| Petrol station Havenweg (with chargers) | Havenweg 6a | (739, 5) |
| Car dealer | Havenweg 8 | (772, 5), new cars come to car park P8 across the street |
| Garage | Havenweg 10 | (802, 5) |
| Petrol station Dijkstraat (with chargers) | Dijkstraat 2 | (706, -168) |
| Petrol station Molenweg (with chargers) | Molenweg 6 | (141, -163) |
| Chargers supermarket | Marktstraat | (512, -134) |
| Chargers beach | Strandlaan | (672, 46) |
| Chargers Lindenkade | Lindenkade | (344, 44), on Lindeneiland |
| Chargers Parkweg | Parkweg | (29, -73), in the old city |
| Farmland | - | (60, -170) |
| South sea dyke | - | (300, -330) |
| Land kept for an airport (west) | - | (285, -245) |
| Land kept for an airport (east) | - | (815, -245) |

Petrol stations and chargers belong to the town; they are made by `tools/island_stations.py` and stand in the list `stations` of `Island.json`. All of these places are in the Maps app.

Shops of players: the property desk in the town hall rents out the small shops, and the offices and warehouses without a use of their own. The name of the company is on the front.

Traffic lights: the six of the old city and 12 junctions of the big part. Speed cameras: Havenweg and Molenweg.

Red-light cameras: at one in nine junctions with traffic lights, always the same ones, with a grey box on a pole.

Ships (`Harbour.cs` has the timetable, Dutch time): a cargo ship at the quay at 7, 11, 15 and 19 hours for almost two hours, a big one on Saturday at 15 hours,
and the ferry every 20 minutes for 5 minutes. New players start at the ferry terminal, (804, 98).

### Parking

607 marked places. `ParkingZones.json` has the zones (number, name, bounds, type `free`): bays along the streets, car parks P1 to P10 in the big part,
P11 at the town hall square, P12 near the bank and the park, P13 at the cafe and P14 at the apartment block.

## The coast, the marina and the racetrack

Made by `tools/island_coast.py` around the old rectangles: a height map (`CoastHeights.bytes`) with 11 new streets and paths at the end of the lists of `Island.json`, and `Coast.json` with the track, docks and car parks.
The sea reaches to x -600 .. 1290, z -800 .. 300; there is an invisible end of the world. New districts: Westduinen, Zuidduinen, Racebaan, Jachthaven, Noordduinen, Havenhoofd and Meeuwenplaat.

| Place | Where |
|---|---|
| Marina: boat rental, boat dealer | (677, 163) and (677, 173), four piers from x 691, car park at (670, 138) |
| Pump for boats | end of pier 2, (735, 155) |
| Public docks | west (-248, -12), (-228, -12), (-286, 34); north (186, 160), (186, 176); harbour (1152, 60), (1152, 84), (1070, 96); south (420, -553); east (1186, -430) |
| Meeuwenplaat | (-326, 74), a small island, only by water |
| West, south and north beach | (-238, -74), (408, -478), (262, 182) |
| Pier head | (1097, 172) |
| Racetrack | circuit of 1.1 km around (900, -540), start line at x 860, z -448; pits north of it; race office (948, -418) with the board next to it |
| Drag strip | z -380, start x 726, finish x 927 |
| Stands | (1020, -420) at the circuit, (780, -394) at the drag strip |
| Kept empty | both airports, and council buildings at (545, 218) |

## Bus line 1 and bikes

One ring of 3.4 km in one direction, a lap takes 13 minutes. The line, the timetable and the stops are numbers in `Transit/BusLineData.cs`; the shelters are built from them.
Stops: Market square (600, -119), Racetrack (743, -402), Oosterdijk (820, -331), Vestingweg (986, -110), Harbour (880, 14), Marina (670, 14), Oosterkade (540, 14), Zonnekade (410, 14), Lindenkade (219, 14),
Winkelstraat (60, 14), Town hall (-35, 14), Parkweg (30, -14), Polderlaan (176, -110), Supermarket (480, -119). The bus depot is a hut at (625, -131).
Streets that are kept free for a tram later are in `TramStrips` in the same file; a self-test fails when a shelter or the depot stands in them. There is no tram.

The bike shop is at (600, -139) on the market square. Rental racks: town hall square, Noordergracht, Parkweg, Lindenkade, Tulpenstraat, Marktstraat, market square, police station, harbour, marina and racetrack.
Sheds: town hall square, Zonnekade, harbour and Parkweg (`Bikes/BikePlaces.cs`).

## Roads check

`City/Run Roads Play Test` looks at every street with rays (holes, steps, things in the way, poles, places, the test pad) and then drives a car
over every street in the graph.

Fixed:
- Two street lamps stood in the middle of Town Lane and Park Lane at z 18.35 and -18.35. They now stand at x -9.
- Kerbs of 13 cm across the lanes at x 0 (z 18, 50, 61 and 64, north and south) and at both ends of the town hall square. They now have low ramps.

Known and not changed:
- The alleys north and south of the main streets at x -115 and 115 are dead ends at pavement height. They have dead-end signs and are not in the navigation.
- The four ends of the main streets and the ends of the Shopping Street and Park Road stop at the edge of the map.
- Driving slowly into the west end of the Gate Road (x -149 .. -143) takes a car to the test area. That is the car gate and works as before, so the navigation stops at x -138.
- The kiosk of the test area (outside the map, around z 600) lends every model of the car config, nine now, with the Corvane Halden as the last one.
- The bike bridges (x -35, 40, 60 and -50, 50) are for bikes, but cars can drive over them too. The bridges were not changed: no geometry, signs or objects.
  What stopped a car was the car's own collision box. It did not tilt with the car, and it bumped into the hidden ends of the boxes that make the arch and into the
  seams of the pavement. Now it tilts, and it ignores those ends and everything lower than the car's belly. There was no invisible wall and no rule.
  All ten bridges were walked and driven in both directions with the Lindro sedan (with a stop on the slope and on the top) and the Velcore Fulmine (City/Run Driving Play Test).
- North of the bike bridge at x -35 the welcome desk of the town hall stands 0.7 m behind the bridge. People walk around it; a car can drive onto the bridge and back, but not past the desk. The desk was left where it is.
- The street edges away from the crossings still have a normal 13 cm kerb.
