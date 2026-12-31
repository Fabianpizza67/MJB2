"""Makes Assets/_Game/Resources/World/Island.json: every street name, house number, sign and place of the whole map, and all buildings,
trees, lamps, bins, bike racks and parking bays of the new island in the east. Run it again after changing a number here:

    python tools/make_island.py

The game reads only the JSON file, so small changes can also be made there by hand. x is east, z is north, in metres. A building's yaw is
the way its front looks (0 = north, 180 = south). World/MapLayout.cs has the same sizes for the ground."""
import json
import math
import os
import random

R = random.Random(2026)
OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "_Game", "Resources", "World", "Island.json")

WEST, EAST = 161.8, 361.8
LANES = [178.0, 245.0, 325.0]          # north-south streets
BRIDGE_ROAD, BRIDGE_BIKE = 245.0, [210.0, 292.0]
BACK = 58.0                            # centre line of the two back streets

streets, buildings, signs, trees, lamps, bins, racks, bays, plates = [], [], [], [], [], [], [], [], []


def street(name, district, kind, width, *points):
    streets.append({"name": name, "district": district, "kind": kind, "width": width, "points": [float(p) for p in points]})


def building(kind, street_name, number, x, z, yaw, width, depth, floors, height, name="", door=0.0, gable=0, colour=0):
    buildings.append({"kind": kind, "name": name, "street": street_name, "number": str(number), "x": round(x, 2), "z": round(z, 2), "yaw": yaw,
                      "width": round(width, 2), "depth": depth, "floors": floors, "floorHeight": height, "door": round(door, 2), "gable": gable,
                      "colour": colour, "seed": R.randrange(1, 100000)})


OLD, HALL, PARK, NEW = "Oude Stad", "Stadhuiskwartier", "Parkbuurt", "Lindeneiland"

# ---------------------------------------------------------------- the old city: names for what was there already
street("Noordergracht", OLD, "road", 6, -146, 13, 149, 13)
street("Zuidergracht", OLD, "road", 6, -146, -13, 149, -13)
street("Westerbrug", OLD, "bridge", 7, -115, 13, -115, -13)
street("Middenbrug", OLD, "bridge", 7, 0, 13, 0, -13)
street("Oosterbrug", OLD, "bridge", 7, 115, 13, 115, -13)
street("Kattenbrug", OLD, "path", 4, 40, 13, 40, -13)
street("Stadslaan", OLD, "lane", 6, 0, 16, 0, 64)
street("Parklaan", OLD, "lane", 6, 0, -16, 0, -64)
street("Molensteeg", OLD, "path", 4, -62, 21, -62, 50)
street("Bakkerssteeg", OLD, "path", 4, 50, 21, 50, 50)
street("Vissteeg", OLD, "path", 6, 115, 21, 115, 50)
street("Touwslagerssteeg", OLD, "path", 6, -115, 21, -115, 50)
street("Kuiperssteeg", OLD, "path", 4, -62, -21, -62, -50)
street("Wolsteeg", OLD, "path", 4, 50, -21, 50, -50)
street("Zeilmakerssteeg", OLD, "path", 6, 115, -21, 115, -50)
street("Turfsteeg", OLD, "path", 6, -115, -21, -115, -50)
street("Raamkade", OLD, "path", 3, -148, 48.5, 148, 48.5)
street("Tuinkade", OLD, "path", 3, -148, -48.5, 148, -48.5)
street("Poortweg", HALL, "road", 6, -146, 67, -58, 67)
street("Stadhuisplein", HALL, "square", 18, -58, 72, -12, 72)
street("Winkelstraat", HALL, "road", 6, -12, 67, 146, 67)
street("Parkweg", PARK, "road", 6, -146, -67, 146, -67)
street("Vijverpad", PARK, "path", 3, -100, -76.5, 100, -76.5)

