# Builds the Army Camp, Ghost Town and Giant Bunker themes: Art/Blender/<theme>_props.blend and their textures.
# VR only. Run:  blender --background --python Tools/blender_make_field_themes.py        (or: ... -- base city bunker)
# Same conventions and the same set of models per theme as blender_make_themes.py. The camp and the town are
# outdoors: their wall pieces may reach above the 3 m wall, and instead of ceiling lamps they have
# <theme>_post (origin on the ground) and <theme>_walllamp (origin like a wall piece), each with a separate
# <name>_tubes model that the game dims when the lamp flickers.
import math
import os
import random
import sys

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import blender_make_hospital as h  # noqa: E402
import blender_make_themes as th  # noqa: E402
import make_textures as t  # noqa: E402

h.COLORS.update({
    "Canvas": (0.12, 0.14, 0.06), "Olive": (0.07, 0.09, 0.035), "Sandbag": (0.3, 0.23, 0.11), "Corrugated": (0.2, 0.22, 0.2),
    "CityBrick": (0.3, 0.1, 0.06), "CityTrim": (0.35, 0.32, 0.26), "CityPaint": (0.06, 0.16, 0.2), "WindowGlow": (0.9, 0.55, 0.2),
    "BunkerSteel": (0.16, 0.19, 0.18), "BunkerPaint": (0.2, 0.24, 0.14),
})

box, cyl, ball, prop = h.box, h.cyl, h.ball, h.prop
rod, letters = th.rod, th.letters
sheet, bars, litter, station = th.sheet, th.bars, th.paper_litter, th.station_frame


def stripes(p, x0, z, w, y, mat="Hazard", dark="CellDark", count=8, height=0.12):
    for i in range(count):
        p.append(box((w / count, 0.008, height), (x0 + (i + 0.5) * w / count, y, z), mat if i % 2 else dark, 0))


def barbed(p, z, y=-0.06):
    """A coil of barbed wire along the top of a wall bay."""
    step = 0.125
    for i in range(12):
        x = -0.75 + i * step
        p.append(rod((x, y - 0.09, z), (x + step / 2, y + 0.02, z + 0.16), 0.006, "DarkMetal", 4))
        p.append(rod((x + step / 2, y + 0.02, z + 0.16), (x + step, y - 0.09, z), 0.006, "DarkMetal", 4))
    p.append(rod((-0.75, y - 0.04, z + 0.07), (0.75, y - 0.04, z + 0.07), 0.005, "DarkMetal", 4))


def sandbags(p, rows, y, seed, width=1.5):
    r = random.Random(seed)
    for row in range(rows):
        shift = 0.0 if row % 2 else 0.18
        x = -width / 2 + shift
        while x < width / 2 - 0.1:
            w = min(0.36, width / 2 - x)
            p.append(box((w - 0.015, 0.24 + r.uniform(-0.02, 0.02), 0.15),
                         (x + w / 2, y, 0.08 + row * 0.145), "Sandbag", 0.055, (0, r.uniform(-0.04, 0.04), r.uniform(-0.03, 0.03))))
            x += w


# ---- Army Camp ---------------------------------------------------------------------------------------

def base_frame(p):
    for x in (-0.72, 0.72):
        p.append(cyl(0.05, 3.05, (x, -0.05, 1.52), "Wood", sides=8))
    barbed(p, 3.0)


def base_sandbag_wall():
    p = []
    base_frame(p)
    sandbags(p, 8, -0.13, 51, 1.34)
    p.append(box((1.4, 0.05, 0.1), (0, -0.05, 2.35), "Wood", 0.008))
    prop("base_sandbag_wall", p)


def base_corrugated():
    p = []
    base_frame(p)
    for i in range(14):
        p.append(cyl(0.035, 2.75, (-0.65 + i * 0.1, -0.012, 1.4), "Corrugated", sides=6))
    for z in (0.3, 1.45, 2.6):
        p.append(box((1.42, 0.05, 0.09), (0, -0.06, z), "Wood", 0.006))
    stripes(p, -0.45, 1.9, 0.9, -0.062, "Hazard", "CellDark", 8, 0.1)
    sheet(p, 0, -0.065, 1.68, 0.9, 0.28, "Paper")
    p.append(letters("RESTRICTED", 0.13, (0, -0.072, 1.68), "Red", 0.004))
    prop("base_corrugated", p)


def base_tent():
    """A barracks of canvas with the door flap tied back."""
    p = []
    base_frame(p)
    p.append(box((1.36, 0.04, 2.7), (0, -0.02, 1.35), "Canvas", 0.008))
    p.append(box((0.62, 0.012, 1.95), (0, -0.045, 0.98), "CellDark", 0))
    for side in (-1, 1):
        p.append(box((0.17, 0.07, 1.6), (side * 0.34, -0.075, 1.05), "Canvas", 0.03, (0, side * 0.17, 0)))
        p.append(box((0.19, 0.09, 0.07), (side * 0.37, -0.08, 1.05), "Sandbag", 0.012))
        p.append(rod((side * 0.66, -0.06, 2.6), (side * 0.3, -0.06, 2.05), 0.008, "Sandbag", 5))
    p.append(box((0.8, 0.12, 0.12), (0, -0.075, 2.03), "Canvas", 0.045))
    p.append(letters("BARRACKS 3", 0.12, (0, -0.048, 2.34), "Paper", 0.004))
    prop("base_tent", p)


def base_fence():
    """Chain wire in front of the wall, with a warning."""
    p = []
    base_frame(p)
    for i in range(-9, 10):
        x = i * 0.16
        for lean in (-1, 1):
            a = max(-0.7, min(0.7, x - lean * 0.6))
            b = max(-0.7, min(0.7, x + lean * 0.6))
            if abs(b - a) > 0.05:
                za = 1.4 + (a - x) * lean * 2.2
                zb = 1.4 + (b - x) * lean * 2.2
                p.append(rod((a, -0.09, za), (b, -0.09, zb), 0.005, "Chrome", 4))
    for z in (0.08, 2.72):
        p.append(rod((-0.72, -0.09, z), (0.72, -0.09, z), 0.014, "DarkMetal", 6))
    p.append(box((0.5, 0.02, 0.36), (0.12, -0.11, 1.55), "Hazard", 0.006))
    p.append(letters("DANGER", 0.11, (0.12, -0.124, 1.62), "CellDark", 0.004))
    p.append(letters("INFECTED", 0.08, (0.12, -0.124, 1.47), "CellDark", 0.004))
    prop("base_fence", p)


