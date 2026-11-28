# Builds the models of the VR task panels:  Art/Blender/task_panels.blend
# Run:  blender --background --python Tools/blender_make_panels.py
# Then: blender --background --python Tools/blender_export.py
# Meters. A panel part is drawn in the XZ plane facing -Y: x is right, z is up, "back" is how far its rear face
# stands out of the panel toward the player. Materials named "Tint" and "Lamp" are colored by the game.
import math
import os
import random
import sys

import bpy
from mathutils import Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import blender_make_hospital as h  # noqa: E402

h.COLORS.update({"Tint": (0.8, 0.1, 0.1), "Lamp": (0.2, 0.9, 0.4), "Brass": (0.72, 0.52, 0.18),
                 "Bag": (0.025, 0.032, 0.028), "PanelFloor": (0.09, 0.11, 0.1)})


def slab(w, h_, d, x, z, back, mat, bevel=0.003, angle=0.0):
    """A box; angle turns it counter-clockwise as the player sees it."""
    return h.box((w, d, h_), (x, -(back + d / 2), z), mat, bevel, (0, -angle, 0))


def disc(r, d, x, z, back, mat, sides=20, front=None):
    """A cylinder standing out of the panel; `front` is the radius of the face toward the player."""
    return h.cyl(r, d, (x, -(back + d / 2), z), mat, "Y", sides, front)


def rod(r, a, b, depth, mat, sides=10):
    """A round bar between two points of the panel."""
    ax, az = a
    bx, bz = b
    o = h.cyl(r, math.hypot(bx - ax, bz - az), ((ax + bx) / 2, -depth, (az + bz) / 2), mat, "Z", sides)
    o.rotation_euler = (0, math.atan2(bx - ax, bz - az), 0)
    return o


def ring(major, minor, x, z, depth, mat, segments=32, around=8):
    bpy.ops.mesh.primitive_torus_add(major_radius=major, minor_radius=minor, major_segments=segments,
                                     minor_segments=around, location=(x, -depth, z), rotation=(math.pi / 2, 0, 0))
    o = bpy.context.active_object
    o.data.materials.append(h.material(mat))
    for p in o.data.polygons:
        p.use_smooth = True
    return o


def screw(x, z, back, r=0.006, turn=0.6):
    return [disc(r, 0.004, x, z, back, "Metal", 10, r * 0.75),
            slab(r * 1.5, r * 0.32, 0.0015, x, z, back + 0.0036, "Rubber", 0, turn)]


def model(name, parts, tile=0.3):
    o = h.prop(name, parts, uv=False)
    h.cube_uv(o, tile)
    print("[panels]", name, "triangles:", sum(len(p.vertices) - 2 for p in o.data.polygons))


# ---- The case every game sits on ----------------------------------------------------------------------

def board():
    """0.64 x 0.44; the floor of the case is 8 mm out."""
    rnd = random.Random(7)
    p = [slab(0.63, 0.43, 0.006, 0, 0, -0.004, "Metal"), slab(0.59, 0.39, 0.006, 0, 0, 0.002, "PanelFloor", 0.001)]
    for z in (-0.205, 0.205):
        p.append(slab(0.636, 0.028, 0.03, 0, z, 0, "Paint", 0.007))
    for x in (-0.305, 0.305):
        p.append(slab(0.028, 0.384, 0.028, x, 0, 0, "Paint", 0.007))
    for x in (-0.305, 0.305):
        for z in (-0.205, 0.205):
            p.append(slab(0.044, 0.044, 0.034, x, z, 0, "Metal", 0.008))
            p += screw(x, z, 0.034, 0.011, rnd.uniform(0, math.pi))
    for x in (-0.15, 0, 0.15):
        for z in (-0.205, 0.205):
            p += screw(x, z, 0.03, 0.005, rnd.uniform(0, math.pi))
    # Warning stripes along the bottom lip.
    for start in (-0.265, 0.135):
        for i in range(6):
            p.append(slab(0.012, 0.022, 0.0015, start + i * 0.026, -0.205, 0.0298, "Hazard", 0, -0.6))
    # The title plate, riveted on.
    p.append(slab(0.4, 0.046, 0.004, -0.02, 0.165, 0.008, "Plastic", 0.0015))
    for x in (-0.21, 0.17):
        p += screw(x, 0.165, 0.012, 0.0045, rnd.uniform(0, math.pi))
    # Hinges, a latch and the cables that feed the case.
    for z in (-0.11, 0.11):
        p.append(h.cyl(0.011, 0.07, (-0.325, -0.012, z), "Metal", "Z", 10))
        p.append(h.cyl(0.013, 0.008, (-0.325, -0.012, z), "DarkMetal", "Z", 10))
    p.append(slab(0.024, 0.06, 0.014, 0.326, 0, 0.006, "Metal", 0.004))
    for x, mat in ((-0.19, "Rubber"), (-0.15, "Red"), (0.2, "Rubber")):
        p.append(disc(0.014, 0.018, x, -0.222, 0.002, "Metal", 10))
        p.append(rod(0.008, (x, -0.22), (x + 0.025, -0.3), 0.012, mat))
    model("panel_board", p)


