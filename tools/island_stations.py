"""Petrol stations and chargers. Runs after everything else was placed, so the rest of the map stays as it was: only a tree or lamp that stands in
the way of a station goes. The buildings on it (roof, pumps, chargers, booth) are made by World/Island/StationKit.cs."""
import math

PETROL, CHARGER = 0, 1
WIDE, DEEP = 30, 17

# name, street, house number, x of the middle, the edge at the pavement, the way the front looks (0 north, 180 south)
PLOTS = [("Petrol station Havenweg", "Havenweg", "6a", 739, 5, 0), ("Petrol station Dijkstraat", "Dijkstraat", "2", 706, -168, 0), ("Petrol station Molenweg", "Molenweg", "6", 141, -163, 0)]

# Chargers at car parks that were there already: name, street, where a car drives to, posts (x, z, yaw to the car, height of the ground).
PARKS = [("Chargers supermarket", "Marktstraat", (500, -121), [(512.4, -134.4, 270, 0), (512.4, -137.1, 270, 0)]), ("Chargers beach", "Strandlaan", (653, 38), [(672.3, 46.4, 180, 0), (675.0, 46.4, 180, 0)]),
         ("Chargers Lindenkade", "Lindenkade", (346, 16), [(343.6, 43.5, 180, 0.0), (346.3, 43.5, 180, 0.0)]), ("Chargers Parkweg", "Parkweg", (29, -67), [(29.0, -72.85, 0, 0.15)])]


def place(e, trees, lamps, signs):
    """Paints the ground and gives the list for Island.json: posts are kind, x, z, yaw, height."""
    out = []
    for i, (name, street, number, x, front, yaw) in enumerate(PLOTS):
        s = 1 if yaw == 0 else -1
        z0, z1 = sorted((front, front - s * DEEP))
        e.paint(x - WIDE / 2, x + WIDE / 2, z0, z1, e.LOT)
        away = [(x - WIDE / 2 - 1, x + WIDE / 2 + 1, z0 - 1, z1 + 1)]
        for at in (-10.5, 10.5):
            a, b = sorted((front, front + s * 5))
            e.paint(x + at - 3.5, x + at + 3.5, a, b, e.DROP, (e.WALK,))
            e.paint(x + at - 3.5, x + at + 3.5, a, b, e.LOT, (e.GRASS,))
            away.append((x + at - 4, x + at + 4, a - 0.5, b + 0.5))
        for things in (trees, lamps):
            for k in range(len(things) - 3, -1, -3):
                if any(a <= things[k] <= b and c <= things[k + 1] <= d for a, b, c, d in away):
                    del things[k:k + 3]
        for sign in signs:
            if any(a <= sign["x"] <= b and c <= sign["z"] <= d for a, b, c, d in away):
                raise SystemExit("a street sign stands in the way of " + name)
        e.KEEP.append((x - WIDE / 2 - 1, x + WIDE / 2 + 1, z0 - 1, z1 + 1))
        posts = []
        for px in (-3.6, 3.6):
            posts += [PETROL, x + s * px, front - s * 7.5, yaw, 0.03]
        for px in (11.4, 14.1):
            posts += [CHARGER, x + s * px, front - s * 16.5, yaw, 0.03]
        out.append({"id": i + 1, "name": name, "street": street, "number": number, "x": x, "z": front, "yaw": float(yaw), "posts": posts})
    for i, (name, street, _, posts) in enumerate(PARKS):
        flat = []
        for px, pz, yaw, y in posts:
            flat += [CHARGER, px, pz, yaw, y]
        out.append({"id": 11 + i, "name": name, "street": street, "number": "", "x": posts[0][0], "z": posts[0][1], "yaw": 0.0, "posts": flat})
    return out


def goals():
    """Where the navigation brings a car."""
    return [(p[0], p[3], p[4] + 3) for p in PLOTS] + [(p[0], p[2][0], p[2][1]) for p in PARKS]
