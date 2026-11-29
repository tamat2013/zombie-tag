# Builds the themes of the other fifteen arena maps: Art/Blender/<theme>_props.blend and their textures. VR only.
# Run:  blender --background --python Tools/blender_make_more_themes.py        (or: ... -- arcade farm)
# Then: blender --background --python Tools/blender_export.py -- arcade_props.blend farm_props.blend
# Same conventions as blender_make_themes.py: wall pieces one 1.5 m tile wide, free standing furniture,
# <theme>_stock (fills a crate tile), <theme>_terminal (task station), <theme>_litter, and <theme>_hang (indoors) or
# <theme>_post and <theme>_walllamp with their _tubes (outdoors).
import math
import os
import random
import sys

import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import blender_make_hospital as h  # noqa: E402
import blender_make_themes as th  # noqa: E402
import blender_make_field_themes as field  # noqa: E402
import make_textures as t  # noqa: E402

for name, color in {
    "Leaf": (0.05, 0.12, 0.03), "Water": (0.02, 0.09, 0.11), "Toxic": (0.25, 0.8, 0.05), "White": (0.7, 0.7, 0.68),
    "Brass": (0.7, 0.45, 0.12), "NeonPink": (1.0, 0.1, 0.5), "NeonBlue": (0.1, 0.6, 1.0), "NeonYellow": (1.0, 0.7, 0.1),
    "ClothRed": (0.4, 0.04, 0.05), "ClothBlue": (0.05, 0.1, 0.3), "ClothCream": (0.65, 0.58, 0.45),
    "Soil": (0.06, 0.04, 0.02), "DryLeaf": (0.28, 0.18, 0.05),
}.items():
    h.COLORS.setdefault(name, color)

box, cyl, ball, prop = h.box, h.cyl, h.ball, h.prop
rod, letters = th.rod, th.letters
sheet, bars, station = th.sheet, th.bars, th.station_frame
BOOKS = ("BookRed", "BookGreen", "BookBlue", "Paper", "CellDark")


# ---- Shared shapes -----------------------------------------------------------------------------------

def bay(p, mat, post=None, top=2.9, thick=0.03):
    """The backing of a wall piece, with an optional post on each side."""
    p.append(box((1.44, thick, top), (0, -thick / 2, top / 2), mat, 0.006))
    if post:
        for x in (-0.69, 0.69):
            p.append(box((0.11, 0.11, top), (x, -0.055, top / 2), post, 0.012))


def wall_prop(name, parts, deep=0.22):
    """A wall piece, pressed flat enough that nobody walks through what stands out of the wall."""
    o = prop(name, parts)
    bpy.context.view_layer.update()
    world, back = o.matrix_world.copy(), o.matrix_world.inverted()
    out = -min((world @ v.co).y for v in o.data.vertices)
    if out > deep:
        for v in o.data.vertices:
            at = world @ v.co
            at.y *= deep / out
            v.co = back @ at


def sign(p, text, z, ink, board="CellDark", w=0.9, size=0.11, y=-0.05):
    p.append(box((w, 0.025, size * 2), (0, y, z), board, 0.008))
    p.append(letters(text, size, (0, y - 0.016, z), ink, 0.004))


def door(p, mat, frame, knob="Brass", panels=True, y=-0.04):
    p.append(box((1.04, 0.07, 2.28), (0, y + 0.01, 1.14), frame, 0.012))
    p.append(box((0.88, 0.05, 2.16), (0, y - 0.02, 1.08), mat, 0.01))
    if panels:
        for z, tall in ((1.62, 0.78), (0.58, 0.78)):
            p.append(box((0.62, 0.02, tall), (0, y - 0.05, z), frame, 0.012))
            p.append(box((0.52, 0.02, tall - 0.1), (0, y - 0.057, z), mat, 0.012))
    p.append(ball(0.04, (0.32, y - 0.08, 1.08), knob, sides=10))


def window(p, frame, pane, z=1.65, w=1.0, tall=1.2, boards=0, seed=0):
    p.append(box((w, 0.02, tall), (0, -0.035, z), pane, 0))
    for x in (-w / 2, 0, w / 2):
        p.append(box((0.06, 0.07, tall + 0.06), (x, -0.055, z), frame, 0.008))
    for dz in (-tall / 2, 0, tall / 2):
        p.append(box((w + 0.08, 0.07, 0.06), (0, -0.055, z + dz), frame, 0.008))
    p.append(box((w + 0.2, 0.14, 0.06), (0, -0.07, z - tall / 2 - 0.05), frame, 0.01))
    r = random.Random(seed)
    for i in range(boards):
        p.append(box((w + 0.22, 0.03, 0.13), (0, -0.11, z - tall * 0.32 + i * tall * 0.32), "Wood", 0.006,
                     (0, r.uniform(-0.22, 0.22), 0)))


def shelves(p, w, depth, levels, mat, fill, seed, y=0.0, tall=1.8):
    """A rack; `fill` puts one thing at (x, y, z) and returns the width it took."""
    r = random.Random(seed)
    for x in (-w / 2, w / 2):
        p.append(box((0.045, depth, tall), (x, y, tall / 2), mat, 0.006))
    for i in range(levels + 1):
        z = 0.1 + i * (tall - 0.14) / levels
        p.append(box((w, depth, 0.035), (0, y, z), mat, 0.006))
        if i == levels:
            continue
        x = -w / 2 + 0.1
        while x < w / 2 - 0.14:
            x += fill(p, r, x, y, z + 0.018) + 0.025


def books(p, r, x, y, z):
    w = r.uniform(0.035, 0.07)
    tall = r.uniform(0.2, 0.32)
    if r.random() > 0.15:
        p.append(box((w, 0.2, tall), (x, y, z + tall / 2), r.choice(BOOKS), 0.004))
    return w


def jars(p, r, x, y, z):
    if r.random() > 0.25:
        p.append(cyl(0.06, 0.17, (x, y, z + 0.085), r.choice(("Glass", "Rust", "Chrome", "Glass")), sides=10))
        p.append(cyl(0.045, 0.025, (x, y, z + 0.18), "DarkMetal", sides=10))
    return 0.12


def boxes(p, r, x, y, z):
    w, tall = r.uniform(0.16, 0.3), r.uniform(0.12, 0.24)
    if r.random() > 0.2:
        p.append(box((w, 0.28, tall), (x + w / 2 - 0.06, y, z + tall / 2), r.choice(("Cardboard", "Cardboard", "Canvas")), 0.012))
    return w


def table(p, w, d, tall, top, legs, at=(0, 0), thick=0.06):
    x0, y0 = at
    p.append(box((w, d, thick), (x0, y0, tall - thick / 2), top, 0.014))
    for x in (-w / 2 + 0.06, w / 2 - 0.06):
        for y in (-d / 2 + 0.06, d / 2 - 0.06):
            p.append(box((0.055, 0.055, tall - thick), (x0 + x, y0 + y, (tall - thick) / 2), legs, 0.008))


def chair(p, x, y, mat, legs, yaw=0.0):
    c, s = math.cos(yaw), math.sin(yaw)

    def at(dx, dy, z):
        return (x + dx * c - dy * s, y + dx * s + dy * c, z)

    p.append(box((0.4, 0.38, 0.06), at(0, 0, 0.45), mat, 0.02, (0, 0, yaw)))
    p.append(box((0.4, 0.05, 0.46), at(0, 0.18, 0.74), mat, 0.02, (0, 0, yaw)))
    for dx in (-0.16, 0.16):
        for dy in (-0.15, 0.15):
            p.append(cyl(0.018, 0.43, at(dx, dy, 0.215), legs, sides=6))


def sofa(p, mat, trim, w=1.4):
    p.append(box((w, 0.55, 0.25), (0, 0, 0.27), mat, 0.06))
    p.append(box((w, 0.16, 0.5), (0, 0.22, 0.65), mat, 0.07))
    for x in (-w / 2 + 0.08, w / 2 - 0.08):
        p.append(box((0.16, 0.57, 0.28), (x, 0, 0.5), mat, 0.07))
    for x in (-w / 4 + 0.04, w / 4 - 0.04):
        p.append(box((w / 2 - 0.2, 0.44, 0.12), (x, -0.04, 0.44), trim, 0.05))
    for x in (-w / 2 + 0.1, w / 2 - 0.1):
        for y in (-0.22, 0.22):
            p.append(cyl(0.03, 0.14, (x, y, 0.07), "Wood", sides=8))


def barrel(p, x, y, mat, hoop="DarkMetal", radius=0.25, tall=0.86, z=0.0):
    p.append(cyl(radius, tall, (x, y, z + tall / 2), mat, sides=16))
    for f in (0.04, 0.34, 0.66, 0.96):
        p.append(cyl(radius + 0.013, 0.035, (x, y, z + tall * f), hoop, sides=16))


def crate(p, size, at, yaw, mat, strap):
    w, d, tall = size
    p.append(box(size, at, mat, 0.014, (0, 0, yaw)))
    for dz in (-tall * 0.38, tall * 0.38):
        p.append(box((w + 0.02, d + 0.02, 0.045), (at[0], at[1], at[2] + dz), strap, 0.004, (0, 0, yaw)))


def stack(p, mat, strap, seed):
    """Crates that fill a crate tile."""
    r = random.Random(seed)
    for x, y in ((-0.33, -0.32), (0.33, -0.32), (-0.33, 0.32), (0.33, 0.32)):
        crate(p, (0.62, 0.6, 0.52), (x, y, 0.26), r.uniform(-0.1, 0.1), mat, strap)
    crate(p, (0.7, 0.6, 0.45), (-0.15, 0.02, 0.75), r.uniform(-0.3, 0.3), mat, strap)
    crate(p, (0.44, 0.42, 0.34), (0.1, 0.0, 1.15), r.uniform(-0.6, 0.6), mat, strap)


def bags(p, mats, seed, count=11):
    """Sacks or suitcases heaped over a crate tile."""
    r = random.Random(seed)
    for i in range(count):
        layer = 0 if i < 5 else 1 if i < 9 else 2
        spread = (0.4, 0.24, 0.08)[layer]
        size = (r.uniform(0.52, 0.66), r.uniform(0.34, 0.44), r.uniform(0.24, 0.34))
        x, y = ((-0.35, -0.3), (0.35, -0.3), (-0.35, 0.3), (0.35, 0.3), (0, 0))[i] if layer == 0 else \
            (r.uniform(-spread, spread), r.uniform(-spread, spread))
        mat = r.choice(mats)
        z = 0.15 + layer * 0.29
        yaw = r.uniform(-0.5, 0.5)
        p.append(box(size, (x, y, z), mat, 0.08, (r.uniform(-0.08, 0.08), r.uniform(-0.08, 0.08), yaw)))
        p.append(box((0.1, size[1] + 0.012, 0.03), (x, y, z + size[2] / 2), "CellDark", 0, (0, 0, yaw)))


def pipes(p, runs, y=-0.1):
    """Horizontal pipes across a wall bay: (height, radius, material)."""
    for z, radius, mat in runs:
        p.append(cyl(radius, 1.5, (0, y, z), mat, "X", sides=10))
        for x in (-0.5, 0.45):
            p.append(cyl(radius + 0.02, 0.07, (x, y, z), "DarkMetal", "X", sides=10))


def valve(p, x, y, z, mat="Red"):
    for k in range(8):
        a, b = k / 8 * math.tau, (k + 1) / 8 * math.tau
        p.append(rod((x + math.cos(a) * 0.13, y, z + math.sin(a) * 0.13), (x + math.cos(b) * 0.13, y, z + math.sin(b) * 0.13),
                     0.016, mat, 6))
    for k in range(4):
        a = k / 4 * math.tau
        p.append(rod((x, y, z), (x + math.cos(a) * 0.13, y, z + math.sin(a) * 0.13), 0.01, mat, 5))
    p.append(cyl(0.035, 0.08, (x, y + 0.03, z), "DarkMetal", "Y", sides=8))


def chains(p, xs, drop):
    for x in xs:
        p.append(rod((x, 0, 0), (x, 0, -drop), 0.008, "DarkMetal", 5))


def hanging_sign(name, text, ink, board, w=1.1):
    p = [box((w, 0.05, 0.3), (0, 0, -0.5), board, 0.012)]
    chains(p, (-w * 0.38, w * 0.38), 0.36)
    for y in (-0.03, 0.03):
        o = letters(text, 0.13, (0, y, -0.5), ink, 0.004)
        if y > 0:
            o.rotation_euler.z += math.pi
        p.append(o)
    prop(name + "_hang", p)


def litter(name, seed, mats, count=26, big=0.09, extra=None):
    r = random.Random(seed)
    p = []
    for _ in range(count):
        s = r.uniform(0.02, big)
        p.append(box((s, s * r.uniform(0.4, 1.0), s * 0.2), (r.uniform(-0.68, 0.68), r.uniform(-0.68, 0.68), s * 0.1 + 0.002),
                     r.choice(mats), 0, (0, 0, r.uniform(0, math.tau))))
    if extra:
        extra(p, r)
    prop(name + "_litter", p)


def terminal(name, body, top, trim, seed, post="DarkMetal"):
    """A desk or cabinet with keys and lights under the shared monitor."""
    r = random.Random(seed)
    p = [box((0.8, 0.6, 0.08), (0, 0, 0.04), trim, 0.012), box((0.66, 0.48, 0.76), (0, 0.03, 0.46), body, 0.03),
         box((0.82, 0.62, 0.06), (0, 0, 0.87), top, 0.015), box((0.5, 0.22, 0.025), (0, -0.17, 0.912), "CellDark", 0.006),
         box((0.46, 0.02, 0.4), (0, -0.22, 0.48), trim, 0.008)]
    station(p, post, trim)
    for i in range(8):
        for j in range(3):
            p.append(box((0.038, 0.038, 0.012), (-0.18 + i * 0.052, -0.22 + j * 0.05, 0.93), "Paper", 0))
    for i in range(4):
        p.append(box((0.035, 0.012, 0.035), (-0.15 + i * 0.1, -0.235, 0.62), r.choice(("LedGreen", "LedRed", "LedGreen")), 0))
    prop(name + "_terminal", p)


