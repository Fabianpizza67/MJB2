# Driving: the measured numbers (build 35, and shifting down after it)

Every table comes out of the test group `Realism` (and `Buses` for the bus), from the same calculation as the game, with pretended drivers. Run that group again after changing `vehicles.config.json` or `Vehicles/Core`, and put the new tables here. Level 3 is Balanced, level 5 Realistic.

## Pulling away in each gear

Full manual, level 3. What the car does four seconds after the clutch is up: its speed in km/h, or **stalls**. "Dropped" is the clutch up in 0.1 second without gas, "quick", "slow" and "very slow" are how long the clutch takes, "half" and "full" the throttle, and "assisted" is shifting by hand with the clutch of the car itself.

| Vehicle | Gear | Dropped, no gas | Quick, half | Careful, half | Quick, full | Slow, full | Very slow, full | Assisted, full |
|---|---|---|---|---|---|---|---|---|
| Lindro Uno | 1 | stalls | 23.2 | 33.2 | 51.3 | 51.4 | 51.4 | 49.9 |
| Lindro Uno | 2 | stalls | stalls | stalls | 33.5 | 63.2 | 68.8 | 19.1 |
| Lindro Uno | 3 | stalls | stalls | stalls | stalls | stalls | 27.7 | 3.2 |
| Lindro Uno | 4 | stalls | stalls | stalls | stalls | stalls | stalls | 1.1 |
| Lindro Uno | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 0.4 |
| Lindro Familia | 1 | stalls | 28.6 | 39.2 | 55.5 | 55.6 | 55.6 | 54.4 |
| Lindro Familia | 2 | stalls | stalls | 20.7 | 46.5 | 70.6 | 71.4 | 33.0 |
| Lindro Familia | 3 | stalls | stalls | stalls | stalls | 35.7 | 75.1 | 5.7 |
| Lindro Familia | 4 | stalls | stalls | stalls | stalls | stalls | stalls | 2.0 |
| Lindro Familia | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 0.8 |
| Lindro Familia | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 0.4 |
| Lindro Sedan | 1 | stalls | 27.7 | 38.5 | 61.1 | 61.6 | 61.6 | 57.3 |
| Lindro Sedan | 2 | stalls | stalls | 20.1 | 44.4 | 76.1 | 79.0 | 30.6 |
| Lindro Sedan | 3 | stalls | stalls | stalls | stalls | 32.1 | 73.2 | 5.6 |
| Lindro Sedan | 4 | stalls | stalls | stalls | stalls | stalls | stalls | 2.1 |
| Lindro Sedan | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 0.9 |
| Lindro Sedan | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 0.4 |
| Astrel Terra | 1 | stalls | 46.5 | 56.9 | 58.6 | 58.6 | 58.6 | 59.2 |
| Astrel Terra | 2 | stalls | 33.9 | 43.9 | 71.3 | 71.4 | 71.4 | 68.2 |
| Astrel Terra | 3 | stalls | stalls | stalls | 60.1 | 86.7 | 86.8 | 31.1 |
| Astrel Terra | 4 | stalls | stalls | stalls | stalls | 48.9 | 99.2 | 6.2 |
| Astrel Terra | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 2.7 |
| Astrel Terra | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 1.3 |
| Astrel Terra | 7 | stalls | stalls | stalls | stalls | stalls | stalls | 0.7 |
| Astrel Terra | 8 | stalls | stalls | stalls | stalls | stalls | stalls | 0.3 |
| Astrel Fulmine | 1 | stalls | 70.0 | 70.0 | 70.7 | 70.7 | 70.7 | 71.3 |
| Astrel Fulmine | 2 | stalls | 68.2 | 87.0 | 88.0 | 88.0 | 88.0 | 88.8 |
| Astrel Fulmine | 3 | stalls | stalls | 67.8 | 108.5 | 109.5 | 109.6 | 97.7 |
| Astrel Fulmine | 4 | stalls | stalls | stalls | stalls | 136.0 | 136.3 | 20.3 |
| Astrel Fulmine | 5 | stalls | stalls | stalls | stalls | stalls | 103.7 | 3.8 |
| Astrel Fulmine | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 1.7 |
| Astrel Fulmine | 7 | stalls | stalls | stalls | stalls | stalls | stalls | 0.8 |
| Police car | 1 | stalls | 64.4 | 64.6 | 65.3 | 65.3 | 65.3 | 65.9 |
| Police car | 2 | stalls | 56.7 | 73.2 | 79.5 | 79.5 | 79.5 | 80.1 |
| Police car | 3 | stalls | stalls | 51.6 | 95.9 | 96.7 | 96.7 | 73.0 |
| Police car | 4 | stalls | stalls | stalls | stalls | 115.5 | 117.6 | 12.8 |
| Police car | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 4.4 |
| Police car | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 2.1 |
| Police car | 7 | stalls | stalls | stalls | stalls | stalls | stalls | 1.1 |
| Police car | 8 | stalls | stalls | stalls | stalls | stalls | stalls | 0.5 |
| Corvane Halden | 1 | stalls | 51.2 | 59.2 | 60.0 | 60.0 | 60.0 | 60.6 |
| Corvane Halden | 2 | stalls | 39.3 | 50.5 | 73.1 | 73.1 | 73.1 | 72.4 |
| Corvane Halden | 3 | stalls | stalls | stalls | 69.7 | 88.9 | 88.9 | 38.5 |
| Corvane Halden | 4 | stalls | stalls | stalls | stalls | 60.2 | 106.8 | 7.1 |
| Corvane Halden | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 3.0 |
| Corvane Halden | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 1.5 |
| Corvane Halden | 7 | stalls | stalls | stalls | stalls | stalls | stalls | 0.7 |
| Corvane Halden | 8 | stalls | stalls | stalls | stalls | stalls | stalls | 0.4 |
| Akkra Veld 40 | 1 | 2.9 | 10.0 | 10.0 | 10.1 | 10.1 | 10.1 | 10.2 |
| Akkra Veld 40 | 2 | 3.9 | 13.3 | 13.3 | 13.4 | 13.4 | 13.4 | 13.6 |
| Akkra Veld 40 | 3 | stalls | 17.7 | 17.7 | 17.9 | 17.9 | 17.9 | 18.1 |
| Akkra Veld 40 | 4 | stalls | stalls | stalls | stalls | 23.8 | 23.8 | 4.8 |
| Akkra Veld 40 | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 1.4 |
| Akkra Veld 40 | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 0.6 |
| Lindro Vrachter | 1 | stalls | 33.8 | 34.7 | 35.2 | 35.2 | 35.2 | 35.5 |
| Lindro Vrachter | 2 | stalls | stalls | 33.2 | 46.6 | 46.8 | 46.8 | 42.0 |
| Lindro Vrachter | 3 | stalls | stalls | stalls | stalls | 50.8 | 62.3 | 6.3 |
| Lindro Vrachter | 4 | stalls | stalls | stalls | stalls | stalls | stalls | 1.9 |
| Lindro Vrachter | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 0.7 |
| Lindro Vrachter | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 0.3 |
| Astrel Kolos | 1 | stalls | 21.1 | 21.1 | 21.4 | 21.4 | 21.4 | 21.6 |
| Astrel Kolos | 2 | stalls | 25.9 | 25.9 | 26.2 | 26.2 | 26.2 | 26.4 |
| Astrel Kolos | 3 | stalls | stalls | 30.8 | 32.2 | 32.2 | 32.2 | 32.3 |
| Astrel Kolos | 4 | stalls | stalls | stalls | stalls | 39.4 | 39.4 | 7.3 |
| Astrel Kolos | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 2.9 |
| Astrel Kolos | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 1.4 |
| Astrel Kolos | 7 | stalls | stalls | stalls | stalls | stalls | stalls | 0.7 |
| Astrel Kolos | 8 | stalls | stalls | stalls | stalls | stalls | stalls | 0.4 |
| Ambulance | 1 | stalls | 36.6 | 40.7 | 41.4 | 41.4 | 41.4 | 41.7 |
| Ambulance | 2 | stalls | stalls | 34.6 | 53.7 | 55.0 | 55.0 | 41.1 |
| Ambulance | 3 | stalls | stalls | stalls | stalls | stalls | 72.8 | 6.2 |
| Ambulance | 4 | stalls | stalls | stalls | stalls | stalls | stalls | 2.0 |
| Ambulance | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 0.7 |
| Ambulance | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 0.3 |
| Astrel Titan | 1 | 4.5 | 18.2 | 18.2 | 18.4 | 18.4 | 18.4 | 18.6 |
| Astrel Titan | 2 | stalls | 23.8 | 23.8 | 24.1 | 24.1 | 24.1 | 24.3 |
| Astrel Titan | 3 | stalls | stalls | stalls | 31.5 | 31.5 | 31.5 | 31.6 |
| Astrel Titan | 4 | stalls | stalls | stalls | stalls | stalls | 41.1 | 4.1 |
| Astrel Titan | 5 | stalls | stalls | stalls | stalls | stalls | stalls | 1.5 |
| Astrel Titan | 6 | stalls | stalls | stalls | stalls | stalls | stalls | 0.6 |
| Astrel Titan | 7 | stalls | stalls | stalls | stalls | stalls | stalls | 0.3 |

