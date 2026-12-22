"""Everything that stands on the ground of island_east.py: buildings, trees, lamps, signs, the graph for the navigation, speed limits, traffic
lights and speed cameras. make_island.py adds it behind what was there before, so doors and house numbers of the old part never change."""
import math

import island_east as e
from island_east import R, ZON, SCHIP, MARKT, BESTUUR, HAVEN, POLDER, STRAND, VEST

streets, buildings, signs, trees, lamps, bins, racks, boards, places = [], [], [], [], [], [], [], [], []
numbers = {}
DISTRICTS = [(VEST, 1020, 1175, -185, -75), (STRAND, 640, 756, 21, 112), (HAVEN, 756, 1030, -3, 112), (HAVEN, 658, 756, -3, 21), (ZON, 373, 658, 0, 112), (SCHIP, 373, 640, -98, 0),
             (MARKT, 385, 640, -176, -98), (BESTUUR, 640, 1030, -176, -3), (POLDER, -165, 1030, -370, -104)]

# Main junctions with traffic lights: x, z.
LIGHTS = [(392, 13), (520, 13), (650, 13), (392, -13), (520, -13), (650, -75), (392, -118), (520, -118), (650, -160), (870, 13), (818, -160), (520, -160)]
# Speed cameras: name, x, z, along x or z, how wide the road is.
CAMERAS = [("Havenweg", 700, 13, "x"), ("Oosterkade", 585, 13, "x"), ("Marktstraat", 450, -118, "x"), ("Molenweg", 120, -160, "x"), ("Oosterdijk", 820, -330, "x"), ("Duinweg", 650, -250, "z")]


def house(kind, street, side, x, z, yaw, width, depth, floors, height, name="", door=0.0, gable=0, colour=0):
    """side 0: odd numbers, 1: even numbers."""
    n = numbers.get((street, side), 1 + side)
    numbers[(street, side)] = n + 2
    buildings.append({"kind": kind, "name": name, "street": street, "number": str(n), "x": round(x, 2), "z": round(z, 2), "yaw": yaw, "width": round(width, 2), "depth": depth,
                      "floors": floors, "floorHeight": height, "door": round(door, 2), "gable": gable, "colour": colour, "seed": R.randrange(1, 100000)})
    e.KEEP.append(box(buildings[-1], 2))


def box(b, room=0.0):
    w, d = b["width"] / 2 + room, b["depth"]
    if b["yaw"] == 180:
        return b["x"] - w, b["x"] + w, b["z"] - room, b["z"] + d + room
    if b["yaw"] == 0:
        return b["x"] - w, b["x"] + w, b["z"] - d - room, b["z"] + room
    if b["yaw"] == 90:
        return b["x"] - d - room, b["x"] + room, b["z"] - w, b["z"] + w
    return b["x"] - room, b["x"] + d + room, b["z"] - w, b["z"] + w


def line_of(kind, street, side, x0, x1, z, yaw, widths, depth, floors, height, gap=0.0, names=None):
    """Houses side by side from west to east."""
    x, i = x0, 0
    while x1 - x >= min(widths) - 0.01:
        w = R.choice([v for v in widths if v <= x1 - x + 0.01])
        rest = x1 - x - w
        if 0 < rest < min(widths) and w + rest <= max(widths) + 1.6:
            w += rest
        edge = w / 2 - 1.3
        door = {"canalhome": R.choice([-1, 1]) * edge, "rowhome": (-1 if i % 2 else 1) * edge, "shop": R.choice([-1, 0, 1]) * (w / 2 - 1.8), "warehouse": 0.0}.get(kind, 0.0)
        house(kind, street, side, x + w / 2, z, yaw, w, depth, R.choice(floors), height, names[i % len(names)] if names else "", door, R.randrange(4), R.randrange(8))
        x += w + gap
        i += 1


