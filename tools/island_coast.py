"""The organic coast around the island: a height map of everything outside the old rectangles (beaches, dunes, sea bed), the roads and trees on it,
the racetrack and the boat docks. Used by make_island.py, which calls it last, so nothing that was there before changes its number or place.

CoastHeights.bytes: int32 version, columns, rows; float32 x of every column; float32 z of every row; then per row and column an int16 height in
centimetres; then per row and column a byte with how sandy it is (0 grass, 255 sand). World/Coast/CoastData.cs reads it."""
import math
import random
import struct

import numpy as np

R = random.Random(4711)
STEP = 4
WEST, EAST, SOUTH, NORTH = -640, 1332, -840, 332
DEEP = -6.0
WATER = -0.4

# The places that keep the ground they had: x0, x1, z0, z1. The same list is in CoastData.cs.
OLD = [(-161.8, 373.0, -104.6, 104.6), (-162.0, 1020.0, -365.0, -104.6), (373.0, 1020.0, -104.6, 105.0), (1080.0, 1160.0, -170.0, -90.0)]

MAIN = [(-158, -110), (-176, -72), (-196, -34), (-240, -22), (-300, -46), (-352, -92), (-376, -140), (-344, -190), (-336, -226), (-376, -270), (-424, -322), (-412, -386), (-352, -424), (-282, -430),
        (-215, -470), (-150, -520), (-60, -536), (10, -500), (62, -452), (130, -434), (200, -454), (260, -506), (340, -546), (430, -540), (500, -494), (560, -472), (620, -502), (660, -572),
        (704, -642), (790, -682), (900, -690), (1010, -664), (1104, -622), (1166, -552), (1182, -470), (1158, -390), (1112, -320), (1078, -262), (1046, -222), (1022, -200), (1014, -150), (1016, -84),
        (1030, -66), (1062, -54), (1100, -42), (1130, 0), (1134, 60), (1126, 130), (1112, 190), (1094, 200), (1080, 182), (1082, 120), (1082, 60), (1076, 22), (1056, 4), (1034, 0), (1015, 10),
        (1010, 60), (1008, 98), (940, 98), (860, 98), (762, 100), (740, 114), (712, 121), (694, 128), (692, 160), (696, 204), (682, 240), (650, 262), (596, 268), (540, 256), (492, 220), (444, 212),
        (400, 238), (340, 248), (268, 236), (214, 204), (192, 164), (212, 136), (268, 125), (330, 122), (366, 116), (380, 98), (384, 60), (384, -60), (384, -98), (360, -112), (200, -114), (0, -114), (-120, -114)]
ISLET = [(-352, 40), (-318, 30), (-286, 52), (-282, 88), (-306, 116), (-344, 112), (-374, 84)]

# Roads over the new land: name, district, width, points. They are drawn as smooth bands, so they may turn any way.
COAST_ROADS = [
    ("Westkustweg", "Westduinen", 6, [(-143, -330), (-190, -332), (-248, -318), (-288, -282), (-300, -230), (-290, -180), (-284, -138), (-262, -104), (-238, -74)]),
    ("Zuidstrandweg", "Zuidduinen", 6, [(250, -333), (254, -376), (286, -424), (342, -462), (408, -478)]),
    ("Racebaanweg", "Racebaan", 6, [(620, -333), (622, -366), (646, -392), (690, -402), (760, -404), (960, -404)]),
    ("Jachthavenweg", "Jachthaven", 6, [(650, 91), (650, 118), (652, 150), (654, 188), (652, 222)]),
    ("Noordkustweg", "Noordduinen", 6, [(652, 150), (606, 172), (548, 190), (486, 172), (428, 168), (350, 188), (262, 182)]),
]
COAST_PATHS = [
    ("Havenhoofdpad", "Havendistrict", 3, [(1002, -34), (1040, -30), (1086, -14), (1106, 24), (1108, 80), (1106, 130), (1097, 180)]),
    ("Duinpad", "Westduinen", 3, [(-262, -104), (-300, -84), (-330, -118)]),
    ("Strandduinpad", "Noordduinen", 3, [(486, 172), (470, 196)]),
]
# Where the roads hang on the streets that were there: name of the road, end, nodes of the road graph are found by place.
DISTRICTS = [("Westduinen", -430, -162, -440, 0), ("Zuidduinen", -430, 600, -560, -365), ("Racebaan", 600, 1190, -700, -365), ("Jachthaven", 600, 742, 105, 275), ("Noordduinen", 180, 600, 105, 275),
             ("Havenhoofd", 1020, 1140, -75, 205), ("Meeuwenplaat", -390, -270, 20, 130)]