Electric cars have one gear and are not in this table. First always works, second needs gas and a slow clutch, third is hard, and the highest gears of every vehicle stall.

## Shifting down too fast

Full manual and paddles, level 5, dry, no throttle and no brake: to second gear at one and a half times the speed that gear can do (group `Downshift`). The hardest braking in g / the engine speed in times its limit / km/h after 3 seconds. Quick is the clutch up in 0.1 second, slow in 2 seconds.

| Vehicle | At | Quick clutch | Slow clutch | Paddles or keys |
|---|---|---|---|---|
| Lindro Uno | 103 km/h | 0.72 / 1.38 / 80 | 0.61 / 1.28 / 82 | 0.39 / 1.36 / 80 |
| Lindro Sedan | 118 km/h | 0.78 / 1.38 / 92 | 0.75 / 1.27 / 93 | 0.47 / 1.34 / 91 |
| Astrel Fulmine | 131 km/h | 0.87 / 1.25 / 68 | 0.83 / 1.09 / 79 | 0.91 / 1.18 / 80 |
| Police car | 118 km/h | 1.27 / 1.26 / 72 | 1.10 / 1.11 / 74 | 0.98 / 1.19 / 74 |
| Lindro Vrachter | 70 km/h | 0.63 / 1.32 / 45 | 0.66 / 1.15 / 46 | 0.51 / 1.24 / 43 |
| Astrel Kolos | 39 km/h | 0.32 / 1.25 / 14 | 0.31 / 1.04 / 18 | 0.33 / 1.15 / 16 |
| Astrel Titan | 36 km/h | 0.30 / 1.24 / 8 | 0.29 / 1.02 / 14 | 0.31 / 1.14 / 13 |