def town():
    canal, row = [5.6, 6.2, 6.8, 7.4], [6.0]
    for x0, x1, north, south in ((400, 512, "Zonnekade", "Maankade"), (528, 641, "Oosterkade", "Sterrenkade")):
        line_of("canalhome", north, 0, x0, x1, 21, 180, canal, 11.0, [3, 3, 4], 3.0)
        line_of("canalhome", south, 0, x0, x1, -21, 0, canal, 11.0, [3, 3, 4], 3.0)
    line_of("rowhome", "Tulpenstraat", 0, 400, 512, 51.5, 0, row, 9.0, [2], 2.9)
    line_of("rowhome", "Narcisstraat", 0, 528, 641, 51.5, 0, row, 9.0, [2], 2.9)
    line_of("rowhome", "Tulpenstraat", 1, 400, 454, 64.5, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Tulpenstraat", 1, 458, 496, 64.5, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Narcisstraat", 1, 528, 582, 64.5, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Narcisstraat", 1, 586, 624, 64.5, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Schippersstraat", 0, 400, 512, -51.5, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Stuurmansstraat", 0, 528, 641, -51.5, 180, row, 9.0, [2], 2.9)
    for x, street, name in ((417, "Schippersstraat", "De Schipper"), (442, "Schippersstraat", "De Loods"), (472, "Schippersstraat", "De Bootsman"), (498, "Schippersstraat", "De Stuurman"),
                            (544, "Stuurmansstraat", "Het Anker"), (570, "Stuurmansstraat", "Het Kompas"), (600, "Stuurmansstraat", "Het Zeil"), (627, "Stuurmansstraat", "Het Roer")):
        house("units", street, 1, x, -64.5, 0, 24 if x not in (442, 570) else 22, 13.0, 4, 2.8, name, 0, 0, R.randrange(8))
    shops = ["Bakkerij", "Bloemen", "Boekhandel", "Fietsen", "Kaaswinkel", "Kleding", "Speelgoed", "Drogist", "Huis en Tuin", "Muziek", "Schoenen", "Thee en Koffie"]
    line_of("shop", "Marktstraat", 0, 400, 454, -110, 180, [8.0, 9.0, 10.0], 11.0, [2, 3], 3.3, 0, shops)
    line_of("shop", "Marktstraat", 0, 458, 512, -110, 180, [8.0, 9.0, 10.0], 11.0, [2, 3], 3.3, 0, shops[6:] + shops[:6])
    line_of("shop", "Kaasmarkt", 0, 528, 582, -110, 180, [8.0, 9.0, 10.0], 11.0, [2, 3], 3.3, 0, shops[3:] + shops[:3])
    line_of("shop", "Kaasmarkt", 0, 586, 640, -110, 180, [8.0, 9.0, 10.0], 11.0, [2, 3], 3.3, 0, shops[9:] + shops[:9])
    line_of("shop", "Marktstraat", 1, 400, 452, -126, 0, [8.0, 9.0, 10.0], 11.0, [2, 3], 3.3, 0, shops[5:] + shops[:5])
    house("market", "Marktstraat", 1, 471, -126, 0, 28, 18.0, 1, 4.4, "Supermarkt", 0, 0, 2)
    line_of("shop", "Kaasmarkt", 1, 528, 586, -126, 0, [8.0, 9.0, 10.0], 11.0, [2, 3], 3.3, 0, shops[2:] + shops[:2])
    line_of("rowhome", "Zuidsingel", 0, 400, 456, -152, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Oostsingel", 0, 528, 588, -152, 180, row, 9.0, [2], 2.9)

    house("police", "Raadhuislaan", 0, 698, -68.5, 180, 30, 18.0, 2, 3.6, "Politie", 0, 0, 1)
    house("post", "Raadhuislaan", 0, 760, -68.5, 180, 18, 13.0, 2, 3.6, "Post", 0, 0, 3)
    house("foodbank", "Postlaan", 0, 828, -68.5, 180, 15, 12.0, 1, 3.8, "Voedselbank", 0, 0, 5)
    office = ["Notaris", "Makelaar", "Verzekering", "Architect", "Drukkerij", "Reisbureau", "Accountant", "Uitzendbureau"]
    line_of("office", "Raadhuislaan", 1, 664, 732, -81.5, 0, [14.0, 16.0], 12.0, [3, 4], 3.3, 3.0, office)
    line_of("office", "Raadhuislaan", 1, 738, 806, -81.5, 0, [14.0, 16.0], 12.0, [3, 4], 3.3, 3.0, office[4:] + office[:4])
    line_of("office", "Postlaan", 1, 832, 896, -81.5, 0, [14.0, 16.0], 12.0, [3, 4], 3.3, 3.0, office[2:] + office[:2])
    line_of("rowhome", "Postlaan", 1, 906, 972, -81.5, 0, row, 9.0, [2], 2.9)
    line_of("rowhome", "Postlaan", 0, 906, 972, -68.5, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Dijkstraat", 0, 664, 686, -152, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Dijkstraat", 0, 696, 804, -152, 180, row, 9.0, [2], 2.9)
    line_of("rowhome", "Vuurtorenweg", 0, 832, 896, -152, 180, row, 9.0, [2], 2.9)
    line_of("office", "Havenweg", 1, 664, 720, 5, 0, [14.0, 16.0], 12.0, [2, 3], 3.3, 4.0, office[5:7] + ["Rijschool"] + office[:5])
    line_of("warehouse", "Havenweg", 1, 760, 856, 5, 0, [20.0, 24.0], 20.0, [1], 6.0, 6.0, ["Autohuis", "Garage", "Loods C", "Loods D"])
    line_of("warehouse", "Kraanweg", 0, 884, 940, 21, 180, [20.0, 24.0], 20.0, [1], 6.0, 6.0, ["Loods E", "Loods F"])
    house("warehouse", "Containerkade", 0, 978.5, 38, 90, 26, 20.0, 1, 6.5, "Havenloods", 0, 0, 3)
    house("warehouse", "Loodskade", 0, 786, 53.5, 0, 20, 14.0, 1, 5.5, "Loods G", 0, 0, 2)
    house("warehouse", "Loodskade", 0, 838, 53.5, 0, 20, 14.0, 1, 5.5, "Loods H", 0, 0, 6)
    house("harbour", "Containerweg", 1, 906, 66.5, 180, 18, 12.0, 2, 3.4, "Havenkantoor", 0, 0, 4)
    house("ferry", "Loodskade", 1, 826, 66.5, 180, 30, 14.0, 1, 4.6, "Veerterminal", 0, 0, 0)
    # The farmland: farmhouses can only be seen from outside, the barns are open.
    for x, z, street in ((70, -178, "Molenweg"), (-10, -178, "Polderweg"), (418, -186, "Zuidsingel"), (590, -186, "Oostsingel")):
        house("farm", street, 1, x, z, 0, 12, 9.0, 2, 3.0, "", 0, 0, R.randrange(8))
        house("barn", street, 1, x + 19, z, 0, 14, 18.0, 1, 5.0, "", 0, 0, R.randrange(3))
    house("barn", "Boerenweg", 0, 66, -240, 270, 14, 18.0, 1, 5.0, "", 0, 0, 1)
    house("barn", "Zuiderdijk", 0, 100, -322, 180, 14, 18.0, 1, 5.0, "", 0, 0, 2)
    house("prison", "Slotpad", 0, 1108, -118, 270, 36, 26.0, 1, 4.2, "Penitentiaire Inrichting", 0, 0, 6)
    places.extend([("Supermarket Marktstraat", 471, -124), ("Shopping street", 520, -118), ("Police station", 698, -67), ("Post office", 760, -67), ("Food bank", 828, -67), ("Car dealer", 772, 6.5), ("Garage", 802, 6.5), ("Driving school", 710, 6.5), ("Harbour office", 906, 65),
                   ("Ferry terminal", 826, 65), ("Cargo quay", 1004, 60), ("Warehouse", 981, 38), ("Beach", 700, 80), ("Prison island", 1092, -124), ("Farmland", 60, -170), ("South sea dyke", 300, -330),
                   ("Land kept for an airport (west)", 285, -245), ("Land kept for an airport (east)", 815, -245)])
    boards.extend([(285, -166, 0, "Reserved: airport west"), (815, -169, 0, "Reserved: airport east"), (520, -178, 0, "Farmland: free plots later"), (727, 22.6, 180, "P8 Harbour"), (779, 66.9, 180, "P7 Ferry"),
                   (508, -125.6, 0, "P3 Supermarket"), (620, -125.6, 0, "P4 Marktstraat"), (722, -68.0, 180, "P5 Police station"), (782, -68.0, 180, "P6 Town services"), (658.5, 33, 270, "P9 Beach"),
                   (993, -142, 270, "P10 Prison bridge"), (398.8, -83, 90, "P1 Schippersstraat"), (526.8, -83, 90, "P2 Stuurmansstraat")])


def crossings(axis, line, a, b):
    """The other roads that meet this one: (place along it, class)."""
    out = {}
    for ax, other, cls, names in e.ROADS:
        if ax == axis:
            continue
        lo, hi = e.pieces(ax, other, cls, names)
        if lo - 1 <= line <= hi + 1 and a - 1 <= other <= b + 1:
            out[other] = max(out.get(other, "C"), cls, key="CNM".index)
    return out


def main_lights():
    """x, z, half width along x, half width along z, arms (1 east, 2 west, 4 north, 8 south)."""
    out = []
    for x, z in LIGHTS:
        mask, half, seen = 0, {"x": 5.0, "z": 3.4}, set()
        for axis, line, cls, names in e.ROADS:
            lo, hi = e.pieces(axis, line, cls, names)
            here, along = (z, x) if axis == "x" else (x, z)
            if line != here or not lo - 1 <= along <= hi + 1:
                continue
            half[axis] = max(half[axis] if axis in seen else 0, 5.0 if cls == "M" else 3.4)
            seen.add(axis)
            mask |= (1 if axis == "x" else 4) if hi > along + 1 else 0
            mask |= (2 if axis == "x" else 8) if lo < along - 1 else 0
        out.append([x, z, half["x"], half["z"], mask])
    return out


def add_streets():
    for axis, line, cls, names in e.ROADS:
        for name, a, b, district in names:
            pts = [a, line, b, line] if axis == "x" else [line, a, line, b]
            streets.append({"name": name, "district": district, "kind": "bridge" if name.endswith("brug") else "road", "width": 6, "points": [float(p) for p in pts]})
            if not name.endswith("brug"):
                add_signs(name, axis, line, a, b, e.WALKS[cls] - 0.35 if cls != "C" else 4.4)
    for name, district, wide, xa, za, xb, zb in e.PATHS:
        streets.append({"name": name, "district": district, "kind": "square" if wide > 5 else "path", "width": wide, "points": [float(v) for v in (xa, za, xb, zb)]})
        axis = "x" if za == zb else "z"
        add_signs(name, axis, za if axis == "x" else xa, xa if axis == "x" else za, xb if axis == "x" else zb, wide / 2 + 0.9)


def add_signs(name, axis, line, a, b, off):
    lo, hi = min(a, b), max(a, b)
    todo.append((name, axis, line, lo, hi, off))


todo = []


def on_street(x, z, room=0.7):
    for s in streets:
        p = s["points"]
        if min(p[0], p[2]) - s["width"] / 2 - room < x < max(p[0], p[2]) + s["width"] / 2 + room and min(p[1], p[3]) - s["width"] / 2 - room < z < max(p[1], p[3]) + s["width"] / 2 + room:
            return True
    return False


def in_house(x, z, room=0.5):
    return any(a - room < x < b + room and c - room < z < d + room for a, b, c, d in (box(k) for k in buildings))


def place_signs():
    for name, axis, line, lo, hi, off in todo:
        spots = [lo + 11, hi - 11] if hi - lo > 40 else [(lo + hi) / 2]
        if hi - lo > 160:
            spots.insert(1, (lo + hi) / 2)
        for t in spots:
            for step in range(0, 200):
                move = (step + 1) // 2 * 0.5 * (1 if step % 2 else -1)
                side = 1 if (step // 40) % 2 == 0 else -1
                x, z = (t + move, line + side * off) if axis == "x" else (line + side * off, t + move)
                ground = e.at(x, z)
                if ground in (e.GRASS, e.WALK, e.PLAZA) + e.COVERS and not on_street(x, z) and not in_house(x, z) and all(math.hypot(x - o["x"], z - o["z"]) > 1.8 for o in signs):
                    signs.append({"street": name, "x": round(x, 2), "z": round(z, 2), "yaw": (180.0 if side > 0 else 0.0) if axis == "x" else (270.0 if side > 0 else 90.0)})
                    break


def clear(x, z, room):
    return not on_street(x, z, room) and not in_house(x, z, room) and all(math.hypot(x - s["x"], z - s["z"]) > 1.2 for s in signs)


def green():
    for axis, line, cls, names in e.ROADS:
        a, b = e.pieces(axis, line, cls, names)
        a = max(a, 380) if axis == "x" and abs(line) < 20 else a
        out = {"M": 7.2, "N": 6.1, "C": 5.0}[cls]
        step = 13
        i = 0
        t = a + 9
        while t < b - 8:
            for side in (-1, 1):
                x, z = (t, line + side * out) if axis == "x" else (line + side * out, t)
                kind = e.at(x, z)
                lamp = (i + (side > 0)) % 2 == 0
                if kind == (e.GRASS if cls == "C" else e.WALK) and clear(x, z, 0.9):
                    yaw = (0.0 if side > 0 else 180.0) if axis == "x" else (90.0 if side > 0 else 270.0)
                    if cls == "C":
                        if not lamp:
                            trees.extend([x, z, round(R.uniform(1.1, 1.6), 2)])
                    elif lamp:
                        lamps.extend([x, z, yaw])
                    elif cls == "M":
                        trees.extend([x, z, round(R.uniform(0.85, 1.1), 2)])
            i += 1
            t += step if cls != "C" else 17
    # Parks, gardens and little woods.
    woods = [(398, 646, 84, 94, 26), (398, 646, 98, 103, 24), (375, 384, 24, 100, 12), (375, 384, -100, -24, 12), (660, 975, -150, -100, 60), (660, 975, -60, -14, 34), (990, 1016, -120, -6, 22), (398, 640, -186, -170, 26),
             (-158, 170, -156, -108, 46), (186, 318, -156, -108, 26), (332, 386, -156, -108, 14), (-150, 385, -362, -340, 40), (395, 1010, -362, -340, 46), (-60, 50, -214, -170, 10), (70, 170, -320, -200, 18), (690, 756, 48, 68, 10)]
    for x0, x1, z0, z1, count in woods:
        tries = 0
        while count > 0 and tries < 900:
            tries += 1
            x, z = R.uniform(x0, x1), R.uniform(z0, z1)
            if e.free(x, z, 1.6) and clear(x, z, 1.5) and all(math.hypot(x - trees[i], z - trees[i + 1]) > 5 for i in range(0, len(trees), 3)):
                trees.extend([round(x, 2), round(z, 2), round(R.uniform(0.9, 1.6), 2)])
                count -= 1
    for x, z in ((430, 7.4), (560, 7.4), (430, -7.4), (560, -7.4), (420, -111), (486, -111), (560, -111), (600, -125), (698, -81.0), (771, -69.0), (880, 65.4), (700, 73.8)):
        if clear(x, z, 0.2):
            bins.extend([float(x), float(z)])
    for x, z, yaw in ((452, 6.8, 0), (548, 6.8, 0), (452, -6.8, 0), (548, -6.8, 0), (436, -111.6, 0), (560, -111.6, 0), (606, -146, 0), (800, 98, 0)):
        racks.extend([float(x), float(z), float(yaw)])


# ---------------------------------------------------------------- navigation, limits and road signs

def graph(old):
    """Adds nodes and edges behind the old ones; the first ones hang on nodes that are there already."""
    ids = {}
    join = {(361.8, 13): "isl_cn", (361.8, -13): "isl_cs", (178, -61): "isl_ab", (325, -61): "isl_cb"}
    nodes, edges = [], []

    def node(x, z):
        key = (x, z)
        if key in join:
            return join[key]
        if key not in ids:
            ids[key] = "m%d" % len(ids)
            nodes.append({"id": ids[key], "x": x, "z": z})
        return ids[key]

    for axis, line, cls, names in e.ROADS:
        a, b = e.pieces(axis, line, cls, names)
        cuts = {a, b} | {n[1] for n in names} | {n[2] for n in names} | {c for c in crossings(axis, line, a, b)}
        cuts = sorted(c for c in cuts if a <= c <= b)
        # Two cuts closer than 4 m are one place.
        for p, q in zip(cuts, cuts[1:]):
            name = next(n[0] for n in names if n[1] <= (p + q) / 2 <= n[2])
            one = node(p, line) if axis == "x" else node(line, p)
            two = node(q, line) if axis == "x" else node(line, q)
            edges.append({"from": one, "to": two, "street": name})
    # Over the bridge to the gate of the prison.
    edges.append({"from": node(1020, -130), "to": node(1100, -130), "street": "Vestingweg"})
    return nodes, edges


def limits():
    areas = []
    for wanted in "MNC":
        for axis, line, cls, names in e.ROADS:
            if cls != wanted:
                continue
            a, b = e.pieces(axis, line, cls, names)
            half = 5.5 if cls != "N" else 6.5
            lo, hi = a - (0 if cls == "M" else 0), b
            r = (lo, hi, line - half, line + half) if axis == "x" else (line - half, line + half, lo, hi)
            if axis == "x" and abs(line) == 13:
                r = (362, hi, line - half, line + half)
            areas.append({"name": names[0][0] + (" to " + names[-1][0] if len(names) > 1 else ""), "kmh": e.LIMITS[cls], "minX": r[0], "maxX": r[1], "minZ": r[2], "maxZ": r[3]})
    return areas


def cameras():
    return [{"id": i + 1, "name": name, "x": x, "z": z, "halfWidth": 5.0, "acrossX": axis == "z"} for i, (name, x, z, axis) in enumerate(CAMERAS)]


def road_signs():
    poles = []

    def pole(x, z, facing, *names):
        for push in range(0, 24):
            px, pz = x + (push * 0.5 if facing in (90,) else -push * 0.5 if facing == 270 else 0), z + (push * 0.5 if facing == 0 else -push * 0.5 if facing == 180 else 0)
            if e.at(px, pz) in (e.WALK, e.GRASS, e.PLAZA) and not on_street(px, pz, 0.3) and not in_house(px, pz) and all(math.hypot(px - o["x"], pz - o["z"]) > 1.0 for o in signs + poles) \
                    and all(math.hypot(px - f[i], pz - f[i + 1]) > 1.0 for f, n in ((lamps, 3), (trees, 3)) for i in range(0, len(f), n)):
                poles.append({"x": round(px, 2), "z": round(pz, 2), "y": 0.15 if e.at(px, pz) != e.GRASS else 0.0, "facing": facing, "signs": list(names)})
                return

    for axis, line, cls, names in e.ROADS:
        a, b = e.pieces(axis, line, cls, names)
        off = {"M": 6.0, "N": 6.0, "C": 4.2}[cls]
        for at, other in sorted(crossings(axis, line, a, b).items()):
            lit = ((at, line) if axis == "x" else (line, at)) in LIGHTS
            for way in (1, -1):
                if way > 0 and at > b - 12 or way < 0 and at < a + 12:
                    continue
                # Leaving the junction: the limit of this road, on the right side of the road, to be read by people driving away.
                if e.LIMITS[other] != e.LIMITS[cls]:
                    t = at + way * 14
                    if axis == "x":
                        pole(t, line - way * off, 270 if way > 0 else 90, "Limit%d" % e.LIMITS[cls])
                    else:
                        pole(line + way * off, t, 180 if way > 0 else 0, "Limit%d" % e.LIMITS[cls])
                # Coming to a bigger road without lights: give way.
                if not lit and "CNM".index(other) > "CNM".index(cls):
                    t = at + way * 9.5
                    if axis == "x":
                        pole(t, line + way * off, 90 if way > 0 else 270, "GiveWay")
                    else:
                        pole(line - way * off, t, 0 if way > 0 else 180, "GiveWay")
    for x, z, facing in ((736, -67.9, 180), (796, -67.9, 180), (776, 66.8, 180), (738, 21.5, 180), (657.6, 43, 270), (494, -125.7, 0), (622, -125.7, 0)):
        pole(x, z, facing, "Parking")
    return poles


def old_spots():
    """Marked places in the old part of the map, where the ground stays as it was: x, z, yaw, number, width, y."""
    spots, zones = [], []

    def add(name, x0, z0, count, dx, dz, yaw, width, y, first=1):
        for i in range(count):
            spots.append((round(x0 + i * dx, 2), round(z0 + i * dz, 2), yaw, first + i if first else 0, width, y))
        xs, zs = [x0, x0 + (count - 1) * dx], [z0, z0 + (count - 1) * dz]
        wide, deep = (width / 2, 2.6) if yaw in (0, 180) else (3.0, width / 2)
        zones.append((name, min(xs) - wide, max(xs) + wide, min(zs) - deep, max(zs) + deep))

    add("P11 Town hall square west", -46, 63, 1, 6, 0, 90, 2.4, 0.15, 0)
    add("P11 Town hall square east", -25, 63, 2, 6, 0, 90, 2.4, 0.15, 0)
    add("P12 Bank and park", 26, -71.5, 2, 6, 0, 270, 2.4, 0.15, 0)
    add("P13 Cafe and locksmith", 339.5, 40.5, 7, 2.7, 0, 0, 2.7, 0.03)
    add("P13 Cafe and locksmith, south row", 339.5, 28.5, 5, 2.7, 0, 180, 2.7, 0.03, 8)
    add("P14 Wilgenhof", 339.5, -40.5, 7, 2.7, 0, 180, 2.7, 0.03)
    add("P14 Wilgenhof, north row", 339.5, -28.5, 5, 2.7, 0, 0, 2.7, 0.03, 8)
    return spots, zones


def make():
    e.ground()
    town()
    add_streets()
    place_signs()
    green()