# Asphalt and concrete areas on the new land: kind (2 asphalt, 11 concrete), x0, x1, z0, z1.
PADS = [(2, 700, 968, -426, -409), (2, -262, -214, -76, -50), (2, 400, 440, -490, -470), (2, 658, 682, 128, 148), (11, 664, 692, 150, 222), (2, 238, 266, 172, 196)]

# The racetrack: the middle line goes round clockwise, seen from above. The start is on the long straight in the north.
TRACK = [(770, -448), (850, -448), (940, -448), (1030, -448), (1084, -460), (1110, -494), (1096, -534), (1048, -554), (992, -538), (946, -514), (900, -520), (878, -556), (898, -598), (880, -634),
         (832, -644), (782, -626), (752, -590), (766, -548), (786, -518), (762, -492), (728, -488), (712, -468), (730, -450)]
TRACK_WIDTH = 11.0
START = (860, -448)
PIT = [(752, -449), (780, -438), (800, -434), (980, -434), (1004, -438), (1032, -447)]
BOXES = [(840 + i * 16, -431) for i in range(6)]
STRIP = {"x0": 712.0, "x1": 1090.0, "z": -380.0, "width": 12.0, "start": 726.0, "finish": 927.0}
STANDS = [(1000, 1040, -424, 0), (760, 800, -390, 0)]

# Places where boats lie: x, z, the way the bow looks, length that fits, marina (1) or public (0).
PIERS = [(691, 736, 132), (691, 736, 156), (691, 736, 180), (691, 744, 206)]


def moorings():
    out = []
    for n, (x0, x1, z) in enumerate(PIERS):
        big = n == 3
        for i in range(3 if big else 4):
            x = x0 + 14 + i * (15 if big else 9.5)
            for side in (1, -1):
                out.append((x, z + side * (3.3 if big else 2.6), 90, 13 if big else 7, 1))
    out += [(-248, -12, 90, 7, 0), (-228, -12, 90, 7, 0), (-286, 34, 90, 7, 0), (1152, 60, 0, 13, 0), (1152, 84, 0, 13, 0), (1070, 96, 0, 13, 0), (420, -553, 0, 7, 0), (1186, -430, 0, 7, 0), (186, 176, 0, 7, 0), (186, 160, 0, 7, 0)]
    return out


def smooth(points, closed=True, each=5.0):
    """A line through the points without corners, in steps of about the same length."""
    n = len(points)
    fine = []
    for i in range(n if closed else n - 1):
        p = [points[(i + k) % n] if closed else points[max(0, min(n - 1, i + k))] for k in (-1, 0, 1, 2)]
        for s in range(40):
            t = s / 40
            fine.append(tuple(0.5 * (2 * p[1][a] + (p[2][a] - p[0][a]) * t + (2 * p[0][a] - 5 * p[1][a] + 4 * p[2][a] - p[3][a]) * t * t + (3 * p[1][a] - p[0][a] - 3 * p[2][a] + p[3][a]) * t ** 3) for a in (0, 1)))
    if closed:
        fine.append(fine[0])
    else:
        fine.append(points[-1])
    total = sum(math.dist(a, b) for a, b in zip(fine, fine[1:]))
    count = max(2, round(total / each))
    out, walked, want = [], 0.0, 0.0
    for a, b in zip(fine, fine[1:]):
        d = math.dist(a, b)
        while want <= walked + d + 1e-9 and len(out) < count:
            t = (want - walked) / max(d, 1e-9)
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
            want += total / count
        walked += d
    if not closed:
        out.append(points[-1])
    return out


def distance(px, pz, line, closed):
    """Distance from many points to a line."""
    best = np.full(px.shape, 1e9)
    pairs = list(zip(line, line[1:] + line[:1])) if closed else list(zip(line, line[1:]))
    for (ax, az), (bx, bz) in pairs:
        dx, dz = bx - ax, bz - az
        t = np.clip(((px - ax) * dx + (pz - az) * dz) / max(1e-9, dx * dx + dz * dz), 0, 1)
        best = np.minimum(best, np.hypot(px - ax - t * dx, pz - az - t * dz))
    return best


