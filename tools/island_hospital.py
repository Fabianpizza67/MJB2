"""The hospital on the Postlaan, with its own ambulance bays and car park. Runs after everything else was placed: the building is the very last one, so
no door, home or house number that was there before changes. The outside is made by World/Island/HospitalFront.cs, the rooms by
World/Interiors/HospitalRooms.cs. The bays must be where World/Interiors/HospitalPlaces.cs says."""

NAME, STREET = "Hospital", "Postlaan"
X, FRONT = 870.0, -56.0
WIDE, DEEP = 44, 26
KERB = -68.5
AMBULANCE = (846.0, 861.0)
PARK = (878.0, 898.0)
GATES = [(847.0, 860.0), (884.0, 890.0)]
PLOT = (842.0, 904.0, KERB - 0.6, FRONT + DEEP + 3)


def place(e, numbers, trees, lamps, signs):
    """Paints the ground, takes away what stands in the way and gives the building."""
    e.paint(AMBULANCE[0], AMBULANCE[1], KERB, FRONT - 1, e.LOT)
    e.paint(PARK[0], PARK[1], KERB, FRONT - 1, e.LOT)
    e.paint(AMBULANCE[1], PARK[0], KERB, FRONT, e.PLAZA)
    e.paint(X - WIDE / 2, X + WIDE / 2, FRONT - 1, FRONT, e.PLAZA)
    for a, b in GATES:
        # The parking places along the kerb make room for the way in.
        for bay in [s for s in e.BAYS if s[1] == -70.75 and a - 3 < s[0] < b + 3]:
            e.BAYS.remove(bay)
            e.paint(bay[0] - 3, bay[0] + 3, -72, KERB, e.WALK)
        e.paint(a, b, -72, KERB, e.DROP)
    for things in (trees, lamps):
        for k in range(len(things) - 3, -1, -3):
            if PLOT[0] <= things[k] <= PLOT[1] and PLOT[2] <= things[k + 1] <= PLOT[3] and (things is trees or any(a - 1 <= things[k] <= b + 1 for a, b in GATES)):
                del things[k:k + 3]
    for sign in signs:
        if PLOT[0] <= sign["x"] <= PLOT[1] and KERB <= sign["z"] <= PLOT[3]:
            raise SystemExit("a street sign stands in the way of the hospital")
    e.KEEP.append(PLOT)
    for x, z, size in ((846.0, -27.5, 1.2), (856.5, -26.8, 1.0), (868.0, -27.4, 1.3), (880.5, -26.6, 1.1), (893.0, -27.5, 1.25), (900.5, -45.0, 1.1), (901.0, -58.5, 0.95), (843.5, -52.0, 1.0)):
        trees.extend([x, z, size])
    lamps.extend([862.0, -67.9, 0.0, 877.2, -67.9, 0.0])
    n = numbers.get((STREET, 0), 1)
    numbers[(STREET, 0)] = n + 2
    return {"kind": "hospital", "name": "Ziekenhuis", "street": STREET, "number": str(n), "x": X, "z": FRONT, "yaw": 180, "width": float(WIDE), "depth": float(DEEP),
            "floors": 3, "floorHeight": 4.0, "door": 0.0, "gable": 0, "colour": 0, "seed": 41020}


def spots():
    """Places for visitors: x, z, yaw, number, width, height; and the zone around them."""
    out = [(round(PARK[0] + 0.55 + 1.35 + i * 2.7, 2), FRONT - 1 - 2.8, 0, i + 1, 2.7, 0.03) for i in range(7)]
    return out, [("P18 Hospital", PARK[0], PARK[1], KERB, FRONT - 1)]


places = [(NAME, X, FRONT - 5)]
goals = [(NAME, X, -74.0)]
boards = [(881.0, -68.0, 180, "P18 Ziekenhuis"), (845.2, -68.0, 180, "Alleen ambulance")]