# ---------------------------------------------------------------- the new island
street("Eilandbrug", NEW, "bridge", 10, 149, 13, 163, 13)
street("Zuider Eilandbrug", NEW, "bridge", 10, 149, -13, 163, -13)
street("Lindenkade", NEW, "road", 6, 163, 13, 330, 13)
street("Wilgenkade", NEW, "road", 6, 163, -13, 330, -13)
street("Lindenbrug", NEW, "bridge", 7, BRIDGE_ROAD, 13, BRIDGE_ROAD, -13)
street("Reigersbrug", NEW, "path", 4, BRIDGE_BIKE[0], 13, BRIDGE_BIKE[0], -13)
street("Eendenbrug", NEW, "path", 4, BRIDGE_BIKE[1], 13, BRIDGE_BIKE[1], -13)
for x, north, south in zip(LANES, ("Kastanjelaan", "Lindenlaan", "Torenstraat"), ("Beukenlaan", "Wilgenlaan", "Havenstraat")):
    street(north, NEW, "road", 6, x, 16, x, 55)
    street(south, NEW, "road", 6, x, -16, x, -55)
street("Kerkstraat", NEW, "road", 6, 175, BACK, 330, BACK)
street("Bloemstraat", NEW, "road", 6, 175, -BACK, 330, -BACK)
street("Kerkpad", NEW, "path", 3, 175, 84, 340, 84)
street("Weidepad", NEW, "path", 3, 175, -84, 340, -84)

# The quays: canal houses with odd numbers from west to east, and the special buildings between them.
BLOCKS = [(184.0, 239.0), (251.0, 319.0)]


def canal_row(x0, x1, z, yaw, name, number):
    x = x0
    while x1 - x > 4.8:
        width = min(R.choice([5.4, 6.0, 6.6, 7.2]), x1 - x)
        if x1 - x - width < 4.8:
            width = x1 - x
        width = min(width, 8.4)
        side = R.choice([-1, 1])
        building("canal", name, number, x + width / 2, z, yaw, width, 11.0, R.choice([3, 3, 4]), 3.0, "", side * (width / 2 - 1.1), R.randrange(4), R.randrange(8))
        x += width
        number += 2
    return number


n = canal_row(184, 224, 21, 180, "Lindenkade", 1)
building("cafe", "Lindenkade", n, 231.5, 21, 180, 15, 12, 2, 3.4, "Cafe De Linde", 0, 0, 2)
n += 2
building("keys", "Lindenkade", n, 255.5, 21, 180, 9, 10, 2, 3.2, "Locksmith and hardware", -2.2, 0, 5)
n += 2
canal_row(260, 319, 21, 180, "Lindenkade", n)
n = canal_row(184, 239, -21, 0, "Wilgenkade", 1)
building("flats", "Wilgenkade", n, 276, -21, 0, 48, 13, 3, 2.7, "Wilgenhof", 0, 0, 6)
canal_row(301, 319, -21, 0, "Wilgenkade", n + 2)

# The back streets: rows of family houses on both sides, odd in the south and even in the north.
for sign, name in ((1, "Kerkstraat"), (-1, "Bloemstraat")):
    odd, even = 1, 2
    for x0, x1 in BLOCKS:
        count = int((x1 - x0) / 6.0)
        gap = (x1 - x0 - count * 6.0) / 2
        tone = R.randrange(8)
        for i in range(count):
            if i % 5 == 0:
                tone = R.randrange(8)
            x = x0 + gap + 3 + i * 6
            door = -1.7 if i % 2 else 1.7
            building("row", name, odd, x, sign * 51.5, 0 if sign > 0 else 180, 6, 9.0, 2, 2.8, "", door, i % 2, tone)
            building("row", name, even, x, sign * 64.5, 180 if sign > 0 else 0, 6, 9.0, 2, 2.8, "", -door, i % 2, (tone + 3) % 8)
            odd += 2
            even += 2
