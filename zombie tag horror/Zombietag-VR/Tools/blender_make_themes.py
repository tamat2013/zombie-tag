# Builds map themes in Blender: Art/Blender/<theme>_props.blend and the theme's textures. VR only.
# Run:  blender --background --python Tools/blender_make_themes.py            (or: ... -- lab prison)
# Then: blender --background --python Tools/blender_export.py -- lab_props.blend prison_props.blend school_props.blend
# Same conventions as blender_make_hospital.py: meters, Z up, models face -Y; things on a wall have their origin on
# the floor at the wall surface and stand out toward -Y. Every theme has the same set: wall pieces one 1.5 m tile wide,
# free standing furniture, <theme>_stock (fills a crate tile), <theme>_terminal (the task station, which shares
# console_screen), <theme>_litter, and <theme>_hang (origin on the ceiling).
import math
import os
import random
import sys

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import blender_make_hospital as h  # noqa: E402
import blender_make_mall as mall  # noqa: E402
import make_textures as t  # noqa: E402

h.COLORS.update({
    # lab
    "LabWhite": (0.68, 0.72, 0.74), "LabSteel": (0.4, 0.44, 0.47), "LabDark": (0.02, 0.03, 0.035),
    "LabTeal": (0.03, 0.25, 0.27), "Specimen": (0.1, 0.8, 0.3), "SpecimenBody": (0.02, 0.1, 0.05),
    "LedRed": (1.0, 0.08, 0.05), "LedGreen": (0.1, 1.0, 0.3), "LedBlue": (0.1, 0.5, 1.0),
    # prison
    "Concrete": (0.32, 0.31, 0.29), "Bars": (0.09, 0.1, 0.11), "Rust": (0.28, 0.1, 0.04),
    "Orange": (0.75, 0.22, 0.02), "CellDark": (0.015, 0.013, 0.012),
    # school
    "LockerBlue": (0.05, 0.14, 0.26), "Chalkboard": (0.015, 0.06, 0.04), "Chalk": (0.75, 0.75, 0.72),
    "Cork": (0.4, 0.24, 0.1), "BookRed": (0.4, 0.04, 0.04), "BookGreen": (0.04, 0.22, 0.09),
    "BookBlue": (0.04, 0.09, 0.3), "NightGlass": (0.012, 0.025, 0.055),
})

box, cyl, ball, prop = h.box, h.cyl, h.ball, h.prop
rod, letters = mall.rod, mall.letters


def sheet(p, x, y, z, w, height, mat, tilt=0.0):
    """A thin flat thing facing -Y: a poster, a note, a plate."""
    p.append(box((w, 0.004, height), (x, y, z), mat, 0, (0, tilt, 0)))


def bars(p, x0, x1, z0, z1, y, step=0.13, radius=0.016, mat="Bars"):
    x = x0
    while x <= x1 + 1e-4:
        p.append(cyl(radius, z1 - z0, (x, y, (z0 + z1) / 2), mat, sides=6))
        x += step
    for z in (z0 + 0.04, (z0 + z1) / 2, z1 - 0.04):
        p.append(box((x1 - x0 + 0.06, 0.04, 0.05), ((x0 + x1) / 2, y, z), mat, 0))


def paper_litter(name, seed, extra):
    r = random.Random(seed)
    p = []
    for _ in range(10):
        p.append(box((0.15, 0.21, 0.002), (r.uniform(-0.65, 0.65), r.uniform(-0.65, 0.65), 0.003 + r.random() * 0.006),
                     "Paper", 0, (0, 0, r.uniform(0, math.tau))))
    extra(p, r)
    prop(name, p)


# ---- Secret Lab --------------------------------------------------------------------------------------

def lab_trim(p):
    """Steel edges of one wall bay, with a teal strip above."""
    for x in (-0.72, 0.72):
        p.append(box((0.06, 0.07, 2.5), (x, -0.035, 1.25), "LabSteel", 0))
    p.append(box((1.5, 0.09, 0.14), (0, -0.045, 2.55), "LabSteel", 0.012))
    p.append(box((1.5, 0.08, 0.12), (0, -0.04, 0.06), "LabDark", 0))
    p.append(box((1.38, 0.02, 0.03), (0, -0.095, 2.55), "LedBlue", 0))


def lab_window():
    """An observation window into a dark room."""
    p = []
    lab_trim(p)
    p.append(box((1.3, 0.012, 1.2), (0, -0.008, 1.55), "LabDark", 0))
    for z in (0.93, 2.17):
        p.append(box((1.38, 0.1, 0.07), (0, -0.05, z), "LabWhite", 0.01))
    for x in (-0.66, 0.66):
        p.append(box((0.07, 0.1, 1.2), (x, -0.05, 1.55), "LabWhite", 0.01))
    # What is left inside: a table, a tipped lamp, a scrawled count on the glass.
    p.append(box((0.5, 0.02, 0.05), (-0.2, -0.016, 1.2), "LabSteel", 0))
    p.append(box((0.2, 0.02, 0.07), (0.3, -0.016, 1.45), "LabSteel", 0, (0, 0.6, 0)))
    for i in range(4):
        p.append(box((0.012, 0.004, 0.2), (0.14 + i * 0.05, -0.02, 1.85), "Red", 0, (0, 0.08, 0)))
    p.append(box((0.24, 0.004, 0.012), (0.215, -0.024, 1.85), "Red", 0, (0, -0.5, 0)))
    p.append(box((1.0, 0.04, 0.32), (0, -0.02, 0.5), "LabWhite", 0.01))
    p.append(letters("LAB 7", 0.14, (0, -0.045, 0.5), "LabTeal", 0.004))
    prop("lab_window", p)


def lab_pod():
    """A specimen tank sunk into the wall, something still floating in it."""
    p = []
    lab_trim(p)
    p.append(box((0.78, 0.016, 1.7), (0, -0.01, 1.3), "Specimen", 0))
    p.append(ball(0.12, (0.02, -0.03, 1.82), "SpecimenBody", (1, 0.4, 1.15), sides=10))
    p.append(ball(0.17, (0, -0.03, 1.45), "SpecimenBody", (1, 0.35, 1.5), sides=10))
    for x, tilt in ((-0.2, 0.35), (0.21, -0.2)):
        p.append(box((0.07, 0.03, 0.55), (x, -0.032, 1.36), "SpecimenBody", 0.012, (0, tilt, 0)))
    for x, tilt in ((-0.08, 0.08), (0.1, -0.16)):
        p.append(box((0.09, 0.03, 0.55), (x, -0.032, 0.93), "SpecimenBody", 0.012, (0, tilt, 0)))
    r = random.Random(3)
    for _ in range(9):
        p.append(ball(r.uniform(0.01, 0.025), (r.uniform(-0.32, 0.32), -0.03, r.uniform(0.6, 2.05)), "Glass", sides=6))
    for x in (-0.46, 0.46):
        p.append(cyl(0.075, 1.8, (x, -0.075, 1.3), "LabSteel", sides=10))
    for z in (0.4, 2.2):
        p.append(box((1.05, 0.16, 0.18), (0, -0.08, z), "LabSteel", 0.025))
    p.append(box((0.3, 0.012, 0.08), (0, -0.165, 0.4), "Hazard", 0))
    p.append(letters("S-13", 0.06, (0, -0.175, 0.4), "LabDark", 0.002))
    prop("lab_pod", p)