# ---- Neon Arcade --------------------------------------------------------------------------------------

def cabinet(p, x, body, glow, y=0.0):
    """An arcade machine, facing -Y."""
    p.append(box((0.62, 0.5, 0.9), (x, y, 0.45), body, 0.025))
    p.append(box((0.62, 0.34, 0.74), (x, y + 0.08, 1.25), body, 0.025))
    p.append(box((0.5, 0.012, 0.42), (x, y - 0.095, 1.28), "CellDark", 0, (-0.12, 0, 0)))
    for i in range(7):
        p.append(box((0.05, 0.008, 0.03), (x - 0.18 + i * 0.06, y - 0.115, 1.2 + (i * 37 % 5) * 0.045), glow, 0))
    p.append(box((0.62, 0.22, 0.06), (x, y - 0.22, 0.94), "CellDark", 0.01, (0.18, 0, 0)))
    p.append(rod((x - 0.14, y - 0.24, 0.96), (x - 0.14, y - 0.26, 1.05), 0.012, "Chrome", 6))
    p.append(ball(0.03, (x - 0.14, y - 0.26, 1.06), "Red", sides=8))
    for i in range(3):
        p.append(cyl(0.025, 0.03, (x + 0.02 + i * 0.07, y - 0.24, 0.975), ("LedRed", "LedGreen", "LedBlue")[i], sides=8))
    p.append(box((0.58, 0.06, 0.2), (x, y - 0.09, 1.72), glow, 0.012))
    for side in (-0.315, 0.315):
        p.append(box((0.012, 0.3, 1.3), (x + side, y + 0.02, 0.95), glow, 0))


def arcade_walls():
    p = []
    bay(p, "LabDark")
    cabinet(p, -0.34, "CellDark", "NeonPink", -0.27)
    cabinet(p, 0.34, "ClothBlue", "NeonBlue", -0.27)
    sign(p, "PLAY", 2.35, "NeonYellow")
    wall_prop("arcade_machines", p, 0.3)
    p = []
    bay(p, "LabDark", "CellDark")
    sign(p, "HIGH SCORE", 2.3, "NeonPink", size=0.13, w=1.15)
    for i, row in enumerate(("AAA 99999", "ZOM 66600", "BOB 01200")):
        p.append(letters(row, 0.11, (0, -0.04, 1.85 - i * 0.2), "NeonBlue", 0.004))
    for z, mat in ((0.5, "NeonPink"), (0.38, "NeonBlue"), (2.7, "NeonBlue")):
        p.append(box((1.28, 0.03, 0.035), (0, -0.045, z), mat, 0))
    wall_prop("arcade_scores", p, 0.3)
    p = []
    bay(p, "LabDark", "CellDark")
    window(p, "Chrome", "NightGlass", 1.6, 1.0, 1.0)
    sign(p, "PRIZES", 2.4, "NeonYellow")
    r = random.Random(5)
    for z in (1.15, 1.65):
        p.append(box((1.0, 0.1, 0.03), (0, -0.09, z - 0.02), "Chrome", 0))
        for i in range(5):
            mat = r.choice(("ClothRed", "ClothBlue", "ClothCream", "Orange"))
            p.append(ball(0.075, (-0.36 + i * 0.18, -0.09, z + 0.07), mat, sides=10))
            p.append(ball(0.05, (-0.36 + i * 0.18, -0.09, z + 0.17), mat, sides=8))
            for e in (-0.035, 0.035):
                p.append(ball(0.018, (-0.36 + i * 0.18 + e, -0.09, z + 0.215), mat, sides=6))
    wall_prop("arcade_prizes", p, 0.3)


def arcade_props():
    p = []
    cabinet(p, 0, "ClothRed", "NeonYellow")
    prop("arcade_cabinet", p)
    p = []
    table(p, 1.3, 0.7, 0.8, "ClothBlue", "Chrome")
    p.append(box((1.14, 0.54, 0.015), (0, 0, 0.805), "White", 0))
    p.append(box((0.012, 0.54, 0.004), (0, 0, 0.816), "Red", 0))
    for y in (-0.33, 0.33):
        p.append(box((1.3, 0.05, 0.07), (0, y, 0.84), "NeonBlue", 0.01))
    for x in (-0.35, 0.32):
        p.append(cyl(0.07, 0.03, (x, 0.05, 0.83), "Red", sides=14))
        p.append(cyl(0.03, 0.08, (x, 0.05, 0.87), "Red", sides=10))
    prop("arcade_hockey", p)
    p = []
    for x in (-0.4, 0.4):
        p.append(cyl(0.2, 0.04, (x, 0, 0.02), "Chrome", sides=16))
        p.append(cyl(0.035, 0.7, (x, 0, 0.38), "Chrome", sides=8))
        p.append(cyl(0.18, 0.1, (x, 0, 0.77), "ClothRed", sides=16))
    prop("arcade_stools", p)
    p = [box((0.7, 0.6, 0.85), (0, 0, 0.43), "ClothRed", 0.03), box((0.72, 0.62, 0.08), (0, 0, 1.75), "ClothRed", 0.02),
         box((0.5, 0.012, 0.1), (0, -0.31, 1.75), "NeonYellow", 0), box((0.62, 0.52, 0.02), (0, 0, 0.86), "ClothBlue", 0)]
    for x in (-0.32, 0.32):
        for y in (-0.27, 0.27):
            p.append(box((0.045, 0.045, 0.86), (x, y, 1.3), "Chrome", 0.006))
    r = random.Random(9)
    for _ in range(16):
        p.append(ball(0.08, (r.uniform(-0.22, 0.22), r.uniform(-0.16, 0.16), 0.93 + r.random() * 0.08),
                      r.choice(("ClothBlue", "ClothCream", "Orange", "Leaf")), sides=8))
    p.append(rod((0.05, 0, 1.72), (0.05, 0, 1.4), 0.008, "Chrome", 5))
    for a in (0, 2.1, 4.2):
        p.append(rod((0.05, 0, 1.4), (0.05 + math.cos(a) * 0.09, math.sin(a) * 0.09, 1.26), 0.012, "Chrome", 5))
    prop("arcade_claw", p)
    p = []
    for x, glow in ((-0.34, "NeonPink"), (0.34, "NeonBlue")):
        cabinet(p, x, "CellDark", glow, -0.3)
    cabinet(p, 0, "ClothBlue", "NeonYellow", 0.32)
    prop("arcade_stock", p)
    terminal("arcade", "ClothBlue", "CellDark", "CellDark", 11)
    litter("arcade", 13, ("Paper", "Brass", "Orange", "NeonPink"), 34, 0.06)
    hanging_sign("arcade", "GAME OVER", "NeonPink", "CellDark")


# ---- Lake Cabins (outdoors) ---------------------------------------------------------------------------

def logs(p):
    for i in range(12):
        p.append(cyl(0.12, 1.5, (0, -0.02, 0.11 + i * 0.235), "Wood", "X", sides=9))


def cabins_walls():
    p = []
    logs(p)
    window(p, "Wood", "WindowGlow", 1.55, 0.8, 0.8, 1, 3)
    wall_prop("cabins_window", p)
    p = []
    logs(p)
    door(p, "Wood", "CellDark", y=-0.13)
    sign(p, "CABIN 13", 2.5, "Paper", "Wood", 0.7, 0.09, -0.15)
    wall_prop("cabins_door", p)
    p = []
    logs(p)
    for z, w in ((0.25, 1.1), (0.45, 0.9)):
        for i in range(int(w / 0.18)):
            p.append(cyl(0.085, 0.3, (-w / 2 + 0.1 + i * 0.18, -0.25, z), "Wood", "Y", sides=8))
    for x in (-0.35, 0.35):
        p.append(rod((x, -0.15, 1.2), (-x, -0.17, 2.1), 0.025, "Wood", 8))
        p.append(box((0.2, 0.03, 0.55), (-x * 1.15, -0.18, 2.22), "Wood", 0.08, (0, -x * 1.2, 0)))
    wall_prop("cabins_woodpile", p)


def cabins_props():
    p = []
    table(p, 1.3, 0.55, 0.75, "Wood", "Wood")
    for y in (-0.42, 0.42):
        table(p, 1.3, 0.2, 0.45, "Wood", "Wood", (0, y))
    prop("cabins_picnic", p)
    p = [box((1.4, 0.62, 0.2), (0, 0, 0.3), "Orange", 0.09), box((1.2, 0.44, 0.05), (0, 0, 0.41), "Wood", 0.015),
         rod((-0.6, -0.1, 0.48), (0.55, 0.1, 0.48), 0.02, "Wood", 8), box((0.24, 0.12, 0.02), (0.62, 0.11, 0.48), "Wood", 0.008)]
    for x in (-0.45, 0.45):
        p.append(box((0.1, 0.5, 0.14), (x, 0, 0.07), "Wood", 0.01))
    prop("cabins_canoe", p)
    p = []
    for k in range(9):
        a = k / 9 * math.tau
        p.append(ball(0.09, (math.cos(a) * 0.3, math.sin(a) * 0.3, 0.05), "Concrete", (1, 1, 0.7), sides=8))
    for a in (0, 1.05, 2.1):
        p.append(rod((math.cos(a) * 0.24, math.sin(a) * 0.24, 0.06), (-math.cos(a) * 0.24, -math.sin(a) * 0.24, 0.16),
                     0.04, "CellDark", 7))
    p.append(ball(0.08, (0, 0, 0.1), "WindowGlow", (1, 1, 0.5), sides=8))
    prop("cabins_campfire", p)
    p = []
    barrel(p, -0.25, 0, "Wood")
    barrel(p, 0.28, 0.02, "Wood", radius=0.2, tall=0.66)
    prop("cabins_barrels", p)
    p = [cyl(0.34, 0.5, (0, 0, 0.25), "Wood", sides=14), cyl(0.3, 0.02, (0, 0, 0.51), "ClothCream", sides=14),
         rod((0.02, 0, 0.5), (0.3, 0.1, 1.05), 0.028, "Wood", 8),
         box((0.2, 0.04, 0.14), (0.04, 0.0, 0.57), "DarkMetal", 0.012, (0, 0.5, 0.3))]
    prop("cabins_stump", p)
    p = []
    r = random.Random(15)
    for row, n in enumerate((6, 5, 4, 3, 2)):
        for i in range(n):
            p.append(cyl(0.12, 1.3, ((i - (n - 1) / 2) * 0.23, r.uniform(-0.04, 0.04), 0.12 + row * 0.2), "Wood", "Y", sides=9))
    prop("cabins_stock", p)
    terminal("cabins", "Wood", "Wood", "CellDark", 17)
    litter("cabins", 19, ("DryLeaf", "DryLeaf", "Leaf", "Soil"), 60, 0.1)
    field.post_lamp("cabins", "Wood", "DarkMetal")
    field.wall_lamp("cabins", "DarkMetal")


# ---- Creepy Mansion -----------------------------------------------------------------------------------

def portrait(p, x, z, w=0.55, tall=0.7):
    p.append(box((w, 0.05, tall), (x, -0.05, z), "Brass", 0.02))
    p.append(box((w - 0.1, 0.012, tall - 0.1), (x, -0.08, z), "CellDark", 0))
    p.append(ball(w * 0.17, (x, -0.082, z + tall * 0.1), "ClothCream", (1, 0.15, 1.3), sides=12))
    p.append(box((w * 0.5, 0.012, tall * 0.28), (x, -0.088, z - tall * 0.24), "ClothRed", 0.04))
    for e in (-0.035, 0.035):
        p.append(ball(0.012, (x + e, -0.11, z + tall * 0.13), "LedRed", sides=6))


def candles(p, x, y, z):
    p.append(cyl(0.09, 0.02, (x, y, z), "Brass", sides=10))
    for dx, tall in ((-0.07, 0.14), (0, 0.2), (0.07, 0.11)):
        p.append(cyl(0.017, tall, (x + dx, y, z + tall / 2), "ClothCream", sides=7))
        p.append(ball(0.018, (x + dx, y, z + tall + 0.025), "NeonYellow", (1, 1, 1.9), sides=7))


def wainscot(p):
    p.append(box((1.5, 0.06, 0.95), (0, -0.03, 0.475), "Wood", 0.012))
    p.append(box((1.5, 0.09, 0.07), (0, -0.045, 0.98), "Wood", 0.012))
    for x in (-0.5, 0, 0.5):
        p.append(box((0.38, 0.02, 0.66), (x, -0.068, 0.5), "Wood", 0.016))


def mansion_walls():
    p = []
    wainscot(p)
    portrait(p, 0, 1.85, 0.75, 1.0)
    wall_prop("mansion_portrait", p)
    p = []
    wainscot(p)
    p.append(box((1.0, 0.18, 0.14), (0, -0.12, 1.07), "Concrete", 0.02))
    for x in (-0.42, 0.42):
        p.append(box((0.16, 0.14, 1.0), (x, -0.1, 0.5), "Concrete", 0.02))
    p.append(box((0.68, 0.02, 0.76), (0, -0.07, 0.4), "CellDark", 0))
    p.append(ball(0.2, (0, -0.1, 0.06), "WindowGlow", (1.3, 0.3, 0.35), sides=10))
    candles(p, -0.28, -0.14, 1.15)
    candles(p, 0.28, -0.14, 1.15)
    portrait(p, 0, 1.85)
    wall_prop("mansion_fireplace", p)
    p = []
    wainscot(p)
    window(p, "Wood", "NightGlass", 1.9, 0.8, 1.35)
    for side in (-1, 1):
        for i in range(3):
            p.append(cyl(0.055, 1.7, (side * (0.47 + i * 0.075), -0.1, 1.82), "ClothRed", sides=8))
    p.append(box((1.35, 0.14, 0.18), (0, -0.09, 2.74), "ClothRed", 0.05))
    wall_prop("mansion_window", p)
    p = []
    wainscot(p)
    door(p, "Wood", "CellDark", y=-0.07)
    for x in (-0.64, 0.64):
        p.append(rod((x, -0.03, 1.8), (x, -0.16, 1.9), 0.014, "Brass", 6))
        candles(p, x, -0.17, 1.92)
    wall_prop("mansion_door", p)