building("church", "Kerkstraat", 100, 336, 66, 180, 10, 18, 1, 7.0, "Lindenkerk", 0, 0, 4)

# Buildings of the old city that can be entered. The town hall keeps its own outside; the bank is built again in the same place.
building("hall", "Stadhuisplein", 1, -35, 83.4, 180, 30, 9, 3, 3.8, "Town hall", 0, 0, 0)
building("bank", "Zuidergracht", 0, 13, -21, 0, 11, 10, 3, 3.4, "Bank", 0, 0, 1)

# ---------------------------------------------------------------- things along the streets
for side in (1, -1):
    for i, x in enumerate(range(170, 330, 9)):
        if min(abs(x - b) for b in [BRIDGE_ROAD] + BRIDGE_BIKE) > 6:
            trees.extend([float(x), side * 7.0, round(R.uniform(0.85, 1.15), 2)])
    for x in range(174, 330, 18):
        if abs(x - BRIDGE_ROAD) > 7:
            lamps.extend([float(x), side * 18.7, 0.0 if side > 0 else 180.0])
    for x in range(188, 320, 22):
        lamps.extend([float(x), side * 54.3, 180.0 if side > 0 else 0.0])
    for x in LANES:
        for z in (30, 44):
            lamps.extend([x + 4.4, side * float(z), 90.0])
    for x in (192, 232, 262, 312):
        bins.extend([float(x), side * 7.4])
    for x in (200, 226, 270, 306):
        racks.extend([float(x), side * 6.8, 0.0])
    for x0, x1 in BLOCKS:
        # Parking bays along the back streets, on the inner side of the houses' pavement.
        x = x0 + 4
        while x + 5.5 < x1 - 2:
            bays.extend([round(x + 2.6, 2), side * 60.1, 90.0])
            x += 5.6
    # The green strips: behind the houses, and the trees beside the car parks in the east.
    for x in range(180, 334, 11):
        trees.extend([float(x) + R.uniform(-2, 2), side * R.uniform(79, 81), round(R.uniform(1.0, 1.4), 2)])
        trees.extend([float(x) + R.uniform(-2, 2), side * R.uniform(87, 90), round(R.uniform(1.0, 1.4), 2)])
    for z in (28, 40, 52, 70):
        trees.extend([167.0 + R.uniform(-1.5, 1.5), side * float(z), round(R.uniform(1.0, 1.3), 2)])

# The two lanes in the south go on to the farmland: no trees there.
trees = [v for i in range(0, len(trees), 3) if not (trees[i + 1] < -62 and min(abs(trees[i] - 178), abs(trees[i] - 325)) < 6) for v in trees[i:i + 3]]


def street_under(x, z, room=0.7):
    """The street a pole at this place would stand on (or right beside), or None."""
    for s in streets:
        p = s["points"]
        for i in range(0, len(p) - 2, 2):
            dx, dz = p[i + 2] - p[i], p[i + 3] - p[i + 1]
            t = max(0.0, min(1.0, ((x - p[i]) * dx + (z - p[i + 1]) * dz) / max(0.01, dx * dx + dz * dz)))
            if math.hypot(p[i] + dx * t - x, p[i + 1] + dz * t - z) < s["width"] / 2 + room:
                return s
    return None