def lab_panel():
    """A control cabinet full of little lights."""
    r = random.Random(6)
    p = []
    lab_trim(p)
    p.append(box((1.2, 0.09, 1.9), (0, -0.045, 1.15), "LabWhite", 0.015))
    for row in range(5):
        z = 0.45 + row * 0.3
        p.append(box((1.08, 0.02, 0.24), (0, -0.095, z), "LabSteel", 0))
        for i in range(10):
            if r.random() < 0.55:
                p.append(box((0.028, 0.012, 0.028), (-0.47 + i * 0.07, -0.11, z + 0.06), r.choice(
                    ("LedGreen", "LedGreen", "LedRed", "LedBlue", "LabDark")), 0))
        for i in range(4):
            p.append(cyl(0.032, 0.025, (-0.4 + i * 0.16, -0.112, z - 0.05), "DarkMetal", "Y", sides=8))
    p.append(box((0.34, 0.015, 0.22), (0.32, -0.112, 1.65), "LabDark", 0))
    for i in range(5):
        p.append(box((r.uniform(0.1, 0.26), 0.006, 0.014), (0.27, -0.122, 1.72 - i * 0.035), "LedGreen", 0))
    # A cable that has come loose.
    points = ((-0.42, -0.1, 2.1), (-0.5, -0.15, 1.5), (-0.38, -0.16, 0.9), (-0.52, -0.14, 0.3), (-0.45, -0.15, 0.05))
    for a, b in zip(points, points[1:]):
        p.append(rod(a, b, 0.018, "Rubber"))
    prop("lab_panel", p)


def lab_door():
    """A sealed airlock door with hazard stripes."""
    p = []
    lab_trim(p)
    p.append(box((1.2, 0.07, 2.3), (0, -0.035, 1.15), "LabSteel", 0.015))
    p.append(box((0.016, 0.012, 2.3), (0, -0.075, 1.15), "LabDark", 0))
    for x in (-0.3, 0.3):
        p.append(box((0.24, 0.02, 0.4), (x, -0.075, 1.7), "LabDark", 0.008))
        for z in (0.35, 0.9, 1.35, 2.1):
            p.append(box((0.5, 0.012, 0.02), (x, -0.075, z), "LabDark", 0))
    for i in range(10):
        p.append(box((0.07, 0.008, 0.15), (-0.54 + i * 0.12, -0.075, 0.18), "Hazard", 0, (0, 0.6, 0)))
    p.append(box((0.14, 0.05, 0.22), (0.52, -0.09, 1.15), "LabDark", 0.008))
    p.append(box((0.05, 0.012, 0.05), (0.52, -0.12, 1.21), "LedRed", 0))
    p.append(letters("BIOHAZARD", 0.1, (0, -0.085, 1.18), "Hazard", 0.006))
    prop("lab_door", p)


def lab_bench():
    r = random.Random(12)
    p = [box((1.3, 0.55, 0.05), (0, 0, 0.88), "LabDark", 0.008)]
    for x in (-0.6, 0.6):
        p.append(box((0.06, 0.5, 0.86), (x, 0, 0.43), "LabSteel", 0.008))
    p.append(box((1.14, 0.45, 0.03), (0, 0, 0.3), "LabSteel", 0))
    for _ in range(9):
        x, y = r.uniform(-0.52, 0.52), r.uniform(-0.18, 0.18)
        height = r.uniform(0.08, 0.2)
        p.append(cyl(0.035, height, (x, y, 0.905 + height / 2), "Glass", sides=8))
        p.append(cyl(0.03, height * 0.5, (x, y, 0.907 + height * 0.25), r.choice(("Specimen", "Fluid", "Hazard")), sides=8))
        p.append(cyl(0.014, 0.05, (x, y, 0.93 + height), "Glass", sides=6))
    p.append(box((0.16, 0.2, 0.04), (-0.35, 0.05, 0.92), "LabWhite", 0.008))
    p.append(rod((-0.35, 0.1, 0.94), (-0.35, 0.02, 1.2), 0.022, "LabWhite", 8))
    p.append(cyl(0.028, 0.1, (-0.35, 0.0, 1.2), "DarkMetal", sides=8))
    prop("lab_bench", p)


def lab_server():
    r = random.Random(14)
    p = [box((0.66, 0.5, 1.8), (0, 0, 0.9), "LabDark", 0.02)]
    for i in range(11):
        z = 0.2 + i * 0.145
        p.append(box((0.56, 0.015, 0.11), (0, -0.256, z), "LabSteel", 0))
        for j in range(5):
            if r.random() < 0.6:
                p.append(box((0.018, 0.008, 0.018), (-0.22 + j * 0.04, -0.267, z), r.choice(
                    ("LedGreen", "LedBlue", "LedRed")), 0))
        p.append(box((0.18, 0.008, 0.012), (0.14, -0.267, z), "LabDark", 0))
    prop("lab_server", p)


def lab_tank():
    """A free standing specimen cylinder."""
    p = [cyl(0.3, 0.22, (0, 0, 0.11), "LabSteel", sides=20), cyl(0.3, 0.18, (0, 0, 1.78), "LabSteel", sides=20),
         cyl(0.2, 0.06, (0, 0, 1.9), "LabDark", sides=16), cyl(0.24, 1.48, (0, 0, 0.96), "Specimen", sides=20),
         ball(0.11, (0, -0.225, 1.3), "SpecimenBody", (1, 0.6, 1.2), sides=10),
         ball(0.14, (0.02, -0.215, 0.95), "SpecimenBody", (1, 0.55, 1.7), sides=10),
         box((0.05, 0.03, 0.42), (-0.15, -0.205, 0.96), "SpecimenBody", 0.012, (0, 0.3, 0)),
         box((0.05, 0.03, 0.34), (0.14, -0.21, 1.1), "SpecimenBody", 0.012, (0, -0.75, 0))]
    for k in range(4):
        a = k / 4 * math.tau + 0.4
        p.append(cyl(0.018, 1.5, (math.cos(a) * 0.265, math.sin(a) * 0.265, 0.96), "LabSteel", sides=6))
    prop("lab_tank", p)


def lab_barrels():
    p = []
    for x, y, z in ((-0.24, 0.0, 0.0), (0.26, 0.05, 0.0)):
        p.append(cyl(0.23, 0.82, (x, y, z + 0.41), "Hazard", sides=16))
        for at in (0.04, 0.28, 0.55, 0.79):
            p.append(cyl(0.242, 0.035, (x, y, z + at), "DarkMetal", sides=16))
        p.append(box((0.2, 0.012, 0.18), (x, y - 0.232, z + 0.42), "LabDark", 0))
        p.append(letters("BIO", 0.08, (x, y - 0.242, z + 0.42), "Hazard", 0.003))
    p.append(cyl(0.16, 0.008, (0.1, -0.3, 0.005), "Specimen", sides=14))
    prop("lab_barrels", p)


def lab_trolley():
    r = random.Random(15)
    p = [box((0.8, 0.46, 0.035), (0, 0, z), "LabSteel", 0.008) for z in (0.28, 0.82)]
    for x in (-0.38, 0.38):
        for y in (-0.21, 0.21):
            p.append(rod((x, y, 0.08), (x, y, 0.92), 0.014, "Chrome", 8))
            p.append(ball(0.04, (x, y, 0.04), "Rubber", sides=8))
    for _ in range(10):
        p.append(box((r.uniform(0.1, 0.18), 0.014, 0.008), (r.uniform(-0.28, 0.28), r.uniform(-0.16, 0.16), 0.845),
                     "Chrome", 0, (0, 0, r.uniform(0, 3))))
    p.append(box((0.3, 0.26, 0.2), (0.1, 0, 0.4), "LabWhite", 0.015))
    prop("lab_trolley", p)


def lab_stock():
    """Sealed sample crates stacked on a pallet."""
    p = []

    def case(size, at, yaw):
        w, d, height = size
        p.append(box(size, at, "LabWhite", 0.03, (0, 0, yaw)))
        p.append(box((w + 0.012, d + 0.012, 0.045), (at[0], at[1], at[2] + height * 0.22), "LabSteel", 0, (0, 0, yaw)))
        front = (at[0] + math.sin(yaw) * (d / 2 + 0.005), at[1] - math.cos(yaw) * (d / 2 + 0.005), at[2] - height * 0.12)
        p.append(box((w * 0.35, 0.006, height * 0.3), front, "Hazard", 0, (0, 0, yaw)))

    case((0.8, 0.72, 0.56), (-0.22, 0.08, 0.28), 0.06)
    case((0.66, 0.6, 0.44), (-0.2, 0.1, 0.78), -0.12)
    case((0.44, 0.42, 0.34), (-0.18, 0.08, 1.17), 0.24)
    case((0.48, 0.48, 0.44), (0.38, -0.3, 0.22), -0.1)
    case((0.4, 0.4, 0.32), (0.37, 0.33, 0.16), 0.4)
    p.append(cyl(0.19, 0.62, (0.38, -0.3, 0.75), "LabTeal", sides=14))
    p.append(cyl(0.2, 0.035, (0.38, -0.3, 1.03), "DarkMetal", sides=14))
    prop("lab_stock", p)


