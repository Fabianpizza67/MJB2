"""The detached houses with a garden and a garage, along the farm roads. Used by make_island.py after everything else, so no building, door or home
that was there before gets another number. The house itself is drawn by World/Island/VillaBuilder.cs and World/Interiors/HomeRooms.Villa.cs."""
import random

R = random.Random(1616)

# Street, first x, how many: all on the north side of the farm road at z -160, a plot every 21 m.
ROWS = [("Veldweg", 199.5, 6), ("Molenweg", 80.0, 4)]
PLOT, FRONT, BACK = 10.5, -153.5, -121.0
HOUSE_Z = -146.0


def houses():
    out = []
    for street, x0, count in ROWS:
        for i in range(count):
            out.append({"kind": "villa", "name": "", "street": street, "number": str(1 + 2 * i), "x": round(x0 + i * 2 * PLOT, 2), "z": HOUSE_Z, "yaw": 180, "width": 14.0, "depth": 9.6,
                        "floors": 1, "floorHeight": 3.0, "door": 1.8, "gable": i % 2, "colour": R.randrange(8), "seed": R.randrange(1, 100000)})
    return out


def without(trees):
    """The trees that do not stand on a plot."""
    plots = [(h["x"] - PLOT - 0.6, h["x"] + PLOT + 0.6) for h in houses_made]
    keep = []
    for i in range(0, len(trees), 3):
        x, z = trees[i], trees[i + 1]
        if not (FRONT - 3.5 < z < BACK + 1 and any(a < x < b for a, b in plots)):
            keep.extend(trees[i:i + 3])
    return keep


houses_made = houses()