def base_cot():
    p = [box((1.4, 0.6, 0.07), (0, 0, 0.42), "Canvas", 0.025), box((1.3, 0.5, 0.05), (0.02, 0, 0.47), "Sheet", 0.02),
         box((0.7, 0.62, 0.06), (0.28, 0, 0.49), "Olive", 0.025), box((0.28, 0.4, 0.09), (-0.52, 0, 0.52), "Sheet", 0.035)]
    for x in (-0.6, 0.0, 0.6):
        p.append(rod((x, -0.28, 0), (x, 0.28, 0.4), 0.018, "DarkMetal", 6))
        p.append(rod((x, 0.28, 0), (x, -0.28, 0.4), 0.018, "DarkMetal", 6))
    prop("base_cot", p)


def ammo_crate(p, size, at, yaw, mark=True):
    w, d, height = size
    p.append(box(size, at, "Olive", 0.012, (0, 0, yaw)))
    for dx in (-w * 0.36, w * 0.36):
        p.append(box((0.045, d + 0.016, height + 0.01), (at[0] + dx * math.cos(yaw), at[1] + dx * math.sin(yaw), at[2]),
                     "DarkMetal", 0, (0, 0, yaw)))
    if mark:
        front = (at[0] + math.sin(yaw) * (d / 2 + 0.006), at[1] - math.cos(yaw) * (d / 2 + 0.006), at[2])
        p.append(box((w * 0.3, 0.006, height * 0.34), front, "Hazard", 0, (0, 0, yaw)))


def base_ammo():
    p = []
    ammo_crate(p, (0.85, 0.42, 0.32), (0, 0, 0.16), 0.03)
    ammo_crate(p, (0.8, 0.4, 0.3), (0.04, 0.01, 0.48), -0.06)
    ammo_crate(p, (0.5, 0.34, 0.24), (-0.1, 0, 0.76), 0.2)
    prop("base_ammo", p)


def base_jerrycans():
    p = []
    for i, (x, y, yaw) in enumerate(((-0.32, 0.02, 0.1), (0.02, -0.04, -0.15), (0.34, 0.06, 0.3))):
        p.append(box((0.28, 0.16, 0.42), (x, y, 0.21), "Olive" if i != 1 else "Rust", 0.035, (0, 0, yaw)))
        p.append(box((0.16, 0.05, 0.05), (x, y, 0.46), "DarkMetal", 0.012, (0, 0, yaw)))
        p.append(cyl(0.03, 0.07, (x + 0.09 * math.cos(yaw), y + 0.09 * math.sin(yaw), 0.45), "DarkMetal", sides=8))
        for lean in (-1, 1):
            p.append(box((0.02, 0.006, 0.34), (x + math.sin(yaw) * 0.083, y - math.cos(yaw) * 0.083, 0.21),
                         "CellDark", 0, (0, lean * 0.6, yaw)))
    prop("base_jerrycans", p)


def base_rack():
    """A rifle rack with one rifle left."""
    p = []
    for x in (-0.55, 0.55):
        p.append(box((0.07, 0.36, 0.06), (x, 0, 0.03), "Wood", 0.008))
        p.append(box((0.07, 0.07, 1.15), (x, 0.08, 0.6), "Wood", 0.008))
    for z in (0.28, 1.05):
        p.append(box((1.14, 0.1, 0.07), (0, 0.04, z), "Wood", 0.008))
    p.append(box((0.07, 0.07, 0.34), (-0.18, -0.03, 0.32), "Wood", 0.02, (0.12, 0, 0)))
    p.append(box((0.055, 0.06, 0.4), (-0.18, 0.005, 0.68), "CellDark", 0.012, (0.12, 0, 0)))
    p.append(rod((-0.18, 0.03, 0.86), (-0.18, 0.09, 1.28), 0.017, "DarkMetal", 8))
    p.append(box((0.04, 0.05, 0.16), (-0.18, -0.07, 0.62), "CellDark", 0.008, (-0.4, 0, 0)))
    p.append(ball(0.14, (0.3, 0.0, 1.16), "Olive", (1, 1.05, 0.65), sides=12))  # a helmet
    prop("base_rack", p)


def base_bags():
    p = []
    sandbags(p, 5, -0.02, 57, 1.2)
    sandbags(p, 3, 0.2, 58, 1.0)
    prop("base_bags", p)


def base_barrel():
    p = [cyl(0.26, 0.86, (0, 0, 0.43), "Olive", sides=16)]
    for z in (0.03, 0.29, 0.57, 0.84):
        p.append(cyl(0.273, 0.035, (0, 0, z), "DarkMetal", sides=16))
    p.append(letters("FUEL", 0.11, (0, -0.272, 0.43), "Paper", 0.004))
    prop("base_barrel", p)


def base_stock():
    """Supply crates under a camouflage net."""
    r = random.Random(61)
    p = []
    ammo_crate(p, (1.2, 0.55, 0.5), (0, -0.35, 0.25), 0.04)
    ammo_crate(p, (1.15, 0.55, 0.5), (0.02, 0.33, 0.25), -0.05)
    ammo_crate(p, (0.9, 0.7, 0.44), (-0.08, 0.02, 0.72), 0.12)
    ammo_crate(p, (0.5, 0.44, 0.3), (0.12, 0.0, 1.09), -0.3)
    for _ in range(70):
        x, y = r.uniform(-0.5, 0.45), r.uniform(-0.4, 0.4)
        z = 1.27 if abs(x - 0.12) < 0.25 and abs(y) < 0.22 else 0.96 if abs(x + 0.08) < 0.45 and abs(y) < 0.36 else 0.52
        s = r.uniform(0.09, 0.2)
        p.append(box((s, s * 0.6, 0.012), (x, y, z), r.choice(("Canvas", "Olive", "Canvas", "Sandbag")), 0,
                     (r.uniform(-0.25, 0.25), r.uniform(-0.25, 0.25), r.uniform(0, 3))))
    prop("base_stock", p)


def base_terminal():
    """A field radio set on a crate."""
    r = random.Random(63)
    p = []
    ammo_crate(p, (0.8, 0.6, 0.5), (0, 0.02, 0.25), 0.0)
    p.append(box((0.74, 0.54, 0.34), (0, 0.03, 0.68), "BunkerPaint", 0.03))
    station(p, "DarkMetal", "Olive")
    for i in range(5):
        p.append(cyl(0.035, 0.03, (-0.26 + i * 0.13, -0.255, 0.74), "DarkMetal", "Y", sides=10))
        p.append(box((0.03, 0.012, 0.03), (-0.26 + i * 0.13, -0.248, 0.62), r.choice(("LedGreen", "LedRed", "LedGreen")), 0))
    p.append(box((0.3, 0.2, 0.025), (-0.1, -0.12, 0.865), "CellDark", 0.006))
    p.append(box((0.07, 0.17, 0.06), (0.26, -0.1, 0.89), "CellDark", 0.024, (0, 0, 0.4)))
    p.append(rod((0.32, 0.2, 0.84), (0.4, 0.24, 1.9), 0.008, "DarkMetal", 6))
    prop("base_terminal", p)


