# Builds the Dead Mall theme in Blender: Art/Blender/mall_props.blend and its textures. VR only.
# Run:  blender --background --python Tools/blender_make_mall.py
# Then: blender --background --python Tools/blender_export.py -- mall_props.blend
# Same conventions as blender_make_hospital.py: meters, Z up, models face -Y; things on a wall have their origin on
# the floor at the wall surface and stand out toward -Y. LevelBuilder places them.
import math
import os
import random
import sys

import bpy
import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import blender_make_hospital as h  # noqa: E402
import make_textures as t  # noqa: E402

h.COLORS.update({
    "MallTrim": (0.16, 0.13, 0.11), "MallStone": (0.46, 0.40, 0.32), "ShopGlass": (0.04, 0.07, 0.09),
    "ShopDark": (0.012, 0.012, 0.014), "Shutter": (0.34, 0.36, 0.37), "Chrome": (0.62, 0.64, 0.66),
    "Mannequin": (0.66, 0.57, 0.47), "Cardboard": (0.38, 0.25, 0.12), "Tape": (0.55, 0.42, 0.22),
    "ClothRed": (0.42, 0.05, 0.07), "ClothBlue": (0.05, 0.12, 0.3), "ClothCream": (0.6, 0.55, 0.42),
    "Soil": (0.07, 0.045, 0.025), "DryLeaf": (0.28, 0.19, 0.05), "SignBoard": (0.025, 0.02, 0.03),
    "NeonPink": (1.0, 0.12, 0.5), "NeonBlue": (0.1, 0.6, 1.0), "NeonYellow": (1.0, 0.75, 0.08),
    "NeonRed": (1.0, 0.08, 0.05), "NeonOff": (0.12, 0.11, 0.12), "Crack": (0.55, 0.66, 0.7),
    "VendBody": (0.36, 0.03, 0.04), "VendGlow": (0.55, 0.8, 0.95),
})

box, cyl, ball, prop = h.box, h.cyl, h.ball, h.prop


def rod(a, b, radius, mat, sides=6):
    """A thin round bar from one point to another."""
    from mathutils import Vector
    a, b = Vector(a), Vector(b)
    o = cyl(radius, (b - a).length, (a + b) / 2, mat, sides=sides)
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference((b - a).normalized())
    return o


def letters(text, size, at, mat, depth=0.018, tilt=0.0):
    """Solid 3D letters facing -Y, centered on `at`."""
    curve = bpy.data.curves.new("text", "FONT")
    curve.body = text
    curve.size = size
    curve.align_x = curve.align_y = "CENTER"
    curve.extrude = depth / 2
    curve.resolution_u = 2
    o = h.link(bpy.data.objects.new("text", curve))
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.convert(target="MESH")
    o = bpy.context.view_layer.objects.active
    o.data.materials.clear()
    o.data.materials.append(h.material(mat))
    o.location = at
    o.rotation_euler = (math.pi / 2, tilt, 0)
    return o


# ---- Along the walls ---------------------------------------------------------------------------------

def frame(p):
    """The stone frame around a shop front, one 1.5 m tile wide."""
    for x in (-0.69, 0.69):
        p.append(box((0.12, 0.1, 2.5), (x, -0.05, 1.25), "MallStone", 0.012))
        p.append(box((0.14, 0.13, 0.16), (x, -0.065, 0.08), "MallTrim", 0.01))
    p.append(box((1.5, 0.11, 0.12), (0, -0.055, 2.52), "MallTrim", 0.012))