def close_button():
    p = [disc(0.028, 0.008, 0, 0, 0, "Metal", 24, 0.026), disc(0.023, 0.006, 0, 0, 0.008, "DarkMetal", 24),
         disc(0.0205, 0.012, 0, 0, 0.012, "Red", 24, 0.017)]
    model("panel_close", p)


def lamp():
    """A pilot lamp in a chrome bezel."""
    p = [disc(0.0105, 0.005, 0, 0, 0, "Metal", 14, 0.0095), h.ball(0.0072, (0, -0.006, 0), "Lamp", (1, 0.7, 1), 12)]
    model("panel_lamp", p)


# ---- Wires --------------------------------------------------------------------------------------------

def wires():
    # One meter of cable along x; the game stretches it.
    model("wire_cable", [h.cyl(0.0085, 1.0, (0, -0.009, 0), "Tint", "X", 10)])

    p = [disc(0.019, 0.012, 0, 0, 0, "Rubber", 18), disc(0.018, 0.022, 0, 0, 0.012, "Tint", 18, 0.0155)]
    for i in range(3):
        p.append(ring(0.0178 - i * 0.0007, 0.0014, 0, 0, 0.016 + i * 0.006, "Tint", 20, 6))
    p.append(disc(0.012, 0.004, 0, 0, 0.034, "Metal", 14))
    p.append(disc(0.006, 0.012, 0, 0, 0.038, "Brass", 10, 0.004))
    model("wire_plug", p)

    p = [disc(0.034, 0.007, 0, 0, 0, "Metal", 6), disc(0.028, 0.004, 0, 0, 0.007, "DarkMetal", 24),
         ring(0.021, 0.0065, 0, 0, 0.014, "Tint", 28, 8), disc(0.014, 0.002, 0, 0, 0.011, "Rubber", 16),
         ring(0.009, 0.002, 0, 0, 0.0135, "Brass", 18, 6)]
    model("wire_socket", p)

    # The terminal the cable comes out of; the cable leaves toward +x.
    p = [slab(0.034, 0.05, 0.026, 0, 0, 0, "Plastic", 0.005)]
    p += screw(-0.006, 0.015, 0.026, 0.0055, 0.4) + screw(-0.006, -0.015, 0.026, 0.0055, 1.9)
    for i in range(3):
        p.append(h.cyl(0.0135 - i * 0.0013, 0.0055, (0.02 + i * 0.0058, -0.015, 0), "Rubber", "X", 12))
    model("wire_gland", p)


# ---- Machine wheel ------------------------------------------------------------------------------------

def wheel():
    """The hand wheel, handle at the top; turns around its own middle."""
    p = [ring(0.11, 0.0115, 0, 0, 0.026, "Red", 48, 10), disc(0.03, 0.026, 0, 0, 0.008, "Metal", 24, 0.024),
         disc(0.012, 0.01, 0, 0, 0.034, "Brass", 6)]
    for i in range(3):
        a = math.pi / 2 + i * math.tau / 3
        end = (math.cos(a) * 0.108, math.sin(a) * 0.108)
        p.append(rod(0.0075, (0, 0), end, 0.025, "Metal"))
        p.append(h.ball(0.014, (end[0], -0.026, end[1]), "Red", (1, 1, 1), 10))
    for i in range(6):
        a = i * math.tau / 6
        p.append(disc(0.0035, 0.004, math.cos(a) * 0.019, math.sin(a) * 0.019, 0.034, "DarkMetal", 8))
    model("crank_wheel", p)

    p = [disc(0.012, 0.016, 0, 0, 0, "Metal", 14), disc(0.021, 0.024, 0, 0, 0.014, "Tint", 20, 0.019),
         h.ball(0.019, (0, -0.038, 0), "Tint", (1, 0.45, 1), 16), ring(0.019, 0.002, 0, 0, 0.02, "Rubber", 20, 6)]
    model("crank_knob", p)

    # A curved arrow on the right of the wheel, pointing clockwise. Origin at the wheel's middle.
    p = []
    r = 0.155
    for i in range(9):
        a = math.radians(38 - i * 7)
        p.append(slab(0.016, 0.022, 0.004, math.cos(a) * r, math.sin(a) * r, 0.002, "Hazard", 0.001, a))
    a = math.radians(-24)
    tip = (math.cos(a - 0.14) * r, math.sin(a - 0.14) * r)
    for radius in (r - 0.022, r + 0.022):
        p.append(rod(0.0055, (math.cos(a) * radius, math.sin(a) * radius), tip, 0.005, "Hazard", 8))
    model("crank_arrow", p)