def base_litter():
    def extra(p, r):
        for _ in range(26):
            p.append(cyl(0.009, 0.05, (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), 0.01), "Hazard", r.choice("XY"), sides=6))
        p.append(ball(0.14, (0.3, 0.25, 0.04), "Olive", (1, 1.05, 0.6), sides=12))
        for _ in range(10):
            s = r.uniform(0.02, 0.08)
            p.append(box((s, s * 0.8, s * 0.5), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), s * 0.2), "Soil", 0,
                         (0, 0, r.uniform(0, 3))))

    litter("base_litter", 67, extra)


def post_lamp(name, pole, head):
    """A lamp post with an arm, and its glowing part apart."""
    p = [cyl(0.13, 0.18, (0, 0, 0.09), pole, sides=10), cyl(0.055, 3.5, (0, 0, 1.8), pole, sides=8),
         rod((0, 0, 3.5), (0, -0.42, 3.62), 0.035, pole, 8),
         box((0.3, 0.42, 0.1), (0, -0.52, 3.6), head, 0.03)]
    prop(name + "_post", p)
    prop(name + "_post_tubes", [box((0.22, 0.32, 0.04), (0, -0.52, 3.54), "Light", 0)])


def wall_lamp(name, metal):
    p = [box((0.2, 0.03, 0.26), (0, -0.015, 2.72), metal, 0.008), rod((0, -0.02, 2.8), (0, -0.2, 2.86), 0.018, metal, 6),
         cyl(0.13, 0.09, (0, -0.22, 2.82), metal, sides=12, radius2=0.05)]
    prop(name + "_walllamp", p)
    prop(name + "_walllamp_tubes", [ball(0.055, (0, -0.22, 2.75), "Light", sides=10)])


def base_post():
    post_lamp("base", "Wood", "Olive")


def base_walllamp():
    wall_lamp("base", "Olive")


