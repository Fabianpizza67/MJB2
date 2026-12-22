"""The big part of the island: everything east of x 373 and south of z -104.6, and the prison island. Used by make_island.py, which writes the
data. Roads are described once here; the ground (roads, cycle paths, pavements, parking bays) is painted on a grid of half metres, so junctions
come out right by themselves, and is then cut into as few rectangles as possible."""
import math
import random

R = random.Random(717)
X0, X1, Z0, Z1 = -162, 1020, -365, 105     # the grid; the real edges of the land are in World/MapLayout.cs
STEP = 0.5
W, H = int((X1 - X0) / STEP), int((Z1 - Z0) / STEP)

# What the ground can be. The numbers are used in World/Expansion/MainlandPart.cs and World/Island/GroundBuilder.cs.
NONE, GRASS, ROAD, BIKE, WALK, LOT, DROP, PLAZA, PATH, WATER, SAND, CONCRETE, WHEAT, GREENS, SOIL, FIELD = range(16)
COVERS = (SAND, CONCRETE, WHEAT, GREENS, SOIL, FIELD)

ZON, SCHIP, MARKT, BESTUUR, HAVEN, POLDER, STRAND, VEST = ("Zonnehaven", "Schipperswijk", "Marktkwartier", "Bestuurswijk", "Havendistrict", "Polderland", "Strandbuurt", "Vestingeiland")

grid = [bytearray(W) for _ in range(H)]


def paint(x0, x1, z0, z1, what, only=None):
    a, b = max(0, round((min(x0, x1) - X0) / STEP)), min(W, round((max(x0, x1) - X0) / STEP))
    c, d = max(0, round((min(z0, z1) - Z0) / STEP)), min(H, round((max(z0, z1) - Z0) / STEP))
    for row in range(c, d):
        if only is None:
            grid[row][a:b] = bytes([what]) * (b - a)
        else:
            line = grid[row]
            for i in range(a, b):
                if line[i] in only:
                    line[i] = what


# Every road: along x or z, its middle, the kind (M main street with cycle paths, N street, C country road) and the names of its stretches.
ROADS = [
    ("x", 13, "M", [("Zonnebrug", 361.8, 385, ZON), ("Zonnekade", 385, 520, ZON), ("Oosterkade", 520, 650, ZON), ("Havenweg", 650, 870, HAVEN), ("Kraanweg", 870, 985, HAVEN)]),
    ("x", -13, "M", [("Maanbrug", 361.8, 385, SCHIP), ("Maankade", 385, 520, SCHIP), ("Sterrenkade", 520, 650, SCHIP)]),
    ("x", 58, "N", [("Tulpenstraat", 392, 520, ZON), ("Narcisstraat", 520, 650, ZON)]),
    ("x", -58, "N", [("Schippersstraat", 392, 520, SCHIP), ("Stuurmansstraat", 520, 650, SCHIP)]),
    ("x", -118, "M", [("Marktstraat", 392, 520, MARKT), ("Kaasmarkt", 520, 650, MARKT)]),
    ("x", -75, "N", [("Raadhuislaan", 650, 818, BESTUUR), ("Postlaan", 818, 985, BESTUUR)]),
    ("x", -160, "C", [("Polderweg", -140, 60, POLDER), ("Molenweg", 60, 178, POLDER), ("Veldweg", 178, 325, POLDER), ("Grensweg", 325, 392, POLDER)]),
    ("x", -160, "M", [("Zuidsingel", 392, 520, MARKT), ("Oostsingel", 520, 650, MARKT), ("Dijkstraat", 650, 818, BESTUUR), ("Vuurtorenweg", 818, 985, BESTUUR)]),
    ("x", -330, "C", [("Zuiderdijk", -140, 178, POLDER), ("Zanddijk", 178, 392, POLDER), ("Hoge Dijk", 392, 650, POLDER), ("Oosterdijk", 650, 985, POLDER)]),
    ("x", 60, "N", [("Loodskade", 760, 870, HAVEN), ("Containerweg", 870, 985, HAVEN)]),
    ("x", -130, "N", [("Vestingweg", 985, 1020, VEST)]),
    ("z", 178, "N", [("Polderlaan", -160, -61, POLDER)]),
    ("z", 325, "N", [("Weidelaan", -160, -61, POLDER)]),
    ("z", 392, "N", [("Bollenlaan", 13, 58, ZON), ("Grensbrug", -13, 13, ZON), ("Loodslaan", -58, -13, SCHIP), ("Kompaslaan", -118, -58, SCHIP), ("Botermarkt", -160, -118, MARKT)]),
    ("z", 520, "N", [("Hyacintlaan", 13, 58, ZON), ("Vissersbrug", -13, 13, ZON), ("Ankerlaan", -58, -13, SCHIP), ("Zeilmakerslaan", -118, -58, SCHIP), ("Vismarkt", -160, -118, MARKT)]),
    ("z", 650, "M", [("Strandlaan", 13, 90, STRAND), ("Zeelaan", -75, 13, BESTUUR), ("Stationslaan", -160, -75, BESTUUR)]),
    ("z", 650, "C", [("Duinweg", -330, -160, POLDER)]),
    ("z", -140, "C", [("Westdijk", -330, -160, POLDER)]),
    ("z", 60, "C", [("Boerenweg", -330, -160, POLDER)]),
    ("z", 760, "N", [("Veerstraat", 13, 60, HAVEN)]),
    ("z", 870, "N", [("Pakhuisstraat", 13, 60, HAVEN)]),
    ("z", 818, "N", [("Griffielaan", -160, -75, BESTUUR)]),
    ("z", 985, "N", [("Containerkade", 13, 60, HAVEN), ("Kustweg", -160, 13, BESTUUR)]),
    ("z", 985, "C", [("Duinzoom", -330, -160, POLDER)]),
]
WALKS = {"M": 8.0, "N": 6.5, "C": 3.0}
LIMITS = {"M": 50, "N": 30, "C": 80}