# ---- Download -----------------------------------------------------------------------------------------

def drive():
    """The USB drive, connector toward +x."""
    p = [slab(0.072, 0.048, 0.022, -0.027, 0, 0, "Tint", 0.008), slab(0.008, 0.044, 0.02, 0.011, 0, 0.001, "Metal"),
         slab(0.034, 0.029, 0.012, 0.03, 0, 0.005, "Metal", 0.0012),
         slab(0.007, 0.006, 0.0012, 0.036, 0.0068, 0.0168, "Rubber", 0), slab(0.007, 0.006, 0.0012, 0.036, -0.0068, 0.0168, "Rubber", 0),
         slab(0.044, 0.026, 0.0016, -0.032, 0, 0.0216, "Paper", 0.0005), ring(0.011, 0.0028, -0.07, 0, 0.011, "Metal", 18, 6)]
    for i in range(3):
        p.append(slab(0.03 - i * 0.006, 0.0025, 0.0008, -0.034, 0.006 - i * 0.006, 0.0229, "Rubber", 0))
    model("usb_drive", p, 0.15)

    # The computer it plugs into; origin where the drive rests when it is in, the box on the right of it.
    p = [slab(0.096, 0.11, 0.036, 0.069, 0, 0, "DarkMetal", 0.007), slab(0.012, 0.056, 0.042, 0.024, 0, 0, "Metal", 0.003)]
    for x in (0.04, 0.104):
        for z in (-0.043, 0.043):
            p += screw(x, z, 0.036, 0.005, x * 40 + z * 20)
    for i in range(4):
        p.append(slab(0.044, 0.005, 0.0015, 0.073, -0.006 - i * 0.011, 0.0358, "Rubber", 0))
    p.append(disc(0.012, 0.012, 0.117, -0.025, 0.006, "Metal", 10))
    p.append(rod(0.008, (0.117, -0.025), (0.125, -0.1), 0.014, "Rubber"))
    model("usb_port", p)

    p = [slab(0.46, 0.05, 0.006, 0, 0, 0, "Rubber", 0.001)]
    for z in (-0.021, 0.021):
        p.append(slab(0.466, 0.009, 0.017, 0, z, 0, "Metal", 0.0025))
    for x in (-0.229, 0.229):
        p.append(slab(0.012, 0.05, 0.019, x, 0, 0, "Metal", 0.003))
        p += screw(x, 0, 0.019, 0.0042, x * 9)
    model("bar_case", p)
    # One meter of light; the game stretches it.
    model("bar_fill", [slab(1.0, 0.026, 0.006, 0, 0, 0.004, "Lamp", 0)])


# ---- Trash --------------------------------------------------------------------------------------------

def trash():
    ball = h.ball(0.043, (0, -0.04, 0), "Bag", (1, 0.8, 0.95), 32)
    for v in ball.data.vertices:
        n = v.co.normalized()
        crease = noise.noise(n * 2.6) * 0.24 + noise.noise(n * 5.5 + Vector((3, 1, 2))) * 0.07
        v.co *= 1 + crease
        if v.co.z < -0.024:  # it sags and sits flat
            v.co.z = -0.024 + (v.co.z + 0.024) * 0.4
            v.co.x *= 1.1
    for p_ in ball.data.polygons:
        p_.use_smooth = True
    p = [ball, h.cyl(0.018, 0.022, (0, -0.04, 0.045), "Bag", "Z", 9, 0.007),
         h.cyl(0.0035, 0.03, (-0.009, -0.04, 0.066), "Bag", "Z", 5, 0.011),
         h.cyl(0.003, 0.026, (0.01, -0.04, 0.064), "Bag", "Z", 5, 0.009)]
    p[2].rotation_euler = (0, -0.6, 0)
    p[3].rotation_euler = (0, 0.7, 0)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.0095, minor_radius=0.003, location=(0, -0.04, 0.053),
                                     major_segments=14, minor_segments=6)
    tie = bpy.context.active_object
    tie.data.materials.append(h.material("Hazard"))
    p.append(tie)
    model("trash_bag", p, 0.1)

    p = [slab(0.17, 0.092, 0.003, 0, 0, 0, "Rubber", 0)]
    for z in (-0.05, 0.05):
        p.append(slab(0.2, 0.016, 0.022, 0, z, 0, "Metal", 0.004))
    for x in (-0.092, 0.092):
        p.append(slab(0.016, 0.09, 0.022, x, 0, 0, "Metal", 0.004))
        for z in (-0.05, 0.05):
            p += screw(x, z, 0.022, 0.0048, x * 31 + z * 17)
    p.append(h.cyl(0.006, 0.17, (0, -0.014, 0.04), "DarkMetal", "X", 10))
    p.append(slab(0.158, 0.026, 0.004, 0, 0.026, 0.008, "Paint", 0.0012))
    for i in range(7):
        p.append(slab(0.009, 0.015, 0.0012, -0.06 + i * 0.02, -0.05, 0.0218, "Hazard", 0, -0.6))
    model("trash_chute", p)


