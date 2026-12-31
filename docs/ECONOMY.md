# The economy: prices, pay and how fast people get on

Goal: nobody poor, not everybody rich, and a first car within a few days. All amounts are in euros. The numbers are in `life.config.json` and in F10, tab
"Money numbers" (see "Changing the numbers" at the end). One day in the game is one real day; pay and rent come at midnight, Dutch time.

## Prices

| Vehicle | New | Back when sold at once (60%) |
|---|---|---|
| Old used car (Zeppa Uno, parts at 80%) | 500 | less than 300 |
| Zeppa Uno | 900 | 540 |
| Orvik E | 1,200 | 720 |
| Lindro Familia | 1,500 | 900 |
| Lindro Sedan | 2,500 | 1,500 |
| Astrel Terra | 3,500 | 2,100 |
| Corvane Halden | 5,000 | 3,000 |
| Corvane EQ | 6,000 | 3,600 |
| Velcore Fulmine (supercar) | 10,000 | 6,000 |
| Rowing boat / motorboat / yacht | 250 / 1,500 / 15,000 | 150 / 900 / 9,000 |
| Bikes: granny, city, electric | 30, 70, 200 | 18, 42, 120 |
| Van / tractor / truck (companies) | 1,750 / 2,000 / 5,000 | 1,050 / 1,200 / 3,000 |

Papers for a car: 25. A car loses 1% of its value a day, down to 30%, and damage comes off. Driving licence: 100 for the course and 50 for the test.

**Garages, car dealers and rides** (build 24):

| What | Costs |
|---|---|
| Repair at a garage of a player | what the owner asks: at first 100% of the damage (17 cents for every missing point, 17 for a part that is quite gone) and 2.50 of work a job |
| Repair at the garage of the town | 150% of the damage, 5 a job, and 12.50 for the call. Only when no player mechanic is at work |
| Towing | 50 at a garage of a player, 75 by the town |
| Paint | 75 |
| Spoiler, three steps | 60, 120, 200 |
| Front splitter, side skirts | 90, 80 |
| Engine, three steps | 300, 650, 1,200 |
| Exhaust: sports, loud | 90, 160 |
| Tinted windows: light, dark | 50, 90 |
| Interior, two steps | 180, 260 |
| Taking a part off | 15 |
| Fine for a loud exhaust, dark windows, a false 112 call | 90, 75, 100 |
| New car for a car dealer | 85% of the price above |
| Test drive | free, with a deposit of 50 |
| Ride with a player | 3 and 2.50 a kilometre, at least 5, at most 100 |

The garage of the town asks 150% for tuning too. Parts at the wholesale: tyre 8, lamps 6.50, body panel 9, engine parts 10, window 8, paint 12, tint film 15, body kit 45, exhaust 50,
interior kit 110, engine kit 140, before the discount of the wholesale.

| Home | Rent a day | To buy | 20% down | Loan a day, 60 days |
|---|---|---|---|---|
| Starter apartment (first home) | free | - | - | - |
| Small apartment (4 of them) | 15 | 1,100 | 220 | 15.40 |
| Apartment | 20 | 1,500 | 300 | 21 |
| Row house | 40 | 3,500 | 700 | 49 |
| Detached house | 40 | 9,000 | 1,800 | 126 |

Renting asks a deposit of 7 days, which comes back.

**Trucks and freight** (build 25), all in the blocks `haul`, `cars` and `law`:

| What | Costs |
|---|---|
| Tractor unit | 6,000 (used 3,600) |
| Trailer: box, flatbed, fridge, tank | 1,500, 1,400, 2,200, 2,500 |
| Hiring for one job | 30 for the truck, 12 for the trailer, and at most 40 for damage |
| Truck licence | 200 for the course, 75 for each test |
| Deposit of a job | half of the pay, back when it is delivered |
| Fine: too heavy, no truck licence, no papers | 150, 150, 75 |

## Pay

| Work | A day |
|---|---|
| Officer, harbour, courier, bus and the other side jobs | 100 at 15 minutes, growing to 200 at 60 minutes. 200 is the most for all of them together |
| Freight with a truck | 45 to start, 30 a kilometre and 15 to 40 for the kind of load. At most 200 a day for a person and 300 for a company |
| Doctor | 100 to 200 |
| Chief of police, chief of the hospital | 500, and 25 more for every day worked, up to 850 |
| New company (a shop) | about 115 to 210 |
| The same shop after a week with customers | about 300 with one hour online a day, 560 with two or more |
| Shop without anybody online | about 10 |
| Wage at a company of a player | what the owner offers, first proposal 60, at most 500 |