def mansion_props():
    p = []
    sofa(p, "ClothRed", "ClothRed")
    for x in (-0.66, 0.66):
        p.append(ball(0.05, (x, -0.27, 0.66), "Brass", sides=8))
    prop("mansion_sofa", p)
    p = [box((0.5, 0.36, 2.0), (0, 0, 1.0), "Wood", 0.035), box((0.58, 0.4, 0.1), (0, 0, 2.04), "Wood", 0.025),
         cyl(0.17, 0.03, (0, -0.19, 1.7), "ClothCream", "Y", sides=20), box((0.3, 0.012, 0.8), (0, -0.185, 0.9), "NightGlass", 0),
         rod((0, -0.2, 1.3), (0.06, -0.2, 0.75), 0.008, "Brass", 5), ball(0.07, (0.06, -0.2, 0.72), "Brass", (1, 0.3, 1), sides=10),
         box((0.012, 0.006, 0.12), (0, -0.21, 1.75), "CellDark", 0), box((0.09, 0.006, 0.012), (0.04, -0.21, 1.7), "CellDark", 0)]
    prop("mansion_clock", p)
    p = []
    shelves(p, 1.2, 0.34, 4, "Wood", books, 21, tall=1.9)
    p.append(box((1.3, 0.38, 0.09), (0, 0, 1.92), "Wood", 0.025))
    prop("mansion_bookcase", p)
    p = []
    table(p, 1.2, 0.6, 0.78, "Wood", "Wood")
    p.append(box((1.0, 0.45, 0.012), (0, 0, 0.785), "ClothCream", 0))
    candles(p, 0.1, 0.0, 0.8)
    for x in (-0.35, 0.38):
        p.append(cyl(0.12, 0.012, (x, -0.05, 0.8), "White", sides=14))
    prop("mansion_table", p)
    p = [box((0.5, 0.5, 0.85), (0, 0, 0.43), "Concrete", 0.03), box((0.6, 0.6, 0.08), (0, 0, 0.88), "Concrete", 0.02),
         cyl(0.2, 0.34, (0, 0, 1.08), "Concrete", sides=10, radius2=0.1), ball(0.13, (0, 0, 1.38), "Concrete", (1, 1, 1.2), sides=12),
         ball(0.05, (0, -0.11, 1.35), "Concrete", sides=8)]
    prop("mansion_bust", p)
    p = [box((1.35, 0.55, 0.45), (0, -0.35, 0.23), "Wood", 0.04), box((1.35, 0.55, 0.45), (0.02, 0.34, 0.23), "Wood", 0.04),
         box((1.3, 0.6, 0.42), (0, 0, 0.68), "CellDark", 0.1), box((0.4, 0.02, 0.012), (0, 0, 0.9), "Brass", 0),
         box((0.02, 0.22, 0.012), (-0.08, 0, 0.9), "Brass", 0)]
    for x in (-0.45, 0.45):
        p.append(rod((x, -0.32, 0.7), (x + 0.14, -0.32, 0.7), 0.016, "Brass", 6))
    candles(p, 0.4, 0.1, 0.9)
    prop("mansion_stock", p)
    terminal("mansion", "Wood", "Wood", "CellDark", 23, "Brass")
    litter("mansion", 25, ("Paper", "DryLeaf", "Wood", "CellDark"), 30)
    p = []
    chains(p, (0,), 0.35)
    for radius, z in ((0.36, -0.55), (0.2, -0.38)):
        for k in range(12):
            a, b = k / 12 * math.tau, (k + 1) / 12 * math.tau
            p.append(rod((math.cos(a) * radius, math.sin(a) * radius, z), (math.cos(b) * radius, math.sin(b) * radius, z),
                         0.015, "Brass", 6))
        for k in range(6):
            a = k / 6 * math.tau
            x, y = math.cos(a) * radius, math.sin(a) * radius
            p.append(rod((0, 0, -0.35), (x, y, z), 0.01, "Brass", 5))
            p.append(cyl(0.015, 0.1, (x, y, z + 0.06), "ClothCream", sides=6))
            p.append(ball(0.016, (x, y, z + 0.13), "NeonYellow", (1, 1, 1.8), sides=6))
            p.append(ball(0.022, (x, y, z - 0.07), "Glass", (1, 1, 1.8), sides=6))
    prop("mansion_hang", p)


# ---- Grand Hotel --------------------------------------------------------------------------------------

def hotel_walls():
    for name, number in (("hotel_door", "217"), ("hotel_door2", "237")):
        p = []
        wainscot(p)
        door(p, "ClothRed" if number == "237" else "Wood", "Brass", y=-0.07)
        sign(p, number, 2.5, "Brass", "CellDark", 0.36, 0.09)
        p.append(box((0.1, 0.006, 0.2), (0.34, -0.13, 0.88), "Paper", 0))
        wall_prop(name, p)
    p = []
    wainscot(p)
    p.append(box((1.0, 0.08, 2.0), (0, -0.04, 1.0), "Brass", 0.012))
    for x in (-0.23, 0.23):
        p.append(box((0.44, 0.03, 1.86), (x, -0.09, 0.95), "Chrome", 0.008))
    p.append(box((0.01, 0.006, 1.86), (0, -0.108, 0.95), "CellDark", 0))
    sign(p, "1 2 3 4", 2.25, "LedRed", w=0.7, size=0.08)
    p.append(box((0.09, 0.02, 0.2), (0.62, -0.08, 1.1), "Brass", 0.008))
    p.append(ball(0.018, (0.62, -0.095, 1.13), "LedGreen", sides=6))
    wall_prop("hotel_elevator", p)
    p = []
    wainscot(p)
    portrait(p, 0, 1.9, 0.9, 0.65)
    for x in (-0.6, 0.6):
        p.append(box((0.1, 0.05, 0.1), (x, -0.05, 1.8), "Brass", 0.02))
        p.append(cyl(0.09, 0.14, (x, -0.13, 1.92), "ClothCream", sides=10, radius2=0.05))
    wall_prop("hotel_painting", p)


def suitcase(p, x, y, z, w, tall, mat):
    p.append(box((w, 0.24, tall), (x, y, z + tall / 2), mat, 0.05))
    for dx in (-w * 0.28, w * 0.28):
        p.append(box((0.045, 0.252, tall + 0.01), (x + dx, y, z + tall / 2), "CellDark", 0))
    p.append(box((0.16, 0.04, 0.05), (x, y, z + tall + 0.03), "Brass", 0.012))


def hotel_props():
    p = [box((1.1, 0.56, 0.08), (0, 0, 0.22), "ClothRed", 0.02)]
    for x in (-0.5, 0.5):
        for y in (-0.24, 0.24):
            p.append(cyl(0.07, 0.05, (x, y, 0.07), "Rubber", "Y", sides=10))
        p.append(cyl(0.022, 1.4, (x, 0, 0.95), "Brass", sides=8))
    p.append(cyl(0.022, 1.0, (0, 0, 1.65), "Brass", "X", sides=8))
    suitcase(p, -0.16, 0, 0.27, 0.6, 0.4, "Wood")
    suitcase(p, 0.3, 0, 0.27, 0.28, 0.55, "ClothBlue")
    suitcase(p, -0.18, 0, 0.72, 0.46, 0.28, "ClothRed")
    prop("hotel_cart", p)
    p = []
    sofa(p, "ClothBlue", "ClothCream")
    prop("hotel_sofa", p)
    p = [box((1.3, 0.46, 1.05), (0, 0, 0.53), "Wood", 0.025), box((1.4, 0.56, 0.07), (0, 0, 1.08), "Concrete", 0.016),
         box((1.1, 0.02, 0.6), (0, -0.24, 0.55), "Brass", 0.01), box((1.02, 0.02, 0.52), (0, -0.25, 0.55), "Wood", 0.01),
         cyl(0.07, 0.05, (0.3, -0.1, 1.14), "Brass", sides=14, radius2=0.015),
         box((0.34, 0.24, 0.04), (-0.25, -0.08, 1.13), "Paper", 0.006)]
    prop("hotel_desk", p)
    p = [cyl(0.2, 0.34, (0, 0, 0.17), "Brass", sides=14, radius2=0.26), cyl(0.035, 0.6, (0, 0, 0.6), "Wood", sides=7)]
    r = random.Random(27)
    for _ in range(34):
        a, reach, z = r.uniform(0, math.tau), r.uniform(0.06, 0.26), r.uniform(0.75, 1.35)
        p.append(box((0.22, 0.07, 0.012), (math.cos(a) * reach, math.sin(a) * reach, z),
                     r.choice(("Leaf", "Leaf", "DryLeaf")), 0.004, (0, r.uniform(-0.7, 0.4), a)))
    prop("hotel_palm", p)
    p = []
    bags(p, ("Wood", "ClothRed", "ClothBlue", "Canvas"), 29)
    prop("hotel_stock", p)
    terminal("hotel", "Wood", "Concrete", "Brass", 31, "Brass")
    litter("hotel", 33, ("Paper", "Paper", "ClothCream", "Brass"), 26)
    hanging_sign("hotel", "RECEPTION", "Brass", "CellDark")


# ---- Infected Farm (outdoors) -------------------------------------------------------------------------

def boards(p, mat="ClothRed"):
    for i in range(10):
        p.append(box((0.145, 0.04, 2.9), (-0.675 + i * 0.15, -0.02, 1.45), mat, 0.008))


def bale(p, x, y, z, yaw=0.0):
    p.append(box((0.68, 0.44, 0.36), (x, y, z + 0.18), "Sandbag", 0.07, (0, 0, yaw)))
    for d in (-0.18, 0.18):
        p.append(box((0.025, 0.452, 0.372), (x + d * math.cos(yaw), y + d * math.sin(yaw), z + 0.18), "Wood", 0.004, (0, 0, yaw)))


def farm_walls():
    p = []
    boards(p)
    for side in (-1, 1):
        p.append(box((1.55, 0.03, 0.09), (0, -0.055, 1.15), "White", 0, (0, side * 1.02, 0)))
    for z in (0.12, 2.25):
        p.append(box((1.2, 0.045, 0.1), (0, -0.056, z), "White", 0.006))
    wall_prop("farm_barndoor", p)
    p = []
    boards(p)
    window(p, "White", "NightGlass", 1.7, 0.75, 0.7, 2, 35)
    wall_prop("farm_window", p)
    p = []
    boards(p, "Wood")
    for i, x in enumerate((-0.45, -0.1, 0.25)):
        p.append(rod((x, -0.07, 0.4), (x + 0.12, -0.07, 1.9), 0.02, "Wood", 7))
        if i == 0:
            for d in (-0.08, 0, 0.08):
                p.append(rod((x + 0.12 + d, -0.07, 1.9), (x + 0.14 + d, -0.07, 2.2), 0.01, "Rust", 5))
            p.append(box((0.2, 0.02, 0.03), (x + 0.12, -0.07, 1.9), "Rust", 0))
        elif i == 1:
            p.append(box((0.2, 0.03, 0.26), (x + 0.13, -0.07, 2.03), "Rust", 0.04))
        else:
            p.append(box((0.4, 0.015, 0.06), (x - 0.04, -0.07, 1.9), "DarkMetal", 0, (0, 0.35, 0)))
    bale(p, 0.2, -0.25, 0)
    wall_prop("farm_tools", p)


def farm_props():
    p = []
    bale(p, -0.24, 0, 0, 0.08)
    bale(p, 0.42, 0.04, 0, -0.1)
    bale(p, 0.02, 0, 0.36, 0.05)
    prop("farm_bales", p)
    p = [box((0.8, 0.5, 0.38), (0, 0, 0.58), "Rust", 0.09), rod((0.35, -0.2, 0.5), (0.7, -0.2, 0.8), 0.02, "Wood", 6),
         rod((0.35, 0.2, 0.5), (0.7, 0.2, 0.8), 0.02, "Wood", 6), cyl(0.19, 0.09, (-0.36, 0, 0.19), "Rubber", "Y", sides=18),
         ball(0.28, (0, 0, 0.74), "Soil", (1.25, 0.75, 0.4), sides=10)]
    for y in (-0.18, 0.18):
        p.append(rod((0.3, y, 0.44), (0.38, y, 0), 0.022, "DarkMetal", 6))
    prop("farm_barrow", p)
    p = []
    for x, y in ((-0.35, 0), (0.0, 0.08), (0.34, -0.04)):
        p.append(cyl(0.16, 0.55, (x, y, 0.28), "Chrome", sides=14))
        p.append(cyl(0.16, 0.14, (x, y, 0.62), "Chrome", sides=14, radius2=0.08))
        p.append(cyl(0.09, 0.08, (x, y, 0.73), "Chrome", sides=12))
    prop("farm_churns", p)
    p = [box((1.25, 0.42, 0.1), (0, 0, 0.28), "Wood", 0.01)]
    for y in (-0.22, 0.22):
        p.append(box((1.3, 0.05, 0.28), (0, y, 0.44), "Wood", 0.01))
    for x in (-0.55, 0.55):
        p.append(box((0.09, 0.5, 0.3), (x, 0, 0.15), "Wood", 0.01))
    p.append(box((1.2, 0.38, 0.02), (0, 0, 0.5), "Water", 0))
    prop("farm_trough", p)
    p = [cyl(0.045, 1.9, (0, 0, 0.95), "Wood", sides=7), rod((-0.55, 0, 1.4), (0.55, 0, 1.4), 0.035, "Wood", 7),
         box((0.42, 0.24, 0.55), (0, 0, 1.16), "ClothBlue", 0.08), ball(0.15, (0, 0, 1.62), "Sandbag", sides=12),
         cyl(0.24, 0.03, (0, 0, 1.74), "Wood", sides=14), cyl(0.12, 0.17, (0, 0, 1.83), "Wood", sides=12, radius2=0.06),
         box((0.6, 0.5, 0.06), (0, 0, 0.03), "Wood", 0.01)]
    for x in (-0.38, 0.38):
        p.append(box((0.38, 0.14, 0.14), (x, 0, 1.4), "ClothBlue", 0.05))
    for x in (-0.05, 0.05):
        p.append(ball(0.022, (x, -0.14, 1.65), "CellDark", sides=6))
    prop("farm_scarecrow", p)
    p = []
    for x, y, z, yaw in ((-0.3, -0.45, 0, 0), (0.32, -0.42, 0, 0.1), (-0.3, 0.05, 0, -0.08), (0.34, 0.08, 0, 0),
                         (0, 0.45, 0, 0.05), (-0.15, -0.25, 0.36, 1.5), (0.25, 0.15, 0.36, 0.3), (0.0, 0.0, 0.72, -0.4)):
        bale(p, x, y, z, yaw)
    prop("farm_stock", p)
    terminal("farm", "ClothRed", "Wood", "Rust", 37)
    litter("farm", 39, ("Sandbag", "Sandbag", "DryLeaf", "Soil"), 70, 0.13)
    field.post_lamp("farm", "Wood", "Rust")
    field.wall_lamp("farm", "Rust")