def shop_window(name="mall_window", seed=21, hit=(0.3, -0.018, 1.5), boarded=False):
    """A dark display window with chrome bars and a ledge of goods, cracked by a hit or boarded up."""
    r = random.Random(seed)
    p = []
    frame(p)
    p.append(box((1.26, 0.012, 2.1), (0, -0.008, 1.42), "ShopDark", 0))
    p.append(box((1.26, 0.1, 0.38), (0, -0.05, 0.19), "MallTrim", 0.012))
    p.append(box((1.28, 0.12, 0.03), (0, -0.06, 0.39), "Chrome", 0))
    for x in (-0.62, 0.0, 0.62):
        p.append(box((0.025, 0.03, 2.06), (x, -0.075, 1.44), "Chrome", 0))
    p.append(box((1.26, 0.03, 0.025), (0, -0.075, 2.0), "Chrome", 0))
    # What is left of the display, behind the bars.
    for x, w, height, mat in ((-0.42, 0.2, 0.16, "ClothCream"), (-0.18, 0.14, 0.28, "ClothBlue"),
                              (0.24, 0.24, 0.11, "ClothRed"), (0.47, 0.12, 0.2, "Cardboard")):
        p.append(box((w, 0.05, height), (x, -0.045, 0.41 + height / 2), mat, 0, (0, r.uniform(-0.15, 0.15), 0)))
    # Glass that still hangs in the corners, and cracks running from a hit.
    for x, z in ((-0.5, 1.9), (0.5, 0.75)):
        p.append(box((0.22, 0.006, 0.34), (x, -0.07, z), "ShopGlass", 0, (0, r.uniform(-0.2, 0.2), 0)))
    if boarded:
        for z, tilt in ((0.85, 0.09), (1.28, -0.06), (1.72, 0.12)):
            p.append(box((1.3, 0.03, 0.2), (r.uniform(-0.03, 0.03), -0.108, z), "Wood", 0.006, (0, tilt, 0)))
            for x in (-0.56, 0.56):
                p.append(cyl(0.012, 0.012, (x, -0.128, z - x * math.tan(tilt)), "DarkMetal", "Y", sides=6))
    for k in range(0 if boarded else 9):
        a = k / 9 * math.tau + r.uniform(-0.2, 0.2)
        length = r.uniform(0.12, 0.34)
        mid = (hit[0] + math.cos(a) * length * 0.5 + r.uniform(-0.03, 0.03), -0.018,
               hit[2] + math.sin(a) * length * 0.5 + r.uniform(-0.03, 0.03))
        end = (hit[0] + math.cos(a) * length, -0.018, hit[2] + math.sin(a) * length)
        p.append(rod(hit, mid, 0.0022, "Crack", 4))
        p.append(rod(mid, end, 0.0014, "Crack", 4))
    prop(name, p)


def shop_shutter():
    """A rolling shutter pulled most of the way down and bent at the bottom."""
    p = []
    frame(p)
    p.append(box((1.26, 0.012, 2.3), (0, -0.008, 1.2), "ShopDark", 0))
    p.append(box((1.28, 0.12, 0.2), (0, -0.065, 2.36), "Shutter", 0.03))
    z = 2.23
    i = 0
    while z > 0.55:
        bent = max(0.0, 0.95 - z) * 0.12
        p.append(box((1.24, 0.028, 0.094), (0, -0.05 - (i % 2) * 0.006, z), "Shutter", 0, (0, bent, 0)))
        z -= 0.098
        i += 1
    p.append(box((1.24, 0.045, 0.07), (0, -0.055, z + 0.03), "MallTrim", 0.008, (0, 0.055, 0)))
    p.append(box((0.1, 0.02, 0.05), (0.0, -0.085, z + 0.03), "Hazard", 0, (0, 0.055, 0)))
    for x in (-0.625, 0.625):
        p.append(box((0.03, 0.07, 2.3), (x, -0.06, 1.15), "DarkMetal", 0))
    prop("mall_shutter", p)


def pillar():
    """A stone column between two shops, with a map board on it."""
    p = [box((0.62, 0.12, 3.0), (0, -0.06, 1.5), "MallStone", 0.025),
         box((0.72, 0.14, 0.22), (0, -0.07, 0.11), "MallTrim", 0.012),
         box((0.72, 0.14, 0.14), (0, -0.07, 2.56), "MallTrim", 0.012),
         box((0.42, 0.025, 0.56), (0, -0.13, 1.45), "Chrome", 0.006),
         box((0.37, 0.012, 0.51), (0, -0.147, 1.45), "SignBoard", 0.002)]
    r = random.Random(8)
    for i in range(4):
        for j in range(5):
            if r.random() < 0.75:
                p.append(box((0.065, 0.006, 0.07), (-0.12 + i * 0.08, -0.155, 1.27 + j * 0.085),
                             r.choice(("MallStone", "ClothBlue", "ClothRed", "ClothCream")), 0))
    prop("mall_pillar", p)


SIGNS = (("fashion", "FASHION", "NeonPink", (2,)), ("toys", "TOYS", "NeonYellow", ()),
         ("cafe", "CAFE", "NeonBlue", (1,)), ("shoes", "SHOES", "NeonRed", (0, 3)),
         ("books", "BOOKS", "NeonBlue", ()), ("games", "GAMES", "NeonPink", (4,)))