# Street signs: at both ends of every street, one more in the middle of long ones, on the kerb.
for s in streets:
    p = s["points"]
    if s["kind"] == "bridge" and "Eiland" not in s["name"]:
        continue
    x0, z0, x1, z1 = p[0], p[1], p[-2], p[-1]
    along_x = abs(x1 - x0) > abs(z1 - z0)
    off = s["width"] / 2 + (3.3 if s["kind"] == "road" and along_x and abs(z0) < 20 else 0.9)
    length = abs(x1 - x0) + abs(z1 - z0)
    spots = [0.06, 0.94] if length > 40 else [0.5]
    if length > 140:
        spots.insert(1, 0.5)
    for t in spots:
        # Never on a road or path that crosses here: move along the own street until the place is free.
        side = 1 if z0 >= 0 else -1
        for step in range(0, 81):
            move = (step + 1) // 2 * 0.5 * (1 if step % 2 else -1)
            x, z = x0 + (x1 - x0) * t + (move if along_x else 0), z0 + (z1 - z0) * t + (0 if along_x else move)
            px, pz = (x, z + side * off) if along_x else (x + off, z)
            if not street_under(px, pz) and all(math.hypot(px - o["x"], pz - o["z"]) > 1.8 for o in signs):
                break
        else:
            raise SystemExit("no free place for a sign of " + s["name"])
        if along_x:
            signs.append({"street": s["name"], "x": round(x, 2), "z": round(z + side * off, 2), "yaw": 180.0 if side > 0 else 0.0})
        else:
            signs.append({"street": s["name"], "x": round(x + off, 2), "z": round(z, 2), "yaw": 270.0})

# House numbers of the old city: every front door that was found in the scene, in order along its street.
source = os.path.join(os.path.dirname(os.path.abspath(__file__)), "old_city_doors.json")
if os.path.exists(source):
    groups = {}
    for x, y, z, yaw in json.load(open(source)):
        if abs(z) < 30:
            name = "Noordergracht" if z > 0 else "Zuidergracht"
        elif abs(z) < 60:
            name = "Raamkade" if z > 0 else "Tuinkade"
        elif z < 0:
            name = "Parkweg"
        else:
            name = "Poortweg" if x < -58 else "Winkelstraat" if x > -12 else "Stadhuisplein"
        groups.setdefault(name, []).append((x, y, z, yaw))
    for name, doors in groups.items():
        for i, (x, y, z, yaw) in enumerate(sorted(doors)):
            number = 1 + 2 * i if name != "Stadhuisplein" else 1
            plates.append({"street": name, "number": str(number), "x": x, "y": y, "z": z, "yaw": yaw})
            if name == "Zuidergracht" and abs(x - 13) < 2:
                next(b for b in buildings if b["kind"] == "bank")["number"] = str(number)

# ---------------------------------------------------------------- the big part of the island (island_east.py): always behind the old things
import island_east as east
import island_east_things as far
import island_stations as stops

far.make()
streets += far.streets
buildings += far.buildings
signs += far.signs
for mine, more in ((trees, far.trees), (lamps, far.lamps), (bins, far.bins), (racks, far.racks)):
    mine.extend(more)

filling = stops.place(east, trees, lamps, signs)

# ---------------------------------------------------------------- the coast around it all (island_coast.py): last, so all old things keep their number
import island_coast as coast

streets += coast.streets()
signs += coast.signs(signs, streets)
trees.extend(coast.trees())
lamps.extend(coast.lamps())

# ---------------------------------------------------------------- the detached houses (island_villas.py): the very last buildings
import island_villas as villas

buildings += villas.houses_made
trees = villas.without(trees)

# ---------------------------------------------------------------- the hospital (island_hospital.py): behind the villas
import island_hospital as hospital

buildings.append(hospital.place(east, far.numbers, trees, lamps, signs))

# ---------------------------------------------------------------- the first supermarket of the game (Noordergracht), now a shop for rent
store = next(p for p in plates if p["street"] == "Noordergracht" and p["x"] == 6.4)
plates.remove(store)
buildings.append({"kind": "shop", "name": "Buurtwinkel", "street": store["street"], "number": store["number"], "x": 14.0, "z": 21.0, "yaw": 180, "width": 16.0, "depth": 14, "floors": 1,
                  "floorHeight": 4.5, "door": 0.0, "gable": 0, "colour": 1, "seed": 41021})

# Two things that stood in a bend, where bikes and trucks drive (the self-test group Bends looks at all of them): from, to.
for sign in signs:
    if (sign["street"], sign["x"], sign["z"]) == ("Bloemstraat", 320.7, -61.9):
        sign["x"] = 318.9