def station_frame(p, post="DarkMetal", rim="DarkMetal"):
    """The monitor every task station shares the place of (console_screen sits in front of it)."""
    p.append(cyl(0.035, 0.45, (0, 0.08, 1.05), post))
    p.append(box((0.66, 0.08, 0.46), (0, 0.07, 1.36), rim, 0.02))


def lab_terminal():
    p = [box((0.8, 0.6, 0.08), (0, 0, 0.04), "LabDark", 0.012),
         box((0.62, 0.46, 0.76), (0, 0.03, 0.46), "LabWhite", 0.04),
         box((0.8, 0.62, 0.06), (0, 0, 0.87), "LabSteel", 0.015),
         box((0.5, 0.2, 0.025), (0, -0.18, 0.912), "LabDark", 0.006),
         box((0.5, 0.012, 0.03), (0, -0.205, 0.65), "LedBlue", 0)]
    station_frame(p, "LabSteel", "LabWhite")
    for i in range(8):
        for j in range(3):
            p.append(box((0.04, 0.04, 0.012), (-0.18 + i * 0.052, -0.23 + j * 0.05, 0.93), "LabWhite", 0))
    p.append(cyl(0.05, 0.2, (0.3, 0.14, 1.0), "Specimen", sides=10))
    p.append(cyl(0.056, 0.03, (0.3, 0.14, 1.11), "DarkMetal", sides=10))
    prop("lab_terminal", p)


def lab_hang():
    """A duct under the ceiling with a leaking joint."""
    p = [box((1.5, 0.34, 0.24), (0, 0, -0.3), "LabSteel", 0.02)]
    for x in (-0.55, 0.0, 0.55):
        p.append(box((0.06, 0.37, 0.27), (x, 0, -0.3), "DarkMetal", 0))
    for x in (-0.5, 0.5):
        p.append(rod((x, 0, 0), (x, 0, -0.2), 0.012, "DarkMetal", 6))
    for y in (-0.24, 0.24):
        p.append(cyl(0.035, 1.5, (0, y, -0.24), "LabTeal", "X", sides=8))
    p.append(ball(0.02, (0.02, 0, -0.45), "Specimen", (1, 1, 2.2), sides=8))
    prop("lab_hang", p)


def lab_litter():
    def extra(p, r):
        for _ in range(14):
            s = r.uniform(0.02, 0.07)
            p.append(box((s, s * 0.4, 0.005), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), 0.004), "Glass", 0,
                         (0, 0, r.uniform(0, math.tau))))
        for _ in range(3):
            p.append(cyl(r.uniform(0.06, 0.18), 0.004, (r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4), 0.002 + r.random() * 0.002),
                         "Specimen", sides=14))
        for _ in range(3):
            p.append(cyl(0.025, 0.14, (r.uniform(-0.5, 0.5), r.uniform(-0.5, 0.5), 0.027), "Glass",
                         r.choice("XY"), sides=8))

    paper_litter("lab_litter", 41, extra)


def lab_textures(folder):
    w, tall = 512, 1024
    n1, n2, n3 = t.fbm(w, tall, 4, 201), t.fbm(w, tall, 16, 202), t.fbm(w, tall, 96, 203)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    joints = t.grout_lines(w, tall, 2, 5, 2.0)
    rgb = t.flat(w, tall, (0.62, 0.67, 0.68)) * (0.93 + 0.1 * n2)[..., None]
    rgb = np.where((v < 0.3)[..., None], t.flat(w, tall, (0.3, 0.36, 0.39)) * (0.9 + 0.15 * n2)[..., None], rgb)
    rgb = np.where(((v > 0.56) & (v < 0.6))[..., None], t.flat(w, tall, (0.05, 0.36, 0.38)), rgb)
    rgb = t.mix(rgb, (0.2, 0.24, 0.26), joints.astype(float))
    streak = t.noise(w, 8, 40, 209)[0:1, :] * t.noise(w, tall, 10, 211)
    rgb = t.mix(rgb, (0.2, 0.22, 0.16), t.smooth(0.34, 0.66, streak) * t.smooth(0.35, 1.0, v) * 0.7)
    rgb = t.mix(rgb, (0.18, 0.2, 0.17), t.smooth(0.25, 0.0, v) * t.smooth(0.35, 0.7, n1) * 0.8)
    rgb *= (0.96 + 0.08 * n3)[..., None]
    t.save(folder, "lab_wall_color", rgb)
    t.save(folder, "lab_wall_normal", t.normal_from_height(np.where(joints, 0.0, 0.5) + n3 * 0.02, 2.0))

    s = 1024
    n1, n2, n3 = t.fbm(s, s, 5, 221), t.fbm(s, s, 20, 222), t.fbm(s, s, 128, 223)
    grout = t.grout_lines(s, s, 3, 3, 3)
    rgb = t.flat(s, s, (0.46, 0.5, 0.52)) * (0.9 + 0.16 * n2)[..., None]
    x = np.arange(s)
    drain = (np.abs(x - s / 2) < s * 0.09)
    slots = drain[None, :] & drain[:, None] & ((x % 28) < 12)[:, None]
    rgb = np.where((drain[None, :] & drain[:, None])[..., None], t.flat(s, s, (0.28, 0.3, 0.31)), rgb)
    rgb = np.where(slots[..., None], t.flat(s, s, (0.04, 0.05, 0.05)), rgb)
    rgb = t.mix(rgb, (0.17, 0.19, 0.2), grout.astype(float))
    rgb = t.mix(rgb, (0.17, 0.21, 0.13), t.smooth(0.56, 0.8, n1) * 0.7)
    rgb *= (0.93 + 0.14 * n3)[..., None]
    t.save(folder, "lab_floor_color", rgb)
    t.save(folder, "lab_floor_normal", t.normal_from_height(np.where(grout | slots, 0.0, 0.5) + n3 * 0.02, 1.8))

    s = 512
    n3 = t.fbm(s, s, 96, 243)
    grid = t.grout_lines(s, s, 2, 2, 6)
    rgb = t.flat(s, s, (0.52, 0.56, 0.58)) * (0.92 + 0.14 * n3)[..., None]
    rgb = t.mix(rgb, (0.26, 0.27, 0.2), t.smooth(0.55, 0.8, t.fbm(s, s, 4, 241)) * 0.8)
    rgb = np.where(grid[..., None], t.flat(s, s, (0.2, 0.23, 0.25)), rgb)
    t.save(folder, "lab_ceiling_color", rgb)
    t.save(folder, "lab_ceiling_normal", t.normal_from_height(np.where(grid, 0.8, 0.5) + n3 * 0.05, 1.6))


# ---- Max Security Prison -----------------------------------------------------------------------------

def concrete_posts(p):
    for x in (-0.68, 0.68):
        p.append(box((0.14, 0.16, 2.6), (x, -0.08, 1.3), "Concrete", 0.012))
    p.append(box((1.5, 0.17, 0.2), (0, -0.085, 2.6), "Concrete", 0.012))