def base_textures(folder):
    w, tall = 512, 1024
    n1, n2, n3 = t.fbm(w, tall, 4, 501), t.fbm(w, tall, 18, 502), t.fbm(w, tall, 100, 503)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    x = np.arange(w)[None, :] * np.ones((tall, 1))
    plank = (x % (w // 6)) < 5
    rgb = t.flat(w, tall, (0.24, 0.2, 0.12)) * (0.75 + 0.5 * t.fbm(w, tall, 3, 505) * n2 * 2)[..., None]
    rgb = t.mix(rgb, (0.06, 0.045, 0.025), plank.astype(float))
    rgb = t.mix(rgb, (0.1, 0.12, 0.07), t.smooth(0.52, 0.75, n1) * 0.6)
    rgb = t.mix(rgb, (0.1, 0.075, 0.045), t.smooth(0.3, 0.0, v) * t.smooth(0.3, 0.7, n1) * 0.9)
    rgb *= (0.88 + 0.24 * n3)[..., None]
    t.save(folder, "base_wall_color", rgb)
    t.save(folder, "base_wall_normal", t.normal_from_height(np.where(plank, 0.0, 0.6) + n3 * 0.12, 2.2))

    s = 1024
    n1, n2, n3 = t.fbm(s, s, 4, 521), t.fbm(s, s, 24, 522), t.fbm(s, s, 160, 523)
    rgb = t.flat(s, s, (0.25, 0.19, 0.11)) * (0.75 + 0.5 * n2)[..., None]
    wet = t.smooth(0.55, 0.72, n1)
    rgb = t.mix(rgb, (0.08, 0.065, 0.045), wet * 0.9)
    rgb = t.mix(rgb, (0.14, 0.17, 0.07), t.smooth(0.6, 0.75, t.fbm(s, s, 9, 525)) * 0.8)
    stones = t.fbm(s, s, 70, 527) > 0.72
    rgb = np.where(stones[..., None], rgb * 1.7, rgb)
    rgb *= (0.8 + 0.4 * n3)[..., None]
    t.save(folder, "base_floor_color", rgb)
    t.save(folder, "base_floor_normal", t.normal_from_height((n2 * 0.5 + n3 * 0.3) * (1 - wet * 0.8) + stones * 0.2, 2.6))


# ---- Ghost Town --------------------------------------------------------------------------------------

def upper_storey(p, lit, seed):
    """The floor above the 3 m wall: brick, a cornice and two windows."""
    r = random.Random(seed)
    p.append(box((1.5, 0.05, 1.5), (0, -0.025, 3.75), "CityBrick", 0))
    p.append(box((1.5, 0.16, 0.12), (0, -0.08, 3.02), "CityTrim", 0.012))
    p.append(box((1.5, 0.2, 0.14), (0, -0.1, 4.52), "CityTrim", 0.012))
    for x in (-0.36, 0.36):
        glow = lit and x > 0
        p.append(box((0.46, 0.012, 0.72), (x, -0.056, 3.72), "WindowGlow" if glow else "NightGlass", 0))
        p.append(box((0.025, 0.02, 0.72), (x, -0.066, 3.72), "CityTrim", 0))
        p.append(box((0.54, 0.09, 0.07), (x, -0.08, 3.31), "CityTrim", 0.008))
        p.append(box((0.54, 0.06, 0.07), (x, -0.065, 4.12), "CityTrim", 0.008))
        if not glow and r.random() < 0.4:
            p.append(box((0.56, 0.025, 0.1), (x, -0.075, 3.72), "Wood", 0, (0, r.uniform(-0.5, 0.5), 0)))


def city_door():
    p = []
    upper_storey(p, True, 71)
    p.append(box((0.86, 0.05, 2.3), (0, -0.025, 1.15), "CityTrim", 0.012))
    p.append(box((0.66, 0.03, 2.1), (0, -0.055, 1.05), "CityPaint", 0.006))
    for z, tilt in ((0.7, 0.2), (1.25, -0.15), (1.65, 0.08)):
        p.append(box((0.98, 0.035, 0.13), (0, -0.088, z), "Wood", 0.006, (0, tilt, 0)))
    p.append(box((1.0, 0.3, 0.12), (0, -0.15, 0.06), "Concrete", 0.012))
    p.append(letters("NO ENTRY", 0.1, (0, -0.075, 1.93), "Red", 0.004, 0.04))
    prop("city_door", p)


def city_window():
    p = []
    upper_storey(p, False, 72)
    p.append(box((1.1, 0.012, 1.3), (0, -0.008, 1.55), "CellDark", 0))
    for z in (0.86, 2.24):
        p.append(box((1.28, 0.12, 0.09), (0, -0.06, z), "CityTrim", 0.01))
    for x in (-0.58, 0.0, 0.58):
        p.append(box((0.07, 0.06, 1.3), (x, -0.03, 1.55), "CityTrim", 0.008))
    r = random.Random(73)
    for x in (-0.29, 0.29):  # broken glass left in the frame
        for _ in range(5):
            s = r.uniform(0.1, 0.24)
            p.append(box((s, 0.006, s * 0.4), (x + r.uniform(-0.18, 0.18), -0.022, r.choice((0.98, 2.12)) + r.uniform(-0.04, 0.04)),
                         "Glass", 0, (0, r.uniform(-0.9, 0.9), 0)))
    p.append(box((0.9, 0.05, 0.14), (0, -0.075, 1.5), "Wood", 0.006, (0, -0.22, 0)))
    prop("city_window", p)


def city_shutter():
    p = []
    upper_storey(p, False, 74)
    for i in range(17):
        p.append(box((1.28, 0.035, 0.118), (0, -0.03, 0.07 + i * 0.128), "Corrugated", 0.012))
    for x in (-0.68, 0.68):
        p.append(box((0.1, 0.08, 2.3), (x, -0.04, 1.15), "DarkMetal", 0.008))
    p.append(box((1.48, 0.14, 0.28), (0, -0.07, 2.42), "CityPaint", 0.02))
    p.append(letters("HARDWARE", 0.15, (0, -0.145, 2.42), "Paper", 0.006))
    p.append(letters("RUN", 0.5, (-0.08, -0.062, 1.25), "Red", 0.003, 0.14))
    prop("city_shutter", p)


def city_plain():
    """Bare brick with a drain pipe and old posters."""
    p = []
    upper_storey(p, False, 75)
    p.append(cyl(0.06, 4.4, (0.55, -0.1, 2.2), "Rust", sides=8))
    for z in (0.4, 1.7, 3.2):
        p.append(cyl(0.078, 0.07, (0.55, -0.1, z), "DarkMetal", sides=8))
    r = random.Random(76)
    for i in range(4):
        sheet(p, -0.35 + (i % 2) * 0.34, -0.004 - i * 0.003, 1.62 - (i // 2) * 0.4, 0.3, 0.38, "Paper", r.uniform(-0.15, 0.15))
    p.append(letters("MISSING", 0.07, (-0.35, -0.02, 1.74), "CellDark", 0.003))
    p.append(box((0.5, 0.18, 0.4), (-0.2, -0.09, 0.3), "Corrugated", 0.02))
    prop("city_plain", p)


def city_dumpster():
    p = [box((1.25, 0.66, 0.78), (0, 0, 0.55), "CityPaint", 0.03),
         box((1.31, 0.72, 0.06), (0, 0, 0.96), "DarkMetal", 0.012),
         box((0.62, 0.7, 0.05), (-0.31, -0.01, 1.02), "CellDark", 0.012),
         box((0.62, 0.7, 0.05), (0.31, 0.05, 1.1), "CellDark", 0.012, (0.28, 0, 0))]
    for x in (-0.5, 0.5):
        for y in (-0.24, 0.24):
            p.append(cyl(0.08, 0.07, (x, y, 0.08), "Rubber", "X", sides=10))
    for x in (-0.3, 0.3):
        p.append(box((0.06, 0.03, 0.6), (x, -0.34, 0.55), "DarkMetal", 0))
    p.append(ball(0.2, (-0.3, 0, 1.0), "Rubber", (1.2, 1, 0.8), sides=10))
    prop("city_dumpster", p)


def city_hydrant():
    p = [cyl(0.19, 0.06, (0, 0, 0.03), "Red", sides=14), cyl(0.13, 0.55, (0, 0, 0.33), "Red", sides=14),
         cyl(0.17, 0.05, (0, 0, 0.6), "Red", sides=14), ball(0.14, (0, 0, 0.64), "Red", (1, 1, 0.8), sides=14),
         cyl(0.04, 0.07, (0, 0, 0.77), "DarkMetal", sides=6), cyl(0.075, 0.38, (0, 0, 0.42), "Red", "X", sides=10),
         cyl(0.095, 0.08, (0, -0.15, 0.4), "DarkMetal", "Y", sides=10)]
    for x in (-0.2, 0.2):
        p.append(cyl(0.085, 0.045, (x, 0, 0.42), "DarkMetal", "X", sides=8))
    prop("city_hydrant", p)


def city_bench():
    p = []
    for i in range(3):
        p.append(box((1.3, 0.1, 0.04), (0, -0.12 + i * 0.12, 0.45), "Wood", 0.008))
        p.append(box((1.3, 0.04, 0.1), (0, 0.22 + i * 0.02, 0.62 + i * 0.13), "Wood", 0.008))
    for x in (-0.55, 0.55):
        p.append(box((0.06, 0.4, 0.05), (x, 0.0, 0.41), "DarkMetal", 0.006))
        p.append(rod((x, -0.15, 0), (x, -0.12, 0.43), 0.025, "DarkMetal", 6))
        p.append(rod((x, 0.2, 0), (x, 0.28, 0.95), 0.025, "DarkMetal", 6))
    sheet(p, 0.25, -0.176, 0.47, 0.3, 0.04, "Paper")
    prop("city_bench", p)


def city_barrier():
    p = [box((1.35, 0.5, 0.14), (0, 0, 0.07), "Concrete", 0.03), box((1.32, 0.3, 0.2), (0, 0, 0.23), "Concrete", 0.07),
         box((1.3, 0.2, 0.5), (0, 0, 0.55), "Concrete", 0.04)]
    stripes(p, -0.6, 0.62, 1.2, -0.105, "Hazard", "Red", 8, 0.16)
    prop("city_barrier", p)


def city_tires():
    p = []
    for x, y, count in ((-0.25, 0.02, 4), (0.33, -0.05, 2)):
        for i in range(count):
            z = 0.1 + i * 0.19
            p.append(cyl(0.3, 0.18, (x + (i % 2) * 0.03, y, z), "Rubber", sides=18))
            p.append(cyl(0.15, 0.185, (x + (i % 2) * 0.03, y, z), "CellDark", sides=14))
    prop("city_tires", p)


def city_mailbox():
    p = [box((0.5, 0.44, 0.72), (0, 0, 0.62), "CityPaint", 0.04), cyl(0.22, 0.5, (0, 0, 0.98), "CityPaint", "X", sides=16),
         box((0.34, 0.012, 0.05), (0, -0.226, 0.92), "CellDark", 0), box((0.3, 0.008, 0.2), (0, -0.224, 0.6), "Paper", 0)]
    for x in (-0.18, 0.18):
        for y in (-0.15, 0.15):
            p.append(box((0.07, 0.07, 0.28), (x, y, 0.14), "DarkMetal", 0.008))
    p.append(letters("POST", 0.09, (0, -0.232, 0.6), "CellDark", 0.003))
    prop("city_mailbox", p)


def city_stock():
    """A heap where a wall came down: bricks, beams and a burnt barrel."""
    r = random.Random(77)
    p = [box((1.3, 1.3, 0.3), (0, 0, 0.12), "Concrete", 0.09)]
    for i in range(80):
        level = r.random() ** 1.6
        spread = 0.55 * (1 - level * 0.7)
        p.append(box((0.24, 0.115, 0.072), (r.uniform(-spread, spread), r.uniform(-spread, spread), 0.28 + level * 0.75),
                     r.choice(("CityBrick", "CityBrick", "Concrete")), 0, (r.uniform(-0.5, 0.5), r.uniform(-0.5, 0.5), r.uniform(0, 3))))
    for a, b in (((-0.6, -0.3, 0.3), (0.35, 0.2, 1.25)), ((0.55, -0.45, 0.28), (-0.2, 0.4, 1.0))):
        p.append(rod(a, b, 0.055, "Wood", 5))
    p.append(cyl(0.23, 0.7, (0.4, 0.38, 0.55), "Rust", sides=14))
    p.append(box((0.8, 0.5, 0.08), (-0.1, -0.05, 0.75), "Concrete", 0.02, (0.35, -0.2, 0.5)))
    prop("city_stock", p)


def city_terminal():
    """A street power cabinet with a service screen."""
    p = [box((0.82, 0.62, 0.1), (0, 0, 0.05), "Concrete", 0.012), box((0.7, 0.5, 0.8), (0, 0.02, 0.5), "Corrugated", 0.03),
         box((0.76, 0.56, 0.05), (0, 0.02, 0.92), "DarkMetal", 0.012), box((0.012, 0.012, 0.74), (0, -0.234, 0.5), "CellDark", 0)]
    station(p, "DarkMetal", "CityPaint")
    for i in range(3):
        for j in range(3):
            p.append(box((0.05, 0.05, 0.015), (-0.07 + i * 0.07, -0.18 + j * 0.065, 0.955), "Chrome", 0.004))
    stripes(p, -0.3, 0.76, 0.6, -0.236, "Hazard", "CellDark", 8, 0.07)
    p.append(letters("CITY POWER", 0.07, (0, -0.24, 0.6), "CellDark", 0.003))
    for x in (-0.22, 0.22):
        p.append(box((0.03, 0.03, 0.09), (x * 0.25, -0.25, 0.42), "DarkMetal", 0.006))
    prop("city_terminal", p)


def city_litter():
    def extra(p, r):
        for _ in range(5):
            p.append(cyl(0.032, 0.12, (r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), 0.033),
                         r.choice(("Glass", "Red", "Chrome")), r.choice("XY"), sides=8))
        for _ in range(12):
            s = r.uniform(0.03, 0.1)
            p.append(box((s, s * 0.6, s * 0.3), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), s * 0.14),
                         r.choice(("CityBrick", "Concrete")), 0, (0, 0, r.uniform(0, 3))))
        for _ in range(8):
            p.append(box((0.07, 0.04, 0.004), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), 0.006), "DryLeaf", 0,
                         (0, 0, r.uniform(0, 3))))

    litter("city_litter", 79, extra)