for i in range(0, len(trees), 3):
    if (trees[i], trees[i + 1]) == (56, -165.0):
        trees[i] = 53

places = [("Town hall", -35, 80), ("Bank", 13, -19), ("Cafe", 231.5, 19.5), ("Apartment block", 276, -19.5), ("Locksmith", 255.5, 19.5), ("Church", 336, 64)] + far.places + [(k["name"], k["x"], k["z"] + 3 if k["number"] else k["z"]) for k in filling] + coast.places + hospital.places
data = {
    "about": "Made by tools/make_island.py. Streets, districts, house numbers and places of the whole map, and the buildings of the new island.",
    "districts": [
        {"name": OLD, "minX": -151, "maxX": 151, "minZ": -52, "maxZ": 52}, {"name": HALL, "minX": -151, "maxX": 151, "minZ": 52, "maxZ": 94},
        {"name": PARK, "minX": -151, "maxX": 151, "minZ": -94, "maxZ": -52}, {"name": NEW, "minX": 151, "maxX": 373, "minZ": -105, "maxZ": 105}]
    + [{"name": n, "minX": a, "maxX": b, "minZ": c, "maxZ": d} for n, a, b, c, d in far.DISTRICTS + coast.DISTRICTS],
    "streets": streets, "buildings": buildings, "signs": signs, "plates": plates, "places": [{"name": a, "x": b, "z": c} for a, b, c in places],
    "trees": [round(v, 2) for v in trees], "lamps": lamps, "bins": bins, "racks": racks, "bays": bays, "stations": filling}


def line(value):
    return json.dumps(value, ensure_ascii=False)


# One thing per line; the lists of plain numbers in rows of twelve.
parts = []
for key, value in data.items():
    if isinstance(value, list) and value and isinstance(value[0], dict):
        parts.append(' "%s": [\n  %s\n ]' % (key, ",\n  ".join(line(v) for v in value)))
    elif isinstance(value, list):
        rows = [", ".join(str(v) for v in value[i:i + 12]) for i in range(0, len(value), 12)]
        parts.append(' "%s": [\n  %s\n ]' % (key, ",\n  ".join(rows)))
    else:
        parts.append(' "%s": %s' % (key, line(value)))
text = "{\n" + ",\n".join(parts) + "\n}"
open(OUT, "w", encoding="utf-8", newline="\n").write(text + "\n")
print(len(streets), "streets,", len(buildings), "buildings,", len(signs), "signs,", len(plates), "plates")

# ---------------------------------------------------------------- the ground, the parking places and the traffic of the big part
HERE = os.path.dirname(OUT)
old_spots, old_zones = far.old_spots()
spots = [(x, z, yaw, n, w, 0.03) for x, z, yaw, n, w in east.BAYS] + old_spots + coast.spots()[0] + hospital.spots()[0]
flat = []
for s in spots:
    flat.extend(s)
roads = []
for axis, at, kind, names in east.ROADS:
    a, b = east.pieces(axis, at, kind, names)
    roads.append({"axis": axis, "at": at, "kind": kind, "from": a, "to": b})
ground = {"about": "Made by tools/make_island.py from tools/island_east.py. ground and covers: kind, x0, x1, z0, z1; spots: x, z, yaw, number, width, height; lights: x, z, half width along x and z, arms.",
          "roads": roads, "boards": [{"text": t, "x": x, "z": z, "yaw": yaw} for x, z, yaw, t in far.boards + coast.boards + hospital.boards], "ground": east.rectangles(), "covers": east.covers(), "spots": flat, "lights": [v for one in far.main_lights() for v in one]}