def signs():
    """Shop names over the fronts. Some letters are dead, and one hangs loose."""
    r = random.Random(13)
    for name, word, color, dead in SIGNS:
        p = [box((1.3, 0.07, 0.34), (0, -0.135, 2.74), "SignBoard", 0.01),
             box((1.34, 0.05, 0.025), (0, -0.14, 2.925), "Chrome", 0.004),
             box((1.34, 0.05, 0.025), (0, -0.14, 2.555), "Chrome", 0.004)]
        step = min(0.21, 1.2 / len(word))
        for i, c in enumerate(word):
            x = (i - (len(word) - 1) / 2) * step
            loose = name == "toys" and i == 3
            p.append(letters(c, 0.24, (x, -0.185, 2.72 - (0.07 if loose else 0)),
                             "NeonOff" if i in dead else color, 0.022, 0.55 if loose else r.uniform(-0.03, 0.03)))
        prop("mall_sign_" + name, p, uv=False)


# ---- Free standing -----------------------------------------------------------------------------------

def cart():
    """A shopping cart, 0.9 x 0.55, its basket made of real wires."""
    p = []
    top = [(-0.42, -0.26, 0.92), (0.42, -0.26, 0.98), (0.42, 0.26, 0.98), (-0.42, 0.26, 0.92)]
    low = [(-0.36, -0.2, 0.52), (0.32, -0.2, 0.62), (0.32, 0.2, 0.62), (-0.36, 0.2, 0.52)]
    for ring, radius in ((top, 0.012), (low, 0.008)):
        for i in range(4):
            p.append(rod(ring[i], ring[(i + 1) % 4], radius, "Chrome"))

    def at(a, b, k):
        return tuple(a[i] + (b[i] - a[i]) * k for i in range(3))

    for side in range(4):
        a, b = side, (side + 1) % 4
        for k in range(6):
            p.append(rod(at(low[a], low[b], k / 6), at(top[a], top[b], k / 6), 0.004, "Chrome", 4))
        p.append(rod(at(low[a], top[a], 0.5), at(low[b], top[b], 0.5), 0.004, "Chrome", 4))
    for k in range(1, 6):
        p.append(rod(at(low[0], low[1], k / 6), at(low[3], low[2], k / 6), 0.004, "Chrome", 4))
    for y in (-0.22, 0.22):
        p.append(rod((-0.34, y, 0.16), (0.34, y, 0.16), 0.012, "Chrome"))
        p.append(rod((-0.34, y, 0.16), (-0.4, y, 0.92), 0.012, "Chrome"))
        p.append(rod((0.28, y, 0.16), (0.32, y, 0.62), 0.012, "Chrome"))
        p.append(rod((0.42, y * 1.18, 0.98), (0.52, y * 1.18, 1.03), 0.012, "Chrome"))
        for x in (-0.32, 0.28):
            p.append(cyl(0.06, 0.035, (x, y, 0.06), "Rubber", "Y"))
            p.append(rod((x, y, 0.09), (x, y, 0.17), 0.008, "DarkMetal"))
    p.append(rod((0.52, -0.31, 1.03), (0.52, 0.31, 1.03), 0.018, "VendBody", 10))
    p.append(box((0.2, 0.16, 0.12), (-0.1, 0.04, 0.63), "Cardboard", 0.006, (0, 0.1, 0.4)))
    prop("mall_cart", p)


def mannequin():
    """A bald shop dummy, one arm gone, in what is left of a jacket."""
    p = [cyl(0.22, 0.03, (0, 0, 0.015), "Chrome", sides=20), cyl(0.016, 0.6, (0.02, 0.04, 0.3), "Chrome")]
    for x in (-0.09, 0.09):
        p.append(cyl(0.062, 0.46, (x, 0, 0.73), "Mannequin", radius2=0.085))
        p.append(cyl(0.04, 0.46, (x, 0, 0.29), "Mannequin", radius2=0.058))
        p.append(box((0.085, 0.2, 0.06), (x, -0.045, 0.07), "Mannequin", 0.025))
        p.append(ball(0.057, (x, 0, 0.51), "Mannequin"))
    p.append(ball(0.14, (0, 0, 0.98), "ClothBlue", (1.15, 0.78, 0.75)))
    p.append(cyl(0.12, 0.34, (0, 0, 1.17), "ClothRed", sides=16, radius2=0.17))
    p.append(ball(0.172, (0, 0, 1.34), "ClothRed", (1.12, 0.72, 0.82)))
    p.append(box((0.07, 0.015, 0.3), (0.01, -0.125, 1.24), "ClothCream", 0.004, (0, 0.06, 0)))
    p.append(cyl(0.04, 0.12, (0, 0, 1.52), "Mannequin"))
    p.append(ball(0.095, (0, -0.005, 1.65), "Mannequin", (0.88, 0.96, 1.18), sides=16))
    p.append(ball(0.016, (0, -0.1, 1.64), "Mannequin", (0.8, 1.0, 1.6), sides=8))
    p.append(ball(0.062, (-0.2, 0, 1.37), "ClothRed"))
    p.append(rod((-0.21, 0, 1.37), (-0.29, -0.01, 1.08), 0.042, "ClothRed", 10))
    p.append(rod((-0.29, -0.01, 1.08), (-0.31, -0.1, 0.83), 0.028, "Mannequin", 10))
    p.append(ball(0.036, (-0.315, -0.11, 0.8), "Mannequin", (0.6, 1.0, 1.4), sides=10))
    p.append(ball(0.055, (0.2, 0, 1.37), "Mannequin"))  # the empty shoulder joint
    p.append(cyl(0.02, 0.02, (0.245, 0, 1.37), "DarkMetal", "X"))
    prop("mall_mannequin", p)