def city_post():
    post_lamp("city", "DarkMetal", "DarkMetal")


def city_walllamp():
    wall_lamp("city", "DarkMetal")


def city_textures(folder):
    w, tall = 512, 1024
    # 20 rows of bricks on 3 m: 15 cm each, a little more than a real brick so they read from afar.
    rows, cols = 24, 5
    n1, n2, n3 = t.fbm(w, tall, 4, 601), t.fbm(w, tall, 20, 602), t.fbm(w, tall, 120, 603)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    row = (np.arange(tall) * rows // tall)
    shift = (row % 2) * (w // (cols * 2))
    xs = np.arange(w)[None, :] + shift[:, None]
    mortar = ((xs % (w / cols)) < 5) | ((np.arange(tall) % (tall / rows)) < 5)[:, None]
    brick = (xs // (w / cols)).astype(int) % cols + row[:, None] * cols
    tone = np.random.default_rng(605).uniform(0.7, 1.25, rows * cols + cols)[brick]
    rgb = t.flat(w, tall, (0.36, 0.15, 0.09)) * (tone * (0.85 + 0.3 * n2))[..., None]
    rgb = np.where(mortar[..., None], t.flat(w, tall, (0.36, 0.32, 0.27)) * (0.8 + 0.4 * n3)[..., None], rgb)
    rgb = t.mix(rgb, (0.1, 0.07, 0.05), t.smooth(0.52, 0.78, n1) * 0.65)
    rgb = t.mix(rgb, (0.09, 0.08, 0.06), t.smooth(0.2, 0.0, v) * 0.7)
    rgb *= (0.9 + 0.2 * n3)[..., None]
    t.save(folder, "city_wall_color", rgb)
    t.save(folder, "city_wall_normal", t.normal_from_height(np.where(mortar, 0.0, 0.6) + n3 * 0.1, 2.4))

    s = 1024
    n1, n2, n3 = t.fbm(s, s, 4, 621), t.fbm(s, s, 20, 622), t.fbm(s, s, 200, 623)
    rgb = t.flat(s, s, (0.17, 0.17, 0.18)) * (0.8 + 0.4 * n2)[..., None]
    rgb = rgb * (0.65 + 0.7 * n3)[..., None]
    cracks = (np.abs(t.fbm(s, s, 4, 626) - 0.5) < 0.005) & (t.fbm(s, s, 3, 627) > 0.45)
    rgb = np.where(cracks[..., None], rgb * 0.35, rgb)
    rgb = t.mix(rgb, (0.07, 0.07, 0.08), t.smooth(0.56, 0.75, n1) * 0.8)
    t.save(folder, "city_floor_color", rgb)
    t.save(folder, "city_floor_normal", t.normal_from_height(np.where(cracks, 0.0, 0.5) + n3 * 0.25, 2.0))


# ---- Giant Bunker ------------------------------------------------------------------------------------

def bunker_frame(p):
    for x in (-0.7, 0.7):
        p.append(box((0.1, 0.1, 2.95), (x, -0.05, 1.475), "BunkerSteel", 0.012))
        for z in (0.2, 0.9, 1.6, 2.3):
            p.append(cyl(0.022, 0.02, (x, -0.105, z), "DarkMetal", "Y", sides=8))
    p.append(box((1.5, 0.11, 0.14), (0, -0.055, 2.88), "BunkerSteel", 0.012))


def wheel(p, at, radius, mat="Red"):
    x, y, z = at
    for k in range(10):
        a, b = k / 10 * math.tau, (k + 1) / 10 * math.tau
        p.append(rod((x + math.cos(a) * radius, y, z + math.sin(a) * radius),
                     (x + math.cos(b) * radius, y, z + math.sin(b) * radius), radius * 0.11, mat, 6))
    for k in range(4):
        a = k / 4 * math.tau + 0.4
        p.append(rod((x, y, z), (x + math.cos(a) * radius, y, z + math.sin(a) * radius), radius * 0.07, mat, 6))
    p.append(cyl(radius * 0.18, 0.06, (x, y + 0.02, z), "DarkMetal", "Y", sides=8))


def bunker_blastdoor():
    p = []
    bunker_frame(p)
    p.append(box((1.24, 0.06, 2.4), (0, -0.03, 1.2), "BunkerSteel", 0.012))
    p.append(box((0.96, 0.06, 2.1), (0, -0.075, 1.15), "BunkerPaint", 0.09))
    wheel(p, (0, -0.15, 1.25), 0.22, "Chrome")
    for z in (0.35, 1.95):
        p.append(box((0.9, 0.025, 0.09), (0, -0.115, z), "DarkMetal", 0.006))
    stripes(p, -0.62, 2.5, 1.24, -0.075, "Hazard", "CellDark", 10, 0.14)
    p.append(letters("SECTOR 4", 0.13, (0, -0.11, 1.68), "Paper", 0.004))
    prop("bunker_blastdoor", p)


def bunker_pipes():
    p = []
    bunker_frame(p)
    for x, radius, mat in ((-0.4, 0.09, "Rust"), (-0.14, 0.055, "BunkerPaint"), (0.04, 0.055, "Red"), (0.38, 0.11, "BunkerSteel")):
        p.append(cyl(radius, 2.85, (x, -0.13, 1.43), mat, sides=10))
        for z in (0.25, 1.9, 2.65):
            p.append(cyl(radius + 0.018, 0.06, (x, -0.13, z), "DarkMetal", sides=10))
    wheel(p, (-0.4, -0.28, 1.35), 0.15)
    p.append(cyl(0.02, 0.12, (-0.4, -0.24, 1.35), "DarkMetal", "Y", sides=6))
    p.append(cyl(0.11, 0.05, (0.04, -0.21, 1.7), "Chrome", "Y", sides=14))
    p.append(cyl(0.09, 0.012, (0.04, -0.24, 1.7), "Paper", "Y", sides=14))
    p.append(box((0.012, 0.004, 0.09), (0.06, -0.249, 1.72), "Red", 0, (0, 0.8, 0)))
    prop("bunker_pipes", p)


def bunker_fan():
    p = []
    bunker_frame(p)
    p.append(box((1.16, 0.06, 1.16), (0, -0.03, 1.7), "BunkerSteel", 0.02))
    p.append(cyl(0.5, 0.02, (0, -0.062, 1.7), "CellDark", "Y", sides=24))
    for k in range(5):
        a = k / 5 * math.tau
        p.append(box((0.4, 0.015, 0.17), (math.cos(a) * 0.24, -0.082, 1.7 + math.sin(a) * 0.24), "DarkMetal", 0.006, (0, -a + 0.25, 0)))
    p.append(cyl(0.1, 0.06, (0, -0.1, 1.7), "Rust", "Y", sides=12))
    for i in range(9):
        z = 1.22 + i * 0.12
        half = math.sqrt(max(0.0, 0.26 - (z - 1.7) ** 2))
        p.append(rod((-half, -0.13, z), (half, -0.13, z), 0.008, "Chrome", 5))
    for i in range(6):
        p.append(box((1.0, 0.05, 0.045), (0, -0.035, 0.25 + i * 0.1), "BunkerSteel", 0, (0.5, 0, 0)))
    prop("bunker_fan", p)


def bunker_board():
    """A map table's chart on the wall, with a red phone."""
    r = random.Random(81)
    p = []
    bunker_frame(p)
    p.append(box((1.12, 0.03, 0.82), (-0.04, -0.015, 1.65), "Paper", 0.006))
    for _ in range(16):
        p.append(box((r.uniform(0.08, 0.34), 0.004, 0.012), (r.uniform(-0.42, 0.34), -0.033, r.uniform(1.32, 1.98)),
                     r.choice(("BookGreen", "BookBlue", "CellDark")), 0, (0, r.uniform(-1.4, 1.4), 0)))
    for _ in range(9):
        p.append(ball(0.022, (r.uniform(-0.48, 0.4), -0.04, r.uniform(1.34, 1.96)), "Red", sides=8))
    p.append(letters("DAY 211", 0.12, (-0.04, -0.034, 2.2), "Red", 0.004))
    p.append(box((0.2, 0.07, 0.28), (0.35, -0.07, 0.95), "Red", 0.02))
    p.append(box((0.06, 0.06, 0.3), (0.35, -0.13, 0.96), "Red", 0.024))
    for i in range(8):
        p.append(cyl(0.012, 0.05, (0.35 + math.sin(i * 1.9) * 0.03, -0.1, 0.78 - i * 0.045), "CellDark", sides=6))
    prop("bunker_board", p)


def bunker_cabinet():
    p = []
    bunker_frame(p)
    for x in (-0.32, 0.32):
        p.append(box((0.6, 0.14, 1.9), (x, -0.07, 0.98), "BunkerPaint", 0.012))
        for z in (1.7, 1.62, 1.54):
            p.append(box((0.34, 0.006, 0.025), (x, -0.142, z), "CellDark", 0))
        p.append(box((0.03, 0.03, 0.16), (x - math.copysign(0.2, x), -0.155, 1.05), "Chrome", 0.006))
        sheet(p, x, -0.143, 1.33, 0.2, 0.09, "Paper")
    p.append(letters("MEDICAL", 0.06, (-0.32, -0.148, 1.33), "Red", 0.003))
    p.append(letters("RATIONS", 0.06, (0.32, -0.148, 1.33), "CellDark", 0.003))
    prop("bunker_cabinet", p)


def bunker_bunk():
    p = []
    for x in (-0.7, 0.7):
        for y in (-0.28, 0.28):
            p.append(box((0.06, 0.06, 1.75), (x, y, 0.875), "BunkerSteel", 0.008))
    for z in (0.3, 0.85, 1.4):
        p.append(box((1.36, 0.58, 0.05), (0, 0, z), "BunkerSteel", 0.008))
        p.append(box((1.32, 0.52, 0.09), (0, 0, z + 0.07), "Canvas", 0.03))
        p.append(box((0.62, 0.55, 0.1), (0.3, 0, z + 0.075), "Olive", 0.025))
        p.append(box((0.26, 0.38, 0.07), (-0.5, 0, z + 0.14), "Sheet", 0.028))
    prop("bunker_bunk", p)


def bunker_generator():
    p = [box((1.2, 0.58, 0.1), (0, 0, 0.1), "DarkMetal", 0.012), box((0.7, 0.5, 0.55), (-0.2, 0, 0.45), "BunkerPaint", 0.07),
         cyl(0.24, 0.42, (0.37, 0, 0.4), "BunkerSteel", "X", sides=16), cyl(0.27, 0.05, (0.2, 0, 0.4), "DarkMetal", "X", sides=16),
         cyl(0.18, 0.28, (-0.3, 0, 0.84), "Rust", "X", sides=12), cyl(0.045, 0.5, (0.02, 0.1, 0.95), "DarkMetal", sides=8)]
    for i in range(7):
        p.append(box((0.035, 0.012, 0.34), (-0.46 + i * 0.07, -0.256, 0.45), "CellDark", 0))
    p.append(box((0.24, 0.03, 0.18), (0.37, -0.25, 0.55), "Hazard", 0.006))
    for x, mat in ((0.31, "LedRed"), (0.43, "LedGreen")):
        p.append(box((0.035, 0.012, 0.035), (x, -0.27, 0.56), mat, 0))
    prop("bunker_generator", p)


def bunker_shelf():
    r = random.Random(83)
    p = []
    for x in (-0.6, 0.6):
        for y in (-0.18, 0.18):
            p.append(box((0.04, 0.04, 1.7), (x, y, 0.85), "DarkMetal", 0))
    for z in (0.2, 0.68, 1.16, 1.64):
        p.append(box((1.24, 0.4, 0.03), (0, 0, z), "BunkerSteel", 0.006))
        if z > 1.5:
            continue
        x = -0.5
        while x < 0.5:
            if r.random() < 0.25:
                x += 0.16
            elif r.random() < 0.6:
                p.append(cyl(0.065, 0.17, (x, r.uniform(-0.06, 0.06), z + 0.1), r.choice(("Chrome", "Rust", "Red")), sides=10))
                x += 0.15
            else:
                p.append(box((0.24, 0.3, 0.2), (x + 0.05, 0, z + 0.115), r.choice(("Cardboard", "Olive")), 0.012))
                x += 0.28
    prop("bunker_shelf", p)


def bunker_barrels():
    p = []
    for x, y, mat in ((-0.26, 0.04, "BunkerPaint"), (0.27, -0.03, "Rust")):
        p.append(cyl(0.25, 0.88, (x, y, 0.44), mat, sides=16))
        for z in (0.03, 0.3, 0.58, 0.86):
            p.append(cyl(0.263, 0.035, (x, y, z), "DarkMetal", sides=16))
    p.append(letters("H2O", 0.12, (-0.26, -0.222, 0.44), "Paper", 0.004))
    prop("bunker_barrels", p)


def bunker_cylinders():
    p = [box((0.9, 0.36, 0.06), (0, 0, 0.03), "DarkMetal", 0.008)]
    for x, mat in ((-0.28, "Red"), (0.0, "BunkerSteel"), (0.28, "Hazard")):
        p.append(cyl(0.12, 1.05, (x, 0, 0.58), mat, sides=14))
        p.append(ball(0.12, (x, 0, 1.1), mat, (1, 1, 0.65), sides=14))
        p.append(cyl(0.03, 0.12, (x, 0, 1.22), "Chrome", sides=8))
        p.append(cyl(0.055, 0.025, (x, 0, 1.28), "DarkMetal", sides=8))
    p.append(rod((-0.42, -0.14, 0.75), (0.42, -0.14, 0.75), 0.012, "Chrome", 6))
    prop("bunker_cylinders", p)


def bunker_stock():
    """Sacks of grain and ration crates."""
    r = random.Random(85)
    p = []
    for x, y, yaw in ((-0.3, -0.3, 0.1), (0.32, -0.32, -0.2), (-0.32, 0.3, -0.1), (0.3, 0.3, 0.15)):
        p.append(box((0.58, 0.58, 0.44), (x, y, 0.22), "Cardboard", 0.012, (0, 0, yaw)))
        p.append(box((0.12, 0.6, 0.012), (x, y, 0.445), "Tape", 0, (0, 0, yaw)))
    for i, (x, y, z) in enumerate(((-0.22, 0.0, 0.56), (0.28, 0.04, 0.56), (0.02, -0.05, 0.8), (0.0, 0.08, 1.02))):
        p.append(box((0.62, 0.42, 0.26), (x, y, z), "Sandbag", 0.11, (r.uniform(-0.08, 0.08), r.uniform(-0.1, 0.1), i * 1.1)))
    prop("bunker_stock", p)


def bunker_terminal():
    """A cold war console full of dials."""
    r = random.Random(87)
    p = [box((0.84, 0.62, 0.78), (0, 0.02, 0.39), "BunkerPaint", 0.04), box((0.86, 0.64, 0.08), (0, 0.02, 0.82), "BunkerSteel", 0.02),
         box((0.7, 0.012, 0.3), (0, -0.294, 0.55), "BunkerSteel", 0.006)]
    station(p, "DarkMetal", "BunkerSteel")
    for i in range(4):
        x = -0.24 + i * 0.16
        p.append(cyl(0.055, 0.025, (x, -0.305, 0.6), "Paper", "Y", sides=14))
        p.append(box((0.008, 0.004, 0.045), (x + 0.01, -0.321, 0.615), "Red", 0, (0, r.uniform(-1, 1), 0)))
        p.append(box((0.025, 0.03, 0.06), (x, -0.31, 0.46), "Chrome", 0.006, (r.choice((-0.5, 0.5)), 0, 0)))
    for i in range(9):
        for j in range(2):
            p.append(box((0.035, 0.035, 0.025), (-0.24 + i * 0.06, -0.22 + j * 0.07, 0.87),
                         r.choice(("LedRed", "LedGreen", "Chrome", "Chrome", "CellDark")), 0))
    stripes(p, -0.35, 0.12, 0.7, -0.294, "Hazard", "CellDark", 8, 0.08)
    prop("bunker_terminal", p)


def bunker_hang():
    """A cable tray under the ceiling with a caged red lamp."""
    r = random.Random(89)
    p = [box((1.5, 0.42, 0.02), (0, 0, -0.24), "DarkMetal", 0)]
    for y in (-0.2, 0.2):
        p.append(box((1.5, 0.02, 0.09), (0, y, -0.2), "DarkMetal", 0))
    for x in (-0.55, 0.55):
        p.append(rod((x, -0.2, 0), (x, -0.2, -0.2), 0.012, "DarkMetal", 5))
        p.append(rod((x, 0.2, 0), (x, 0.2, -0.2), 0.012, "DarkMetal", 5))
    for i in range(5):
        p.append(cyl(0.026, 1.5, (0, -0.13 + i * 0.064, -0.205 + r.uniform(0, 0.02)), r.choice(("Rubber", "Rubber", "Red", "Hazard")), "X", sides=6))
    p.append(cyl(0.07, 0.1, (0, 0, -0.31), "LedRed", sides=10))
    p.append(cyl(0.085, 0.015, (0, 0, -0.37), "DarkMetal", sides=10))
    prop("bunker_hang", p)


def bunker_litter():
    def extra(p, r):
        for _ in range(7):
            p.append(cyl(0.045, 0.1, (r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), 0.046),
                         r.choice(("Chrome", "Rust")), r.choice("XY"), sides=8))
        for _ in range(10):
            s = r.uniform(0.02, 0.08)
            p.append(box((s, s * 0.7, s * 0.4), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), s * 0.18), "Concrete", 0,
                         (0, 0, r.uniform(0, 3))))
        p.append(cyl(r.uniform(0.2, 0.3), 0.003, (0.1, -0.2, 0.002), "CellDark", sides=16))

    litter("bunker_litter", 91, extra)