def rows(data, wide):
    out = []
    for key, value in data.items():
        if isinstance(value, list) and value and isinstance(value[0], dict):
            out.append(' "%s": [\n  %s\n ]' % (key, ",\n  ".join(line(v) for v in value)))
        elif isinstance(value, list):
            n = wide.get(key, 12)
            out.append(' "%s": [\n  %s\n ]' % (key, ",\n  ".join(", ".join("%g" % v for v in value[i:i + n]) for i in range(0, len(value), n))))
        else:
            out.append(' "%s": %s' % (key, line(value)))
    return "{\n" + ",\n".join(out) + "\n}\n"


def write(name, text):
    open(os.path.join(HERE, name), "w", encoding="utf-8", newline="\n").write(text)


write("Mainland.json", rows(ground, {"ground": 20, "covers": 20, "spots": 24, "lights": 5}))
zones = [{"id": i + 1, "name": n, "type": "free", "minX": a, "maxX": b, "minZ": c, "maxZ": d} for i, (n, a, b, c, d) in enumerate(east.ZONES + old_zones + coast.spots()[1] + hospital.spots()[1])]
write("ParkingZones.json", rows({"about": "Places where cars may stand. type: free (nothing is fined yet). Made by tools/make_island.py.", "zones": zones}, {}))


def load(name):
    """A file that was partly made by hand: what this tool added the last time is taken out first."""
    data = json.load(open(os.path.join(HERE, name), encoding="utf-8"))
    return {k: [o for o in v if not (isinstance(o, dict) and o.get("made"))] if isinstance(v, list) else v for k, v in data.items()}


def made(items):
    return [dict(o, made=True) for o in items]


graph = load("RoadGraph.json")
nodes, edges = far.graph(graph)
graph["nodes"] += made(nodes)
graph["edges"] += made(edges)
more, links = coast.graph(graph["nodes"], graph["edges"], 0)
graph["nodes"] += made(more)
graph["edges"] += made(links)
graph["about"] = graph["about"].replace(" There is no harbour in the world.", "")
known = {n["id"]: n for n in graph["nodes"]}


def on_road(x, z):
    """The nearest place on a road, so the navigation has a goal a car can reach."""
    best = None
    for o in graph["edges"]:
        a, b = known[o["from"]], known[o["to"]]
        dx, dz = b["x"] - a["x"], b["z"] - a["z"]
        t = max(0, min(1, ((x - a["x"]) * dx + (z - a["z"]) * dz) / max(0.01, dx * dx + dz * dz)))
        px, pz = a["x"] + dx * t, a["z"] + dz * t
        d = math.hypot(px - x, pz - z)
        if best is None or d < best[0]:
            best = (d, px, pz)
    return round(best[1], 1), round(best[2], 1)


graph["places"] += made([{"name": n, "x": on_road(x, z)[0], "z": on_road(x, z)[1]} for n, x, z in far.places + stops.goals() + coast.goals + hospital.goals])
write("RoadGraph.json", rows(graph, {}))
limits = load("SpeedZones.json")
limits["areas"] += made(far.limits() + coast.limits())
limits["about"] = limits["about"].replace(" There is no harbour in the world.", "")
limits["cameras"] = far.cameras()
write("SpeedZones.json", rows(limits, {}))
poles = load("RoadSigns.json")
poles["poles"] += made(far.road_signs())
write("RoadSigns.json", rows(poles, {}))
open(os.path.join(HERE, "CoastHeights.bytes"), "wb").write(coast.bytes_of()[0])
write("Coast.json", rows(coast.data(), {"boxes": 2, "pads": 5, "docks": 5, "piers": 3, "stands": 4}))
from collections import Counter
print(len(ground["ground"]) // 5, "ground pieces,", len(ground["covers"]) // 5, "covers,", len(spots), "parking places in", len(zones), "zones,", len(nodes), "road nodes")
print(Counter(b["kind"] for b in buildings), len(trees) // 3, "trees", len(lamps) // 3, "lamps", len(poles["poles"]), "road signs")