# Footpaths and cycle paths: name, district, width, points.
PATHS = [
    ("Tulpenpad", ZON, 3, 400, 80, 640, 80), ("Bloemenpad", ZON, 3, 456, 64, 456, 80), ("Dahliapad", ZON, 3, 584, 64, 584, 80), ("Kustpad", ZON, 3, 400, 96, 640, 96),
    ("Strandpad", STRAND, 3, 656, 72, 750, 72), ("Schelpenpad", STRAND, 3, 700, 21, 700, 72), ("Veerplein", HAVEN, 20, 790, 92, 850, 92), ("Meeuwenpad", HAVEN, 3, 745, 72, 745, 96),
    ("Touwpad", SCHIP, 3, 456, -80, 456, -64), ("Netpad", SCHIP, 3, 584, -80, 584, -64), ("Kruidenpad", MARKT, 3, 456, -110, 456, -98), ("Honingpad", MARKT, 3, 584, -110, 584, -98),
    ("Marktplein", MARKT, 18, 590, -139, 608, -139), ("Singelpad", MARKT, 3, 400, -172, 640, -172), ("Raadspad", BESTUUR, 3, 735, -118, 735, -82), ("Bestuurspark", BESTUUR, 3, 662, -118, 806, -118),
    ("Zegelpad", BESTUUR, 3, 690, -152, 690, -118), ("Dossierpad", BESTUUR, 3, 900, -152, 900, -82), ("Wachtpad", BESTUUR, 3, 830, -118, 972, -118), ("Zeepad", BESTUUR, 3, 1002, -120, 1002, 5),
    ("Korenpad", POLDER, 3, -40, -326, -40, -164), ("Haverpad", POLDER, 3, 120, -326, 120, -164), ("Klaverpad", POLDER, 3, 186, -326, 186, -164), ("Ganzenpad", POLDER, 3, 450, -326, 450, -176),
    ("Kievitpad", POLDER, 3, 550, -326, 550, -176), ("Reigerpad", POLDER, 3, 658, -326, 658, -170), ("Zuidstrandpad", POLDER, 3, -140, -350, 985, -350), ("Slotpad", VEST, 3, 1090, -130, 1090, -110),
]

BAYS = []          # x, z, yaw, number, width
ZONES = []         # name, bounds
KEEP = []          # places without trees


def lot(name, x0, x1, z0, z1, along, entry, first=1, rows=2):
    """A car park: an aisle in the middle and bays on both sides. along: the aisle runs along x or z. entry: a rectangle to the road."""
    paint(x0, x1, z0, z1, LOT)
    if entry:
        paint(*entry, DROP, (WALK, GRASS))
        paint(*entry, LOT, (GRASS,))
    ZONES.append((name, x0, x1, z0, z1))
    KEEP.append((x0 - 1, x1 + 1, z0 - 1, z1 + 1))
    number = first
    pitch, deep = 2.7, 5.2
    a0, a1 = (x0, x1) if along == "x" else (z0, z1)
    count = int((a1 - a0 - 1) / pitch)
    start = (a0 + a1 - count * pitch) / 2 + pitch / 2
    for side in range(rows):
        for i in range(count):
            at = start + i * pitch
            if along == "x":
                z = z1 - deep / 2 - 0.2 if side == 0 else z0 + deep / 2 + 0.2
                spot, yaw = (at, z), (180 if side == 0 else 0)
            else:
                x = x1 - deep / 2 - 0.2 if side == 0 else x0 + deep / 2 + 0.2
                spot, yaw = (x, at), (270 if side == 0 else 90)
            if entry and min(entry[0], entry[1]) - 1.4 < spot[0] < max(entry[0], entry[1]) + 1.4 and min(entry[2], entry[3]) - 1.4 < spot[1] < max(entry[2], entry[3]) + 1.4:
                continue
            BAYS.append((round(spot[0], 2), round(spot[1], 2), yaw, number, pitch))
            number += 1
    return number