# ---- Old Coal Mine ------------------------------------------------------------------------------------

def timber(p):
    for x in (-0.66, 0.66):
        p.append(box((0.17, 0.18, 2.9), (x, -0.09, 1.45), "Wood", 0.025))
    p.append(box((1.5, 0.2, 0.2), (0, -0.1, 2.82), "Wood", 0.025))
    for side in (-1, 1):
        p.append(rod((side * 0.62, -0.1, 2.35), (side * 0.25, -0.1, 2.75), 0.045, "Wood", 8))


def rocks(p, seed, count, reach=0.62, high=1.0, mat="Concrete", y=-0.06):
    r = random.Random(seed)
    for _ in range(count):
        z = r.uniform(0, high)
        s = r.uniform(0.07, 0.17)
        p.append(ball(s, (r.uniform(-reach, reach) * (1 - z / (high + 0.7)), y - r.uniform(0, 0.08), z), mat,
                      (1, r.uniform(0.5, 0.9), r.uniform(0.6, 0.9)), sides=7))


def mine_walls():
    p = []
    timber(p)
    rocks(p, 41, 22, 0.55, 0.8)
    wall_prop("mine_rubble", p)
    p = []
    timber(p)
    for i in range(6):
        p.append(box((1.18, 0.05, 0.2), (0, -0.04, 0.3 + i * 0.36), "Wood", 0.008, (0, (i % 3 - 1) * 0.05, 0)))
    sign(p, "NO ENTRY", 1.65, "CellDark", "Hazard", 0.8, 0.12, -0.09)
    wall_prop("mine_boarded", p)
    p = []
    timber(p)
    r = random.Random(43)
    for _ in range(14):
        p.append(ball(r.uniform(0.04, 0.12), (r.uniform(-0.45, 0.45), -0.02, r.uniform(0.2, 2.4)), "CellDark",
                      (1.4, 0.4, 0.8), sides=6))
    for _ in range(6):
        p.append(ball(0.028, (r.uniform(-0.4, 0.4), -0.06, r.uniform(0.5, 2.2)), "Brass", sides=5))
    p.append(rod((-0.35, -0.12, 0.05), (0.1, -0.1, 1.25), 0.022, "Wood", 7))
    p.append(rod((-0.15, -0.1, 1.2), (0.38, -0.1, 1.22), 0.025, "DarkMetal", 7))
    wall_prop("mine_vein", p)


def cart(p, x=0.0, y=0.0):
    p.append(box((1.0, 0.6, 0.45), (x, y, 0.5), "Rust", 0.05))
    p.append(box((1.06, 0.66, 0.07), (x, y, 0.73), "DarkMetal", 0.012))
    for dx in (-0.32, 0.32):
        for dy in (-0.3, 0.3):
            p.append(cyl(0.14, 0.06, (x + dx, y + dy, 0.14), "DarkMetal", "Y", sides=14))
    r = random.Random(45)
    for _ in range(18):
        p.append(ball(r.uniform(0.08, 0.14), (x + r.uniform(-0.36, 0.36), y + r.uniform(-0.17, 0.17), 0.76 + r.random() * 0.07),
                      "CellDark", sides=6))


def mine_props():
    p = []
    cart(p)
    prop("mine_cart", p)
    p = []
    for x, y, z, yaw in ((-0.3, 0, 0.18, 0.1), (0.3, 0.03, 0.18, -0.15), (0, 0, 0.52, 0.3)):
        crate(p, (0.55, 0.44, 0.34), (x, y, z), yaw, "Wood", "DarkMetal")
    p.append(letters("TNT", 0.16, (0.0, -0.245, 0.53), "Red", 0.005))
    prop("mine_tnt", p)
    p = []
    barrel(p, -0.24, 0, "Rust")
    barrel(p, 0.28, 0.02, "Wood", radius=0.22, tall=0.7)
    prop("mine_barrels", p)
    p = []
    rocks(p, 47, 30, 0.55, 0.65, "CellDark", 0.04)
    prop("mine_coal", p)
    p = []
    shelves(p, 1.1, 0.34, 3, "Wood", jars, 49, tall=1.5)
    prop("mine_shelf", p)
    p = []
    r = random.Random(51)
    for _ in range(60):
        x, y = r.uniform(-0.48, 0.48), r.uniform(-0.48, 0.48)
        z = r.uniform(0, 1.1) * max(0.15, 1 - (x * x + y * y))
        p.append(ball(r.uniform(0.14, 0.3), (x, y, z), r.choice(("Concrete", "Concrete", "CellDark")),
                      (1, r.uniform(0.7, 1.1), r.uniform(0.65, 0.95)), sides=7))
    p.append(box((0.12, 0.12, 1.5), (0.1, 0.0, 0.7), "Wood", 0.02, (0.5, 0.6, 0)))
    prop("mine_stock", p)
    terminal("mine", "Rust", "Wood", "DarkMetal", 53)
    litter("mine", 55, ("CellDark", "CellDark", "Concrete", "Soil"), 55, 0.11)
    p = [box((1.5, 0.18, 0.18), (0, 0, -0.1), "Wood", 0.025), rod((0, 0, -0.18), (0, 0, -0.38), 0.008, "DarkMetal", 5),
         cyl(0.07, 0.03, (0, 0, -0.39), "DarkMetal", sides=10), cyl(0.055, 0.12, (0, 0, -0.46), "NeonYellow", sides=10),
         cyl(0.07, 0.03, (0, 0, -0.53), "DarkMetal", sides=10)]
    prop("mine_hang", p)


# ---- Swamp Village (outdoors) -------------------------------------------------------------------------

def moss(p, seed, y=-0.07):
    r = random.Random(seed)
    for _ in range(22):
        x, top = r.uniform(-0.7, 0.7), r.uniform(2.2, 2.95)
        for i in range(r.randint(1, 4)):
            p.append(box((0.04, 0.012, 0.16), (x + r.uniform(-0.02, 0.02), y - r.uniform(0, 0.02), top - i * 0.13), "Leaf", 0.004,
                         (0, r.uniform(-0.3, 0.3), 0)))


def planks(p, seed):
    r = random.Random(seed)
    for i in range(10):
        top = r.uniform(2.65, 2.95)
        p.append(box((0.14, 0.04, top), (-0.675 + i * 0.15, -0.02, top / 2), "Wood", 0.008, (0, r.uniform(-0.012, 0.012), 0)))


def swamp_walls():
    p = []
    planks(p, 57)
    window(p, "Wood", "WindowGlow", 1.6, 0.6, 0.6, 2, 58)
    moss(p, 59)
    wall_prop("swamp_window", p)
    p = []
    planks(p, 61)
    door(p, "Wood", "CellDark", "DarkMetal", False)
    for i in range(3):
        p.append(box((0.9, 0.02, 0.12), (0, -0.075, 0.55 + i * 0.6), "Wood", 0.008, (0, (i - 1) * 0.09, 0)))
    p.append(letters("GO BACK", 0.15, (0, -0.092, 1.75), "Red", 0.004))
    moss(p, 62, -0.1)
    wall_prop("swamp_door", p)
    p = []
    planks(p, 63)
    r = random.Random(64)
    for i in range(16):
        x = -0.65 + i * 0.087
        top = r.uniform(0.7, 1.7)
        p.append(rod((x, -0.12, 0), (x + r.uniform(-0.08, 0.08), -0.13, top), 0.01, "Leaf", 5))
        if i % 3 == 0:
            p.append(cyl(0.028, 0.18, (x, -0.13, top), "Soil", sides=7))
    moss(p, 65)
    wall_prop("swamp_reeds", p)


def swamp_props():
    p = [box((1.3, 0.55, 0.14), (0, 0, 0.14), "Wood", 0.05)]
    for y in (-0.27, 0.27):
        p.append(box((1.38, 0.06, 0.22), (0, y, 0.28), "Wood", 0.025))
    for x in (-0.66, -0.15, 0.4, 0.66):
        p.append(box((0.1, 0.52, 0.08), (x, 0, 0.3), "Wood", 0.012))
    p.append(rod((-0.5, 0.05, 0.38), (0.6, -0.1, 0.4), 0.022, "Wood", 7))
    prop("swamp_boat", p)
    p = [cyl(0.2, 0.75, (0, 0, 0.37), "Soil", sides=9, radius2=0.12)]
    for a in (0.3, 1.9, 3.4, 5.0):
        p.append(rod((0, 0, 0.18), (math.cos(a) * 0.4, math.sin(a) * 0.4, 0), 0.055, "Soil", 7))
    p.append(rod((0, 0, 0.6), (0.34, 0.08, 1.2), 0.045, "Soil", 7))
    p.append(rod((0, 0, 0.65), (-0.28, -0.05, 1.45), 0.055, "Soil", 7))
    p.append(rod((-0.18, -0.03, 1.15), (-0.45, 0.05, 1.3), 0.025, "Soil", 6))
    prop("swamp_stump", p)
    p = []
    for x, y, z in ((-0.35, 0, 0), (0.3, 0.05, 0), (0, 0, 0.28)):
        for dy in (-0.17, 0.17):
            p.append(box((0.55, 0.035, 0.035), (x, y + dy, z + 0.27), "Wood", 0.004))
            p.append(box((0.55, 0.035, 0.035), (x, y + dy, z + 0.02), "Wood", 0.004))
        for i in range(6):
            for dy in (-0.17, 0.17):
                p.append(rod((x - 0.26 + i * 0.104, y + dy, z), (x - 0.26 + i * 0.104, y + dy, z + 0.28), 0.007, "Sandbag", 4))
            p.append(rod((x - 0.26 + i * 0.104, y - 0.17, z + 0.28), (x - 0.26 + i * 0.104, y + 0.17, z + 0.28), 0.007, "Sandbag", 4))
    prop("swamp_traps", p)
    p = []
    barrel(p, -0.24, 0, "Wood")
    barrel(p, 0.28, 0.03, "Rust", radius=0.22, tall=0.72)
    p.append(cyl(0.2, 0.012, (-0.24, 0, 0.87), "Water", sides=14))
    prop("swamp_barrels", p)
    p = [cyl(0.3, 0.34, (0, 0, 0.42), "CellDark", sides=14, radius2=0.36), cyl(0.38, 0.05, (0, 0, 0.6), "DarkMetal", sides=16),
         cyl(0.33, 0.012, (0, 0, 0.62), "Toxic", sides=16)]
    for a in (0, 2.1, 4.2):
        p.append(rod((math.cos(a) * 0.42, math.sin(a) * 0.42, 0), (math.cos(a) * 0.24, math.sin(a) * 0.24, 0.32), 0.022, "DarkMetal", 6))
    for dx, dy, s in ((0.1, 0.05, 0.05), (-0.12, -0.08, 0.035), (-0.02, 0.15, 0.028)):
        p.append(ball(s, (dx, dy, 0.63), "Toxic", sides=8))
    prop("swamp_cauldron", p)
    p = []
    stack(p, "Wood", "Soil", 67)
    prop("swamp_stock", p)
    terminal("swamp", "Wood", "Wood", "Soil", 69)
    litter("swamp", 71, ("Leaf", "DryLeaf", "Soil", "Leaf"), 60, 0.12)
    field.post_lamp("swamp", "Wood", "Rust")
    field.wall_lamp("swamp", "Rust")


# ---- Office Tower -------------------------------------------------------------------------------------