def inside(px, pz, line):
    odd = np.zeros(px.shape, bool)
    for (ax, az), (bx, bz) in zip(line, line[1:] + line[:1]):
        cross = (az > pz) != (bz > pz)
        odd ^= cross & (px < (bx - ax) * (pz - az) / (bz - az if bz != az else 1e-9) + ax)
    return odd


def lines(a, b, special):
    out = list(range(a, b + 1, STEP))
    for s in special:
        i = min(range(len(out)), key=lambda k: abs(out[k] - s))
        out[i] = s
    return np.array(out, float)


def noise(px, pz, size, seed):
    """Soft bumps between 0 and 1 that repeat never on this map."""
    rnd = np.random.RandomState(seed)
    table = rnd.rand(128, 128)
    u, v = px / size + 500, pz / size + 500
    i, j = np.floor(u).astype(int), np.floor(v).astype(int)
    fu, fv = u - i, v - j
    fu, fv = fu * fu * (3 - 2 * fu), fv * fv * (3 - 2 * fv)
    at = lambda a, b: table[a % 128, b % 128]
    return (at(i, j) * (1 - fu) + at(i + 1, j) * fu) * (1 - fv) + (at(i, j + 1) * (1 - fu) + at(i + 1, j + 1) * fu) * fv


def step(a, b, v):
    t = np.clip((v - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def old_room(px, pz):
    """How far a place is from the old ground."""
    best = np.full(px.shape, 1e9)
    for x0, x1, z0, z1 in OLD:
        best = np.minimum(best, np.hypot(np.maximum(0, np.maximum(x0 - px, px - x1)), np.maximum(0, np.maximum(z0 - pz, pz - z1))))
    return best


track = smooth(TRACK, True, 5.0)
pit = smooth(PIT, False, 5.0)
roads = [(n, d, w, smooth(p, False, 6.0), "road") for n, d, w, p in COAST_ROADS] + [(n, d, w, smooth(p, False, 6.0), "path") for n, d, w, p in COAST_PATHS]


def heights(px, pz):
    land = np.full(px.shape, -1e9)
    for shape in (MAIN, ISLET):
        line = smooth(shape, True, 6.0)
        d = distance(px, pz, line, True)
        land = np.maximum(land, np.where(inside(px, pz, line), d, -d))
    wide = 7 + 17 * noise(px, pz, 90, 11)
    up = step(0, 1, np.clip(land / wide, 0, 1))
    h = np.where(land >= 0, WATER * (1 - up), np.where(land > -26, WATER + land * 0.1, WATER - 2.6 + (land + 26) * 0.05))
    h = np.maximum(h, DEEP)
    # Dunes behind the beaches, flat again near roads, the track and the old ground.
    flat = np.minimum(distance(px, pz, track, True) - 24, old_room(px, pz) - 8)
    for name, district, w, line, kind in roads:
        flat = np.minimum(flat, distance(px, pz, line, False) - w / 2 - 3)
    for kind, x0, x1, z0, z1 in PADS + [(2, 690, 1110, -432, -366)]:
        flat = np.minimum(flat, np.hypot(np.maximum(0, np.maximum(x0 - px, px - x1)), np.maximum(0, np.maximum(z0 - pz, pz - z1))) - 4)
    dune = step(6, 26, land) * (1 - step(60, 95, land)) * step(0, 14, flat)
    h = h + np.where(land > 0, dune * (0.3 + 2.1 * noise(px, pz, 26, 5) * noise(px, pz, 70, 6)), 0)
    # Never deeper than the old canals right beside the old quays, so there is no gap under them.
    room = old_room(px, pz)
    h = np.maximum(h, np.minimum(np.where(room < 60, -2.0 - np.maximum(0, room - 6) * 0.25, DEEP), WATER - 0.3) * (room < 60) + DEEP * (room >= 60))
    strait = (px > 1016) & (px < 1084) & (np.abs(pz + 130) < 12)
    h = np.where(strait, np.maximum(h, -2.0), h)
    sand = np.clip(1 - (land - wide * 1.1) / 9, 0, 1)
    sand = np.maximum(sand, 0.75 * dune * (noise(px, pz, 16, 9) > 0.55))
    return h, sand, land


XS = lines(WEST, EAST, (-162, 373, 1020, 1080, 1160))
ZS = lines(SOUTH, NORTH, (-365, -104.6, 105, -170, -90))
GRID = heights(*np.meshgrid(XS, ZS))


def height_at(x, z):
    """Height, sand and metres from the water line of the nearest point of the grid."""
    i, k = int(np.abs(XS - x).argmin()), int(np.abs(ZS - z).argmin())
    return tuple(float(g[k, i]) for g in GRID)


def bytes_of():
    xs, zs, h, sand = XS, ZS, GRID[0], GRID[1]
    head = struct.pack("<iii", 1, len(xs), len(zs))
    return head + xs.astype("<f4").tobytes() + zs.astype("<f4").tobytes() + np.round(h * 100).astype("<i2").tobytes() + np.round(sand * 255).astype("u1").tobytes(), (xs, zs, h, sand)


def near_road(x, z, room):
    p, q = np.array([[float(x)]]), np.array([[float(z)]])
    if any(distance(p, q, line, False)[0, 0] < w / 2 + room for n, d, w, line, kind in roads):
        return True
    if distance(p, q, track, True)[0, 0] < 14 + room or distance(p, q, pit, False)[0, 0] < 8 + room:
        return True
    return any(x0 - room < x < x1 + room and z0 - room < z < z1 + room for k, x0, x1, z0, z1 in PADS + [(2, 690, 1110, -432, -366), (2, 500, 590, 200, 236)])


def streets():
    return [{"name": n, "district": d, "kind": kind, "width": w, "coast": True, "points": [round(v, 1) for p in line for v in p]} for n, d, w, line, kind in roads]


def trees():
    """Groups of trees behind the dunes. x, z, size."""
    out = []
    for _ in range(4000):
        if len(out) >= 280 * 3:
            break
        x, z = R.uniform(-420, 1170), R.uniform(-690, 262)
        if float(old_room(np.array([x]), np.array([z]))[0]) < 5:
            continue
        if noise(np.array([x]), np.array([z]), 45, 21)[0] < 0.5 or near_road(x, z, 3.5):
            continue
        h, sand, land = height_at(x, z)
        if land < 34 or abs(h) > 0.12:
            continue
        if any(math.hypot(x - out[i], z - out[i + 1]) < 5.5 for i in range(0, len(out), 3)):
            continue
        out += [round(x, 1), round(z, 1), round(R.uniform(0.85, 1.35), 2)]
    return out


def beside(line, i, off):
    a, b = line[max(0, i - 1)], line[min(len(line) - 1, i + 1)]
    d = math.dist(a, b)
    return line[i][0] + (b[1] - a[1]) / d * off, line[i][1] - (b[0] - a[0]) / d * off


def lamps():
    """x, z, yaw towards the road."""
    out = []
    for name, district, w, line, kind in roads:
        if kind != "road":
            continue
        for i in range(5, len(line) - 1, 7):
            x, z = beside(line, i, w / 2 + 1.2)
            if float(old_room(np.array([x]), np.array([z]))[0]) < 1 or min(distance(np.array([[x]]), np.array([[z]]), l, False)[0, 0] - v / 2 for n, d, v, l, k in roads) < 1:
                continue
            out += [round(x, 1), round(z, 1), round(math.degrees(math.atan2(line[i][0] - x, line[i][1] - z)) % 360, 1)]
    return out


def signs(old, all_streets):
    out = []

    def free(x, z):
        for s in all_streets:
            p = s["points"]
            line = [(p[i], p[i + 1]) for i in range(0, len(p), 2)]
            if distance(np.array([[x]]), np.array([[z]]), line, False)[0, 0] < s["width"] / 2 + 0.7:
                return False
        return all(math.hypot(x - o["x"], z - o["z"]) > 1.8 for o in old + out)

    for name, district, w, line, kind in roads:
        for i in range(2, len(line) - 1):
            x, z = beside(line, i, w / 2 + 1.0)
            if free(x, z) and abs(height_at(x, z)[0]) < 0.12 and height_at(x, z)[2] > 20 and float(old_room(np.array([x]), np.array([z]))[0]) > 1:
                a, b = line[i - 1], line[i + 1]
                along_x = abs(b[0] - a[0]) > abs(b[1] - a[1])
                out.append({"street": name, "x": round(x, 2), "z": round(z, 2), "yaw": (0.0 if z < line[i][1] else 180.0) if along_x else (270.0 if x > line[i][0] else 90.0)})
                break
    return out


places = [("Marina", 662, 158), ("Racetrack", 830, -404), ("West beach", -238, -74), ("South beach", 408, -478), ("North beach", 262, 182), ("Pier head", 1097, 172), ("Meeuwenplaat", -326, 74),
          ("Land kept for council buildings", 545, 218)]
boards = [(662, 126.5, 180, "Marina: rent, buy, moorings"), (690, -407.6, 0, "Racetrack"), (545, 200, 180, "Reserved: council buildings"), (-240, -47, 180, "West beach")]
goals = [("Marina", 653.5, 158), ("Racetrack", 830, -404), ("West beach", -238, -74), ("South beach", 408, -478), ("North beach", 262, 182)]


def spots():
    """Marked parking places: x, z, yaw, number, width, height."""
    out, zones = [], []

    def row(name, x, z, count, dx, dz, yaw):
        for i in range(count):
            out.append((round(x + i * dx, 2), round(z + i * dz, 2), yaw, i + 1, 2.7, 0.03))
        wide, deep = (1.4, 2.7) if yaw in (0, 180) else (2.7, 1.4)
        zones.append((name, x - wide, x + (count - 1) * dx + wide, z - deep, z + (count - 1) * dz + deep))

    row("P13 Racetrack", 706, -422.5, 14, 2.7, 0, 0)
    row("P14 West beach", -258, -53, 12, 2.7, 0, 180)
    row("P15 South beach", 404, -487, 11, 2.7, 0, 0)
    row("P16 Marina", 661, 131, 7, 2.7, 0, 0)
    row("P17 North beach", 241, 193, 8, 2.7, 0, 180)
    return out, zones


def graph(old_nodes, old_edges, start):
    """New nodes and edges, hung on the nearest place of a road that is there already."""
    nodes, edges = [], []
    known = {n["id"]: (n["x"], n["z"]) for n in old_nodes}
    every = [(o["from"], o["to"], o["street"]) for o in old_edges]

    def add(x, z):
        key = "c%d" % (start + len(nodes))
        nodes.append({"id": key, "x": round(x, 1), "z": round(z, 1)})
        known[key] = (round(x, 1), round(z, 1))
        return key

    def edge(a, b, street):
        edges.append({"from": a, "to": b, "street": street})
        every.append((a, b, street))

    def hang(x, z):
        best = None
        for a, b, street in every:
            (ax, az), (bx, bz) = known[a], known[b]
            dx, dz = bx - ax, bz - az
            t = max(0, min(1, ((x - ax) * dx + (z - az) * dz) / max(0.01, dx * dx + dz * dz)))
            d = math.hypot(ax + dx * t - x, az + dz * t - z)
            if best is None or d < best[0]:
                best = (d, a, b, street, ax + dx * t, az + dz * t)
        d, a, b, street, px, pz = best
        if math.dist((px, pz), known[a]) < 2:
            return a
        if math.dist((px, pz), known[b]) < 2:
            return b
        mid = add(px, pz)
        edge(a, mid, street)
        edge(mid, b, street)
        return mid

    for name, district, w, line, kind in roads:
        if kind != "road":
            continue
        last = hang(*line[0])
        picked = [line[i] for i in range(4, len(line) - 3, 4)] + [line[-1]]
        for p in picked:
            here = add(*p)
            edge(last, here, name)
            last = here
    return nodes, edges


def limits():
    out = []
    for name, district, w, line, kind in roads:
        if kind == "road":
            for i in range(0, len(line) - 1, 3):
                part = line[i:i + 4]
                out.append({"name": name, "kmh": 50 if name in ("Racebaanweg", "Jachthavenweg") else 60, "minX": round(min(p[0] for p in part) - 4, 1), "maxX": round(max(p[0] for p in part) + 4, 1),
                            "minZ": round(min(p[1] for p in part) - 4, 1), "maxZ": round(max(p[1] for p in part) + 4, 1)})
    return out


def data():
    flat = lambda rows: [round(v, 2) for r in rows for v in r]
    return {"about": "Made by tools/make_island.py from tools/island_coast.py. track and pit: x, z of the middle line; roads are in Island.json; pads: kind, x0, x1, z0, z1; docks: x, z, bow, length, marina; "
                     "piers: x0, x1, z; stands: x0, x1, z, yaw.",
            "trackWidth": TRACK_WIDTH, "startX": float(START[0]), "startZ": float(START[1]), "stripX0": STRIP["x0"], "stripX1": STRIP["x1"], "stripZ": STRIP["z"], "stripWidth": STRIP["width"],
            "stripStart": STRIP["start"], "stripFinish": STRIP["finish"],
            "track": flat(track), "pit": flat(pit), "boxes": flat(BOXES), "pads": flat(PADS), "docks": flat(moorings()), "piers": flat(PIERS), "stands": flat(STANDS)}