With a slow clutch the car loses less than 60 % of the speed in the first 0.6 second that it loses with a quick one. The Uno is the only car here without ABS and traction control: its front wheels lock for a moment.

## Metres to a stop

From 100 km/h, or from the top speed of what is slower (Kolos and Titan 84, tractor 39.5, forklift 19.6). "Worn" is a set with 0 % left.

| Vehicle | Level 3: dry | wet | worn, dry | worn, wet | Level 5: dry | wet | worn, dry | worn, wet |
|---|---|---|---|---|---|---|---|---|
| Lindro Uno | 28.5 | 35.5 | 35.1 | 62.5 | 38.9 | 54.4 | 48.1 | 96.0 |
| Corvane e-Mini | 28.3 | 35.5 | 35.1 | 62.7 | 34.2 | 47.7 | 42.3 | 84.2 |
| Lindro Familia | 28.7 | 35.8 | 35.4 | 63.1 | 34.7 | 48.2 | 42.8 | 84.9 |
| Lindro Sedan | 28.1 | 35.1 | 34.7 | 61.9 | 34.0 | 47.3 | 42.0 | 83.4 |
| Corvane EQ | 27.5 | 34.5 | 34.0 | 61.2 | 33.2 | 46.5 | 41.2 | 82.8 |
| Astrel Terra | 28.9 | 35.9 | 35.5 | 63.2 | 34.9 | 48.3 | 43.0 | 85.1 |
| Astrel Fulmine | 22.4 | 27.9 | 27.5 | 49.1 | 27.2 | 37.7 | 33.5 | 66.6 |
| Police car | 26.9 | 33.4 | 33.0 | 58.6 | 32.5 | 44.9 | 39.9 | 79.1 |
| Corvane Halden | 28.2 | 35.1 | 34.7 | 62.0 | 34.2 | 47.4 | 42.1 | 83.7 |
| Akkra Veld 40 | 10.2 | 12.6 | 12.4 | 21.6 | 13.6 | 18.8 | 16.8 | 32.7 |
| Lindro Vrachter | 34.7 | 43.1 | 42.6 | 75.2 | 42.0 | 57.9 | 51.5 | 100.5 |
| Astrel Kolos | 35.4 | 44.0 | 43.4 | 76.3 | 42.8 | 59.0 | 52.6 | 102.2 |
| Ambulance | 32.8 | 40.8 | 40.3 | 71.4 | 39.6 | 54.8 | 48.8 | 95.7 |
| Astrel Titan | 38.4 | 47.6 | 47.0 | 82.1 | 46.4 | 63.7 | 56.8 | 109.7 |
| Akkra Heffer | 1.9 | 2.3 | 2.3 | 4.1 | 2.5 | 3.5 | 3.1 | 6.3 |