def cell(name, ajar):
    r = random.Random(7 if ajar else 4)
    p = []
    concrete_posts(p)
    p.append(box((1.24, 0.012, 2.46), (0, -0.008, 1.25), "CellDark", 0))
    # A bunk and a blanket in the dark behind the bars.
    for z in (0.5, 1.35):
        p.append(box((0.8, 0.04, 0.07), (-0.18, -0.03, z), "Rust", 0))
        p.append(box((0.7, 0.045, 0.09), (-0.2, -0.032, z + 0.08), r.choice(("Sheet", "Orange")), 0.015))
    for i in range(6):
        p.append(box((0.012, 0.004, 0.14), (0.28 + i * 0.045, -0.018, 1.75), "Paper", 0))
    if ajar:
        bars(p, -0.58, -0.14, 0.05, 2.46, -0.11)
        bars(p, 0.12, 0.54, 0.12, 2.4, -0.15, 0.12)
        p.append(box((0.06, 0.07, 2.46), (-0.1, -0.11, 1.25), "Bars", 0))
    else:
        bars(p, -0.56, 0.56, 0.05, 2.46, -0.11, 0.14)
        p.append(box((0.18, 0.07, 0.24), (0.42, -0.12, 1.1), "Bars", 0.008))
        p.append(cyl(0.025, 0.02, (0.42, -0.165, 1.1), "Chrome", "Y", sides=8))
    p.append(box((0.3, 0.015, 0.13), (0, -0.175, 2.6), "Paper", 0))
    p.append(letters("C-%d" % (14 if ajar else 7), 0.09, (0, -0.187, 2.6), "CellDark", 0.003))
    prop(name, p)


def prison_door():
    """A solid steel door with a hatch, in a wall of its own."""
    p = []
    concrete_posts(p)
    p.append(box((1.24, 0.08, 2.46), (0, -0.04, 1.25), "Concrete", 0))
    p.append(box((0.94, 0.06, 2.16), (0, -0.1, 1.1), "DarkMetal", 0.012))
    p.append(box((0.36, 0.02, 0.2), (0, -0.14, 1.55), "CellDark", 0.004))
    bars(p, -0.13, 0.13, 1.46, 1.64, -0.155, 0.065, 0.008)
    p.append(box((0.4, 0.04, 0.07), (0, -0.145, 1.05), "Bars", 0.008))
    for z in (0.3, 1.95):
        for x in (-0.4, 0.4):
            p.append(cyl(0.025, 0.02, (x, -0.14, z), "Rust", "Y", sides=8))
        p.append(box((0.86, 0.02, 0.07), (0, -0.138, z), "Bars", 0))
    p.append(letters("SOLITARY", 0.11, (0, -0.134, 0.7), "Paper", 0.004))
    prop("prison_door", p)


def prison_pillar():
    p = [box((1.5, 0.08, 2.6), (0, -0.04, 1.3), "Concrete", 0), box((0.46, 0.17, 2.7), (0, -0.085, 1.35), "Concrete", 0.02)]
    for z in (0.25, 0.37):
        for i in range(7):
            p.append(box((0.07, 0.006, 0.09), (-0.18 + i * 0.06, -0.173, z), "Hazard" if i % 2 else "CellDark", 0))
    p.append(letters("B", 0.34, (0, -0.176, 1.75), "Orange", 0.006))
    # A caged lamp and a pipe.
    p.append(box((0.16, 0.05, 0.22), (-0.5, -0.1, 2.15), "Hazard", 0.02))
    bars(p, -0.57, -0.43, 2.02, 2.28, -0.13, 0.047, 0.006)
    p.append(cyl(0.04, 2.7, (0.52, -0.12, 1.35), "Rust", sides=8))
    for z in (0.5, 1.4, 2.3):
        p.append(cyl(0.055, 0.06, (0.52, -0.12, z), "Bars", sides=8))
    prop("prison_pillar", p)


def prison_bunk():
    p = []
    for x in (-0.72, 0.72):
        for y in (-0.3, 0.3):
            p.append(rod((x, y, 0), (x, y, 1.7), 0.024, "Bars", 8))
    for z in (0.34, 1.22):
        p.append(box((1.46, 0.62, 0.05), (0, 0, z), "Bars", 0.006))
        p.append(box((1.38, 0.56, 0.13), (0, 0, z + 0.09), "Sheet", 0.035))
        p.append(box((0.8, 0.585, 0.15), (0.26, 0, z + 0.092), "Orange", 0.025))
        p.append(box((0.3, 0.4, 0.09), (-0.5, 0, z + 0.19), "Paper", 0.035))
    for z in (0.55, 0.75, 0.95, 1.15):
        p.append(rod((0.76, -0.3, z), (0.76, 0.02, z), 0.014, "Bars", 6))
    prop("prison_bunk", p)


def prison_table():
    """A steel table bolted down, with fixed stools."""
    p = [cyl(0.34, 0.045, (0, 0, 0.74), "LabSteel", sides=18), cyl(0.07, 0.74, (0, 0, 0.37), "Bars", sides=10),
         cyl(0.18, 0.025, (0, 0, 0.012), "Bars", sides=12)]
    for k in range(4):
        a = k / 4 * math.tau + math.pi / 4
        x, y = math.cos(a) * 0.47, math.sin(a) * 0.47
        p.append(rod((0, 0, 0.2), (x, y, 0.2), 0.028, "Bars", 6))
        p.append(rod((x, y, 0.2), (x, y, 0.43), 0.028, "Bars", 6))
        p.append(cyl(0.13, 0.045, (x, y, 0.45), "LabSteel", sides=12))
    p.append(cyl(0.12, 0.02, (0.08, -0.05, 0.773), "Chrome", sides=12))
    p.append(cyl(0.045, 0.1, (-0.13, 0.08, 0.81), "Chrome", sides=8))
    prop("prison_table", p)


def prison_toilet():
    """A steel toilet and basin in one."""
    p = [box((0.6, 0.18, 1.05), (0, 0.16, 0.525), "LabSteel", 0.02),
         cyl(0.16, 0.4, (-0.1, -0.08, 0.2), "LabSteel", sides=14, radius2=0.2),
         cyl(0.215, 0.04, (-0.1, -0.08, 0.42), "Chrome", sides=16), cyl(0.15, 0.012, (-0.1, -0.08, 0.443), "CellDark", sides=16),
         box((0.34, 0.24, 0.12), (0.12, -0.02, 0.9), "LabSteel", 0.045),
         box((0.24, 0.16, 0.012), (0.12, -0.03, 0.962), "CellDark", 0.004),
         rod((0.12, 0.08, 0.96), (0.12, 0.0, 1.08), 0.014, "Chrome", 8),
         cyl(0.025, 0.02, (-0.16, 0.063, 0.76), "Chrome", "Y", sides=8)]
    prop("prison_toilet", p)


def prison_weights():
    """A weight bench with the bar still on it."""
    p = [box((1.1, 0.3, 0.09), (-0.05, 0, 0.45), "CellDark", 0.025)]
    for x in (-0.5, 0.42):
        p.append(box((0.07, 0.4, 0.05), (x, 0, 0.025), "Bars", 0.008))
        p.append(box((0.07, 0.07, 0.4), (x, 0, 0.22), "Bars", 0.008))
    for y in (-0.3, 0.3):
        p.append(rod((0.45, y, 0), (0.45, y, 1.0), 0.028, "Bars", 8))
    p.append(cyl(0.018, 1.0, (0.45, 0, 1.0), "Chrome", "Y", sides=8))
    for y in (-0.42, 0.42):
        for dy, radius in ((0, 0.17), (0.055 if y < 0 else -0.055, 0.13)):
            p.append(cyl(radius, 0.045, (0.45, y + dy, 1.0), "DarkMetal", "Y", sides=18))
    p.append(cyl(0.16, 0.05, (-0.55, -0.27, 0.025), "DarkMetal", sides=16))
    prop("prison_weights", p)


def prison_bench():
    p = [box((1.3, 0.34, 0.07), (0, 0, 0.45), "LabSteel", 0.012)]
    for x in (-0.55, 0.55):
        p.append(box((0.07, 0.26, 0.42), (x, 0, 0.21), "Bars", 0.008))
    p.append(box((0.36, 0.28, 0.07), (0.3, 0, 0.52), "Orange", 0.025, (0, 0, 0.2)))
    prop("prison_bench", p)