**Income tax:** 5% of what is above 600 on one day. Somebody who earns 850 pays 12.50. Own money that is moved is not income.

## Day by day

Money after midnight. Food is counted as 5 a day (the food bank is free under 600), fuel as 5.

**New player**, 500 and an old bike. Takes the licence on day 1, lives in the free apartment.

| | Day 1 | 2 | 3 | 4 | 5 | 6 | 7 |
|---|---|---|---|---|---|---|---|
| Works an hour a day | 545 | 740 | 935 | 1,130 | 1,325 | 1,520 | 1,715 |
| Works 15 minutes a day | 445 | 540 | 635 | 730 | 825 | 920 | 1,015 |

The used car costs 525 with papers: on day 2 with an hour of work a day, on day 3 with 15 minutes.

**Side-job worker** with nothing saved, 200 a day, rent of an apartment 20, food and fuel: 170 left every day.

| Day 1 | 2 | 3 | 4 | 5 | 6 | 7 | 14 | 30 |
|---|---|---|---|---|---|---|---|---|
| 170 | 340 | 510 | 680 | 850 | 1,020 | 1,190 | 2,380 | 5,100 |

**New company.** Starting costs: 50 for the company, 20 for the first day of rent, about 150 for goods; the first shelf, register and crate come with the building. The
owner starts with 300 left, rents an apartment, and is online for two hours in the evening.

| | Day 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 |
|---|---|---|---|---|---|---|---|---|
| Profit of the day | 212 | 263 | 313 | 363 | 413 | 463 | 513 | 561 |
| Money of the owner | 482 | 715 | 998 | 1,331 | 1,714 | 2,147 | 2,630 | 3,161 |
| Profit with one hour online | 116 | 145 | 171 | 196 | 223 | 250 | 278 | 303 |

**Established company:** 562 a day, house of 40, food and fuel: 512 left a day. After a week 3,584, after a month 15,360. A second shop is possible, but all shops of one
owner together sell for at most 2,500 a day, and somebody has to fill them.

**Chief**, house of 40, food and fuel.

| Day as chief | 1 | 2 | 3 | 5 | 7 | 10 | 15 |
|---|---|---|---|---|---|---|---|
| Pay before tax | 500 | 525 | 550 | 600 | 650 | 725 | 850 |
| Tax | 0 | 0 | 0 | 0 | 2.50 | 6.25 | 12.50 |
| Money | 450 | 925 | 1,425 | 2,500 | 3,671 | 5,606 | 9,306 |

Before that comes at least a week as an officer (chief of police).

## How long until

Days of saving for one thing, with nothing else bought. The new player and the company start with what is said above; the others with nothing.

| | Used car | New small car (925) | Middle car (2,525) | Supercar | Apartment, 20% down | Apartment, paid | Row house, 20% down | Row house, paid | Detached, 20% down |
|---|---|---|---|---|---|---|---|---|---|
| New player, an hour a day | 1 | 3 | 12 | 50 | 1 | 6 | 2 | 17 | 8 |
| Side-job worker | 4 | 6 | 15 | 59 | 2 | 9 | 5 | 21 | 11 |
| New company | 2 | 3 | 7 | 21 | 1 | 5 | 2 | 9 | 6 |
| Established company | 2 | 2 | 5 | 20 | 1 | 3 | 2 | 7 | 4 |
| Chief | 2 | 2 | 6 | 16 | 1 | 4 | 2 | 7 | 4 |

A loan needs an income: the bank lends 1,000 plus 30 days of what somebody earned on average in the last week.

## Why nobody gets rich by a trick, or stays poor

- Everything that can be bought gives at most 60% back, of its worth or of today's new price, whichever is less. Repairing it first brings no extra. A test buys and sells every car.
- Broke? The food bank gives three free meals a day, the starter apartment is free, and the harbour takes anybody at once: no licence, no course, no money needed.
- Fines were not changed. The dearest, for a drug lab, is 350, about two days of work.
- A car dealer pays 85% at the harbour for a car that gives at most 60% at the dealer of the town. The server refuses a setting that closes that gap. A dealer that stops gets at most half of what the cars are worth.
- Garages, car dealers and rides only move money between players, apart from parts and new cars, which cost money that leaves the game.
- The old hospital and drug prices were not changed. Build 26 adds small ones, see "The hospital". A visit costs at most 150 and never takes the last 100 of somebody. Drugs can earn an evening's pay (at most 20 portions at 5 to the dealer and six
  at 11 on the street, 166 a day without stars), about the same as a side job, with the risk of a fine and a cell. That does not break the targets.