def rack():
    """A rail of clothes on hangers, one piece dropped."""
    r = random.Random(5)
    p = [rod((-0.6, 0, 1.45), (0.6, 0, 1.45), 0.018, "Chrome", 10)]
    for x in (-0.6, 0.6):
        p.append(rod((x, 0, 0.06), (x, 0, 1.46), 0.018, "Chrome", 10))
        p.append(rod((x, -0.24, 0.06), (x, 0.24, 0.06), 0.018, "Chrome", 10))
        for y in (-0.22, 0.22):
            p.append(ball(0.032, (x, y, 0.032), "Rubber", sides=8))
    x = -0.52
    while x < 0.5:
        mat = r.choice(("ClothRed", "ClothBlue", "ClothCream", "Pants"))
        length, yaw = r.uniform(0.55, 0.8), r.uniform(-0.18, 0.18)
        p.append(rod((x, 0, 1.45), (x, 0, 1.37), 0.004, "DarkMetal", 4))
        p.append(rod((x, -0.19, 1.31), (x, 0.0, 1.38), 0.006, "Wood", 5))
        p.append(rod((x, 0.0, 1.38), (x, 0.19, 1.31), 0.006, "Wood", 5))
        p.append(box((0.03, 0.4, 0.16), (x, 0, 1.25), mat, 0.012, (0, 0, yaw)))
        p.append(box((0.036, 0.3, length), (x, 0, 1.2 - length / 2), mat, 0.012, (r.uniform(-0.05, 0.05), 0, yaw)))
        x += r.uniform(0.09, 0.19)
    p.append(box((0.4, 0.28, 0.035), (0.2, -0.12, 0.02), "ClothCream", 0.014, (0, 0, 0.7)))
    prop("mall_rack", p)