def prison_stock():
    """Laundry sacks and a cart of orange uniforms."""
    r = random.Random(19)
    p = []
    for x in (-0.55, 0.19):
        for y in (-0.42, 0.22):
            p.append(ball(0.07, (x + 0.02, y, 0.07), "Rubber", sides=8))
    p.append(box((0.9, 0.8, 0.62), (-0.18, -0.1, 0.45), "LabSteel", 0.03))
    for z in (0.18, 0.45, 0.74):
        p.append(box((0.94, 0.84, 0.035), (-0.18, -0.1, z), "Bars", 0))
    for _ in range(9):
        p.append(box((0.4, 0.34, 0.12), (-0.18 + r.uniform(-0.22, 0.22), -0.1 + r.uniform(-0.2, 0.2), 0.78 + r.uniform(0, 0.16)),
                     r.choice(("Orange", "Orange", "Sheet")), 0.045, (r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), r.uniform(0, 3))))
    for x, y, z, radius in ((0.42, 0.34, 0.26, 0.28), (0.45, -0.32, 0.24, 0.26), (0.36, 0.05, 0.62, 0.23),
                            (-0.4, 0.45, 0.22, 0.24)):
        p.append(ball(radius, (x, y, z), "Sheet", (1, 1, 1.05), sides=12))
        p.append(cyl(0.05, 0.1, (x, y, z + radius), "Sheet", sides=8, radius2=0.09))
    prop("prison_stock", p)


def prison_terminal():
    """The guard desk with its monitor."""
    p = [box((0.86, 0.66, 0.07), (0, 0, 0.86), "DarkMetal", 0.012),
         box((0.78, 0.5, 0.82), (0, 0.04, 0.41), "Concrete", 0.02),
         box((0.8, 0.012, 0.1), (0, -0.215, 0.62), "Hazard", 0),
         box((0.4, 0.18, 0.025), (0, -0.19, 0.91), "CellDark", 0.006)]
    station_frame(p, "Bars", "Bars")
    for i in range(7):
        for j in range(3):
            p.append(box((0.04, 0.038, 0.012), (-0.15 + i * 0.05, -0.235 + j * 0.047, 0.928), "LabSteel", 0))
    p.append(cyl(0.045, 0.11, (0.33, -0.14, 0.95), "Paper", sides=10))
    p.append(cyl(0.05, 0.06, (-0.33, 0.12, 0.925), "Red", sides=10))
    for k in range(5):
        a = k * 0.55 - 1.1
        p.append(box((0.014, 0.004, 0.1), (-0.28 + math.sin(a) * 0.05, -0.22, 0.43 - math.cos(a) * 0.05), "Chrome", 0, (0, -a, 0)))
    prop("prison_terminal", p)


def prison_hang():
    """A cell block sign on chains."""
    p = []
    for x in (-0.46, 0.46):
        for i in range(5):
            p.append(box((0.028, 0.008, 0.075) if i % 2 else (0.008, 0.028, 0.075), (x, 0, -0.035 - i * 0.065), "Bars", 0))
    p.append(box((1.1, 0.04, 0.3), (0, 0, -0.48), "DarkMetal", 0.008))
    for side, yaw in ((-1, 0), (1, math.pi)):
        o = letters("BLOCK C", 0.18, (0, side * 0.026, -0.48), "Paper", 0.006)
        o.rotation_euler = (math.pi / 2, 0, yaw)
        p.append(o)
    prop("prison_hang", p)


def prison_litter():
    def extra(p, r):
        for _ in range(3):
            x, y, a = r.uniform(-0.5, 0.5), r.uniform(-0.5, 0.5), r.uniform(0, 3)
            p.append(cyl(0.09, 0.012, (x, y, 0.008), "Chrome", sides=12))
            p.append(box((0.16, 0.018, 0.008), (x + math.cos(a) * 0.17, y + math.sin(a) * 0.17, 0.006), "Chrome", 0, (0, 0, a)))
        for _ in range(12):
            s = r.uniform(0.025, 0.09)
            p.append(box((s, s * 0.7, s * 0.4), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), s * 0.18), "Concrete", 0,
                         (r.uniform(-0.2, 0.2), r.uniform(-0.2, 0.2), r.uniform(0, 3))))
        p.append(box((0.5, 0.3, 0.025), (0.2, -0.3, 0.016), "Orange", 0.01, (0, 0, 0.8)))

    paper_litter("prison_litter", 43, extra)