def street_bays(name, axis, line, a, b, side):
    """Bays along the kerb, cut into the pavement of a street."""
    count = int((b - a) / 6.0)
    start = (a + b) / 2 - count * 3.0
    near, far = line + side * 3.0, line + side * 5.5
    if axis == "x":
        paint(start, start + count * 6.0, near, far, LOT)
        ZONES.append((name, start, start + count * 6.0, min(near, far), max(near, far)))
    else:
        paint(near, far, start, start + count * 6.0, LOT)
        ZONES.append((name, min(near, far), max(near, far), start, start + count * 6.0))
    for i in range(count):
        at = start + 3.0 + i * 6.0
        mid = line + side * 4.25
        BAYS.append((round(at if axis == "x" else mid, 2), round(mid if axis == "x" else at, 2), (90 if side < 0 else 270) if axis == "x" else (0 if side > 0 else 180), 0, 2.4))


def pieces(axis, line, cls, names):
    return min(n[1] for n in names), max(n[2] for n in names)


def ground():
    paint(X0, X1, Z0, Z1, GRASS)
    paint(X0, 373, -104.5, Z1, NONE)
    # The canal through the new town, with a quay of its own.
    paint(373, 600, -5.5, 5.5, WATER)
    for axis, line, cls, names in ROADS:
        a, b = pieces(axis, line, cls, names)
        a, b = a if a < 373 and axis == "x" and abs(line) < 20 else a - (3 if cls != "C" else 3), b + (0 if b >= 1020 else 3)
        wide = WALKS[cls]
        if cls != "C":
            if axis == "x":
                paint(a - (3 if a > 380 else 0), b + (0 if b >= 1020 else 3), line - wide, line + wide, WALK, (GRASS, WALK))
            else:
                paint(line - wide, line + wide, a - 3, b + 3, WALK, (GRASS, WALK))
    for axis, line, cls, names in ROADS:
        a, b = pieces(axis, line, cls, names)
        if cls == "M":
            for s in (-1, 1):
                if axis == "x":
                    paint(a, b, line + s * 3, line + s * 5, BIKE, (GRASS, WALK))
                else:
                    paint(line + s * 3, line + s * 5, a, b, BIKE, (GRASS, WALK))
    for axis, line, cls, names in ROADS:
        a, b = pieces(axis, line, cls, names)
        a, b = a - 3, min(b + 3, 1020)
        what = (GRASS, WALK, BIKE)
        if axis == "x":
            paint(a, b, line - 3, line + 3, ROAD, what)
        else:
            paint(line - 3, line + 3, a, b, ROAD, what)
    for name, district, wide, xa, za, xb, zb in PATHS:
        half = wide / 2
        what = PLAZA if wide > 5 else PATH
        paint(min(xa, xb) - (half if xa == xb else 0), max(xa, xb) + (half if xa == xb else 0), min(za, zb) - (half if za == zb else 0), max(za, zb) + (half if za == zb else 0), what, (GRASS,))

    # Fields of the farmland; the two big empty ones are kept for later.
    for i, x in enumerate(range(-132, 52, 23)):
        for j, z in enumerate((-318, -268, -218)):
            if not (x < -38 < x + 21) and not (z == -218 and x in range(-109, 30)):
                paint(x, x + 20, z, z + 40, (WHEAT, GREENS, SOIL, FIELD)[(i + j * 3) % 4], (GRASS,))
    for i, x in enumerate(range(400, 640, 24)):
        for j, z in enumerate((-318, -268)):
            if not any(p - 2 < x + 21 and x < p + 2 for p in (450, 550)):
                paint(x, x + 21, z, z + 42, (GREENS, WHEAT, FIELD, SOIL)[(i + j) % 4], (GRASS,))
    # The beach, the ferry quay and the cargo quay.
    paint(662, 742, 76, 105, SAND, (GRASS,))
    paint(772, 862, 82, 105, CONCRETE, (GRASS,))
    paint(994, 1020, 14, 105, CONCRETE, (GRASS,))
    paint(878, 994, 88, 105, CONCRETE, (GRASS,))

    # The aprons in front of the warehouses and the farm yards.
    for x0, x1, z0, z1 in ((60, 100, -196, -166), (-20, 20, -196, -166), (408, 440, -200, -176), (580, 612, -200, -176)):
        paint(x0, x1, z0, z1, CONCRETE, (GRASS,))
    # Parking: bays along the quiet streets.
    for name, axis, line, a, b in (("Tulpenstraat", "x", 58, 402, 510), ("Narcisstraat", "x", 58, 530, 640), ("Schippersstraat", "x", -58, 402, 510), ("Stuurmansstraat", "x", -58, 530, 640),
                                   ("Raadhuislaan", "x", -75, 662, 806), ("Postlaan", "x", -75, 830, 972), ("Loodskade", "x", 60, 772, 858), ("Containerweg", "x", 60, 882, 972)):
        for side in (-1, 1):
            street_bays(name + (" north" if side > 0 else " south"), axis, line, a, b, side)
    for name, line, a, b in (("Bollenlaan", 392, 24, 46), ("Hyacintlaan", 520, 24, 46), ("Loodslaan", 392, -46, -24), ("Ankerlaan", 520, -46, -24), ("Griffielaan", 818, -148, -86), ("Kustweg", 985, -122, -86), ("Kustweg north", 985, -64, 2)):
        for side in (-1, 1):
            street_bays(name + (" east" if side > 0 else " west"), "z", line, a, b, side)
    # Car parks.
    lot("P1 Schippersstraat west", 402, 452, -96, -80, "x", (395, 402, -91, -85))
    lot("P2 Schippersstraat east", 530, 580, -96, -80, "x", (523, 530, -91, -85))
    lot("P3 Supermarket", 488, 512, -147, -127, "z", (497, 503, -127, -121))
    lot("P4 Shopping street", 614, 640, -147, -127, "z", (624, 630, -127, -121))
    lot("P5 Police station", 716, 742, -66, -44, "z", (726, 732, -78, -66))
    lot("P6 Town services", 776, 802, -66, -44, "z", (786, 792, -78, -66))
    lot("P7 Ferry terminal", 768, 794, 68, 82, "x", (778, 784, 60, 68))
    lot("P8 Harbour", 720, 746, 24, 40, "x", (730, 736, 13, 24))
    lot("P9 Beach", 662, 688, 30, 46, "x", (653, 662, 35, 41))
    lot("P10 Prison bridge", 996, 1016, -156, -138, "x", (988, 996, -150, -144))
    # Parking courts between the houses.
    for x in (505, 635):
        lot("Court %d" % x, x - 7, x + 5, 66, 78, "z", (x - 4, x + 2, 61, 66), rows=1)


