# Builds the five obstacle course looks and what every course shares (spikes, saw, rail, checkpoint, finish):
# Art/Blender/<name>_props.blend and their textures. VR only.
# Run:  blender --background --python Tools/blender_make_courses.py        (or: ... -- rookie course)
# Then: blender --background --python Tools/blender_export.py -- rookie_props.blend sawyard_props.blend
#       snake_props.blend marsh_props.blend gauntlet_props.blend course_props.blend
# Same conventions as blender_make_more_themes.py. A course has no furniture: the route stays as the tiles say.
import math
import os
import random
import sys

import bmesh
import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import blender_make_hospital as h  # noqa: E402
import blender_make_field_themes as field  # noqa: E402
import blender_make_more_themes as m  # noqa: E402  (adds the shared colors)

box, cyl, ball, prop, rod, letters = m.box, m.cyl, m.ball, m.prop, m.rod, m.letters
bay, wall_prop, sign, litter = m.bay, m.wall_prop, m.sign, m.litter
NONE = m.NONE


def tooth(at, radius, a, step, thick, mat):
    """A hooked cutting tooth: a long sloped back and a tip that leans into the spin."""
    bm = bmesh.new()
    ring = [(radius * 0.76, a), (radius, a + step * 0.95), (radius * 0.76, a + step * 1.02)]
    front, back = ([bm.verts.new((math.cos(t) * r, y, math.sin(t) * r)) for r, t in ring] for y in (-thick / 2, thick / 2))
    bm.faces.new(front)
    bm.faces.new(back[::-1])
    for i in range(3):
        j = (i + 1) % 3
        bm.faces.new((front[j], front[i], back[i], back[j]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    o = h.mesh_object("tooth", bm, mat)
    o.location = at
    return o


def blade(p, at, radius, mat="Chrome", teeth=18, thick=0.03):
    """A toothed saw disc facing -Y, around `at`."""
    x, y, z = at
    p.append(cyl(radius * 0.8, thick, at, mat, "Y", sides=32))
    for i in range(teeth):
        p.append(tooth(at, radius, i / teeth * math.tau, math.tau / teeth, thick * 0.6, mat))
    p.append(cyl(radius * 0.3, thick + 0.02, at, "DarkMetal", "Y", sides=16))
    p.append(cyl(radius * 0.09, thick + 0.05, at, "Brass", "Y", sides=8))
    for k in range(4):
        a = k / 4 * math.tau
        p.append(cyl(radius * 0.08, thick + 0.004, (x + math.cos(a) * radius * 0.55, y, z + math.sin(a) * radius * 0.55),
                     "CellDark", "Y", sides=8))


def stripes(p, z, w=1.44, tall=0.18, y=-0.045):
    p.append(box((w, 0.02, tall), (0, y, z), "Hazard", 0.004))
    for i in range(6):
        p.append(box((0.07, 0.006, tall * 1.2), (-0.6 + i * 0.24, y - 0.012, z), "CellDark", 0, (0, 0.65, 0)))


# ---- What every course shares -------------------------------------------------------------------------

def spikes():
    """A trap that fills one tile: a striped frame around a plate of spikes."""
    p = [box((1.46, 1.46, 0.025), (0, 0, 0.012), "DarkMetal", 0.004)]
    for s in (-1, 1):
        for i in range(7):
            mat = "Red" if i % 2 else "Hazard"
            p.append(box((0.2, 0.09, 0.02), (-0.6 + i * 0.2, s * 0.68, 0.032), mat, 0))
            p.append(box((0.09, 0.2, 0.02), (s * 0.68, -0.6 + i * 0.2, 0.032), mat, 0))
    for i in range(4):
        for j in range(4):
            x, y = -0.45 + i * 0.3, -0.45 + j * 0.3
            p.append(cyl(0.08, 0.03, (x, y, 0.035), "Rust", sides=8))
            p.append(cyl(0.05, 0.24, (x, y, 0.16), "Chrome", sides=6, radius2=0.002))
    prop("course_spikes", p)


def saw():
    """The spinning disc, its origin in the hub so Unity can turn it."""
    p = []
    blade(p, (0, 0, 0), 0.56, teeth=22, thick=0.05)
    prop("course_saw", p)
    rail = [box((1.5, 0.2, 0.02), (0, 0, 0.01), "DarkMetal", 0.003), box((1.5, 0.07, 0.006), (0, 0, 0.023), "CellDark", 0)]
    for y in (-0.085, 0.085):
        rail.append(box((1.5, 0.025, 0.02), (0, y, 0.028), "Chrome", 0.002))
    for x in (-0.5, 0.0, 0.5):
        rail.append(box((0.09, 0.28, 0.012), (x, 0, 0.006), "Hazard", 0.002))
    prop("course_rail", rail)


def checkpoint():
    """A pad to step on and a flag in one corner; the lit parts are apart so they can turn green."""
    p = [cyl(0.52, 0.02, (0, 0, 0.01), "DarkMetal", sides=32)]
    post = (-0.58, 0.58)
    p.append(cyl(0.1, 0.08, (*post, 0.04), "DarkMetal", sides=12))
    p.append(cyl(0.025, 2.0, (*post, 1.0), "Chrome", sides=8))
    prop("course_checkpoint", p)
    glow = [ball(0.07, (*post, 2.05), "LedRed", sides=10),
            box((0.5, 0.015, 0.14), (post[0] + 0.27, post[1], 1.82), "LedRed", 0.003),
            box((0.34, 0.015, 0.12), (post[0] + 0.19, post[1], 1.69), "LedRed", 0.003)]
    for k in range(20):
        a = k / 20 * math.tau
        glow.append(box((0.13, 0.04, 0.012), (math.cos(a) * 0.45, math.sin(a) * 0.45, 0.025), "LedRed", 0,
                        (0, 0, a + math.pi / 2)))
    prop("course_checkpoint_glow", glow)


def finish():
    """One tile of the finish line: a checkered floor, and a checkered banner overhead."""
    floor = []
    for i in range(6):
        for j in range(6):
            floor.append(box((0.25, 0.25, 0.012), (-0.625 + i * 0.25, -0.625 + j * 0.25, 0.006),
                             "White" if (i + j) % 2 else "CellDark", 0))
    prop("course_finish_floor", floor)
    p = [box((1.5, 0.07, 0.07), (0, 0, 2.86), "Chrome", 0.01), box((1.5, 0.05, 0.05), (0, 0, 2.32), "Chrome", 0.008)]
    for i in range(8):
        for j in range(3):
            p.append(box((0.1875, 0.025, 0.1667), (-0.656 + i * 0.1875, 0, 2.43 + j * 0.1667),
                         "White" if (i + j) % 2 else "CellDark", 0))
    prop("course_finish", p)


# ---- Rookie Course: a training hall --------------------------------------------------------------------

def rookie_walls():
    p = []
    bay(p, "ClothBlue", "DarkMetal")
    for x in (-0.44, 0, 0.44):
        p.append(box((0.4, 0.1, 1.5), (x, -0.08, 0.8), "ClothBlue", 0.045))
        for z in (0.45, 1.15):
            p.append(box((0.34, 0.012, 0.03), (x, -0.134, z), "White", 0))
    stripes(p, 1.72)
    wall_prop("rookie_pads", p)

    p = []
    bay(p, "Wood")
    for i, radius in enumerate((0.46, 0.37, 0.28, 0.19, 0.1)):
        p.append(cyl(radius, 0.02, (0, -0.05 - i * 0.008, 1.5), "Red" if i % 2 == 0 else "White", "Y", sides=32))
    for x, z in ((0.12, 1.61), (-0.2, 1.38), (0.04, 1.47)):
        p.append(rod((x, -0.08, z), (x + 0.02, -0.2, z + 0.02), 0.008, "DarkMetal", 6))
        p.append(box((0.05, 0.03, 0.05), (x + 0.02, -0.2, z + 0.02), "Hazard", 0))
    wall_prop("rookie_target", p)

    p = []
    bay(p, "White")
    p.append(box((1.2, 0.06, 0.85), (0, -0.05, 1.7), "CellDark", 0.015))
    p.append(letters("TRAINING", 0.17, (0, -0.088, 1.96), "NeonYellow", 0.004))
    for i, z in enumerate((1.68, 1.47)):
        for k in range(4 - i):
            p.append(box((0.14, 0.012, 0.1), (-0.36 + k * 0.22, -0.086, z), "LedGreen", 0))
    stripes(p, 0.35)
    wall_prop("rookie_board", p)


def rookie_props():
    m.hanging_sign("rookie", "KEEP MOVING", "NeonYellow", "CellDark", 1.2)

    def cones(p, r):
        for x, y in ((-0.5, 0.45), (0.52, -0.4)):
            p.append(box((0.26, 0.26, 0.02), (x, y, 0.01), "CellDark", 0.003))
            p.append(cyl(0.09, 0.3, (x, y, 0.17), "Orange", sides=12, radius2=0.02))
            p.append(cyl(0.066, 0.05, (x, y, 0.16), "White", sides=12, radius2=0.055))

    litter("rookie", 11, ("Paper", "Rubber"), 10, 0.07, cones)


# ---- Saw Valley: a timber yard under the sky ------------------------------------------------------------

def sawyard_walls():
    r = random.Random(21)
    p = []
    bay(p, "Wood", "Wood")
    for row in range(9):
        for i in range(2):
            w = r.uniform(0.6, 0.68)
            p.append(box((w, 0.14, 0.085), (-0.34 + i * 0.68 + r.uniform(-0.02, 0.02), -0.1, 0.06 + row * 0.12), "Wood", 0.008))
    for x in (-0.55, 0.55):
        p.append(box((0.07, 0.17, 1.2), (x, -0.1, 0.6), "DarkMetal", 0.008))
    wall_prop("sawyard_lumber", p)

    p = []
    bay(p, "Wood", "Wood")
    for row, count in enumerate((5, 4, 5, 4)):
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.27
            z = 0.15 + row * 0.235
            p.append(cyl(0.13, 0.17, (x, -0.1, z), "Wood", "Y", sides=12))
            p.append(cyl(0.1, 0.006, (x, -0.188, z), "Sandbag", "Y", sides=12))
            p.append(cyl(0.035, 0.006, (x, -0.192, z), "Wood", "Y", sides=8))
    wall_prop("sawyard_logs", p)

    p = []
    bay(p, "Wood", "Wood")
    blade(p, (-0.3, -0.07, 1.7), 0.32, "Rust", 16)
    blade(p, (0.35, -0.07, 1.35), 0.24, "Chrome", 14)
    p.append(box((0.9, 0.02, 0.12), (0.05, -0.07, 2.25), "Chrome", 0.004, (0, 0.12, 0)))
    p.append(box((0.18, 0.05, 0.2), (-0.48, -0.08, 2.3), "Wood", 0.02, (0, 0.12, 0)))
    sign(p, "DANGER", 0.7, "White", "Red", 0.8)
    wall_prop("sawyard_blades", p)


def sawyard_props():
    field.post_lamp("sawyard", "Wood", "Rust")
    field.wall_lamp("sawyard", "Rust")

    def stump(p, r):
        p.append(cyl(0.14, 0.09, (-0.45, 0.4, 0.045), "Wood", sides=10))
        p.append(cyl(0.11, 0.005, (-0.45, 0.4, 0.093), "Sandbag", sides=10))

    litter("sawyard", 22, ("Wood", "Sandbag", "Sandbag"), 55, 0.08, stump)


# ---- The Snake: an overgrown snake temple ---------------------------------------------------------------

def serpent(p, seed, z0=1.45):
    """A carved snake winding across the bay, head to the right."""
    points = [(-0.68 + i * 0.062, z0 + math.sin(i * 0.5 + seed) * 0.3) for i in range(21)]
    for i, ((x1, z1), (x2, z2)) in enumerate(zip(points, points[1:])):
        radius = 0.035 + 0.04 * min(1.0, i / 9)
        p.append(rod((x1, -0.09, z1), (x2, -0.09, z2), radius, "Leaf", 8))
        p.append(ball(radius, (x2, -0.09, z2), "Leaf", sides=8))
    x, z = points[-1]
    p.append(ball(0.11, (x + 0.04, -0.1, z), "Leaf", (1.35, 0.8, 0.85), sides=12))
    for dz in (-0.035, 0.035):
        p.append(ball(0.022, (x + 0.09, -0.18, z + dz), "NeonYellow", sides=8))
    p.append(rod((x + 0.15, -0.11, z), (x + 0.24, -0.11, z - 0.03), 0.008, "Red", 5))


def vine(p, x, top, bottom, seed, y=-0.07):
    r = random.Random(seed)
    last = (x, y, top)
    z = top
    while z > bottom:
        z -= 0.16
        now = (x + r.uniform(-0.07, 0.07), y, z)
        p.append(rod(last, now, 0.012, "Soil", 5))
        for _ in range(2):
            p.append(ball(0.05, (now[0] + r.uniform(-0.08, 0.08), y - 0.02, z + r.uniform(-0.05, 0.05)), "Leaf",
                          (1.0, 0.3, 0.65), sides=7))
        last = now


def snake_walls():
    p = []
    bay(p, "CityTrim", "CityTrim")
    for z in (0.12, 2.05):
        p.append(box((1.3, 0.1, 0.16), (0, -0.07, z), "CityTrim", 0.02))
        for i in range(8):
            p.append(box((0.07, 0.02, 0.07), (-0.53 + i * 0.152, -0.125, z), "Brass", 0.006, (0, math.pi / 4, 0)))
    serpent(p, 0.4, 1.2)
    wall_prop("snake_carving", p)

    p = []
    bay(p, "CityTrim")
    p.append(box((0.14, 0.06, 0.34), (0, -0.05, 1.5), "DarkMetal", 0.015))
    p.append(rod((0, -0.07, 1.4), (0, -0.19, 1.82), 0.03, "Wood", 8))
    p.append(cyl(0.065, 0.1, (0, -0.2, 1.86), "DarkMetal", sides=10, radius2=0.08))
    p.append(cyl(0.07, 0.24, (0, -0.19, 2.02), "Orange", sides=10, radius2=0.004))
    p.append(cyl(0.045, 0.16, (0, -0.2, 1.99), "NeonYellow", sides=8, radius2=0.004))
    for x, z in ((-0.45, 0.35), (0.4, 0.6)):
        p.append(box((0.4, 0.05, 0.28), (x, -0.04, z), "Limestone", 0.02))
    wall_prop("snake_torch", p)

    p = []
    bay(p, "CityTrim", "CityTrim")
    for i, x in enumerate((-0.45, -0.18, 0.14, 0.42)):
        vine(p, x, 2.9, (0.5, 1.4, 0.2, 1.0)[i], 31 + i)
    wall_prop("snake_vines", p)


def snake_props():
    p = []
    for i, (x, y, drop) in enumerate(((-0.35, 0.1, 0.55), (0.1, -0.2, 0.8), (0.4, 0.2, 0.4), (-0.05, 0.3, 0.65))):
        vine(p, x, 0.0, -drop, 41 + i, y)
    prop("snake_hang", p)

    def skull(p, r):
        p.append(ball(0.1, (-0.45, -0.4, 0.09), "ClothCream", (1.0, 1.15, 0.9)))
        for x in (-0.49, -0.41):
            p.append(ball(0.025, (x, -0.5, 0.11), "CellDark", sides=7))
        p.append(rod((-0.2, -0.45, 0.025), (0.15, -0.3, 0.025), 0.022, "ClothCream", 6))

    litter("snake", 32, ("Limestone", "CityTrim", "Leaf"), 34, 0.11, skull)


# ---- Mud Marsh: a bog under the sky ---------------------------------------------------------------------

def reeds(p, x, y, count, seed):
    r = random.Random(seed)
    for _ in range(count):
        a = (x + r.uniform(-0.2, 0.2), y + r.uniform(-0.05, 0.05), 0.0)
        tall = r.uniform(0.7, 1.5)
        top = (a[0] + r.uniform(-0.14, 0.14), a[1] - r.uniform(0, 0.05), tall)
        p.append(rod(a, top, 0.009, "Leaf", 5))
        if r.random() < 0.4:
            p.append(cyl(0.028, 0.18, (top[0], top[1], top[2]), "Wood", sides=8))


def marsh_walls():
    p = []
    bay(p, "Soil")
    for i, x in enumerate((-0.45, 0.0, 0.45)):
        reeds(p, x, -0.1, 14, 51 + i)
    wall_prop("marsh_reeds", p)

    p = []
    bay(p, "Soil")
    r = random.Random(52)
    for i in range(6):
        tall = r.uniform(0.9, 1.7)
        p.append(box((0.17, 0.05, tall), (-0.57 + i * 0.228, -0.07, tall / 2), "Wood", 0.015, (0, r.uniform(-0.09, 0.09), 0)))
    for z in (0.5, 1.0):
        p.append(box((1.42, 0.04, 0.09), (0, -0.12, z), "Wood", 0.008, (0, r.uniform(-0.08, 0.08), 0)))
    for x, z in ((-0.4, 0.85), (0.2, 1.1), (0.5, 0.4)):
        p.append(ball(0.09, (x, -0.13, z), "Leaf", (1.3, 0.35, 0.8), sides=8))
    wall_prop("marsh_fence", p)

    p = []
    bay(p, "Soil")
    r = random.Random(53)
    for i in range(7):
        x = -0.6 + i * 0.2
        mid = (x + r.uniform(-0.2, 0.2), -0.12, r.uniform(0.5, 1.2))
        p.append(rod((x, -0.1, 0.0), mid, 0.05, "Wood", 7))
        p.append(rod(mid, (mid[0] + r.uniform(-0.25, 0.25), -0.07, mid[2] + r.uniform(0.4, 1.1)), 0.028, "Wood", 6))
    for x, z in ((-0.3, 1.7), (0.35, 1.45)):
        for dx in (-0.045, 0.045):
            p.append(ball(0.016, (x + dx, -0.09, z), "Toxic", sides=7))
    wall_prop("marsh_roots", p)


def marsh_props():
    field.post_lamp("marsh", "Wood", "DarkMetal")
    field.wall_lamp("marsh", "DarkMetal")

    def tuft(p, r):
        for x, y in ((-0.5, 0.45), (0.45, -0.5), (0.5, 0.4)):
            for _ in range(8):
                p.append(rod((x, y, 0), (x + r.uniform(-0.12, 0.12), y + r.uniform(-0.12, 0.12), r.uniform(0.12, 0.3)),
                             0.006, "Leaf", 4))

    litter("marsh", 54, ("Soil", "Leaf", "DryLeaf"), 30, 0.09, tuft)


# ---- Saw Gauntlet: a steel death-trap arena -------------------------------------------------------------

def gauntlet_walls():
    p = []
    bay(p, "DarkMetal", "Rust")
    stripes(p, 0.22, tall=0.26)
    blade(p, (0, -0.09, 1.45), 0.52, "Chrome", 22)
    for x in (-0.58, 0.58):
        for z in (0.55, 2.35):
            p.append(cyl(0.035, 0.03, (x, -0.1, z), "Chrome", "Y", sides=8))
    wall_prop("gauntlet_blade", p)

    p = []
    bay(p, "DarkMetal", "Rust")
    for z in (0.5, 1.1, 1.7):
        p.append(box((1.2, 0.04, 0.4), (0, -0.05, z), "Rust", 0.012))
        for i in range(6):
            p.append(rod((-0.45 + i * 0.18, -0.06, z), (-0.45 + i * 0.18, -0.2, z), 0.018, "Chrome", 6))
    stripes(p, 2.2)
    wall_prop("gauntlet_spikes", p)

    p = []
    bay(p, "DarkMetal", "Rust")
    p.append(box((0.5, 0.06, 0.3), (0, -0.05, 2.2), "CellDark", 0.015))
    p.append(ball(0.11, (0, -0.1, 2.2), "NeonRed", (1.4, 0.8, 0.8)))
    for x in (-0.12, 0, 0.12):
        p.append(rod((x, -0.2, 2.06), (x, -0.2, 2.34), 0.008, "DarkMetal", 5))
    for z in (0.9, 1.0, 1.1, 1.2, 1.3):
        p.append(box((0.9, 0.03, 0.045), (0, -0.05, z), "CellDark", 0.004))
    sign(p, "NO EXIT", 1.7, "NeonRed", "CellDark", 0.8)
    stripes(p, 0.22, tall=0.26)
    wall_prop("gauntlet_alarm", p)


def gauntlet_props():
    p = []
    for x, y, drop in ((-0.3, 0.0, 0.6), (0.3, 0.1, 0.4)):
        for i in range(int(drop / 0.07)):
            flat = i % 2
            p.append(box((0.02 if flat else 0.06, 0.06 if flat else 0.02, 0.09), (x, y, -0.04 - i * 0.07), "DarkMetal", 0.006))
        p.append(cyl(0.02, 0.12, (x, y, -drop - 0.04), "Chrome", sides=8))
        blade(p, (x, y, -drop - 0.2), 0.13, "Rust", 10, 0.02)
    prop("gauntlet_hang", p)

    litter("gauntlet", 61, ("DarkMetal", "Rust", "Chrome"), 26, 0.09)


THEMES = {
    "course": (None, (spikes, saw, checkpoint, finish)),
    "rookie": (m.textures("rookie", 2500, ("slabs", (0.55, 0.57, 0.6), NONE, (0.08, 0.17, 0.4)),
                        ("planks", (0.5, 0.33, 0.15), NONE), ("plates", (0.35, 0.37, 0.4), NONE)),
               (rookie_walls, rookie_props)),
    "sawyard": (m.textures("sawyard", 2600, ("logs", (0.36, 0.23, 0.11), NONE), ("ground", (0.3, 0.2, 0.1), (0.5, 0.38, 0.18)), None),
                (sawyard_walls, sawyard_props)),
    "snake": (m.textures("snake", 2700, ("brick", (0.27, 0.28, 0.18), NONE, (0.08, 0.15, 0.07)),
                       ("slabs", (0.25, 0.23, 0.16), NONE), ("rock", (0.15, 0.15, 0.1), NONE)),
              (snake_walls, snake_props)),
    "marsh": (m.textures("marsh", 2800, ("planks", (0.17, 0.14, 0.08), NONE), ("ground", (0.11, 0.1, 0.05), (0.08, 0.13, 0.05)), None),
              (marsh_walls, marsh_props)),
    "gauntlet": (m.textures("gauntlet", 2900, ("plates", (0.17, 0.17, 0.19), NONE, (0.24, 0.05, 0.04)),
                          ("plates", (0.2, 0.2, 0.21), NONE), ("plates", (0.1, 0.1, 0.11), NONE)),
                 (gauntlet_walls, gauntlet_props)),
}


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(THEMES)
    for theme in wanted:
        paint_all, models = THEMES[theme]
        h.fresh()
        if paint_all:
            paint_all(os.path.join(h.SOURCES, "textures"))
        for make in models:
            make()
        for col in bpy.data.collections:
            for o in col.objects:
                o.data.calc_loop_triangles()
                print(f"[courses] {o.name}: {len(o.data.loop_triangles)} tris")
        h.save(theme + "_props.blend")
    print("[courses] done")


if __name__ == "__main__":
    main()