def office_walls():
    p = []
    bay(p, "White", "LabSteel")
    window(p, "LabSteel", "NightGlass", 1.55, 1.24, 1.7)
    for i in range(7):
        p.append(box((1.2, 0.012, 0.035), (0, -0.1, 2.36 - i * 0.09 - (i % 3) * 0.01), "ClothCream", 0, (0.5, 0, 0)))
    wall_prop("office_window", p)
    p = []
    bay(p, "White", "LabSteel")
    p.append(box((1.1, 0.03, 0.8), (0, -0.045, 1.6), "White", 0.008))
    for dz in (-0.42, 0.42):
        p.append(box((1.16, 0.045, 0.04), (0, -0.052, 1.6 + dz), "Chrome", 0.004))
    for i, (w, mat) in enumerate(((0.3, "BookBlue"), (0.5, "BookBlue"), (0.42, "BookGreen"))):
        p.append(box((w, 0.004, 0.014), (-0.2, -0.063, 1.82 - i * 0.14), mat, 0))
    p.append(rod((-0.4, -0.064, 1.28), (0.35, -0.064, 1.75), 0.007, "Red", 4))
    p.append(letters("RUN", 0.18, (0.2, -0.064, 1.38), "Red", 0.003))
    wall_prop("office_board", p)
    p = []
    bay(p, "White", "LabSteel")
    door(p, "Wood", "LabSteel", "Chrome", False)
    sign(p, "EXIT", 2.52, "LedGreen", w=0.5, size=0.1)
    wall_prop("office_door", p)


def office_chair(p, x, y, yaw):
    chair(p, x, y, "CellDark", "Chrome", yaw)
    p.append(cyl(0.22, 0.03, (x, y, 0.06), "CellDark", sides=10))


def office_props():
    p = []
    table(p, 1.3, 0.6, 0.74, "ClothCream", "LabSteel")
    p.append(box((0.46, 0.04, 0.3), (-0.2, 0.1, 1.02), "CellDark", 0.012))
    p.append(cyl(0.025, 0.14, (-0.2, 0.12, 0.8), "CellDark", sides=8))
    p.append(box((0.4, 0.14, 0.02), (-0.2, -0.12, 0.75), "CellDark", 0.004))
    p.append(cyl(0.04, 0.09, (0.3, -0.05, 0.785), "ClothRed", sides=10))
    for i in range(5):
        p.append(box((0.22, 0.3, 0.004), (0.42, 0.05, 0.745 + i * 0.005), "Paper", 0, (0, 0, i * 0.13)))
    prop("office_desk", p)
    p = [box((1.4, 0.07, 1.4), (0, 0.18, 0.75), "ClothBlue", 0.025), box((1.44, 0.09, 0.05), (0, 0.18, 1.47), "LabSteel", 0.006)]
    for x in (-0.55, 0.55):
        p.append(box((0.09, 0.42, 0.04), (x, 0.1, 0.02), "LabSteel", 0.006))
    for i, x in enumerate((-0.45, -0.05, 0.38)):
        p.append(box((0.17, 0.008, 0.22), (x, 0.138, 1.05 + i % 2 * 0.12), "Paper", 0, (0, (i - 1) * 0.12, 0)))
    office_chair(p, 0.1, -0.15, 2.8)
    prop("office_cubicle", p)
    p = []
    for x, mat in ((-0.3, "LabSteel"), (0.2, "Chrome")):
        p.append(box((0.46, 0.46, 1.35), (x, 0, 0.675), mat, 0.016))
        for i in range(4):
            p.append(box((0.4, 0.012, 0.28), (x, -0.236, 0.2 + i * 0.32), "LabSteel", 0.006))
            p.append(box((0.14, 0.02, 0.025), (x, -0.25, 0.28 + i * 0.32), "CellDark", 0))
    prop("office_files", p)
    p = [box((0.38, 0.38, 1.0), (0, 0, 0.5), "White", 0.03), cyl(0.15, 0.4, (0, 0, 1.22), "Glass", sides=14),
         cyl(0.065, 0.09, (0, 0, 1.01), "Glass", sides=10), box((0.2, 0.03, 0.14), (0, -0.19, 0.82), "CellDark", 0.008)]
    for x, mat in ((-0.05, "LedBlue"), (0.05, "LedRed")):
        p.append(box((0.035, 0.04, 0.035), (x, -0.21, 0.88), mat, 0.006))
    prop("office_cooler", p)
    p = [box((0.75, 0.6, 0.9), (0, 0, 0.45), "White", 0.035), box((0.78, 0.62, 0.12), (0, 0, 0.99), "LabSteel", 0.02),
         box((0.5, 0.35, 0.03), (0, 0.05, 1.065), "CellDark", 0.006), box((0.26, 0.02, 0.1), (0.18, -0.31, 0.99), "CellDark", 0),
         ball(0.016, (0.26, -0.33, 0.99), "LedGreen", sides=6), box((0.4, 0.2, 0.02), (-0.1, -0.34, 0.7), "Paper", 0, (0.3, 0, 0))]
    prop("office_copier", p)
    p = []
    r = random.Random(73)
    for x in (-0.34, 0.34):
        table(p, 0.64, 1.3, 0.62, "ClothCream", "LabSteel", (x, 0))
    for i in range(12):
        x, y = r.uniform(-0.45, 0.45), r.uniform(-0.45, 0.45)
        p.append(box((0.38, 0.32, 0.26), (x, y, 0.75 + (0.27 if i > 8 else 0)), "Cardboard", 0.012, (0, 0, r.uniform(-0.5, 0.5))))
    office_chair(p, 0.0, 0.0, 0.7)
    prop("office_stock", p)
    terminal("office", "LabSteel", "ClothCream", "CellDark", 75)
    litter("office", 77, ("Paper", "Paper", "Paper", "CellDark"), 40, 0.2)
    hanging_sign("office", "FLOOR 13", "White", "ClothBlue")


# ---- Subway Tunnels -----------------------------------------------------------------------------------

def subway_walls():
    p = []
    bay(p, "White")
    p.append(box((1.5, 0.045, 0.28), (0, -0.03, 2.3), "ClothBlue", 0.008))
    p.append(letters("CENTRAL", 0.17, (0, -0.058, 2.3), "White", 0.004))
    pipes(p, ((2.72, 0.04, "Rubber"), (2.84, 0.03, "Rust")), -0.06)
    wall_prop("subway_name", p)
    p = []
    bay(p, "White")
    p.append(box((1.14, 0.045, 1.34), (0, -0.03, 1.5), "DarkMetal", 0.012))
    r = random.Random(79)
    p.append(box((1.02, 0.008, 1.22), (0, -0.057, 1.5), "Paper", 0))
    for mat in ("Red", "BookBlue", "BookGreen", "Orange"):
        at = (r.uniform(-0.45, -0.3), -0.064, r.uniform(1.0, 2.0))
        for _ in range(3):
            to = (at[0] + r.uniform(0.18, 0.28), -0.064, min(2.05, max(0.95, at[2] + r.uniform(-0.35, 0.35))))
            p.append(rod(at, to, 0.01, mat, 5))
            p.append(ball(0.022, to, "CellDark", (1, 0.4, 1), sides=8))
            at = to
    wall_prop("subway_map", p)
    p = []
    bay(p, "White")
    p.append(box((1.12, 0.07, 2.15), (0, -0.035, 1.1), "DarkMetal", 0.012))
    for x in (-0.27, 0.27):
        p.append(box((0.5, 0.03, 2.0), (x, -0.08, 1.07), "Chrome", 0.008))
        p.append(box((0.34, 0.012, 0.7), (x, -0.098, 1.55), "NightGlass", 0.004))
    p.append(letters("HELP", 0.14, (-0.27, -0.108, 1.55), "Red", 0.003))
    sign(p, "NO SERVICE", 2.45, "LedRed", size=0.1)
    wall_prop("subway_train", p)
    p = []
    bay(p, "White")
    for z, mat in ((1.85, "ClothRed"), (1.15, "NeonYellow")):
        p.append(box((0.9, 0.02, 0.58), (0, -0.045, z), mat, 0.006))
    p.append(letters("SMILE!", 0.2, (0, -0.06, 1.85), "White", 0.004))
    p.append(letters("TAXI 24/7", 0.14, (0, -0.06, 1.15), "CellDark", 0.004))
    wall_prop("subway_ads", p)


def subway_props():
    p = [box((1.4, 0.42, 0.07), (0, 0, 0.45), "Wood", 0.012), box((1.4, 0.06, 0.34), (0, 0.2, 0.74), "Wood", 0.012)]
    for x in (-0.6, 0.0, 0.6):
        p.append(box((0.06, 0.44, 0.45), (x, 0, 0.22), "DarkMetal", 0.012))
        p.append(box((0.04, 0.05, 0.4), (x, 0.21, 0.66), "DarkMetal", 0.006))
    prop("subway_bench", p)
    p = [box((0.78, 0.55, 1.8), (0, 0, 0.9), "ClothRed", 0.03), box((0.52, 0.012, 1.1), (-0.08, -0.282, 1.1), "NightGlass", 0),
         box((0.1, 0.02, 0.28), (0.29, -0.285, 1.15), "Chrome", 0.006), box((0.5, 0.03, 0.14), (-0.08, -0.29, 0.34), "CellDark", 0.006)]
    r = random.Random(81)
    for row in range(4):
        for i in range(4):
            if r.random() < 0.7:
                p.append(cyl(0.04, 0.13, (-0.26 + i * 0.12, -0.25, 0.68 + row * 0.27), r.choice(("Red", "LedBlue", "Hazard", "Chrome")), sides=8))
    prop("subway_vending", p)
    p = []
    for x in (-0.4, 0.4):
        p.append(box((0.18, 0.55, 0.98), (x, 0, 0.49), "Chrome", 0.035))
        p.append(box((0.1, 0.012, 0.1), (x, -0.282, 0.85), "LedRed" if x < 0 else "CellDark", 0))
    for k in range(3):
        a = k / 3 * math.tau + 0.5
        p.append(rod((-0.3, 0, 0.75), (0.02, math.cos(a) * 0.26, 0.75 + math.sin(a) * 0.26), 0.022, "DarkMetal", 7))
        p.append(rod((0.3, 0, 0.75), (-0.02, math.cos(a) * 0.26, 0.75 + math.sin(a) * 0.26), 0.022, "DarkMetal", 7))
    prop("subway_turnstile", p)
    p = [cyl(0.24, 0.8, (0, 0, 0.4), "BunkerPaint", sides=14), cyl(0.27, 0.07, (0, 0, 0.84), "DarkMetal", sides=14),
         box((0.2, 0.012, 0.2), (0, -0.242, 0.5), "White", 0)]
    prop("subway_trash", p)
    p = []
    for y in (-0.4, 0.4):
        p.append(box((1.45, 0.07, 0.1), (0, y, 0.05), "Rust", 0.006))
    for i in range(5):
        p.append(box((0.18, 1.2, 0.05), (-0.58 + i * 0.29, 0, 0.12), "Wood", 0.008))
    for z in (0.2, 0.33, 0.46):
        for y in (-0.35, -0.12, 0.12, 0.35):
            p.append(box((1.3, 0.09, 0.1), (0, y, z), "Rust", 0.012))
    for i in range(4):
        p.append(box((0.2, 1.0, 0.2), (-0.45 + i * 0.3, 0, 0.62), "Concrete", 0.016))
    crate(p, (0.6, 0.5, 0.4), (0.05, 0.0, 0.92), 0.2, "Hazard", "DarkMetal")
    prop("subway_stock", p)
    terminal("subway", "ClothBlue", "Chrome", "DarkMetal", 83)
    litter("subway", 85, ("Paper", "Paper", "CellDark", "Chrome"), 38, 0.12)
    hanging_sign("subway", "PLATFORM 2", "White", "CellDark", 1.3)


# ---- Cruise Ship --------------------------------------------------------------------------------------

def porthole(p, x, z, radius=0.27):
    p.append(cyl(radius, 0.07, (x, -0.06, z), "Brass", "Y", sides=22))
    p.append(cyl(radius - 0.06, 0.02, (x, -0.098, z), "NightGlass", "Y", sides=22))
    for k in range(8):
        a = k / 8 * math.tau
        p.append(ball(0.018, (x + math.cos(a) * (radius - 0.03), -0.098, z + math.sin(a) * (radius - 0.03)), "Chrome", sides=6))