def vending():
    """A drinks machine, still lit. Back against +Y, 0.85 wide and 0.5 deep."""
    r = random.Random(9)
    p = [box((0.85, 0.46, 1.85), (0, 0.02, 0.945), "VendBody", 0.03),
         box((0.6, 0.012, 1.2), (-0.08, -0.214, 1.12), "VendGlow", 0.004)]
    for row in range(4):
        z = 0.62 + row * 0.29
        p.append(box((0.6, 0.05, 0.016), (-0.08, -0.235, z), "Chrome", 0.002))
        for i in range(5):
            if r.random() < 0.6:
                x = -0.31 + i * 0.115
                mat = r.choice(("ClothRed", "ClothBlue", "Hazard", "ClothCream"))
                p.append(cyl(0.032, 0.13, (x, -0.235, z + 0.075), mat, sides=10))
                p.append(cyl(0.027, 0.012, (x, -0.235, z + 0.145), "Chrome", sides=10))
    p.append(box((0.64, 0.03, 0.03), (-0.08, -0.22, 1.74), "DarkMetal", 0.004))
    p.append(box((0.15, 0.02, 0.5), (0.31, -0.215, 1.15), "DarkMetal", 0.006))
    for i in range(9):
        p.append(box((0.028, 0.012, 0.028), (0.275 + (i % 3) * 0.036, -0.23, 1.24 - (i // 3) * 0.04), "Chrome", 0.004))
    p.append(box((0.5, 0.02, 0.18), (-0.08, -0.215, 0.3), "ShopDark", 0.004))
    p.append(letters("COLA", 0.12, (0, -0.215, 1.805), "ClothCream", 0.008))
    prop("mall_vending", p)


def planter():
    """A stone pot with a dead bush."""
    r = random.Random(17)
    p = [cyl(0.24, 0.46, (0, 0, 0.23), "MallStone", sides=8, radius2=0.32),
         cyl(0.34, 0.07, (0, 0, 0.49), "MallTrim", sides=8),
         cyl(0.29, 0.02, (0, 0, 0.53), "Soil", sides=8)]
    for _ in range(11):
        a, reach = r.uniform(0, math.tau), r.uniform(0.06, 0.3)
        base = (r.uniform(-0.08, 0.08), r.uniform(-0.08, 0.08), 0.52)
        bend = (math.cos(a) * reach * 0.5, math.sin(a) * reach * 0.5, r.uniform(0.7, 0.92))
        tip = (math.cos(a) * reach, math.sin(a) * reach, bend[2] + r.uniform(0.05, 0.32))
        p.append(rod(base, bend, 0.011, "Soil", 5))
        p.append(rod(bend, tip, 0.006, "Soil", 4))
        for _ in range(3):
            k = r.random()
            at = tuple(bend[i] + (tip[i] - bend[i]) * k for i in range(3))
            p.append(box((0.07, 0.04, 0.003), at, "DryLeaf", 0, (r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(0, 3))))
    for _ in range(14):
        a, reach = r.uniform(0, math.tau), r.uniform(0.34, 0.55)
        p.append(box((0.07, 0.04, 0.003), (math.cos(a) * reach, math.sin(a) * reach, 0.006), "DryLeaf", 0,
                     (0, 0, r.uniform(0, 3))))
    prop("mall_planter", p)


def mall_bench():
    """Wooden slats on black iron ends."""
    p = []
    for k in range(4):
        p.append(box((1.3, 0.075, 0.035), (0, -0.14 + k * 0.095, 0.45), "Wood", 0.008))
    for k in range(3):
        p.append(box((1.3, 0.03, 0.08), (0, 0.2 + k * 0.022, 0.58 + k * 0.11), "Wood", 0.008, (-0.2, 0, 0)))
    for x in (-0.6, 0.6):
        p.append(box((0.06, 0.4, 0.04), (x, 0, 0.415), "DarkMetal", 0.008))
        p.append(rod((x, -0.16, 0.42), (x, -0.2, 0.0), 0.025, "DarkMetal", 8))
        p.append(rod((x, 0.14, 0.42), (x, 0.22, 0.0), 0.025, "DarkMetal", 8))
        p.append(rod((x, 0.16, 0.42), (x, 0.265, 0.84), 0.022, "DarkMetal", 8))
        p.append(rod((x, -0.17, 0.46), (x, -0.17, 0.62), 0.016, "DarkMetal", 8))
        p.append(rod((x, -0.19, 0.62), (x, 0.2, 0.64), 0.022, "DarkMetal", 8))
    prop("mall_bench", p)


def table():
    """A low sale table with folded clothes and a price card."""
    r = random.Random(31)
    p = [box((1.15, 0.6, 0.06), (0, 0, 0.7), "Wood", 0.012), box((1.0, 0.46, 0.03), (0, 0, 0.3), "Wood", 0.008)]
    for x in (-0.52, 0.52):
        for y in (-0.25, 0.25):
            p.append(box((0.05, 0.05, 0.68), (x, y, 0.34), "DarkMetal", 0.006))
    for x in (-0.36, 0.0, 0.34):
        z = 0.745
        for _ in range(r.randint(2, 5)):
            mat = r.choice(("ClothRed", "ClothBlue", "ClothCream", "Pants"))
            p.append(box((0.27, 0.34, 0.032), (x + r.uniform(-0.02, 0.02), r.uniform(-0.05, 0.05), z), mat, 0.012,
                         (0, 0, r.uniform(-0.15, 0.15))))
            z += 0.034
    p.append(box((0.3, 0.012, 0.16), (0.44, -0.25, 0.81), "Hazard", 0.002, (-0.15, 0, -0.2)))
    p.append(letters("-50%", 0.085, (0.438, -0.263, 0.81), "ShopDark", 0.004))
    p[-1].rotation_euler = (math.pi / 2 - 0.15, 0, -0.2)
    prop("mall_table", p)


def stock():
    """Fills a crate tile: cardboard boxes stacked on pallets, about as big as the hospital's crates."""
    p = []

    def carton(size, at, yaw):
        w, d, height = size
        p.append(box(size, at, "Cardboard", 0.01, (0, 0, yaw)))
        p.append(box((w + 0.004, 0.07, 0.003), (at[0], at[1], at[2] + height / 2 + 0.002), "Tape", 0, (0, 0, yaw)))

    for x, y, yaw in ((-0.2, 0.08, 0.08), (0.37, -0.32, -0.1)):
        w = 0.82 if x < 0 else 0.5
        for dy in (-w * 0.38, 0, w * 0.38):
            p.append(box((w + 0.04, 0.11, 0.025), (x - math.sin(yaw) * dy, y + math.cos(yaw) * dy, 0.115), "Wood", 0.004,
                         (0, 0, yaw)))
            p.append(box((w, 0.09, 0.09), (x - math.sin(yaw) * dy, y + math.cos(yaw) * dy, 0.05), "Wood", 0.006,
                         (0, 0, yaw)))
    carton((0.76, 0.7, 0.5), (-0.2, 0.08, 0.38), 0.08)
    carton((0.62, 0.55, 0.42), (-0.22, 0.1, 0.84), -0.14)
    carton((0.42, 0.4, 0.3), (-0.16, 0.06, 1.2), 0.3)
    carton((0.46, 0.46, 0.4), (0.37, -0.32, 0.33), -0.1)
    carton((0.4, 0.34, 0.3), (0.38, 0.33, 0.15), 0.42)
    carton((0.34, 0.32, 0.26), (0.36, -0.3, 0.66), 0.2)
    prop("mall_stock", p)


def kiosk():
    """The task station: an information kiosk. Its screen is the shared console_screen, in the same place."""
    p = [cyl(0.4, 0.08, (0, 0, 0.04), "DarkMetal", sides=24),
         box((0.46, 0.34, 0.78), (0, 0.04, 0.47), "VendBody", 0.04),
         box((0.5, 0.38, 0.05), (0, 0.04, 0.88), "Chrome", 0.012),
         box((0.4, 0.2, 0.03), (0, -0.16, 0.9), "DarkMetal", 0.006, (0.25, 0, 0)),
         box((0.16, 0.14, 0.28), (0, 0.08, 1.02), "DarkMetal", 0.02),
         box((0.66, 0.1, 0.46), (0, 0.075, 1.36), "DarkMetal", 0.02),
         box((0.7, 0.09, 0.2), (0, 0.075, 1.72), "SignBoard", 0.02),
         box((0.3, 0.012, 0.4), (0, -0.134, 0.47), "SignBoard", 0.004)]
    for x in (-0.31, 0.31):
        p.append(box((0.035, 0.03, 0.46), (x, 0.015, 1.36), "Chrome", 0.004))
    for i in range(6):
        for j in range(2):
            p.append(box((0.045, 0.045, 0.014), (-0.14 + i * 0.056, -0.19 + j * 0.06, 0.912 + j * 0.015), "Chrome", 0.004,
                         (0.25, 0, 0)))
    p.append(letters("INFO", 0.12, (0, 0.02, 1.72), "NeonBlue", 0.012))
    back = letters("INFO", 0.12, (0, 0.13, 1.72), "NeonBlue", 0.012)
    back.rotation_euler = (math.pi / 2, 0, math.pi)
    p.append(back)
    p.append(letters("i", 0.28, (0, -0.145, 0.48), "NeonYellow", 0.006))
    prop("mall_kiosk", p)


def banner():
    """A sale banner hanging from the ceiling, readable from both sides. Origin on the ceiling."""
    p = [rod((-0.62, 0, -0.34), (0.62, 0, -0.34), 0.012, "Chrome")]
    for x in (-0.5, 0.5):
        p.append(rod((x, 0, 0), (x, 0, -0.34), 0.004, "DarkMetal", 4))
    p.append(box((1.15, 0.008, 0.42), (0, 0, -0.56), "ClothRed", 0))
    # Torn along the bottom.
    r = random.Random(2)
    for i in range(9):
        length = r.uniform(0.02, 0.14)
        p.append(box((0.128, 0.008, length), (-0.51 + i * 0.128, 0, -0.77 - length / 2), "ClothRed", 0))
    for side, yaw in ((-1, 0), (1, math.pi)):
        o = letters("SALE", 0.3, (0, side * 0.008, -0.55), "ClothCream", 0.004)
        o.rotation_euler = (math.pi / 2, 0, yaw)
        p.append(o)
    prop("mall_banner", p)


def litter():
    """Shopping bags, hangers, receipts and broken glass for the floor."""
    r = random.Random(44)
    p = []
    for _ in range(3):
        x, y, yaw = r.uniform(-0.45, 0.45), r.uniform(-0.45, 0.45), r.uniform(0, math.tau)
        mat = r.choice(("ClothRed", "ClothCream", "ClothBlue"))
        p.append(box((0.3, 0.36, 0.05), (x, y, 0.03), mat, 0.02, (0, r.uniform(-0.08, 0.08), yaw)))
        p.append(rod((x - 0.07, y + 0.18, 0.05), (x, y + 0.27, 0.012), 0.006, "DarkMetal", 4))
        p.append(rod((x + 0.07, y + 0.18, 0.05), (x, y + 0.27, 0.012), 0.006, "DarkMetal", 4))
    for _ in range(3):
        x, y, a = r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), r.uniform(0, math.tau)
        ends = [(x + math.cos(a + k) * 0.2, y + math.sin(a + k) * 0.2, 0.008) for k in (0, math.pi)]
        top = (x + math.cos(a + math.pi / 2) * 0.09, y + math.sin(a + math.pi / 2) * 0.09, 0.008)
        for u, v in ((ends[0], ends[1]), (ends[1], top), (top, ends[0])):
            p.append(rod(u, v, 0.005, "Wood", 4))
    for _ in range(8):
        p.append(box((0.09, 0.19, 0.002), (r.uniform(-0.65, 0.65), r.uniform(-0.65, 0.65), 0.003 + r.random() * 0.005),
                     "Paper", 0, (0, 0, r.uniform(0, math.tau))))
    for _ in range(16):
        s = r.uniform(0.02, 0.075)
        p.append(box((s, s * 0.45, 0.005), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), 0.004), "ShopGlass", 0,
                     (0, 0, r.uniform(0, math.tau))))
    prop("mall_litter", p)


# ---- Textures ----------------------------------------------------------------------------------------

def stone_texture(folder):
    """Plain stone with a fine grain and faint stains, for the frames, columns, pots and cardboard."""
    s = 512
    n1, n2, n3 = t.fbm(s, s, 4, 161), t.fbm(s, s, 24, 162), t.fbm(s, s, 128, 163)
    rgb = t.flat(s, s, (0.82, 0.8, 0.76)) * (0.9 + 0.12 * n2 + 0.08 * n3)[..., None]
    rgb = t.mix(rgb, (0.5, 0.45, 0.37), t.smooth(0.52, 0.85, n1) * 0.35)
    t.save(folder, "mall_stone_color", rgb)
    t.save(folder, "mall_stone_normal", t.normal_from_height(n2 * 0.3 + n3 * 0.08, 1.2))


def wall_texture(folder):
    """1.5 m wide, 3 m tall: stone cladding in big slabs below, dark painted panels above."""
    w, height = 512, 1024
    n1, n2, n3 = t.fbm(w, height, 4, 101), t.fbm(w, height, 14, 102), t.fbm(w, height, 64, 103)
    v = np.arange(height)[:, None] / height * np.ones((1, w))
    low = v < 0.56
    slabs = t.grout_lines(w, height, 2, 10, 2.0)
    ids = t.rng_for(104).random((11, 2))[(np.arange(height) * 10 // height)[:, None], (np.arange(w) * 2 // w)[None, :]]
    stone = t.flat(w, height, (0.58, 0.51, 0.40)) * (0.84 + 0.24 * ids)[..., None]
    veins = np.abs(t.fbm(w, height, 6, 105) - 0.5) < 0.008
    stone = t.mix(stone, (0.34, 0.27, 0.2), veins.astype(float) * 0.6)
    stone = t.mix(stone, (0.2, 0.17, 0.13), slabs.astype(float))
    panels = t.grout_lines(w, height, 3, 8, 1.6)
    upper = t.mix(t.flat(w, height, (0.27, 0.22, 0.26)), (0.17, 0.14, 0.16), t.smooth(0.4, 0.75, n1))
    upper = t.mix(upper, (0.08, 0.06, 0.08), panels.astype(float))
    rgb = np.where(low[..., None], stone, upper)
    rgb = np.where(((v >= 0.56) & (v < 0.575))[..., None], t.flat(w, height, (0.5, 0.38, 0.16)), rgb)
    rgb = np.where((v < 0.04)[..., None], t.flat(w, height, (0.12, 0.1, 0.09)), rgb)
    streak = t.noise(w, 8, 36, 109)[0:1, :] * t.noise(w, height, 10, 111)
    rgb = t.mix(rgb, (0.14, 0.11, 0.07), t.smooth(0.3, 0.64, streak) * t.smooth(0.4, 1.0, v) * 0.8)
    rgb = t.mix(rgb, (0.13, 0.1, 0.07), t.smooth(0.3, 0.0, v) * t.smooth(0.35, 0.7, n2) * 0.8)
    rgb *= (0.88 + 0.24 * n3)[..., None]
    bumps = np.where(low, np.where(slabs, 0.0, 0.6) + n3 * 0.05, np.where(panels, 0.15, 0.5) + n3 * 0.06)
    t.save(folder, "mall_wall_color", rgb)
    t.save(folder, "mall_wall_normal", t.normal_from_height(bumps, 2.2))


def floor_texture(folder):
    """1.5 m square: polished speckled stone with dark diamonds where four slabs meet, cracked and dirty."""
    s = 1024
    n1, n2, n3 = t.fbm(s, s, 5, 121), t.fbm(s, s, 18, 122), t.fbm(s, s, 128, 123)
    specks = t.noise(s, s, 220, 124)
    rgb = t.flat(s, s, (0.58, 0.52, 0.43)) * (0.88 + 0.22 * n2)[..., None]
    rgb = t.mix(rgb, (0.3, 0.24, 0.19), t.smooth(0.7, 0.86, specks) * 0.8)
    rgb = t.mix(rgb, (0.78, 0.74, 0.66), t.smooth(0.72, 0.9, t.noise(s, s, 160, 125)) * 0.6)
    grout = t.grout_lines(s, s, 2, 2, 2.5)
    x = np.arange(s) % (s // 2)
    d = np.minimum(x, s // 2 - x)
    diamond = (d[None, :] + d[:, None]) < s * 0.085
    rim = ((d[None, :] + d[:, None]) < s * 0.1) & ~diamond
    rgb = np.where(diamond[..., None], t.flat(s, s, (0.2, 0.08, 0.07)) * (0.8 + 0.4 * n2)[..., None], rgb)
    rgb = np.where(rim[..., None], t.flat(s, s, (0.45, 0.34, 0.15)), rgb)
    rgb = t.mix(rgb, (0.16, 0.13, 0.1), grout.astype(float))
    cracks = (np.abs(t.fbm(s, s, 4, 126) - 0.5) < 0.0045) & (t.fbm(s, s, 3, 127) > 0.52)
    rgb = t.mix(rgb, (0.07, 0.06, 0.05), cracks.astype(float) * 0.85)
    rgb = t.mix(rgb, (0.16, 0.12, 0.07), t.smooth(0.5, 0.76, n1) * 0.75)
    rgb *= (0.9 + 0.2 * n3)[..., None]
    bumps = np.where(grout | cracks, 0.0, 0.5) + n3 * 0.03
    t.save(folder, "mall_floor_color", rgb)
    t.save(folder, "mall_floor_normal", t.normal_from_height(bumps, 1.6))


def ceiling_texture(folder):
    """1.5 m square: a metal grid of panels, some stained and some fallen out into the dark."""
    s = 512
    n1, n3 = t.fbm(s, s, 5, 141), t.fbm(s, s, 96, 143)
    grid = t.grout_lines(s, s, 2, 2, 6)
    which = (np.arange(s) * 2 // s)
    rgb = t.flat(s, s, (0.55, 0.53, 0.5)) * (0.85 + 0.3 * n3)[..., None]
    rgb = t.mix(rgb, (0.28, 0.2, 0.1), t.smooth(0.5, 0.74, n1) * 0.85)
    hole = (which[:, None] == 1) & (which[None, :] == 0)
    rgb = np.where(hole[..., None], t.flat(s, s, (0.03, 0.028, 0.03)), rgb)
    duct = hole & (np.abs((np.arange(s) % (s / 2)) - s * 0.2) < s * 0.035)[None, :]
    rgb = np.where(duct[..., None], t.flat(s, s, (0.14, 0.15, 0.16)), rgb)
    rgb = np.where(grid[..., None], t.flat(s, s, (0.2, 0.19, 0.18)), rgb)
    bumps = np.where(grid, 0.8, np.where(hole, 0.0, 0.5) + n3 * 0.15)
    t.save(folder, "mall_ceiling_color", rgb)
    t.save(folder, "mall_ceiling_normal", t.normal_from_height(bumps, 2.0))


def main():
    h.fresh()
    textures = os.path.join(h.SOURCES, "textures")
    stone_texture(textures)
    wall_texture(textures)
    floor_texture(textures)
    ceiling_texture(textures)
    shop_window("mall_window_b", 57, (-0.28, -0.018, 1.02))
    shop_window("mall_window_boards", 63, boarded=True)
    for make in (shop_window, shop_shutter, pillar, signs, cart, mannequin, rack, vending, planter, mall_bench, table,
                 stock, kiosk, banner, litter):
        make()
    for col in bpy.data.collections:
        for o in col.objects:
            o.data.calc_loop_triangles()
            print(f"[mall] {o.name}: {len(o.data.loop_triangles)} triangles")
    h.save("mall_props.blend")
    print("[make] done")


if __name__ == "__main__":
    main()