def prison_textures(folder):
    w, tall = 512, 1024
    n1, n2, n3 = t.fbm(w, tall, 4, 301), t.fbm(w, tall, 20, 302), t.fbm(w, tall, 110, 303)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    rows, cols = 12, 3
    row = np.arange(tall) * rows // tall
    shift = (row % 2) * (w // (cols * 2))
    xs = (np.arange(w)[None, :] + shift[:, None]) % (w // cols)
    mortar = (xs < 4) | ((np.arange(tall) % (tall / rows)) < 4)[:, None]
    rgb = t.flat(w, tall, (0.46, 0.46, 0.42)) * (0.86 + 0.24 * n2)[..., None]
    rgb = np.where((v < 0.4)[..., None], t.flat(w, tall, (0.24, 0.3, 0.27)) * (0.86 + 0.24 * n2)[..., None], rgb)
    rgb = t.mix(rgb, (0.16, 0.15, 0.13), mortar.astype(float) * 0.9)
    streak = t.noise(w, 8, 34, 309)[0:1, :] * t.noise(w, tall, 10, 311)
    rgb = t.mix(rgb, (0.2, 0.11, 0.05), t.smooth(0.34, 0.66, streak) * t.smooth(0.4, 1.0, v) * 0.75)
    rgb = t.mix(rgb, (0.12, 0.1, 0.08), t.smooth(0.28, 0.0, v) * t.smooth(0.35, 0.7, n1) * 0.85)
    rgb *= (0.9 + 0.2 * n3)[..., None]
    t.save(folder, "prison_wall_color", rgb)
    t.save(folder, "prison_wall_normal", t.normal_from_height(np.where(mortar, 0.0, 0.6) + n3 * 0.12, 2.4))

    s = 1024
    n1, n2, n3 = t.fbm(s, s, 5, 321), t.fbm(s, s, 22, 322), t.fbm(s, s, 150, 323)
    joints = t.grout_lines(s, s, 1, 1, 4)
    rgb = t.flat(s, s, (0.34, 0.33, 0.3)) * (0.86 + 0.24 * n2)[..., None]
    rgb = t.mix(rgb, (0.14, 0.12, 0.09), t.smooth(0.5, 0.78, n1) * 0.75)
    cracks = (np.abs(t.fbm(s, s, 4, 326) - 0.5) < 0.004) & (t.fbm(s, s, 3, 327) > 0.5)
    rgb = t.mix(rgb, (0.07, 0.065, 0.055), (cracks | joints).astype(float) * 0.85)
    rgb *= (0.86 + 0.28 * n3)[..., None]
    t.save(folder, "prison_floor_color", rgb)
    t.save(folder, "prison_floor_normal", t.normal_from_height(np.where(cracks | joints, 0.0, 0.5) + n3 * 0.08, 2.0))

    s = 512
    n1, n3 = t.fbm(s, s, 4, 341), t.fbm(s, s, 90, 343)
    x = np.arange(s)
    beam = np.abs(x - s / 2) < s * 0.07
    rgb = t.flat(s, s, (0.36, 0.35, 0.32)) * (0.86 + 0.28 * n3)[..., None]
    rgb = np.where(beam[None, :, None], t.flat(s, s, (0.2, 0.19, 0.18)), rgb)
    rgb = t.mix(rgb, (0.22, 0.12, 0.05), t.smooth(0.55, 0.8, n1) * 0.8)
    t.save(folder, "prison_ceiling_color", rgb)
    t.save(folder, "prison_ceiling_normal", t.normal_from_height(np.where(beam[None, :], 0.9, 0.4) + n3 * 0.15, 2.0))


# ---- Haunted School ----------------------------------------------------------------------------------

def school_lockers():
    r = random.Random(22)
    p = []
    width = 0.37
    for i in range(4):
        x = -0.555 + i * width
        p.append(box((width - 0.015, 0.1, 1.85), (x, -0.05, 1.0), "LockerBlue", 0.01))
        if i == 2:  # one hangs open
            p.append(box((width - 0.06, 0.008, 1.72), (x, -0.104, 1.0), "CellDark", 0))
            for z in (0.75, 1.45):
                p.append(box((width - 0.07, 0.014, 0.025), (x, -0.108, z), "LockerBlue", 0))
            p.append(box((0.2, 0.02, 0.1), (x, -0.112, 0.82), "BookRed", 0.006))
            p.append(box((width - 0.03, 0.02, 1.78), (x + 0.17, -0.2, 1.0), "LockerBlue", 0.004, (0, 0, -1.15)))
        else:
            for k in range(5):
                p.append(box((width * 0.5, 0.006, 0.014), (x, -0.102, 1.72 - k * 0.04), "CellDark", 0))
            p.append(box((0.025, 0.025, 0.09), (x + 0.11, -0.11, 1.05), "Chrome", 0.004))
            p.append(letters(str(104 + i + r.randrange(3) * 10), 0.06, (x, -0.104, 1.45), "Chalk", 0.003))
    p.append(box((1.5, 0.12, 0.08), (0, -0.06, 0.04), "DarkMetal", 0))
    p.append(box((1.5, 0.12, 0.05), (0, -0.06, 1.95), "Wood", 0.008))
    prop("school_lockers", p)


def school_board():
    p = [box((1.36, 0.04, 1.0), (0, -0.02, 1.5), "Chalkboard", 0)]
    for z in (0.98, 2.02):
        p.append(box((1.44, 0.07, 0.06), (0, -0.035, z), "Wood", 0.008))
    for x in (-0.69, 0.69):
        p.append(box((0.06, 0.07, 1.04), (x, -0.035, 1.5), "Wood", 0.008))
    p.append(box((1.3, 0.1, 0.025), (0, -0.075, 0.96), "Wood", 0.006))
    for x in (-0.3, -0.18, 0.34):
        p.append(cyl(0.01, 0.08, (x, -0.09, 0.983), "Chalk", "X", sides=6))
    p.append(letters("THEY ARE", 0.14, (-0.05, -0.043, 1.78), "Chalk", 0.002, 0.05))
    p.append(letters("STILL HERE", 0.15, (0.04, -0.043, 1.55), "Chalk", 0.002, -0.07))
    p.append(letters("2+2=5", 0.09, (-0.4, -0.043, 1.18), "Chalk", 0.002, 0.12))
    for i in range(5):
        p.append(box((0.01, 0.003, 0.16), (0.3 + i * 0.045, -0.043, 1.22), "Chalk", 0, (0, 0.1, 0)))
    prop("school_board", p)


def school_door():
    p = []
    for x in (-0.55, 0.55):
        p.append(box((0.09, 0.1, 2.3), (x, -0.05, 1.15), "Wood", 0.01))
    p.append(box((1.19, 0.1, 0.1), (0, -0.05, 2.33), "Wood", 0.01))
    p.append(box((1.01, 0.05, 2.26), (0, -0.025, 1.13), "Wood", 0.006))
    p.append(box((0.5, 0.012, 0.62), (0, -0.056, 1.63), "NightGlass", 0))
    p.append(box((0.02, 0.02, 0.62), (0, -0.064, 1.63), "Wood", 0))
    p.append(box((0.5, 0.02, 0.02), (0, -0.064, 1.63), "Wood", 0))
    p.append(box((0.62, 0.012, 0.5), (0, -0.056, 0.6), "DarkMetal", 0))
    p.append(ball(0.035, (0.36, -0.085, 1.1), "Chrome", sides=10))
    p.append(box((0.34, 0.012, 0.13), (0, -0.056, 2.12), "Paper", 0))
    p.append(letters("ROOM 13", 0.07, (0, -0.066, 2.12), "CellDark", 0.003))
    # A small hand print.
    p.append(box((0.07, 0.003, 0.08), (-0.1, -0.064, 1.45), "Red", 0.001))
    for i in range(4):
        p.append(box((0.014, 0.003, 0.07), (-0.127 + i * 0.019, -0.064, 1.52), "Red", 0, (0, (i - 1.5) * 0.14, 0)))
    prop("school_door", p)


def school_notice():
    r = random.Random(27)
    p = [box((1.24, 0.03, 0.86), (0, -0.015, 1.52), "Cork", 0)]
    for z in (1.07, 1.97):
        p.append(box((1.3, 0.045, 0.04), (0, -0.022, z), "Wood", 0.006))
    for x in (-0.63, 0.63):
        p.append(box((0.04, 0.045, 0.9), (x, -0.022, 1.52), "Wood", 0.006))
    for i in range(7):
        x, z = -0.45 + (i % 4) * 0.3 + r.uniform(-0.03, 0.03), 1.7 - (i // 4) * 0.37 + r.uniform(-0.03, 0.03)
        tilt, y = r.uniform(-0.2, 0.2), -0.033 - i * 0.0008
        sheet(p, x, y, z, 0.22, 0.28, "Paper", tilt)
        ink = r.choice(("BookRed", "BookBlue", "CellDark", "BookGreen"))
        # A child's drawing: a stick figure.
        p.append(cyl(0.025, 0.004, (x, y - 0.004, z + 0.06), ink, "Y", sides=8))
        sheet(p, x, y - 0.004, z - 0.02, 0.01, 0.12, ink, tilt)
        sheet(p, x, y - 0.0045, z + 0.0, 0.1, 0.01, ink, tilt + r.uniform(-0.3, 0.3))
        for side in (-1, 1):
            sheet(p, x + side * 0.022, y - 0.004, z - 0.1, 0.01, 0.08, ink, side * -0.5)
        p.append(cyl(0.012, 0.012, (x, y - 0.008, z + 0.12), "Red", "Y", sides=6))
    p.append(letters("ART WEEK", 0.1, (0, -0.032, 2.07), "Chalk", 0.004))
    prop("school_notice", p)


def school_window():
    """A tall window onto the night, one pane boarded."""
    p = [box((1.14, 0.014, 1.3), (0, -0.008, 1.62), "NightGlass", 0)]
    for z in (0.95, 1.62, 2.3):
        p.append(box((1.24, 0.06, 0.06), (0, -0.03, z), "Chalk", 0.006))
    for x in (-0.59, 0.0, 0.59):
        p.append(box((0.06, 0.06, 1.36), (x, -0.03, 1.62), "Chalk", 0.006))
    p.append(box((1.36, 0.14, 0.05), (0, -0.07, 0.9), "Wood", 0.008))
    p.append(box((0.72, 0.03, 0.14), (-0.27, -0.075, 1.95), "Wood", 0.006, (0, 0.28, 0)))
    p.append(box((0.7, 0.03, 0.13), (-0.3, -0.078, 1.78), "Wood", 0.006, (0, -0.16, 0)))
    p.append(cyl(0.07, 0.004, (0.3, -0.018, 2.05), "Chalk", "Y", sides=16))  # the moon
    # A radiator under it.
    for i in range(12):
        p.append(box((0.055, 0.09, 0.52), (-0.42 + i * 0.077, -0.06, 0.45), "LabWhite", 0.012))
    prop("school_window", p)


def school_desk():
    """A pupil's desk with its chair."""
    p = [box((0.66, 0.46, 0.035), (0, -0.08, 0.72), "Wood", 0.008), box((0.6, 0.4, 0.09), (0, -0.08, 0.64), "LabSteel", 0.008)]
    for x in (-0.29, 0.29):
        for y in (-0.27, 0.11):
            p.append(rod((x, y, 0), (x, y, 0.66), 0.016, "Bars", 6))
    p.append(box((0.4, 0.38, 0.035), (0.05, 0.27, 0.44), "Wood", 0.01, (0, 0, 0.25)))
    p.append(box((0.4, 0.035, 0.24), (0.0, 0.47, 0.76), "Wood", 0.01, (0, 0, 0.25)))
    for x, y in ((-0.17, 0.1), (0.2, 0.1), (-0.17, 0.42), (0.2, 0.42)):
        cx, cy = 0.05 + x * math.cos(0.25) - (y - 0.27) * math.sin(0.25), 0.27 + x * math.sin(0.25) + (y - 0.27) * math.cos(0.25)
        p.append(rod((cx, cy, 0), (cx, cy, 0.43 if y < 0.3 else 0.86), 0.014, "Bars", 6))
    p.append(box((0.2, 0.27, 0.022), (-0.1, -0.1, 0.75), "Paper", 0, (0, 0, -0.3)))
    p.append(cyl(0.008, 0.16, (0.14, -0.14, 0.746), "Hazard", "X", sides=6))
    prop("school_desk", p)


def school_shelf():
    r = random.Random(29)
    p = []
    for x in (-0.55, 0.55):
        p.append(box((0.05, 0.34, 1.6), (x, 0, 0.8), "Wood", 0.008))
    p.append(box((1.1, 0.02, 1.6), (0, 0.16, 0.8), "Wood", 0))
    for level in range(4):
        z = 0.08 + level * 0.43
        p.append(box((1.06, 0.34, 0.035), (0, 0, z), "Wood", 0.006))
        x = -0.5
        while x < 0.46 and level < 3:
            w = r.uniform(0.035, 0.075)
            tall = r.uniform(0.2, 0.32)
            if r.random() < 0.82:
                tilt = 0.28 if r.random() < 0.1 else 0.0
                p.append(box((w, 0.22, tall), (x + w / 2, -0.01, z + 0.018 + tall / 2),
                             r.choice(("BookRed", "BookGreen", "BookBlue", "Paper")), 0, (0, tilt, 0)))
            x += w + 0.006
    p.append(box((1.18, 0.38, 0.05), (0, 0, 1.62), "Wood", 0.012))
    p.append(ball(0.09, (-0.25, 0, 1.75), "Paper", (1, 1.1, 1), sides=10))  # a skull from the science room
    for x in (-0.285, -0.215):
        p.append(ball(0.022, (x, -0.093, 1.76), "CellDark", sides=6))
    prop("school_shelf", p)


def school_teacher():
    """The teacher's desk with a globe and a pile of books."""
    p = [box((1.25, 0.62, 0.06), (0, 0, 0.78), "Wood", 0.012), box((0.34, 0.54, 0.72), (-0.42, 0, 0.37), "Wood", 0.01)]
    for z in (0.18, 0.4, 0.62):
        p.append(box((0.28, 0.012, 0.18), (-0.42, -0.275, z), "Cork", 0.004))
        p.append(box((0.09, 0.02, 0.02), (-0.42, -0.29, z + 0.04), "Chrome", 0))
    for y in (-0.25, 0.25):
        p.append(box((0.06, 0.06, 0.76), (0.55, y, 0.38), "Wood", 0.006))
    p.append(cyl(0.09, 0.025, (0.34, 0.05, 0.822), "Chrome", sides=12))
    p.append(rod((0.34, 0.05, 0.83), (0.34, 0.05, 0.9), 0.012, "Chrome", 6))
    p.append(ball(0.14, (0.34, 0.05, 1.03), "BookBlue", sides=16))
    for at, radius in (((0.28, -0.07, 1.07), 0.05), ((0.42, -0.06, 0.99), 0.04)):
        p.append(ball(radius, at, "BookGreen", (1, 0.5, 0.8), sides=8))
    z = 0.828
    for mat in ("BookRed", "BookGreen", "Paper", "BookBlue"):
        p.append(box((0.26, 0.19, 0.04), (-0.34, 0.02, z), mat, 0.006, (0, 0, (z - 0.9) * 3)))
        z += 0.042
    p.append(ball(0.045, (0.02, -0.1, 0.855), "Red", (1, 1, 0.92), sides=10))
    prop("school_teacher", p)


def school_cubbies():
    """Low coat cubbies with a few bags left behind."""
    r = random.Random(33)
    p = [box((1.2, 0.36, 0.05), (0, 0, 0.82), "Wood", 0.008), box((1.2, 0.36, 0.05), (0, 0, 0.06), "Wood", 0.008),
         box((1.2, 0.02, 0.8), (0, 0.17, 0.44), "Wood", 0)]
    for i in range(5):
        p.append(box((0.035, 0.36, 0.76), (-0.58 + i * 0.29, 0, 0.44), "Wood", 0.006))
    for i in range(4):
        if r.random() < 0.75:
            x = -0.435 + i * 0.29
            mat = r.choice(("BookRed", "BookBlue", "BookGreen", "Orange"))
            p.append(box((0.21, 0.26, 0.28), (x, -0.02, 0.23), mat, 0.08, (0, 0, r.uniform(-0.2, 0.2))))
            p.append(box((0.14, 0.03, 0.12), (x, -0.165, 0.2), "CellDark", 0.012))
    p.append(box((0.3, 0.22, 0.14), (0.28, 0, 0.915), "Cardboard", 0.008, (0, 0, 0.3)))
    p.append(ball(0.1, (-0.3, 0, 0.945), "Orange", sides=12))
    prop("school_cubbies", p)


def school_stock():
    """Stacked chairs, tables on their sides and boxes: a barricade."""
    p = []

    def table(x, y, z, yaw, tip):
        p.append(box((0.9, 0.55, 0.05), (x, y, z), "Wood", 0.01, (tip, 0, yaw)))
        for dx in (-0.38, 0.38):
            p.append(box((0.045, 0.045, 0.6), (x + dx * math.cos(yaw), y + dx * math.sin(yaw), z - 0.3 * math.cos(tip)),
                         "Bars", 0.006, (tip, 0, yaw)))

    def chair(x, y, z, yaw, roll):
        p.append(box((0.38, 0.36, 0.035), (x, y, z), "Wood", 0.01, (roll, 0, yaw)))
        p.append(box((0.38, 0.035, 0.3), (x - math.sin(yaw) * 0.17, y + math.cos(yaw) * 0.17, z + 0.2), "Wood", 0.01,
                     (roll, 0, yaw)))
        for dx in (-0.15, 0.15):
            for dy in (-0.14, 0.14):
                px, py = x + dx * math.cos(yaw) - dy * math.sin(yaw), y + dx * math.sin(yaw) + dy * math.cos(yaw)
                p.append(rod((px, py, z), (px + roll * 0.2, py, z - 0.3), 0.014, "Bars", 6))

    table(-0.1, 0.05, 0.62, 0.15, 0.0)
    table(0.05, -0.05, 0.69, -1.3, 0.1)
    p.append(box((0.55, 0.5, 0.42), (-0.28, -0.2, 0.21), "Cardboard", 0.012, (0, 0, 0.2)))
    p.append(box((0.48, 0.5, 0.36), (0.34, 0.28, 0.18), "Cardboard", 0.012, (0, 0, -0.35)))
    chair(-0.25, 0.15, 1.02, 0.4, 0.15)
    chair(0.24, -0.18, 1.04, -2.0, -0.2)
    chair(0.42, -0.36, 0.34, 1.1, 0.0)
    chair(-0.42, 0.36, 0.34, 2.6, 0.0)
    prop("school_stock", p)


def school_terminal():
    """An old computer on a rolling table."""
    p = [box((0.84, 0.62, 0.05), (0, 0, 0.82), "Wood", 0.012), box((0.76, 0.54, 0.03), (0, 0, 0.28), "Wood", 0.008)]
    for x in (-0.36, 0.36):
        for y in (-0.25, 0.25):
            p.append(rod((x, y, 0.08), (x, y, 0.8), 0.022, "Bars", 8))
            p.append(ball(0.05, (x, y, 0.05), "Rubber", sides=8))
    station_frame(p, "Paper", "Paper")
    p.append(box((0.44, 0.22, 0.28), (0, 0.2, 1.35), "Paper", 0.05))
    p.append(box((0.3, 0.46, 0.26), (-0.18, 0.02, 0.43), "Paper", 0.02))
    p.append(box((0.5, 0.2, 0.03), (0, -0.18, 0.86), "Paper", 0.006))
    for i in range(10):
        for j in range(3):
            p.append(box((0.036, 0.036, 0.012), (-0.2 + i * 0.044, -0.23 + j * 0.05, 0.878), "Chalk", 0))
    p.append(box((0.07, 0.1, 0.03), (0.34, -0.17, 0.86), "Paper", 0.012))
    p.append(letters("ABC", 0.07, (0.2, -0.277, 0.28), "Chalk", 0.003))
    prop("school_terminal", p)


def school_hang():
    """A string of paper flags, half fallen."""
    r = random.Random(37)
    p = []
    points = [(-0.75 + i * 0.15, 0, -0.06 - math.sin(i / 10 * math.pi) * 0.26) for i in range(11)]
    for a, b in zip(points, points[1:]):
        p.append(rod(a, b, 0.004, "CellDark", 4))
    for i, a in enumerate(points[1:-1]):
        mat = ("BookRed", "Hazard", "BookBlue", "BookGreen")[i % 4]
        length = 0.16 + r.uniform(-0.03, 0.03)
        for k in range(4):
            p.append(box((0.11 * (1 - k / 4), 0.004, length / 4), (a[0], 0, a[2] - length / 8 - k * length / 4), mat, 0))
    prop("school_hang", p)


def school_litter():
    def extra(p, r):
        for _ in range(4):
            x, y, a = r.uniform(-0.55, 0.55), r.uniform(-0.55, 0.55), r.uniform(0, math.tau)
            mat = r.choice(("BookRed", "BookBlue", "BookGreen"))
            p.append(box((0.2, 0.27, 0.035), (x, y, 0.019), mat, 0.004, (0, 0, a)))
            p.append(box((0.19, 0.26, 0.02), (x + 0.008, y, 0.021), "Paper", 0, (0, 0, a)))
        for _ in range(9):
            p.append(cyl(0.008, 0.15, (r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), 0.009),
                         r.choice(("Hazard", "Red", "BookBlue")), r.choice("XY"), sides=6))
        # A rag doll.
        p.append(ball(0.06, (0.25, -0.2, 0.06), "Paper", sides=10))
        p.append(box((0.11, 0.17, 0.05), (0.25, -0.34, 0.03), "BookRed", 0.02))
        for x in (0.17, 0.33):
            p.append(box((0.035, 0.13, 0.03), (x, -0.32, 0.02), "Paper", 0.01, (0, 0, (x - 0.25) * 6)))

    paper_litter("school_litter", 47, extra)


def school_textures(folder):
    w, tall = 512, 1024
    n1, n2, n3 = t.fbm(w, tall, 4, 401), t.fbm(w, tall, 16, 402), t.fbm(w, tall, 90, 403)
    v = np.arange(tall)[:, None] / tall * np.ones((1, w))
    rgb = t.flat(w, tall, (0.68, 0.62, 0.45)) * (0.9 + 0.16 * n2)[..., None]
    low = v < 0.42
    rgb = np.where(low[..., None], t.flat(w, tall, (0.2, 0.34, 0.26)) * (0.88 + 0.2 * n2)[..., None], rgb)
    rail = (v >= 0.42) & (v < 0.45)
    rgb = np.where(rail[..., None], t.flat(w, tall, (0.3, 0.17, 0.08)), rgb)
    rgb = np.where((v < 0.035)[..., None], t.flat(w, tall, (0.2, 0.11, 0.05)), rgb)
    # Paint that has peeled to the plaster.
    peel = (t.fbm(w, tall, 7, 405) > 0.66) & (v > 0.45)
    rgb = np.where(peel[..., None], t.flat(w, tall, (0.46, 0.44, 0.4)) * (0.85 + 0.3 * n3)[..., None], rgb)
    streak = t.noise(w, 8, 30, 409)[0:1, :] * t.noise(w, tall, 10, 411)
    rgb = t.mix(rgb, (0.22, 0.16, 0.08), t.smooth(0.34, 0.66, streak) * t.smooth(0.4, 1.0, v) * 0.75)
    rgb = t.mix(rgb, (0.13, 0.1, 0.06), t.smooth(0.25, 0.0, v) * t.smooth(0.35, 0.7, n1) * 0.8)
    rgb *= (0.92 + 0.16 * n3)[..., None]
    t.save(folder, "school_wall_color", rgb)
    bumps = np.where(rail, 1.0, np.where(peel, 0.25, 0.45)) + n3 * 0.05
    t.save(folder, "school_wall_normal", t.normal_from_height(bumps, 2.0))

    s = 1024
    n1, n2, n3 = t.fbm(s, s, 5, 421), t.fbm(s, s, 18, 422), t.fbm(s, s, 140, 423)
    cell_ = (np.arange(s) * 4 // s) % 2
    checker = (cell_[None, :] ^ cell_[:, None]).astype(bool)
    rgb = np.where(checker[..., None], t.flat(s, s, (0.24, 0.17, 0.11)), t.flat(s, s, (0.55, 0.47, 0.32)))
    rgb = rgb * (0.88 + 0.22 * n2)[..., None]
    seams = t.grout_lines(s, s, 4, 4, 1.6)
    rgb = t.mix(rgb, (0.1, 0.08, 0.05), seams.astype(float))
    rgb = t.mix(rgb, (0.13, 0.1, 0.06), t.smooth(0.52, 0.78, n1) * 0.7)
    rgb *= (0.92 + 0.16 * n3)[..., None]
    t.save(folder, "school_floor_color", rgb)
    t.save(folder, "school_floor_normal", t.normal_from_height(np.where(seams, 0.0, 0.5) + n3 * 0.02, 1.4))

    s = 512
    n1, n3 = t.fbm(s, s, 5, 441), t.fbm(s, s, 120, 443)
    grid = t.grout_lines(s, s, 2, 2, 5)
    rgb = t.flat(s, s, (0.6, 0.57, 0.5)) * (0.84 + 0.3 * n3)[..., None]
    rgb = t.mix(rgb, (0.34, 0.24, 0.11), t.smooth(0.52, 0.78, n1) * 0.85)
    rgb = np.where(grid[..., None], t.flat(s, s, (0.26, 0.22, 0.17)), rgb)
    t.save(folder, "school_ceiling_color", rgb)
    t.save(folder, "school_ceiling_normal", t.normal_from_height(np.where(grid, 0.8, 0.5) + n3 * 0.14, 1.8))


def prison_cell():
    cell("prison_cell", False)


def prison_cell_open():
    cell("prison_cell_open", True)


THEMES = {
    "lab": (lab_textures, (lab_window, lab_pod, lab_panel, lab_door, lab_bench, lab_server, lab_tank, lab_barrels,
                           lab_trolley, lab_stock, lab_terminal, lab_hang, lab_litter)),
    "prison": (prison_textures, (prison_cell, prison_cell_open, prison_door, prison_pillar, prison_bunk, prison_table,
                                 prison_toilet, prison_weights, prison_bench, prison_stock, prison_terminal, prison_hang,
                                 prison_litter)),
    "school": (school_textures, (school_lockers, school_board, school_door, school_notice, school_window, school_desk,
                                 school_shelf, school_teacher, school_cubbies, school_stock, school_terminal, school_hang,
                                 school_litter)),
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