# ---- Temperature --------------------------------------------------------------------------------------

def thermostat():
    p = [disc(0.095, 0.008, 0, 0, 0, "Metal", 48, 0.092), disc(0.086, 0.002, 0, 0, 0.008, "Paper", 48)]
    for i in range(25):
        a = math.radians(i * 15)
        long = i % 4 == 0
        length = 0.014 if long else 0.008
        r = 0.084 - length / 2
        hot = 90 > i * 15 > 0 or i * 15 > 330
        p.append(slab(length, 0.0028 if long else 0.0016, 0.001, math.cos(a) * r, math.sin(a) * r, 0.0098,
                      "Red" if hot else "Rubber", 0, a))
    model("dial_plate", p)

    # The knob; its pointer is at the top.
    p = [disc(0.063, 0.02, 0, 0, 0.01, "Plastic", 40), disc(0.058, 0.008, 0, 0, 0.03, "DarkMetal", 40, 0.052),
         disc(0.034, 0.004, 0, 0, 0.038, "Metal", 32, 0.032)]
    for i in range(36):
        a = i * math.tau / 36
        p.append(slab(0.006, 0.0055, 0.018, math.cos(a) * 0.063, math.sin(a) * 0.063, 0.011, "Rubber", 0.0012, a))
    p.append(slab(0.008, 0.044, 0.003, 0, 0.028, 0.041, "Hazard", 0.001))
    model("dial_knob", p)

    # Backing of the thermometer, 0.24 of scale starting at the origin (the bottom).
    p = [slab(0.074, 0.29, 0.005, 0, 0.12, 0, "Metal", 0.004), slab(0.062, 0.276, 0.001, 0, 0.12, 0.005, "Paper", 0),
         slab(0.026, 0.25, 0.001, 0, 0.121, 0.006, "Rubber", 0)]
    for i in range(25):
        long = i % 4 == 0
        p.append(slab(0.014 if long else 0.008, 0.0016, 0.001, -0.022 if long else -0.019, i * 0.01, 0.006, "Rubber", 0))
    for z in (-0.018, 0.258):
        p += screw(0.025, z, 0.006, 0.0045, z * 12)
    for x in (-0.013, 0.013):  # the edges of the glass tube
        p.append(h.cyl(0.0022, 0.25, (x, -0.012, 0.122), "Glass", "Z", 8))
    p.append(h.cyl(0.016, 0.012, (0, -0.012, -0.006), "Brass", "Z", 14))
    model("thermo_case", p)
    # One meter of liquid growing up from the origin.
    column = h.cyl(0.0095, 1.0, (0, -0.012, 0.5), "Lamp", "Z", 10)
    model("thermo_liquid", [column])
    p = [h.ball(0.019, (0, -0.015, 0), "Lamp", (1, 0.65, 1), 16)]
    model("thermo_bulb", p)

    p = []
    for side in (-1, 1):
        p.append(disc(0.009, 0.008, side * 0.04, 0, 0.012, "Lamp", 3))
        p.append(slab(0.022, 0.004, 0.005, side * 0.028, 0, 0.012, "Lamp", 0.001))
    p[0].rotation_euler = (math.pi / 2, math.pi / 6, 0)
    p[2].rotation_euler = (math.pi / 2, -math.pi / 6, 0)
    model("thermo_mark", p)


def main():
    h.fresh()
    for make in (board, close_button, lamp, wires, wheel, drive, trash, thermostat):
        make()
    h.save("task_panels.blend")
    print("[panels] done")


main()