def ring(p, x, y, z, radius=0.26):
    for k in range(16):
        a, b = k / 16 * math.tau, (k + 1) / 16 * math.tau
        p.append(rod((x + math.cos(a) * radius, y, z + math.sin(a) * radius), (x + math.cos(b) * radius, y, z + math.sin(b) * radius),
                     0.055, "White" if (k // 2) % 2 else "Red", 8))


def handrail(p):
    p.append(cyl(0.028, 1.5, (0, -0.11, 0.95), "Brass", "X", sides=10))
    for x in (-0.55, 0.55):
        p.append(rod((x, -0.02, 0.93), (x, -0.11, 0.95), 0.016, "Brass", 6))


def ship_walls():
    p = []
    bay(p, "White", "Chrome")
    porthole(p, 0, 1.65, 0.38)
    handrail(p)
    wall_prop("ship_porthole", p)
    p = []
    bay(p, "White", "Chrome")
    ring(p, 0, -0.1, 1.65)
    p.append(letters("S.S. AURORA", 0.11, (0, -0.045, 2.2), "BookBlue", 0.004))
    handrail(p)
    wall_prop("ship_ring", p)
    p = []
    bay(p, "White", "Chrome")
    door(p, "LabSteel", "Chrome", "Brass", False)
    porthole(p, 0, 1.65, 0.22)
    valve(p, 0, -0.14, 1.05, "Chrome")
    sign(p, "DECK 4", 2.5, "Brass", w=0.6, size=0.09)
    wall_prop("ship_hatch", p)


def ship_props():
    p = [box((1.3, 0.55, 0.06), (0, 0, 0.32), "Wood", 0.012), box((0.45, 0.55, 0.06), (0.55, 0.0, 0.52), "Wood", 0.012, (0, -0.7, 0)),
         box((0.9, 0.44, 0.07), (-0.15, 0, 0.38), "ClothBlue", 0.03)]
    for x in (-0.55, 0.35):
        for y in (-0.22, 0.22):
            p.append(box((0.06, 0.06, 0.3), (x, y, 0.15), "Wood", 0.008))
    prop("ship_deckchair", p)
    p = []
    table(p, 0.8, 0.8, 0.76, "White", "Chrome")
    p.append(cyl(0.045, 0.22, (0.1, 0.05, 0.87), "Leaf", sides=10))
    for x in (-0.18, 0.2):
        p.append(cyl(0.035, 0.1, (x, -0.15, 0.81), "Glass", sides=8))
    prop("ship_table", p)
    p = [box((0.9, 0.4, 0.06), (0, 0, 0.03), "DarkMetal", 0.008)]
    for x in (-0.22, 0.22):
        p.append(cyl(0.12, 0.34, (x, 0, 0.23), "DarkMetal", sides=14))
        p.append(cyl(0.17, 0.05, (x, 0, 0.42), "DarkMetal", sides=14))
    for i in range(9):
        p.append(cyl(0.13 + (i % 2) * 0.012, 0.03, (-0.22, 0, 0.1 + i * 0.032), "Sandbag", sides=14))
    prop("ship_bollards", p)
    p = []
    crate(p, (1.1, 0.5, 0.5), (0, 0, 0.25), 0, "White", "ClothBlue")
    p.append(letters("LIFE VESTS", 0.09, (0, -0.265, 0.27), "Red", 0.004))
    for i, x in enumerate((-0.28, 0.25)):
        p.append(box((0.42, 0.36, 0.14), (x, 0, 0.57), "Orange", 0.06, (0, 0, i * 0.4)))
    prop("ship_lockbox", p)
    p = []
    sofa(p, "ClothRed", "ClothCream", 1.3)
    prop("ship_sofa", p)
    p = []
    bags(p, ("ClothBlue", "ClothRed", "Wood", "Orange"), 87)
    ring(p, 0.2, -0.62, 0.34)
    prop("ship_stock", p)
    terminal("ship", "White", "Wood", "Brass", 89, "Brass")
    litter("ship", 91, ("Paper", "Glass", "ClothCream", "Water"), 30)
    p = [rod((-0.75, 0, -0.06), (0.75, 0, -0.06), 0.012, "Rubber", 5)]
    for i, mat in enumerate(("ClothRed", "ClothCream", "ClothBlue", "NeonYellow", "ClothRed", "Leaf")):
        x = -0.62 + i * 0.25
        p.append(cyl(0.09, 0.2, (x, 0, -0.18), mat, sides=3, radius2=0.004))
        p[-1].rotation_euler = (math.pi, 0, 0)
    prop("ship_hang", p)


# ---- Empty Stadium (outdoors) -------------------------------------------------------------------------

def stadium_walls():
    p = []
    bay(p, "Concrete")
    for row in range(3):
        z, y = 0.55 + row * 0.55, -0.1
        p.append(box((1.5, 0.2, 0.09), (0, y, z), "Concrete", 0.012))
        for x in (-0.48, 0.0, 0.48):
            mat = ("ClothRed", "ClothBlue", "NeonYellow")[row]
            p.append(box((0.38, 0.17, 0.05), (x, y - 0.03, z + 0.09), mat, 0.02))
            p.append(box((0.38, 0.05, 0.28), (x, y + 0.06, z + 0.25), mat, 0.03))
    wall_prop("stadium_seats", p)
    p = []
    bay(p, "Concrete", "DarkMetal")
    p.append(box((1.2, 0.06, 0.8), (0, -0.04, 1.9), "CellDark", 0.012))
    p.append(letters("HOME  0", 0.17, (0, -0.075, 2.07), "NeonYellow", 0.004))
    p.append(letters("DEAD 99", 0.17, (0, -0.075, 1.75), "NeonPink", 0.004))
    for i in range(3):
        p.append(box((0.38, 0.03, 0.5), (-0.44 + i * 0.44, -0.04, 0.55), ("ClothRed", "White", "ClothBlue")[i], 0.008))
    wall_prop("stadium_score", p)
    p = []
    bay(p, "Concrete")
    door(p, "DarkMetal", "CellDark", "Chrome", False)
    sign(p, "GATE C", 2.5, "White", "ClothBlue", 0.8, 0.12)
    bars(p, -0.55, 0.55, 0.05, 2.15, -0.14, 0.17)
    wall_prop("stadium_gate", p)


def ball_rack(p, x, y, seed):
    r = random.Random(seed)
    for dx in (-0.4, 0.4):
        for dy in (-0.18, 0.18):
            p.append(box((0.035, 0.035, 0.8), (x + dx, y + dy, 0.4), "DarkMetal", 0.006))
    for z in (0.12, 0.45):
        for dy in (-0.18, 0.18):
            p.append(rod((x - 0.4, y + dy, z), (x + 0.4, y + dy, z), 0.014, "Chrome", 6))
        for i in range(4):
            p.append(ball(0.13, (x - 0.3 + i * 0.2, y, z + 0.14), r.choice(("White", "White", "Orange")), sides=12))


def stadium_props():
    p = []
    ball_rack(p, 0, 0, 93)
    prop("stadium_balls", p)
    p = [box((1.4, 0.34, 0.07), (0, 0, 0.45), "Chrome", 0.012)]
    for x in (-0.55, 0.55):
        p.append(box((0.07, 0.3, 0.45), (x, 0, 0.22), "DarkMetal", 0.01))
    p.append(box((0.32, 0.22, 0.03), (-0.3, 0, 0.5), "White", 0.01))
    p.append(cyl(0.045, 0.2, (0.25, 0, 0.58), "LedBlue", sides=10))
    prop("stadium_bench", p)
    p = []
    for x in (-0.65, 0.65):
        p.append(cyl(0.032, 1.1, (x, -0.1, 0.55), "White", sides=8))
        p.append(rod((x, -0.1, 1.1), (x, 0.25, 0), 0.018, "White", 6))
    p.append(cyl(0.032, 1.3, (0, -0.1, 1.1), "White", "X", sides=8))
    for i in range(11):
        x = -0.6 + i * 0.12
        p.append(rod((x, -0.1, 1.08), (x, 0.24, 0.02), 0.004, "Paper", 4))
    for i in range(1, 6):
        f = i / 6
        p.append(rod((-0.65, -0.1 + 0.35 * f, 1.1 * (1 - f)), (0.65, -0.1 + 0.35 * f, 1.1 * (1 - f)), 0.004, "Paper", 4))
    prop("stadium_goal", p)
    p = []
    for x, y in ((-0.34, 0), (0.0, 0.1), (0.34, -0.05)):
        p.append(box((0.26, 0.26, 0.025), (x, y, 0.015), "Orange", 0.006))
        p.append(cyl(0.1, 0.4, (x, y, 0.22), "Orange", sides=12, radius2=0.02))
        p.append(cyl(0.062, 0.07, (x, y, 0.23), "White", sides=12, radius2=0.05))
    prop("stadium_cones", p)
    p = [box((0.9, 0.5, 0.62), (0, 0, 0.42), "ClothRed", 0.05), box((0.94, 0.54, 0.08), (0, 0, 0.77), "White", 0.025),
         letters("DRINKS", 0.12, (0, -0.258, 0.45), "White", 0.004)]
    for x in (-0.36, 0.36):
        p.append(cyl(0.09, 0.06, (x, 0, 0.09), "Rubber", "Y", sides=12))
    prop("stadium_cooler", p)
    p = []
    for x, y in ((0, -0.45), (0, 0.0), (0, 0.45)):
        ball_rack(p, x - 0.12, y, 95 + int(y * 10))
    bags(p, ("ClothBlue", "ClothRed"), 97, 3)
    prop("stadium_stock", p)
    terminal("stadium", "ClothBlue", "Chrome", "DarkMetal", 99)
    litter("stadium", 101, ("Paper", "Paper", "Red", "Leaf"), 55, 0.1)
    field.post_lamp("stadium", "Chrome", "DarkMetal")
    field.wall_lamp("stadium", "DarkMetal")


# ---- Toxic Factory ------------------------------------------------------------------------------------

def factory_walls():
    p = []
    bay(p, "Corrugated", "Rust")
    pipes(p, ((0.55, 0.1, "Rust"), (1.9, 0.14, "Hazard"), (2.4, 0.07, "Chrome")), -0.18)
    valve(p, 0.15, -0.36, 1.9)
    p.append(ball(0.04, (-0.2, -0.3, 1.72), "Toxic", (1, 1, 2.4), sides=8))
    wall_prop("factory_pipes", p)
    p = []
    bay(p, "Corrugated", "Rust")
    p.append(box((1.0, 0.14, 1.5), (0, -0.07, 1.15), "BunkerPaint", 0.025))
    for i, x in enumerate((-0.3, 0.0, 0.3)):
        p.append(cyl(0.11, 0.03, (x, -0.155, 1.65), "White", "Y", sides=18))
        p.append(box((0.012, 0.006, 0.09), (x, -0.175, 1.68), "Red", 0, (0, i - 1, 0)))
        p.append(box((0.05, 0.06, 0.18), (x, -0.16, 1.1), "Red" if i == 1 else "CellDark", 0.016, (0.4, 0, 0)))
    for i in range(7):
        p.append(box((0.07, 0.012, 0.05), (-0.36 + i * 0.12, -0.147, 0.7), ("LedRed", "LedGreen")[i % 3 == 0], 0))
    sign(p, "DANGER", 2.35, "CellDark", "Hazard", 0.8, 0.13)
    wall_prop("factory_controls", p)
    p = []
    bay(p, "Corrugated", "Rust")
    p.append(cyl(0.48, 0.06, (0, -0.05, 1.35), "DarkMetal", "Y", sides=26))
    p.append(cyl(0.38, 0.02, (0, -0.085, 1.35), "Toxic", "Y", sides=26))
    for k in range(10):
        a = k / 10 * math.tau
        p.append(ball(0.032, (math.cos(a) * 0.43, -0.09, 1.35 + math.sin(a) * 0.43), "Chrome", sides=8))
    for z in (1.2, 1.5):
        p.append(box((0.82, 0.04, 0.045), (0, -0.11, z), "DarkMetal", 0))
    sign(p, "TOXIC", 2.2, "Toxic", w=0.8, size=0.13)
    wall_prop("factory_tank", p)


def toxic_drum(p, x, y, z=0.0):
    barrel(p, x, y, "Hazard", z=z)
    p.append(cyl(0.2, 0.012, (x, y, z + 0.87), "Toxic", sides=14))
    p.append(cyl(0.07, 0.006, (x, y - 0.254, z + 0.48), "CellDark", "Y", sides=3))


def factory_props():
    p = []
    toxic_drum(p, -0.27, 0.02)
    toxic_drum(p, 0.3, -0.02)
    p.append(cyl(0.28, 0.006, (0.0, -0.16, 0.004), "Toxic", sides=14))
    prop("factory_drums", p)
    p = [box((1.4, 0.5, 0.07), (0, 0, 0.72), "Rubber", 0.025)]
    for i in range(8):
        p.append(cyl(0.05, 0.52, (-0.61 + i * 0.175, 0, 0.66), "Chrome", "Y", sides=10))
    for x in (-0.6, 0.6):
        for y in (-0.22, 0.22):
            p.append(box((0.06, 0.06, 0.66), (x, y, 0.33), "Hazard", 0.008))
    for x in (-0.35, 0.1, 0.45):
        p.append(cyl(0.07, 0.18, (x, 0, 0.85), "Chrome", sides=10))
        p.append(box((0.08, 0.006, 0.07), (x, -0.07, 0.85), "Toxic", 0))
    prop("factory_conveyor", p)
    p = [cyl(0.34, 0.9, (0, 0, 0.75), "Chrome", sides=18), ball(0.34, (0, 0, 1.2), "Chrome", (1, 1, 0.4), sides=18),
         cyl(0.355, 0.07, (0, 0, 0.55), "Rust", sides=18), box((0.12, 0.03, 0.5), (0, -0.34, 0.8), "Toxic", 0.008),
         rod((0, 0, 1.3), (0.3, 0, 1.55), 0.045, "DarkMetal", 8)]
    for a in (0.6, 2.7, 4.8):
        p.append(rod((math.cos(a) * 0.36, math.sin(a) * 0.36, 0), (math.cos(a) * 0.26, math.sin(a) * 0.26, 0.4), 0.035, "DarkMetal", 8))
    prop("factory_vat", p)
    p = []
    for x, y, z in ((-0.3, 0, 0), (0.3, 0.02, 0), (0, 0, 0.42)):
        for dz in (0.03, 0.12):
            p.append(box((0.55, 0.5, 0.03), (x, y, z + dz), "Wood", 0.004))
        p.append(box((0.46, 0.42, 0.27), (x, y, z + 0.27), "Cardboard", 0.016))
        p.append(box((0.47, 0.43, 0.05), (x, y, z + 0.27), "Hazard", 0))
    prop("factory_pallets", p)
    p = []
    for x, y in ((-0.34, -0.33), (0.34, -0.33), (-0.34, 0.33), (0.34, 0.33)):
        toxic_drum(p, x, y)
    toxic_drum(p, 0, 0, 0.88)
    prop("factory_stock", p)
    terminal("factory", "BunkerPaint", "Chrome", "Hazard", 103)
    litter("factory", 105, ("Rust", "Chrome", "CellDark", "Concrete"), 32, 0.09,
           lambda p, r: [p.append(cyl(r.uniform(0.07, 0.2), 0.004, (r.uniform(-0.45, 0.45), r.uniform(-0.45, 0.45),
                                                                    0.002 + i * 0.001), "Toxic", sides=13)) for i in range(2)])
    p = [cyl(0.16, 1.5, (0, 0, -0.34), "Rust", "X", sides=12), cyl(0.07, 1.5, (0, 0.28, -0.22), "Hazard", "X", sides=10)]
    for x in (-0.55, 0.55):
        p.append(cyl(0.19, 0.08, (x, 0, -0.34), "DarkMetal", "X", sides=12))
        p.append(rod((x, 0, 0), (x, 0, -0.18), 0.016, "DarkMetal", 6))
    p.append(ball(0.03, (0.1, 0, -0.54), "Toxic", (1, 1, 2.4), sides=8))
    prop("factory_hang", p)


# ---- The Sewers ---------------------------------------------------------------------------------------

def slime(p, seed, y=-0.04):
    r = random.Random(seed)
    for _ in range(9):
        x, z = r.uniform(-0.65, 0.65), r.uniform(0.1, 0.9)
        p.append(ball(r.uniform(0.035, 0.09), (x, y, z), "Leaf", (1.2, 0.25, r.uniform(0.7, 2.6)), sides=7))


def sewer_walls():
    p = []
    p.append(cyl(0.62, 0.16, (0, -0.08, 0.9), "Concrete", "Y", sides=24))
    p.append(cyl(0.5, 0.02, (0, -0.165, 0.9), "CellDark", "Y", sides=24))
    bars(p, -0.4, 0.4, 0.55, 1.25, -0.2, 0.16)
    p.append(ball(0.3, (0, -0.15, 0.4), "Water", (0.55, 0.35, 1.6), sides=10))
    slime(p, 107)
    wall_prop("sewer_outflow", p)
    p = []
    for x in (-0.22, 0.22):
        p.append(cyl(0.024, 2.9, (x, -0.1, 1.45), "Rust", sides=8))
    for i in range(10):
        p.append(cyl(0.017, 0.44, (0, -0.1, 0.25 + i * 0.27), "Rust", "X", sides=6))
    for z in (0.6, 2.2):
        for x in (-0.22, 0.22):
            p.append(rod((x, 0, z), (x, -0.1, z), 0.016, "DarkMetal", 6))
    slime(p, 109, -0.015)
    wall_prop("sewer_ladder", p)
    p = []
    pipes(p, ((1.1, 0.16, "Rust"), (2.2, 0.09, "BunkerSteel")), -0.17)
    for x in (-0.35, 0.4):
        p.append(cyl(0.07, 2.9, (x, -0.06, 1.45), "Rust", sides=10))
    valve(p, 0.05, -0.38, 1.1)
    p.append(ball(0.03, (-0.15, -0.28, 0.9), "Water", (1, 1, 2.6), sides=8))
    slime(p, 111, -0.015)
    wall_prop("sewer_pipes", p)


def sewer_props():
    p = []
    barrel(p, -0.24, 0, "Rust")
    barrel(p, 0.28, 0.02, "BunkerPaint", radius=0.22, tall=0.7)
    prop("sewer_barrels", p)
    p = [box((0.8, 0.5, 0.7), (0, 0, 0.45), "BunkerPaint", 0.05), cyl(0.22, 0.5, (0, 0, 0.95), "Rust", "X", sides=14),
         box((1.0, 0.62, 0.1), (0, 0, 0.05), "Concrete", 0.016), cyl(0.07, 0.6, (0.48, 0, 0.6), "Rust", sides=10)]
    valve(p, -0.1, -0.3, 0.55)
    prop("sewer_pump", p)
    p = []
    r = random.Random(113)
    for _ in range(30):
        x, y = r.uniform(-0.45, 0.45), r.uniform(-0.28, 0.28)
        s = r.uniform(0.09, 0.24)
        p.append(box((s, s * 0.7, s * 0.5), (x, y, r.uniform(0.02, 0.4) * (1 - abs(x))),
                     r.choice(("Cardboard", "Rust", "Wood", "Soil", "Soil")), 0.012,
                     (r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), r.uniform(0, 3))))
    p.append(cyl(0.19, 0.1, (0.2, -0.2, 0.2), "Rubber", "Y", sides=16))
    prop("sewer_junk", p)
    p = [box((1.2, 0.5, 0.08), (0, 0, 0.5), "Wood", 0.012), box((1.0, 0.46, 0.1), (0, 0, 0.59), "Canvas", 0.04),
         box((0.3, 0.34, 0.09), (-0.34, 0, 0.67), "Sheet", 0.035)]
    for x in (-0.45, 0.45):
        crate(p, (0.22, 0.4, 0.44), (x, 0, 0.22), 0, "Wood", "Rust")
    prop("sewer_bed", p)
    p = [box((1.35, 1.35, 0.5), (0, 0, 0.25), "Concrete", 0.035)]
    for x in (-0.33, 0.33):
        p.append(cyl(0.29, 1.3, (x, 0, 0.8), "Rust", "Y", sides=16))
        p.append(cyl(0.22, 1.32, (x, 0, 0.8), "CellDark", "Y", sides=16))
    p.append(cyl(0.29, 1.3, (0, 0, 1.29), "Rust", "Y", sides=16))
    p.append(cyl(0.22, 1.32, (0, 0, 1.29), "CellDark", "Y", sides=16))
    prop("sewer_stock", p)
    terminal("sewer", "BunkerPaint", "Rust", "DarkMetal", 115)

    def puddles(p, r):
        for i in range(3):
            p.append(cyl(r.uniform(0.1, 0.28), 0.004, (r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4), 0.002 + i * 0.001), "Water", sides=14))
        for _ in range(2):
            x, y = r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4)
            p.append(ball(0.06, (x, y, 0.045), "CellDark", (1.6, 0.8, 0.8), sides=8))
            p.append(rod((x - 0.09, y, 0.03), (x - 0.26, y + 0.07, 0.006), 0.007, "ClothCream", 4))

    litter("sewer", 117, ("Soil", "Leaf", "Paper", "Rust"), 28, 0.09, puddles)
    p = [cyl(0.2, 1.5, (0, 0, -0.26), "Rust", "X", sides=14)]
    for x in (-0.5, 0.5):
        p.append(cyl(0.23, 0.09, (x, 0, -0.26), "DarkMetal", "X", sides=14))
    r = random.Random(119)
    for _ in range(10):
        p.append(box((0.03, 0.012, r.uniform(0.1, 0.28)), (r.uniform(-0.65, 0.65), r.uniform(-0.1, 0.1), -0.5), "Leaf", 0.004))
    prop("sewer_hang", p)