## The hospital

A bill is made of what was done and is still never more than 150, and never takes the last 100 of somebody.

| On the bill | Euros |
|---|---|
| Visit, small wound, serious wound, ambulance (not changed) | 15, 10, 25, 20 |
| Every test (blood, X-ray, scan) | 4 |
| Every medicine | 2 |
| Operation | 40 |
| Heart started again | 30 |

The money of the hospital is only a number in its books. It starts with 1,500, gets 600 a day from the town and 50 for every treated person of the town. Orders for the store go out of it; an emergency delivery (5 minutes
instead of an hour) costs 2.5 times as much. Nobody can take money out. With half of the normal budget bills and the pharmacy cost 50 percent more, and 30 percent of every order is left out. The rules start with `medical_`;
the two for the budget are `medical_budget_day_cents` and `medical_budget_normal_cents`.

## Clothes, grocery shops and the supermarket (build 31)

| What | Euros |
|---|---|
| A T-shirt, jeans, a long coat (what town people pay at most) | 10, 45, 125 |
| The same at the harbour, for a clothing shop | half of that, 5 pieces in a crate |
| Clothes rack, mannequin, fitting room, self-checkout | 50, 75, 120, 450 |
| Rice, pasta, spices, truffle (what town people pay at most) | 1.80, 1.60, 2.40, 18 |
| The same at the harbour, for a grocery shop | 70% of that |
| Bread roll, cheese, water in the supermarket of the town | 1.80, 7.20, 1.95 (three times the normal price) |

Dearer clothes last longer. A shop for clothes or groceries has the same limits a day as every other shop, so it earns about the same. Town workers who help customers are paid 1.5 minutes for each.
Food out of the supermarket only is now more than the 5 a day that the tables above count with: up to about 19 for four hours of playing. The cafe, player shops and cooking at home are cheaper.

## What these numbers are

The rows about pay, tax and rent are plain sums. Those about companies come from the test `Economy`, which plays a shop with the real rules of the server for two weeks: one shelf with
sandwiches, cheese, soda, water and bread rolls at 95% of the supermarket price, never empty. A shop with less on the shelf, higher prices or staff earns less; a kitchen that makes good
food itself pays less for its goods and can earn somewhat more than 600. That was not simulated. Nobody has played this economy yet.

## Changing the numbers

- **F10, "Money numbers":** choose a group, type the new number (euros) and it counts at once, also after a restart. `file` goes back to the number of the file. On the console: `townrules cars_`
  and `townrule cars_models_zeppa_uno 950`.
- **`life.config.json`:** the same numbers in cents; restart the server after a change. What was set in F10 goes before the file.
- **An older `life.config.json` on the server keeps its own numbers.** Blocks that are in it (for example `jobs`, `shops` or `housing`) win over the new ones above. Take the blocks out, or copy the new ones from
  `server/life.config.example.json`. The same goes for numbers that were changed in F10 before: `townrules` shows them.
- **Taxes:** `income_tax_percent`, `income_tax_free_euros` and the sales tax are town rules, ready for a council.

## Crime (build 28)

| What | Euros |
|---|---|
| Hammer, crowbar, baseball bat, rope, work gloves (shop) | 12, 19, 22, 6, 9 |
| At the docks: knife, rope, gloves, heavy drill | 25, 9, 15, 450 |
| At the docks: dock pistol, shotgun, rifle, carbine | 950, 1,800, 2,600, 4,200 |
| 12 pistol rounds, 8 shells, 12 rifle rounds | 30, 32, 60 |
| Selling a gun to him | 30% of the price |
| Asking him for something he has not got | the price and 60% more, there after about an hour |
| Repair of a window, a door, furniture | 15, 25, 8% of the price |
| Hold-up of somebody of the town | 8 to 45, every 4 minutes at most |
| Register of a shop of the town | 80 to 200, that shop once an hour, that robber once in two hours |
| Register of a player's shop | 25% of the sales of today, at most 300 |
| The vault of the bank | 1,800 to 3,200 for the whole team, once in 24 hours |
| Cleaning stolen money | 25% is lost, 400 at a time, 1,500 a day |
| Fines: killing, the bank | 350 |
| Fines: captive, forcing a driver out | 250 |
| Fines: stolen money, breaking things | 150, 75 |

The bank gives a team of two about 900 to 1,600 each, minus 450 for the drill and a quarter to make it clean: some days of work, against a day of waiting, eight officers and an hour in prison. That is a guess and was not simulated.
The rules start with `combat_`, `guns_` and `crime_`.