The city bus with a player at the wheel, from 55 km/h: 22.6 metres dry and 33.3 wet, at every level.

## As fast as before

Level 3, automatic: seconds to 50, 80 and 100 km/h and the top speed, build 34 and now.

| Vehicle | 0-50 before | now | 0-80 before | now | 0-100 before | now | Top before | now |
|---|---|---|---|---|---|---|---|---|
| Lindro Uno | 3.6 | 3.4 | 6.7 | 6.8 | 9.8 | 10.2 | 156.5 | 156.4 |
| Corvane e-Mini | 3.4 | 3.3 | 6.5 | 6.6 | 9.7 | 9.8 | 137.7 | 137.7 |
| Lindro Familia | 3.3 | 3.0 | 5.8 | 5.8 | 8.2 | 8.3 | 181.8 | 181.7 |
| Lindro Sedan | 3.1 | 2.9 | 5.6 | 5.5 | 7.6 | 7.7 | 201.3 | 201.1 |
| Corvane EQ | 1.3 | 1.3 | 2.4 | 2.5 | 3.4 | 3.5 | 228.2 | 228.2 |
| Astrel Terra | 1.5 | 1.6 | 3.4 | 3.6 | 5.0 | 5.3 | 216.9 | 216.8 |
| Astrel Fulmine | 1.7 | 1.5 | 2.9 | 2.5 | 3.7 | 3.2 | 248.4 | 248.4 |
| Police car | 1.4 | 1.4 | 2.6 | 2.6 | 3.5 | 3.6 | 242.5 | 242.4 |
| Corvane Halden | 1.4 | 1.5 | 3.1 | 3.2 | 4.6 | 4.8 | 222.8 | 222.7 |
| Akkra Veld 40 | - | - | - | - | - | - | 39.5 | 39.5 |
| Lindro Vrachter | 3.9 | 3.7 | 7.6 | 7.8 | 11.4 | 11.5 | 136.7 | 136.6 |
| Astrel Kolos | 4.4 | 4.6 | 9.9 | 10.2 | - | - | 83.9 | 83.9 |
| Ambulance | 3.6 | 3.3 | 6.5 | 6.6 | 9.5 | 9.7 | 161.4 | 161.3 |
| Astrel Titan | 4.3 | 4.4 | 9.2 | 9.6 | - | - | 83.9 | 83.9 |
| Akkra Heffer | - | - | - | - | - | - | 19.6 | 19.6 |

## Slides, and catching them with keys

Largest slide in degrees / seconds until it drives straight again, by somebody who only presses left or right and reacts 0.15 second late.