def cut(kind_of, longest):
    """Cuts the grid into rectangles of one kind; kind_of gives 0 for places to leave out."""
    done = [bytearray(W) for _ in range(H)]
    kinds = [kind_of(k) for k in range(16)]
    out = []
    most = int(longest / STEP)
    for z in range(H):
        row = grid[z]
        x = 0
        while x < W:
            what = kinds[row[x]]
            if done[z][x] or not what:
                x += 1
                continue
            end = x
            while end < W and end - x < most and not done[z][end] and kinds[row[end]] == what:
                end += 1
            low = z + 1
            while low < H and low - z < most:
                other = grid[low]
                if any(done[low][i] or kinds[other[i]] != what for i in range(x, end)):
                    break
                low += 1
            for k in range(z, low):
                done[k][x:end] = b"\1" * (end - x)
            out.extend([what, X0 + x * STEP, X0 + end * STEP, Z0 + z * STEP, Z0 + low * STEP])
            x = end
    return out


def rectangles():
    """The ground itself: fields, sand and concrete lie on grass."""
    return cut(lambda k: 0 if k in (NONE, WATER) else GRASS if k in COVERS else k, 80)


def covers():
    """Fields, sand and concrete, in pieces that fit the cells of 40 m."""
    return cut(lambda k: k if k in COVERS else 0, 40)


def at(x, z):
    i, k = int((x - X0) / STEP), int((z - Z0) / STEP)
    return grid[k][i] if 0 <= i < W and 0 <= k < H else NONE


def free(x, z, room, kinds=(GRASS,)):
    """Only this kind of ground around a place, and no car park."""
    if any(a <= x <= b and c <= z <= d for a, b, c, d in KEEP):
        return False
    return all(at(x + dx * room, z + dz * room) in kinds for dx in (-1, 0, 1) for dz in (-1, 0, 1))
