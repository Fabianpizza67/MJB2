# Text map of the city

North is up. One character is 5 m east-west; rows are picked z positions (in metres, from the code in
`World/MapLayout.cs`). The playable area is x -150.6 .. 150.6, z -93.4 .. 93.4, closed by hedges and
invisible walls inside the outer canal; beyond it only backdrop buildings.

```
       -150  -120  -90   -60   -30   0     30    60    90    120   150   
       |     |     |     |     |     |     |     |     |     |     |
   95 |~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~~| outer canal (boundary, not playable)
   85 |HHHHHHHHHHHHHHHHHHTTTTTTTTTTTssssssssssssssssssHHHHHHHHHHHHHH| north district houses, town hall (T), shopping street shops (s)
   75 |HHHHHHHHHHHHHHHHHHSSSSSfSSSSSssssssssssssssssssHHHHHHHHHHHHHH| town hall square (S) with fountain (f)
   67 |==================SSSSSSSSSSS================================| north road and quay street (square interrupts the road)
   56 |~~~~~~~~~~~~~~~~~~~~~~~#~~~~~~#~~~~~~~~~~~#~~~~~~~~~~~~~~~~~~| north canal, bridges at x -35 (bike), 0 (road), 60 (bike)
   45 |..............HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHH..............| original neighbourhood (x -80..80) and alleys to the new canals
   21 |HHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHHMHHHHHHHHHHHHHHHHHHHHHHHHHHH| house rows at z 21, supermarket (M)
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
`T` town hall, `S` town hall square, `f` fountain, `s` shops, `M` supermarket, `X` spawn, `P` park,
`o` pond, `B` bandstand.

## Places

| Place | Where | Notes |
|---|---|---|
| Spawn | (-7, 1, 7) | north main street, facing east |
| Supermarket | around (14, 0, 21) | north side of the main street, glass front |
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