| Vehicle | Level | Dry: handbrake | braking in a bend | full throttle in a bend | Wet: handbrake | braking | throttle |
|---|---|---|---|---|---|---|---|
| Lindro Uno | 1 | 19.4/0.8 | 3.0/0.2 | 1.5/0.2 | 17.7/0.9 | 3.4/0.2 | 1.6/0.2 |
| Lindro Uno | 3 | 28.8/1.2 | 10.1/0.9 | 1.4/0.2 | 23.5/1.3 | 6.0/0.2 | 1.8/0.2 |
| Lindro Uno | 5 | 40.7/1.7 | 9.5/1.1 | 1.3/0.3 | 32.7/2.9 | 3.7/0.0 | 1.5/0.2 |
| Corvane e-Mini | 1 | 18.7/0.9 | 2.9/0.2 | 1.5/0.2 | 17.2/0.9 | 3.2/0.2 | 1.6/0.2 |
| Corvane e-Mini | 3 | 27.5/1.2 | 7.5/0.7 | 1.5/0.2 | 22.5/1.3 | 3.8/0.2 | 1.6/0.2 |
| Corvane e-Mini | 5 | 38.7/1.8 | 11.8/2.0 | 1.3/0.3 | 30.7/3.7 | 7.6/1.1 | 1.4/0.2 |
| Lindro Familia | 1 | 18.4/0.8 | 2.6/0.2 | 2.2/0.2 | 16.7/0.8 | 2.9/0.2 | 1.8/0.2 |
| Lindro Familia | 3 | 26.7/1.2 | 9.0/0.8 | 1.9/0.2 | 21.9/1.2 | 5.5/0.2 | 1.5/0.2 |
| Lindro Familia | 5 | 38.5/1.7 | 11.7/1.3 | 1.6/0.3 | 30.6/2.7 | 7.4/1.1 | 1.2/0.2 |
| Lindro Sedan | 1 | 18.4/0.8 | 2.5/0.2 | 2.3/0.2 | 16.7/0.8 | 2.7/0.2 | 1.9/0.2 |
| Lindro Sedan | 3 | 26.7/1.2 | 8.4/0.8 | 2.0/0.2 | 21.8/1.2 | 5.2/0.2 | 1.4/0.2 |
| Lindro Sedan | 5 | 38.6/1.6 | 11.2/1.2 | 1.7/0.3 | 30.7/2.7 | 7.2/1.1 | 1.2/0.2 |
| Corvane EQ | 1 | 18.5/0.8 | 3.1/0.2 | 2.1/0.2 | 17.0/0.9 | 3.4/0.2 | 2.2/0.2 |
| Corvane EQ | 3 | 26.1/1.2 | 10.9/0.9 | 1.9/0.2 | 21.5/1.2 | 8.1/0.8 | 2.0/0.2 |
| Corvane EQ | 5 | 36.8/1.7 | 10.0/1.1 | 1.5/0.2 | 29.0/3.1 | 6.5/1.1 | 1.8/0.2 |
| Astrel Terra | 1 | 20.3/0.8 | 3.5/0.2 | 2.2/0.2 | 18.4/0.9 | 3.6/0.2 | 1.9/0.2 |
| Astrel Terra | 3 | 30.4/1.2 | 13.5/0.9 | 1.9/0.2 | 24.8/1.3 | 9.7/0.9 | 1.9/0.2 |
| Astrel Terra | 5 | 41.9/1.7 | 15.1/2.0 | 1.6/0.2 | 33.9/1.9 | 9.0/1.2 | 1.8/0.2 |
| Astrel Fulmine | 1 | 18.0/0.7 | 3.2/0.2 | 3.1/0.2 | 18.7/0.8 | 3.6/0.2 | 3.2/0.2 |
| Astrel Fulmine | 3 | 30.2/1.0 | 15.2/0.9 | 2.5/0.2 | 31.4/1.2 | 11.4/0.8 | 2.8/0.2 |
| Astrel Fulmine | 5 | 60.1/1.2 | 16.1/1.2 | 2.2/0.2 | 45.7/2.0 | 8.4/1.0 | 2.6/0.2 |
| Police car | 1 | 22.0/0.8 | 3.3/0.2 | 2.2/0.2 | 20.1/0.9 | 3.6/0.2 | 2.1/0.2 |
| Police car | 3 | 33.6/1.1 | 13.3/0.9 | 1.9/0.2 | 27.1/1.2 | 9.6/0.9 | 1.9/0.2 |
| Police car | 5 | 45.5/1.7 | 14.4/1.4 | 1.6/0.2 | 37.3/1.9 | 8.5/1.2 | 1.8/0.1 |
| Corvane Halden | 1 | 19.7/0.8 | 2.8/0.2 | 2.5/0.2 | 17.9/0.8 | 3.2/0.2 | 2.0/0.2 |
| Corvane Halden | 3 | 29.1/1.1 | 10.9/0.9 | 2.1/0.2 | 23.9/1.2 | 8.4/0.8 | 2.0/0.2 |
| Corvane Halden | 5 | 40.8/1.6 | 11.4/1.2 | 1.8/0.3 | 33.1/1.9 | 7.1/1.1 | 1.6/0.2 |
| Akkra Veld 40 | 1 | 25.8/0.9 | 10.9/0.2 | 2.5/0.2 | 23.9/0.9 | 9.1/0.2 | 2.0/0.2 |
| Akkra Veld 40 | 3 | 40.6/1.2 | 9.5/0.3 | 2.1/0.2 | 33.3/1.3 | 5.6/0.3 | 1.3/0.2 |
| Akkra Veld 40 | 5 | 52.6/1.0 | 22.6/0.5 | 1.8/0.3 | 42.4/1.9 | 14.3/1.1 | 1.2/0.3 |
| Lindro Vrachter | 1 | 15.0/0.9 | 2.3/0.2 | 2.8/0.2 | 13.8/0.9 | 2.6/0.2 | 2.3/0.2 |
| Lindro Vrachter | 3 | 22.1/1.2 | 7.1/0.8 | 2.4/0.2 | 18.0/1.3 | 4.9/0.2 | 1.5/0.2 |
| Lindro Vrachter | 5 | 33.2/1.7 | 9.9/1.3 | 2.1/0.3 | 25.4/2.1 | 6.7/1.2 | 1.1/0.2 |
| Astrel Kolos | 1 | 14.6/0.9 | 2.1/0.2 | 2.7/0.2 | 13.5/0.9 | 2.6/0.2 | 2.1/0.2 |
| Astrel Kolos | 3 | 22.2/1.3 | 9.5/1.0 | 2.3/0.2 | 18.6/1.3 | 7.5/0.9 | 1.4/0.2 |
| Astrel Kolos | 5 | 34.1/1.8 | 6.9/1.1 | 2.0/0.3 | 27.4/2.0 | 5.0/0.4 | 5.6/0.5 |
| Ambulance | 1 | 15.9/0.9 | 2.2/0.2 | 3.2/0.2 | 14.5/0.9 | 2.5/0.2 | 2.6/0.2 |
| Ambulance | 3 | 23.4/1.2 | 8.2/0.8 | 2.6/0.2 | 18.9/1.2 | 5.2/0.2 | 1.7/0.2 |
| Ambulance | 5 | 34.9/1.7 | 10.9/1.3 | 2.3/0.3 | 26.7/2.0 | 7.1/1.2 | 1.2/0.2 |
| Astrel Titan | 1 | 14.4/0.9 | 2.0/0.2 | 3.0/0.2 | 13.4/0.9 | 2.5/0.2 | 2.4/0.2 |
| Astrel Titan | 3 | 20.8/1.3 | 9.2/1.0 | 2.5/0.2 | 17.5/1.3 | 7.2/0.9 | 1.6/0.2 |
| Astrel Titan | 5 | 32.0/1.8 | 6.5/1.1 | 2.2/0.3 | 25.7/2.0 | 4.8/0.4 | 1.5/0.3 |

## Tyre wear

Percent of the worst pair, level 5.

| Vehicle | 10 km in town | 20 full stops from 80 | 20 full throttle starts | 1 minute of hard bends | 20 handbrake turns from 60 |
|---|---|---|---|---|---|
| Lindro Uno | 1.43 | 5.35 | 6.35 | 0.25 | 7.97 |
| Lindro Sedan | 1.43 | 0.06 | 0.15 | 0.19 | 7.71 |
| Corvane EQ | 1.43 | 0.06 | 0.29 | 0.28 | 7.03 |
| Astrel Fulmine | 1.43 | 0.05 | 0.27 | 0.17 | 3.60 |
| Lindro Vrachter | 1.46 | 0.08 | 3.29 | 0.32 | 8.91 |
| Astrel Kolos | 1.43 | 0.11 | 1.05 | 0.45 | 8.61 |
| Astrel Titan | 1.43 | 0.12 | 0.12 | 0.31 | 8.82 |