# ---- Abandoned Airport --------------------------------------------------------------------------------

def airport_walls():
    p = []
    bay(p, "White", "Chrome")
    p.append(box((1.24, 0.06, 0.95), (0, -0.05, 1.95), "CellDark", 0.012))
    p.append(letters("DEPARTURES", 0.11, (0, -0.085, 2.3), "NeonYellow", 0.004))
    for i, row in enumerate(("LONDON  CANCELLED", "TOKYO   CANCELLED", "PARIS   CANCELLED", "ROME    DELAYED")):
        p.append(letters(row, 0.07, (0, -0.085, 2.13 - i * 0.16), "LedRed" if i < 3 else "NeonYellow", 0.003))
    wall_prop("airport_board", p)
    p = []
    bay(p, "White", "Chrome")
    window(p, "Chrome", "NightGlass", 1.55, 1.2, 1.9)
    p.append(box((0.75, 0.008, 0.08), (0.02, -0.052, 1.7), "Concrete", 0.03, (0, -0.12, 0)))
    p.append(box((0.1, 0.008, 0.46), (0.0, -0.052, 1.66), "Concrete", 0.03, (0, 0.5, 0)))
    p.append(box((0.04, 0.008, 0.18), (-0.33, -0.052, 1.8), "Concrete", 0.012, (0, 0.4, 0)))
    wall_prop("airport_window", p)
    p = []
    bay(p, "White", "Chrome")
    door(p, "LabSteel", "Chrome", "CellDark", False)
    sign(p, "GATE 7", 2.52, "White", "ClothBlue", 0.8, 0.12)
    p.append(box((0.5, 0.02, 0.3), (0, -0.09, 1.55), "Hazard", 0.006))
    p.append(letters("CLOSED", 0.1, (0, -0.103, 1.55), "CellDark", 0.003))
    wall_prop("airport_gate", p)


def airport_props():
    p = [box((1.4, 0.07, 0.07), (0, 0.05, 0.34), "Chrome", 0.012)]
    for x in (-0.47, 0.0, 0.47):
        p.append(box((0.42, 0.42, 0.07), (x, 0, 0.45), "ClothBlue", 0.025))
        p.append(box((0.42, 0.07, 0.42), (x, 0.21, 0.74), "ClothBlue", 0.03, (-0.15, 0, 0)))
    for x in (-0.6, 0.6):
        p.append(box((0.07, 0.45, 0.34), (x, 0.05, 0.17), "Chrome", 0.012))
    prop("airport_seats", p)
    p = [box((0.9, 0.55, 0.05), (0, 0, 0.22), "Chrome", 0.012)]
    for x in (-0.36, 0.36):
        for y in (-0.22, 0.22):
            p.append(cyl(0.065, 0.045, (x, y, 0.065), "Rubber", "Y", sides=10))
    for y in (-0.24, 0.24):
        p.append(rod((0.42, y, 0.22), (0.55, y, 1.0), 0.018, "Chrome", 8))
    p.append(cyl(0.022, 0.5, (0.55, 0, 1.0), "Red", "Y", sides=8))
    suitcase(p, -0.1, 0.08, 0.25, 0.55, 0.36, "ClothRed")
    suitcase(p, -0.05, -0.1, 0.62, 0.4, 0.28, "CellDark")
    prop("airport_trolley", p)
    p = [box((0.28, 0.75, 2.05), (-0.42, 0, 1.02), "LabSteel", 0.03), box((0.28, 0.75, 2.05), (0.42, 0, 1.02), "LabSteel", 0.03),
         box((1.12, 0.75, 0.24), (0, 0, 2.15), "LabSteel", 0.03), box((0.4, 0.012, 0.07), (0, -0.382, 2.15), "LedRed", 0)]
    prop("airport_scanner", p)
    p = [box((1.2, 0.5, 1.0), (0, 0, 0.5), "ClothBlue", 0.025), box((1.3, 0.6, 0.06), (0, 0, 1.03), "White", 0.016),
         box((0.3, 0.05, 0.22), (-0.25, 0.05, 1.22), "CellDark", 0.008), box((0.26, 0.2, 0.012), (0.25, -0.05, 1.07), "Paper", 0),
         letters("CHECK-IN", 0.12, (0, -0.258, 0.65), "White", 0.004)]
    prop("airport_counter", p)
    p = []
    for x in (-0.55, 0.55):
        p.append(cyl(0.17, 0.035, (x, 0, 0.018), "DarkMetal", sides=14))
        p.append(cyl(0.028, 0.95, (x, 0, 0.5), "Chrome", sides=8))
        p.append(ball(0.045, (x, 0, 0.99), "Chrome", sides=8))
    p.append(box((1.1, 0.012, 0.06), (0, 0, 0.9), "ClothRed", 0))
    prop("airport_barrier", p)
    p = []
    bags(p, ("ClothRed", "ClothBlue", "CellDark", "Canvas", "Orange"), 121, 12)
    prop("airport_stock", p)
    terminal("airport", "White", "Chrome", "ClothBlue", 123, "Chrome")
    litter("airport", 125, ("Paper", "Paper", "ClothBlue", "CellDark"), 36, 0.16)
    hanging_sign("airport", "GATES 1-12", "CellDark", "NeonYellow", 1.2)


# ---- University Campus --------------------------------------------------------------------------------

def campus_walls():
    p = []
    bay(p, "CityBrick")
    p.append(box((1.14, 0.06, 0.9), (0, -0.045, 1.6), "Wood", 0.012))
    p.append(box((1.02, 0.012, 0.78), (0, -0.08, 1.6), "Cork", 0))
    r = random.Random(127)
    for i in range(11):
        sheet(p, r.uniform(-0.38, 0.38), -0.09 - i * 0.001, r.uniform(1.36, 1.84), r.uniform(0.15, 0.24), r.uniform(0.18, 0.28),
              r.choice(("Paper", "Paper", "ClothCream", "NeonYellow")), r.uniform(-0.2, 0.2))
    p.append(letters("MISSING", 0.13, (0, -0.105, 1.9), "Red", 0.003))
    wall_prop("campus_notice", p)
    p = []
    bay(p, "CityBrick")
    window(p, "CityTrim", "NightGlass", 1.7, 0.9, 1.4, 1, 128)
    p.append(box((1.2, 0.16, 0.18), (0, -0.08, 2.52), "CityTrim", 0.025))
    wall_prop("campus_window", p)
    p = []
    bay(p, "CityBrick")
    door(p, "Wood", "CityTrim")
    sign(p, "LIBRARY", 2.52, "CellDark", "CityTrim", 0.9, 0.12)
    wall_prop("campus_door", p)
    p = []
    bay(p, "CityBrick")
    p.append(box((1.2, 0.05, 0.9), (0, -0.035, 1.55), "Chalkboard", 0.008))
    p.append(box((1.26, 0.08, 0.05), (0, -0.05, 1.07), "Wood", 0.008))
    for i, row in enumerate(("E = DEAD", "R0 > 1", "NO CURE?")):
        p.append(letters(row, 0.13, ((i % 2) * 0.12 - 0.06, -0.064, 1.82 - i * 0.24), "Chalk", 0.002))
    wall_prop("campus_board", p)