def bunker_textures(folder):
    w, tall = 512, 1024
    n1, n2, n3 = t.fbm(w, tall, 4, 701), t.fbm(w, tall, 18, 702), t.fbm(w, tall, 130, 703)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    joints = t.grout_lines(w, tall, 1, 3, 3.0)
    rgb = t.flat(w, tall, (0.34, 0.36, 0.31)) * (0.82 + 0.34 * n2)[..., None]
    band = (v > 0.4) & (v < 0.46)
    rgb = np.where(band[..., None], t.flat(w, tall, (0.55, 0.34, 0.05)) * (0.7 + 0.5 * n2)[..., None], rgb)
    rgb = t.mix(rgb, (0.08, 0.08, 0.07), joints.astype(float))
    x = np.arange(w)[None, :] * np.ones((tall, 1))
    holes = (((x % (w / 2) - w / 4) ** 2 + ((np.arange(tall)[:, None] % (tall / 6)) - tall / 12) ** 2) < 90)
    rgb = np.where(holes[..., None], rgb * 0.4, rgb)
    streak = t.noise(w, 8, 26, 709)[0:1, :] * t.noise(w, tall, 10, 711)
    rgb = t.mix(rgb, (0.19, 0.1, 0.04), t.smooth(0.34, 0.66, streak) * t.smooth(0.3, 1.0, v) * 0.85)
    rgb = t.mix(rgb, (0.08, 0.1, 0.07), t.smooth(0.3, 0.0, v) * t.smooth(0.35, 0.7, n1) * 0.9)
    rgb *= (0.88 + 0.24 * n3)[..., None]
    t.save(folder, "bunker_wall_color", rgb)
    t.save(folder, "bunker_wall_normal", t.normal_from_height(np.where(joints | holes, 0.0, 0.5) + n3 * 0.1, 2.2))

    s = 1024
    n1, n2, n3 = t.fbm(s, s, 5, 721), t.fbm(s, s, 22, 722), t.fbm(s, s, 160, 723)
    joints = t.grout_lines(s, s, 2, 2, 3)
    rgb = t.flat(s, s, (0.24, 0.25, 0.23)) * (0.82 + 0.34 * n2)[..., None]
    rgb = t.mix(rgb, (0.1, 0.09, 0.07), t.smooth(0.52, 0.76, n1) * 0.8)
    rgb = t.mix(rgb, (0.07, 0.07, 0.06), joints.astype(float))
    rgb *= (0.84 + 0.32 * n3)[..., None]
    t.save(folder, "bunker_floor_color", rgb)
    t.save(folder, "bunker_floor_normal", t.normal_from_height(np.where(joints, 0.0, 0.5) + n3 * 0.07, 1.8))

    s = 512
    n1, n3 = t.fbm(s, s, 4, 741), t.fbm(s, s, 90, 743)
    ribs = (np.arange(s) % (s // 4)) < s // 16
    rgb = t.flat(s, s, (0.28, 0.29, 0.26)) * (0.86 + 0.28 * n3)[..., None]
    rgb = np.where(ribs[None, :, None], rgb * 0.55, rgb)
    rgb = t.mix(rgb, (0.2, 0.11, 0.04), t.smooth(0.55, 0.8, n1) * 0.8)
    t.save(folder, "bunker_ceiling_color", rgb)
    t.save(folder, "bunker_ceiling_normal", t.normal_from_height(np.where(ribs[None, :], 0.9, 0.4) * np.ones((s, 1)) + n3 * 0.1, 2.0))


THEMES = {
    "base": (base_textures, (base_sandbag_wall, base_corrugated, base_tent, base_fence, base_cot, base_ammo, base_jerrycans,
                             base_rack, base_bags, base_barrel, base_stock, base_terminal, base_litter, base_post,
                             base_walllamp)),
    "city": (city_textures, (city_door, city_window, city_shutter, city_plain, city_dumpster, city_hydrant, city_bench,
                             city_barrier, city_tires, city_mailbox, city_stock, city_terminal, city_litter, city_post,
                             city_walllamp)),
    "bunker": (bunker_textures, (bunker_blastdoor, bunker_pipes, bunker_fan, bunker_board, bunker_cabinet, bunker_bunk,
                                 bunker_generator, bunker_shelf, bunker_barrels, bunker_cylinders, bunker_stock,
                                 bunker_terminal, bunker_hang, bunker_litter)),
}


def main():
    import bpy
    wanted = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else list(THEMES)
    for theme in wanted:
        textures, models = THEMES[theme]
        h.fresh()
        textures(os.path.join(h.SOURCES, "textures"))
        for make in models:
            make()
        for col in bpy.data.collections:
            for o in col.objects:
                o.data.calc_loop_triangles()
                print(f"[themes] {o.name}: {len(o.data.loop_triangles)} triangles")
        h.save(theme + "_props.blend")
    print("[themes] done")


if __name__ == "__main__":
    main()