def campus_props():
    p = []
    shelves(p, 1.2, 0.34, 4, "Wood", books, 129, tall=1.8)
    prop("campus_books", p)
    p = []
    table(p, 1.3, 0.6, 0.76, "Wood", "DarkMetal")
    r = random.Random(131)
    z = 0.78
    for _ in range(4):
        p.append(box((0.24, 0.18, 0.04), (-0.3, 0.05, z), r.choice(BOOKS[:3]), 0.006, (0, 0, r.uniform(-0.3, 0.3))))
        z += 0.042
    p.append(box((0.34, 0.24, 0.02), (0.2, -0.05, 0.77), "CellDark", 0.004))
    p.append(box((0.34, 0.02, 0.22), (0.2, 0.09, 0.88), "CellDark", 0.004, (-0.2, 0, 0)))
    prop("campus_desk", p)
    p = [box((0.6, 0.4, 0.06), (0, 0, 1.02), "Wood", 0.012, (0.3, 0, 0)), box((0.4, 0.3, 0.95), (0, 0.02, 0.48), "Wood", 0.025),
         box((0.56, 0.44, 0.07), (0, 0, 0.035), "Wood", 0.012), box((0.26, 0.02, 0.26), (0, -0.14, 0.6), "Brass", 0.008)]
    prop("campus_lectern", p)
    p = []
    for x in (-0.46, 0.0, 0.46):
        chair(p, x, 0, "Wood", "DarkMetal")
        p.append(box((0.3, 0.28, 0.03), (x + 0.1, -0.16, 0.68), "Wood", 0.012))
    prop("campus_chairs", p)
    p = [cyl(0.2, 0.05, (0, 0, 0.025), "DarkMetal", sides=14), cyl(0.022, 0.7, (0, 0, 0.4), "Chrome", sides=8)]
    skull = ball(0.12, (0, 0, 1.62), "ClothCream", (1, 1, 1.15), sides=12)
    p.append(skull)
    p.append(rod((0, 0, 0.8), (0, 0, 1.5), 0.025, "ClothCream", 7))
    for i in range(5):
        z, w = 1.38 - i * 0.08, 0.17 - i * 0.012
        for side in (-1, 1):
            p.append(rod((0, 0.02, z), (side * w, -0.03, z - 0.03), 0.012, "ClothCream", 5))
            p.append(rod((side * w, -0.03, z - 0.03), (0, -0.1, z - 0.07), 0.01, "ClothCream", 5))
    for side in (-1, 1):
        p.append(rod((side * 0.2, 0, 1.4), (side * 0.27, 0, 0.8), 0.018, "ClothCream", 6))
        p.append(rod((side * 0.09, 0, 0.82), (side * 0.11, 0, 0.15), 0.025, "ClothCream", 6))
        p.append(ball(0.028, (side * 0.045, -0.11, 1.65), "CellDark", sides=7))
    p.append(box((0.24, 0.12, 0.1), (0, 0, 0.84), "ClothCream", 0.035))
    prop("campus_skeleton", p)
    p = []
    shelves(p, 1.35, 0.4, 3, "Wood", books, 133, y=-0.45, tall=1.3)
    shelves(p, 1.35, 0.4, 3, "Wood", books, 134, y=0.45, tall=1.3)
    r = random.Random(137)
    for _ in range(26):
        p.append(box((0.26, 0.19, 0.045), (r.uniform(-0.5, 0.5), r.uniform(-0.18, 0.18), r.uniform(0.02, 0.5)),
                     r.choice(BOOKS), 0.006, (r.uniform(-0.3, 0.3), r.uniform(-0.3, 0.3), r.uniform(0, 3))))
    prop("campus_stock", p)
    terminal("campus", "Wood", "Wood", "CityTrim", 139)
    litter("campus", 141, ("Paper", "Paper", "BookBlue", "DryLeaf"), 40, 0.18)
    hanging_sign("campus", "EXAM HALL", "CityTrim", "ClothBlue", 1.2)


# ---- Textures -----------------------------------------------------------------------------------------

def surface(w, tall, style, base, accent, seed):
    """Color and height of a tileable surface, in rows from the bottom up."""
    n1, n2, n3 = t.fbm(w, tall, 4, seed), t.fbm(w, tall, 16, seed + 1), t.fbm(w, tall, 96, seed + 2)
    X = np.arange(w)[None, :] * np.ones((tall, 1))
    Y = np.arange(tall)[:, None] * np.ones((1, w))
    rgb = t.flat(w, tall, base) * (0.86 + 0.28 * n2)[..., None]
    height = 0.5 + n3 * 0.08
    cuts = np.zeros((tall, w), dtype=bool)
    unit = w // 8
    if style == "brick":
        row = (Y // unit).astype(int)
        shifted = (X + (row % 2) * unit) % (unit * 2)
        cuts = (Y % unit < 3) | (shifted < 3)
        ids = t.rng_for(seed).random((64, 16))
        rgb *= (0.8 + 0.4 * ids[row % 64, (((X + (row % 2) * unit) // (unit * 2)) % 16).astype(int)])[..., None]
    elif style in ("planks", "logs"):
        across = Y if style == "logs" else X
        size = w // 4
        part = (across // size).astype(int)
        cuts = across % size < 3
        ids = t.rng_for(seed).random(64)
        grain = t.noise(w, tall, 48, seed + 3) if style == "logs" else t.noise(w, 8, 48, seed + 3)[0:1, :] * np.ones((tall, 1))
        rgb *= (0.7 + 0.35 * ids[part % 64] + 0.35 * grain)[..., None]
    elif style == "tiles":
        cuts = t.grout_lines(w, tall, 4, 4 * tall // w, 3)
    elif style == "slabs":
        cuts = t.grout_lines(w, tall, 2, 2 * tall // w, 3)
    elif style == "checker":
        cell = w // 4
        odd = ((X // cell + Y // cell) % 2) == 1
        rgb = np.where(odd[..., None], t.flat(w, tall, accent) * (0.86 + 0.28 * n2)[..., None], rgb)
        cuts = t.grout_lines(w, tall, 4, 4 * tall // w, 2)
    elif style == "stripes":
        band = (X % (w // 6)) < w // 18
        rgb = np.where(band[..., None], t.flat(w, tall, accent) * (0.9 + 0.2 * n2)[..., None], rgb)
        height = 0.5 + n3 * 0.02
    elif style == "carpet":
        cell = w / 4
        diamond = np.abs((X % cell) - cell / 2) + np.abs((Y % cell) - cell / 2)
        line = np.abs(diamond - cell * 0.36) < 5
        rgb = np.where((line | (diamond < 9))[..., None], t.flat(w, tall, accent), rgb) * (0.75 + 0.5 * n3)[..., None]
    elif style == "plates":
        cuts = t.grout_lines(w, tall, 2, 2 * tall // w, 3)
        bumps = (((X % 48) - 24) ** 2 * 0.25 + ((Y % 48) - 24) ** 2 * 2.5 < 70) & (((X // 48 + Y // 48) % 2) == 0)
        height = height + bumps * 0.35
        rgb *= (1 + 0.25 * bumps)[..., None]
    elif style == "rock":
        crag = t.fbm(w, tall, 7, seed + 4)
        height = crag * 1.6
        rgb *= (0.45 + 1.1 * crag)[..., None]
        cuts = np.abs(t.fbm(w, tall, 6, seed + 5) - 0.5) < 0.008
    elif style == "ground":
        rgb = t.mix(rgb, accent, t.smooth(0.45, 0.7, n1))
        rgb *= (0.6 + 0.8 * n3)[..., None]
        height = 0.3 + n2 * 0.4 + n3 * 0.2
    rgb = np.where(cuts[..., None], rgb * 0.35, rgb)
    height = np.where(cuts, 0.0, height)
    return rgb, height, n1, n2, n3


def paint(folder, name, w, tall, spec, seed, wall=False):
    style, base, accent = spec[0], spec[1], spec[2]
    rgb, height, n1, n2, n3 = surface(w, tall, style, base, accent, seed)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    if wall:
        # A lower band, drips from above and dirt where the wall meets the floor.
        if len(spec) > 3:
            low = v < 0.32
            rgb = np.where(low[..., None], t.flat(w, tall, spec[3]) * (0.8 + 0.35 * n2)[..., None], rgb)
            rgb = np.where((np.abs(v - 0.32) < 0.008)[..., None], rgb * 0.5, rgb)
        streak = t.noise(w, 8, 30, seed + 7)[0:1, :] * t.noise(w, tall, 10, seed + 8)
        rgb = t.mix(rgb, (0.12, 0.09, 0.05), t.smooth(0.36, 0.68, streak) * t.smooth(0.35, 1.0, v) * 0.65)
        rgb = t.mix(rgb, (0.07, 0.07, 0.05), t.smooth(0.24, 0.0, v) * t.smooth(0.3, 0.7, n1) * 0.85)
    else:
        rgb = t.mix(rgb, (0.1, 0.08, 0.05), t.smooth(0.55, 0.8, n1) * 0.6)
    t.save(folder, name + "_color", rgb)
    t.save(folder, name + "_normal", t.normal_from_height(height, 2.0))


def textures(theme, seed, wall, floor, ceiling):
    def make(folder):
        paint(folder, theme + "_wall", 512, 1024, wall, seed, True)
        paint(folder, theme + "_floor", 512, 512, floor, seed + 20)
        if ceiling:
            paint(folder, theme + "_ceiling", 256, 256, ceiling, seed + 40)
    return make


NONE = (0, 0, 0)
THEMES = {
    "arcade": (textures("arcade", 1000, ("slabs", (0.1, 0.07, 0.17), NONE, (0.05, 0.04, 0.09)),
                        ("carpet", (0.07, 0.05, 0.14), (0.55, 0.1, 0.45)), ("slabs", (0.07, 0.06, 0.1), NONE)),
               (arcade_walls, arcade_props)),
    "cabins": (textures("cabins", 1100, ("logs", (0.3, 0.18, 0.09), NONE), ("ground", (0.18, 0.13, 0.08), (0.11, 0.17, 0.07)), None),
               (cabins_walls, cabins_props)),
    "mansion": (textures("mansion", 1200, ("stripes", (0.22, 0.06, 0.08), (0.3, 0.1, 0.09)),
                         ("planks", (0.23, 0.12, 0.06), NONE), ("slabs", (0.38, 0.33, 0.26), NONE)),
                (mansion_walls, mansion_props)),
    "hotel": (textures("hotel", 1300, ("stripes", (0.55, 0.46, 0.3), (0.45, 0.36, 0.22)),
                       ("carpet", (0.32, 0.05, 0.07), (0.65, 0.47, 0.15)), ("slabs", (0.65, 0.6, 0.5), NONE)),
              (hotel_walls, hotel_props)),
    "farm": (textures("farm", 1400, ("planks", (0.4, 0.1, 0.07), NONE), ("ground", (0.27, 0.18, 0.09), (0.45, 0.36, 0.14)), None),
             (farm_walls, farm_props)),
    "mine": (textures("mine", 1500, ("rock", (0.22, 0.18, 0.15), NONE), ("ground", (0.14, 0.11, 0.08), (0.04, 0.04, 0.04)),
                      ("rock", (0.15, 0.12, 0.1), NONE)),
             (mine_walls, mine_props)),
    "swamp": (textures("swamp", 1600, ("planks", (0.2, 0.19, 0.11), NONE), ("ground", (0.12, 0.13, 0.07), (0.06, 0.11, 0.08)), None),
              (swamp_walls, swamp_props)),
    "office": (textures("office", 1700, ("slabs", (0.62, 0.63, 0.62), NONE, (0.3, 0.34, 0.4)),
                        ("carpet", (0.2, 0.24, 0.3), (0.24, 0.29, 0.36)), ("tiles", (0.65, 0.65, 0.62), NONE)),
               (office_walls, office_props)),
    "subway": (textures("subway", 1800, ("tiles", (0.62, 0.62, 0.55), NONE, (0.1, 0.22, 0.3)),
                        ("slabs", (0.27, 0.26, 0.24), NONE), ("slabs", (0.2, 0.2, 0.19), NONE)),
               (subway_walls, subway_props)),
    "ship": (textures("ship", 1900, ("slabs", (0.7, 0.72, 0.72), NONE, (0.3, 0.17, 0.08)),
                      ("planks", (0.45, 0.28, 0.13), NONE), ("plates", (0.6, 0.62, 0.64), NONE)),
             (ship_walls, ship_props)),
    "stadium": (textures("stadium", 2000, ("slabs", (0.42, 0.42, 0.4), NONE, (0.1, 0.2, 0.42)),
                         ("ground", (0.09, 0.22, 0.06), (0.2, 0.26, 0.08)), None),
                (stadium_walls, stadium_props)),
    "factory": (textures("factory", 2100, ("plates", (0.3, 0.32, 0.27), NONE, (0.38, 0.3, 0.06)),
                         ("plates", (0.26, 0.26, 0.24), NONE), ("plates", (0.2, 0.21, 0.19), NONE)),
                (factory_walls, factory_props)),
    "sewer": (textures("sewer", 2200, ("brick", (0.24, 0.21, 0.15), NONE, (0.1, 0.15, 0.09)),
                       ("slabs", (0.17, 0.18, 0.13), NONE), ("brick", (0.16, 0.15, 0.11), NONE)),
              (sewer_walls, sewer_props)),
    "airport": (textures("airport", 2300, ("slabs", (0.66, 0.68, 0.7), NONE, (0.36, 0.4, 0.45)),
                         ("checker", (0.52, 0.52, 0.5), (0.38, 0.39, 0.4)), ("tiles", (0.55, 0.57, 0.6), NONE)),
                (airport_walls, airport_props)),
    "campus": (textures("campus", 2400, ("brick", (0.42, 0.18, 0.11), NONE),
                        ("checker", (0.56, 0.5, 0.38), (0.14, 0.24, 0.2)), ("tiles", (0.6, 0.58, 0.52), NONE)),
               (campus_walls, campus_props)),
}


def main():
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(THEMES)
    for theme in wanted:
        paint_all, models = THEMES[theme]
        h.fresh()
        paint_all(os.path.join(h.SOURCES, "textures"))
        for make in models:
            make()
        for col in bpy.data.collections:
            for o in col.objects:
                o.data.calc_loop_triangles()
                bpy.context.view_layer.update()
                ys = [(o.matrix_world @ v.co).y for v in o.data.vertices]
                print(f"[themes] {o.name}: {len(o.data.loop_triangles)} tris, front {-min(ys):.2f} back {max(ys):.2f}")
        h.save(theme + "_props.blend")
    print("[themes] done")


if __name__ == "__main__":
    main()
