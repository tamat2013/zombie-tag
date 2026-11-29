# Builds the hospital theme and the character sources in Blender:
#   Art/Blender/hospital_props.blend, Art/Blender/character.blend, Art/Blender/textures/*.png
# Run:  blender --background --python Tools/blender_make_hospital.py
# Then: blender --background --python Tools/blender_export.py
# Scale is meters, Z up, every model faces -Y (which is "forward" once imported in Unity).
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCES = os.path.join(ROOT, "Art", "Blender")
sys.path.insert(0, os.path.join(ROOT, "Tools"))
import make_textures  # noqa: E402
import character_extras  # noqa: E402
import costume_pieces  # noqa: E402
import wall_details  # noqa: E402

# Material name -> preview color. Unity builds the real materials by these names.
COLORS = {
    "Metal": (0.45, 0.47, 0.48), "DarkMetal": (0.12, 0.13, 0.14), "Paint": (0.62, 0.66, 0.62),
    "Mattress": (0.55, 0.62, 0.60), "Sheet": (0.80, 0.78, 0.72), "Wood": (0.40, 0.26, 0.13),
    "Rubber": (0.03, 0.03, 0.03), "Plastic": (0.20, 0.22, 0.22), "Screen": (0.1, 0.9, 0.4),
    "Glass": (0.35, 0.55, 0.55), "Red": (0.55, 0.03, 0.03), "Light": (0.95, 0.97, 1.0),
    "Paper": (0.75, 0.72, 0.62), "Fluid": (0.55, 0.12, 0.10), "Hazard": (0.9, 0.65, 0.05),
    "Skin": (0.72, 0.52, 0.40), "Shirt": (0.3, 0.5, 0.9), "Accent": (0.1, 0.2, 0.5), "Pants": (0.10, 0.11, 0.14),
    "Hair": (0.08, 0.05, 0.03), "Shoe": (0.05, 0.04, 0.04), "Eye": (0.9, 0.9, 0.85),
    "Wound": (0.16, 0.012, 0.010), "Face": (0.72, 0.52, 0.40),
    "HairCards": (0.10, 0.06, 0.035), "Iris": (0.16, 0.09, 0.04),
    "Coat": (0.78, 0.78, 0.75), "Hat": (0.25, 0.08, 0.06), "Frame": (0.02, 0.02, 0.022),
    "Bite": (0.05, 0.0, 0.0), "Bruise": (0.2, 0.02, 0.05),
    "Maw": (0.03, 0.002, 0.002), "Tooth": (0.72, 0.62, 0.40), "Gum": (0.16, 0.015, 0.018),
    "CrackDark": (0.02, 0.017, 0.013), "Plaster": (0.55, 0.58, 0.5), "Brick": (0.35, 0.12, 0.07),
    "TileShard": (0.5, 0.64, 0.6),
    "Limestone": (0.62, 0.57, 0.44), "Sludge": (0.1, 0.16, 0.015),
    # Costume colors, tinted in Unity.
    "SuitA": (0.55, 0.08, 0.1), "SuitB": (0.08, 0.1, 0.25), "SuitMetal": (0.35, 0.38, 0.42), "SuitGlow": (1.0, 0.65, 0.1),
    "Cardboard": (0.6, 0.42, 0.22), "LedBlue": (0.08, 0.4, 0.8),
}


def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
        bsdf.inputs["Base Color"].default_value = (*COLORS[name], 1)
        m.diffuse_color = (*COLORS[name], 1)
    return m


def link(obj):
    bpy.context.scene.collection.objects.link(obj)
    return obj


def mesh_object(name, bm, mat, smooth=False):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material(mat))
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    return link(bpy.data.objects.new(name, me))


def box(size, at, mat, bevel=0.012, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    width = min(bevel, min(size) * 0.3)
    if width > 0.001:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=width, segments=2, profile=0.5, affect="EDGES")
    o = mesh_object("box", bm, mat)
    o.location, o.rotation_euler = at, rot
    return o


def cyl(radius, length, at, mat, axis="Z", sides=12, radius2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius,
                          radius2=radius if radius2 is None else radius2, depth=length)
    o = mesh_object("cyl", bm, mat)
    o.location = at
    if axis == "X":
        o.rotation_euler = (0, math.pi / 2, 0)
    elif axis == "Y":
        o.rotation_euler = (math.pi / 2, 0, 0)
    for p in o.data.polygons:
        p.use_smooth = len(p.vertices) == 4
    return o


def ball(radius, at, mat, scale=(1, 1, 1), sides=12):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=sides, v_segments=sides * 2 // 3, radius=radius)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    o = mesh_object("ball", bm, mat, smooth=True)
    o.location = at
    return o


def cube_uv(obj, meters_per_tile=1.0):
    """Box projection in world meters, so textures keep the same size on every part."""
    me = obj.data
    layer = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        n = poly.normal
        axis = max(range(3), key=lambda i: abs(n[i]))
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            u, v = ((co.y, co.z), (co.x, co.z), (co.x, co.y))[axis]
            layer.data[li].uv = (u / meters_per_tile, v / meters_per_tile)


def join(name, parts):
    """Bakes every part's transform and merges them into one object with its origin at (0, 0, 0)."""
    bpy.context.view_layer.update()
    for o in parts:
        o.data.transform(o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    bpy.ops.object.select_all(action="DESELECT")
    for o in parts:
        o.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.name = o.data.name = name
    return o


def prop(name, parts, uv=True):
    o = join(name, parts)
    if uv:
        cube_uv(o)
    col = bpy.data.collections.new("export:" + name)
    bpy.context.scene.collection.children.link(col)
    col.objects.link(o)
    bpy.context.scene.collection.objects.unlink(o)
    return o


# ---- Hospital props ---------------------------------------------------------------------------------

def bed():
    """Lies along X, 1.3 x 0.7 m, so it fits one 1.5 m tile."""
    p = []
    for x in (-0.62, 0.62):
        for y in (-0.31, 0.31):
            p.append(cyl(0.022, 0.52, (x, y, 0.30), "Metal"))
            p.append(cyl(0.045, 0.04, (x, y, 0.045), "Rubber", "Y"))
        top = 1.0 if x < 0 else 0.78
        for y in (-0.31, 0.31):
            p.append(cyl(0.02, top - 0.5, (x, y, (top + 0.5) / 2), "Metal"))
        for z in (top, top - 0.18):
            p.append(cyl(0.018, 0.62, (x, 0, z), "Metal", "Y"))
        for y in (-0.15, 0, 0.15):
            p.append(cyl(0.01, top - 0.55, (x, y, (top + 0.55) / 2), "Metal", sides=8))
    for y in (-0.31, 0.31):
        p.append(box((1.24, 0.03, 0.06), (0, y, 0.50), "Metal"))
    p.append(box((1.22, 0.62, 0.14), (0, 0, 0.60), "Mattress", 0.05))
    p.append(box((0.28, 0.46, 0.09), (-0.42, 0, 0.71), "Sheet", 0.04, (0, 0.08, 0.06)))
    p.append(box((0.78, 0.65, 0.04), (0.2, 0.01, 0.685), "Sheet", 0.015, (0.03, 0, -0.04)))
    p.append(box((0.5, 0.02, 0.26), (0.28, -0.33, 0.56), "Sheet", 0.008, (-0.05, 0.1, 0)))
    prop("bed", p)


def gurney():
    p = [box((1.3, 0.55, 0.08), (0, 0, 0.82), "Mattress", 0.035), box((1.34, 0.58, 0.03), (0, 0, 0.76), "Metal")]
    for x in (-0.52, 0.52):
        for y in (-0.22, 0.22):
            p.append(cyl(0.018, 0.68, (x, y, 0.42), "Metal"))
            p.append(cyl(0.07, 0.05, (x, y, 0.07), "Rubber", "Y"))
        p.append(cyl(0.012, 1.1, (0, x * 0.42, 0.3), "Metal", "X"))
        p.append(cyl(0.012, 0.44, (x, 0, 0.3), "Metal", "Y"))
    p.append(box((0.7, 0.56, 0.02), (0.15, 0.02, 0.875), "Sheet", 0.008, (0.04, 0.01, 0.07)))
    prop("gurney", p)


def iv_stand():
    p = [cyl(0.014, 1.7, (0, 0, 0.9), "Metal"), cyl(0.01, 0.34, (0, 0, 1.74), "Metal", "X")]
    for i in range(5):
        a = i * math.tau / 5
        p.append(box((0.26, 0.025, 0.025), (math.cos(a) * 0.13, math.sin(a) * 0.13, 0.07), "Metal", 0.006, (0, 0, a)))
        p.append(ball(0.03, (math.cos(a) * 0.25, math.sin(a) * 0.25, 0.035), "Rubber", sides=8))
    p.append(box((0.11, 0.05, 0.19), (0.15, 0, 1.6), "Glass", 0.025))
    p.append(box((0.095, 0.045, 0.09), (0.15, 0, 1.55), "Fluid", 0.02))
    p.append(cyl(0.004, 0.7, (0.15, 0, 1.16), "Glass", sides=6))
    prop("iv_stand", p)


def cabinet():
    """Back against +Y, 0.8 wide and 0.36 deep."""
    p = [box((0.8, 0.34, 1.8), (0, 0.01, 0.92), "Paint", 0.02), box((0.84, 0.36, 0.06), (0, 0.0, 1.84), "Metal")]
    for x in (-0.2, 0.2):
        p.append(box((0.36, 0.02, 0.72), (x, -0.17, 1.33), "Glass", 0.006))
        p.append(box((0.36, 0.025, 0.74), (x, -0.165, 0.50), "Paint", 0.008))
        p.append(cyl(0.012, 0.12, (x * 0.2, -0.195, 1.15), "DarkMetal"))
        p.append(cyl(0.012, 0.12, (x * 0.2, -0.195, 0.65), "DarkMetal"))
    p.append(box((0.16, 0.012, 0.05), (0, -0.188, 1.74), "Red", 0.002))
    p.append(box((0.05, 0.012, 0.16), (0, -0.188, 1.74), "Red", 0.002))
    prop("cabinet", p)


def locker():
    p = []
    for i, x in enumerate((-0.42, 0, 0.42)):
        p.append(box((0.4, 0.34, 1.85), (x, 0, 0.95), "Paint", 0.015))
        yaw = -0.5 if i == 2 else 0
        p.append(box((0.36, 0.015, 1.75), (x + (0.05 if yaw else 0), -0.18 - (0.08 if yaw else 0), 0.95), "Metal", 0.004, (0, 0, yaw)))
        for k in range(4):
            p.append(box((0.2, 0.012, 0.015), (x, -0.19, 1.62 - k * 0.04), "DarkMetal", 0.002))
        p.append(box((0.025, 0.03, 0.12), (x + 0.12, -0.2, 1.0), "DarkMetal"))
    prop("locker", p)


def wheelchair():
    p = [box((0.42, 0.4, 0.05), (0, 0, 0.5), "Plastic", 0.02), box((0.42, 0.05, 0.5), (0, 0.22, 0.8), "Plastic", 0.02, (-0.12, 0, 0))]
    for x in (-0.26, 0.26):
        bpy.ops.mesh.primitive_torus_add(major_radius=0.28, minor_radius=0.028, major_segments=24, minor_segments=8,
                                         location=(x, 0.08, 0.31), rotation=(0, math.pi / 2, 0))
        tyre = bpy.context.active_object
        tyre.data.materials.append(material("Rubber"))
        p.append(tyre)
        for k in range(4):
            spoke = cyl(0.006, 0.54, (x, 0.08, 0.31), "Metal", sides=6)
            spoke.rotation_euler = (k * math.pi / 4, 0, 0)
            p.append(spoke)
        p.append(cyl(0.05, 0.04, (x * 0.9, -0.24, 0.06), "Rubber", "X"))
        p.append(cyl(0.016, 0.45, (x * 0.85, -0.2, 0.28), "Metal"))
        p.append(box((0.05, 0.34, 0.03), (x * 0.86, -0.02, 0.68), "Plastic"))
        p.append(cyl(0.015, 0.4, (x * 0.8, 0.25, 0.95), "Metal"))
        p.append(cyl(0.02, 0.12, (x * 0.8, 0.32, 1.14), "Rubber", "Y"))
        p.append(box((0.14, 0.16, 0.02), (x * 0.45, -0.34, 0.12), "Metal"))
    p.append(cyl(0.015, 0.52, (0, 0.08, 0.31), "Metal", "X"))
    prop("wheelchair", p)


def crate():
    """Fills a crate tile's middle: two stacked supply crates and a barrel."""
    p = []

    def one(size, at, yaw):
        p.append(box((size, size, size), at, "Wood", 0.015, (0, 0, yaw)))
        rot = Matrix.Rotation(yaw, 3, "Z")
        h = size / 2
        for sx, sy in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
            off = rot @ Vector((sx * h, sy * h, 0))
            p.append(box((0.05, 0.05, size + 0.02), (at[0] + off.x, at[1] + off.y, at[2]), "DarkMetal", 0.006, (0, 0, yaw)))

    one(0.8, (-0.22, 0.1, 0.4), 0.15)
    one(0.55, (-0.2, 0.06, 1.08), -0.3)
    one(0.5, (0.4, -0.38, 0.25), -0.12)
    p.append(cyl(0.23, 0.82, (0.42, 0.32, 0.41), "Hazard", sides=20))
    for z in (0.06, 0.28, 0.58, 0.8):
        p.append(cyl(0.243, 0.035, (0.42, 0.32, z), "DarkMetal", sides=20))
    prop("crate", p)


def console():
    """The task station: a medical computer cart with a lit monitor. Reads from every side."""
    p = [box((0.7, 0.55, 0.72), (0, 0, 0.45), "Paint", 0.03), box((0.82, 0.66, 0.06), (0, 0, 0.84), "Metal", 0.02)]
    for x in (-0.3, 0.3):
        for y in (-0.22, 0.22):
            p.append(ball(0.06, (x, y, 0.06), "Rubber", sides=10))
    p.append(cyl(0.035, 0.45, (0, 0.08, 1.05), "DarkMetal"))
    p.append(box((0.62, 0.07, 0.42), (0, 0.06, 1.36), "Plastic", 0.02))
    p.append(box((0.42, 0.18, 0.03), (0, -0.2, 0.89), "Plastic", 0.008))
    for i in range(9):
        for j in range(3):
            p.append(box((0.034, 0.036, 0.012), (-0.17 + i * 0.043, -0.25 + j * 0.045, 0.91), "DarkMetal", 0.003))
    for y in (-0.285,):
        for i, mat in enumerate(("Red", "Hazard", "Red", "Plastic")):
            p.append(cyl(0.028, 0.02, (-0.2 + i * 0.13, y, 0.62), mat, "Y", sides=10))
    p.append(cyl(0.03, 0.03, (0.26, 0.15, 1.62), "Hazard", sides=10))
    prop("console", p)

    # The screen is its own model so Unity can give it a 0..1 UV and make it glow.
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    corners = [(-0.28, 0.022, 1.18), (0.28, 0.022, 1.18), (0.28, 0.022, 1.54), (-0.28, 0.022, 1.54)]
    face = bm.faces.new([bm.verts.new(c) for c in corners])
    for loop, t in zip(face.loops, ((0, 0), (1, 0), (1, 1), (0, 1))):
        loop[uv].uv = t
    prop("console_screen", [mesh_object("console_screen", bm, "Screen")], uv=False)


def ceiling_lamp():
    """Hangs from the ceiling: origin at the ceiling, the lamp below it."""
    p = [box((1.1, 0.34, 0.07), (0, 0, -0.06), "Paint", 0.015)]
    for x in (-0.45, 0.45):
        p.append(cyl(0.006, 0.05, (x, 0, -0.012), "DarkMetal", sides=6))
    prop("lamp_body", p)
    tubes = [cyl(0.028, 0.98, (0, y, -0.11), "Light", "X", sides=8) for y in (-0.08, 0.08)]
    prop("lamp_tubes", tubes)


def pipes():
    """One tile (1.5 m) of pipework running along X under the ceiling, against the wall at +Y."""
    p = []
    for z, y, r, mat in ((2.74, -0.1, 0.06, "Metal"), (2.58, -0.07, 0.035, "DarkMetal"), (2.47, -0.06, 0.028, "Red")):
        p.append(cyl(r, 1.5, (0, y, z), mat, "X"))
        p.append(cyl(r * 1.35, 0.06, (0.3, y, z), "DarkMetal", "X"))
        p.append(box((0.05, abs(y) + 0.02, 0.025), (-0.45, y / 2, z), "DarkMetal"))
    prop("pipes", p)


def bench():
    p = [box((1.2, 0.34, 0.06), (0, 0, 0.45), "Plastic", 0.025), box((1.2, 0.05, 0.3), (0, 0.17, 0.76), "Plastic", 0.02, (-0.1, 0, 0))]
    for x in (-0.5, 0.5):
        p.append(box((0.05, 0.3, 0.43), (x, 0, 0.22), "DarkMetal"))
        p.append(box((0.05, 0.04, 0.4), (x, 0.17, 0.6), "DarkMetal"))
    prop("bench", p)


def bin_():
    p = [cyl(0.17, 0.5, (0, 0, 0.26), "Metal", sides=16, radius2=0.2), cyl(0.21, 0.05, (0, 0, 0.53), "DarkMetal", sides=16)]
    p.append(box((0.12, 0.01, 0.12), (0, -0.19, 0.3), "Hazard", 0.002, (0.08, 0, 0)))
    prop("bin", p)


def debris():
    """Papers, pill bottles and broken pieces to scatter on the floor."""
    import random
    r = random.Random(4)
    p = []
    for _ in range(9):
        p.append(box((0.21, 0.29, 0.002), (r.uniform(-0.6, 0.6), r.uniform(-0.6, 0.6), 0.004 + r.random() * 0.006),
                     "Paper", 0, (0, 0, r.uniform(0, math.tau))))
    for _ in range(5):
        at = (r.uniform(-0.4, 0.4), r.uniform(-0.4, 0.4), 0.025)
        p.append(cyl(0.025, 0.08, at, "Fluid" if r.random() < 0.5 else "Glass", "X", sides=8))
    for _ in range(12):
        s = r.uniform(0.025, 0.09)
        p.append(box((s, s * 0.7, s * 0.4), (r.uniform(-0.7, 0.7), r.uniform(-0.7, 0.7), s * 0.2), "Paint", 0.004,
                     (r.random(), r.random(), r.random())))
    prop("debris", p)


def stone():
    """A lump of limestone: pale, rough, with flat broken faces."""
    import random
    r = random.Random(11)
    o = ball(0.09, (0, 0, 0.07), "Limestone", (1.2, 1.0, 0.8), sides=9)
    for v in o.data.vertices:
        v.co *= r.uniform(0.76, 1.18)
    for face in o.data.polygons:
        face.use_smooth = False
    prop("stone", [o])


def broken_pipe():
    """A burst pipe hanging out of the ceiling: what the spill on the floor leaked out of. Origin on the ceiling."""
    import random
    r = random.Random(6)
    p = [cyl(0.17, 0.04, (0, 0, -0.02), "DarkMetal", sides=14),
         cyl(0.085, 0.4, (0, 0, -0.22), "Metal", sides=14),
         cyl(0.112, 0.05, (0, 0, -0.26), "DarkMetal", sides=14)]
    for k in range(6):
        a = k / 6 * math.tau
        p.append(cyl(0.012, 0.07, (math.cos(a) * 0.098, math.sin(a) * 0.098, -0.26), "DarkMetal", sides=6))
    # The torn end: jagged teeth of different lengths.
    for k in range(11):
        a = k / 11 * math.tau
        length = r.uniform(0.025, 0.11)
        p.append(cyl(0.026, length, (math.cos(a) * 0.075, math.sin(a) * 0.075, -0.42 - length / 2), "Metal", sides=4,
                     radius2=0.001))
        p[-1].rotation_euler = (math.pi, 0, 0)
    p.append(ball(0.072, (0, 0, -0.43), "Sludge", (1, 1, 0.55)))
    for x, y, length in ((0.05, 0.02, 0.13), (-0.045, -0.04, 0.08), (0.0, 0.065, 0.05)):
        p.append(cyl(0.011, length, (x, y, -0.44 - length / 2), "Sludge", sides=6))
        p.append(ball(0.017, (x, y, -0.445 - length), "Sludge", sides=8))
    prop("broken_pipe", p)


# ---- Character ---------------------------------------------------------------------------------------

# name: (head, tail, parent, radius at head, radius at tail). A 1.75 m figure in an A pose facing -Y.
BONES = {
    "Hips": ((0, 0, 0.94), (0, 0, 1.05), None, 0.145, 0.135),
    "Spine": ((0, 0, 1.05), (0, 0, 1.24), "Hips", 0.13, 0.15),
    "Chest": ((0, 0, 1.24), (0, 0, 1.45), "Spine", 0.165, 0.15),
    "Neck": ((0, 0, 1.45), (0, -0.005, 1.55), "Chest", 0.055, 0.05),
    "Head": ((0, -0.005, 1.55), (0, -0.01, 1.76), "Neck", 0.10, 0.09),
}
for side, s in (("L", 1), ("R", -1)):
    BONES["UpperArm." + side] = ((s * 0.19, 0, 1.40), (s * 0.31, 0, 1.12), "Chest", 0.066, 0.046)
    BONES["LowerArm." + side] = ((s * 0.31, 0, 1.12), (s * 0.40, -0.02, 0.87), "UpperArm." + side, 0.046, 0.03)
    BONES["Hand." + side] = ((s * 0.40, -0.02, 0.87), (s * 0.44, -0.035, 0.76), "LowerArm." + side, 0.036, 0.022)
    BONES["UpperLeg." + side] = ((s * 0.095, 0, 0.94), (s * 0.11, -0.005, 0.51), "Hips", 0.092, 0.062)
    BONES["LowerLeg." + side] = ((s * 0.11, -0.005, 0.51), (s * 0.115, 0.01, 0.09), "UpperLeg." + side, 0.06, 0.044)
    BONES["Foot." + side] = ((s * 0.115, 0.03, 0.055), (s * 0.12, -0.16, 0.04), "LowerLeg." + side, 0.055, 0.045)


def segment_distance(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / ab.length_squared))
    return (p - (a + ab * t)).length, t


# The figure is built from separate, shaped parts (head, neck, torso, belt, legs, arms, hands, shoes) so each
# reads on its own. Every part is skinned only to its own bones: an arm never drags the torso with it.

def spline(keys, spacing):
    """Catmull-Rom through the key rings (x, y, z, half width, half depth)."""
    out = []
    for i in range(len(keys) - 1):
        p0, p1 = keys[max(i - 1, 0)], keys[i]
        p2, p3 = keys[i + 1], keys[min(i + 2, len(keys) - 1)]
        n = max(1, math.ceil(math.dist(p1[:3], p2[:3]) / spacing - 1e-6))
        for k in range(n):
            t = k / n
            out.append([0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t
                               + (3 * b - 3 * c + d - a) * t ** 3) for a, b, c, d in zip(p0, p1, p2, p3)])
    out.append(list(keys[-1]))
    return out


def loft(keys, mat, sides=16, spacing=0.025, power=2.0, caps=(0.5, 0.5), deform=None, tile=0.4):
    """A tube through elliptical cross-sections. mat is a name, or a function of a face's center giving one."""
    rings = spline(keys, spacing)
    centers = [Vector(r[:3]) for r in rings]
    bm = bmesh.new()
    loops, along = [], [0.0]
    # One reference axis for the whole tube, so the cross-sections never twist halfway along it.
    chord = (centers[-1] - centers[0]).normalized()
    ref = Vector((1, 0, 0)) if abs(chord.x) < 0.8 else Vector((0, 1, 0))
    for i, (c, ring) in enumerate(zip(centers, rings)):
        tangent = (centers[min(i + 1, len(rings) - 1)] - centers[max(i - 1, 0)]).normalized()
        side = (ref - tangent * ref.dot(tangent)).normalized()
        front = tangent.cross(side)
        verts = []
        for k in range(sides):
            angle = 2 * math.pi * k / sides
            cos, sin = math.cos(angle), math.sin(angle)
            x = math.copysign(abs(cos) ** (2 / power), cos) * max(ring[3], 0.001)
            y = math.copysign(abs(sin) ** (2 / power), sin) * max(ring[4], 0.001)
            co = c + side * x + front * y
            verts.append(bm.verts.new(deform(co) if deform else co))
        loops.append(verts)
        if i:
            along.append(along[-1] + (c - centers[i - 1]).length)
    uv = bm.loops.layers.uv.new("UVMap")
    girth = math.pi * (max(r[3] for r in rings) + max(r[4] for r in rings))
    for i in range(len(loops) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            face = bm.faces.new((loops[i][k], loops[i][j], loops[i + 1][j], loops[i + 1][k]))
            coords = ((k, i), (k + 1, i), (k + 1, i + 1), (k, i + 1))
            for corner, (u, v) in zip(face.loops, coords):
                corner[uv].uv = (u / sides * girth / tile, along[v] / tile)
    for end, direction, height in ((0, -1, caps[0]), (-1, 1, caps[1])):
        if height is None:
            continue
        tangent = (centers[1] - centers[0] if end == 0 else centers[-1] - centers[-2]).normalized()
        tip = centers[end] + tangent * direction * height * min(rings[end][3], rings[end][4])
        top = bm.verts.new(deform(tip) if deform else tip)
        ring = loops[end]
        for k in range(sides):
            face = bm.faces.new((ring[k], ring[(k + 1) % sides], top))
            for corner in face.loops:
                corner[uv].uv = (corner.vert.co.x / tile, corner.vert.co.y / tile)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    names = []
    for face in bm.faces:
        name = mat(face.calc_center_median()) if callable(mat) else mat
        if name not in names:
            names.append(name)
        face.material_index = names.index(name)
        face.smooth = True
    me = bpy.data.meshes.new("loft")
    bm.to_mesh(me)
    bm.free()
    for name in names:
        me.materials.append(material(name))
    return link(bpy.data.objects.new("loft", me))


def vertical(rows):
    """Rows of (z, half width, half depth, y) as loft keys."""
    return [(0, y, z, a, b) for z, a, b, y in rows]


def torso_parts():
    shirt = loft(vertical([
        (1.012, 0.158, 0.112, 0), (1.045, 0.147, 0.103, 0), (1.12, 0.134, 0.094, 0), (1.215, 0.150, 0.104, -0.002),
        (1.29, 0.166, 0.114, -0.006), (1.325, 0.173, 0.118, -0.007), (1.385, 0.192, 0.108, -0.002),
        (1.43, 0.190, 0.092, 0.003), (1.462, 0.148, 0.076, 0.004), (1.49, 0.072, 0.064, 0.002),
    ]), lambda c: "Accent" if 1.288 < c.z < 1.326 else "Shirt", sides=18, spacing=0.032, power=2.4, caps=(0.1, 0.1))
    collar = loft(vertical([(1.476, 0.100, 0.085, 0.001), (1.510, 0.081, 0.077, -0.001), (1.532, 0.072, 0.072, -0.004)]),
                  "Accent", sides=16, caps=(None, None))
    placket = loft([(0, -0.106, 1.335, 0.011, 0.004), (0, -0.108, 1.39, 0.011, 0.004), (0, -0.082, 1.465, 0.011, 0.004)],
                   "Accent", sides=6)
    belt = loft(vertical([(0.972, 0.152, 0.107, 0), (0.99, 0.157, 0.111, 0), (1.018, 0.155, 0.109, 0)]),
                "Shoe", sides=24, power=2.4, caps=(0.05, 0.05))
    buckle = box((0.052, 0.014, 0.036), (0, -0.113, 0.995), "Metal", 0.004)
    pelvis = loft(vertical([
        (0.865, 0.070, 0.055, 0.004), (0.895, 0.128, 0.088, 0.004), (0.945, 0.150, 0.104, 0.003),
        (0.985, 0.146, 0.101, 0),
    ]), "Pants", sides=24, power=2.3)
    upper = ["Hips", "Spine", "Chest"]
    return [(shirt, upper), (collar, ["Chest", "Neck"]), (placket, ["Chest"]), (belt, ["Hips", "Spine"]),
            (buckle, ["Hips"]), (pelvis, ["Hips", "UpperLeg.L", "UpperLeg.R"])]


def limb_parts(side, s):
    def path(rows):
        return [(s * x, y, z, a, b) for x, y, z, a, b in rows]

    leg = loft(path([
        (0.086, 0.002, 0.945, 0.076, 0.092), (0.095, 0.000, 0.86, 0.083, 0.090), (0.105, -0.003, 0.68, 0.068, 0.073),
        (0.110, -0.006, 0.545, 0.055, 0.060), (0.110, -0.006, 0.495, 0.055, 0.062), (0.112, 0.006, 0.38, 0.060, 0.067),
        (0.114, 0.008, 0.22, 0.047, 0.051), (0.115, 0.009, 0.125, 0.047, 0.052), (0.115, 0.009, 0.095, 0.052, 0.058),
    ]), "Pants", sides=10, spacing=0.042, caps=(0.4, 0.15))
    shoe = loft(path([
        (0.115, 0.075, 0.062, 0.038, 0.038), (0.115, 0.045, 0.070, 0.052, 0.052), (0.115, -0.005, 0.072, 0.054, 0.056),
        (0.117, -0.065, 0.055, 0.052, 0.036), (0.118, -0.125, 0.048, 0.054, 0.029), (0.119, -0.165, 0.044, 0.040, 0.022),
    ]), "Shoe", sides=12, spacing=0.03, power=2.6)
    sole = loft(path([
        (0.115, 0.086, 0.016, 0.040, 0.016), (0.115, 0.045, 0.016, 0.058, 0.016), (0.116, -0.04, 0.016, 0.056, 0.016),
        (0.118, -0.125, 0.016, 0.060, 0.016), (0.119, -0.178, 0.018, 0.038, 0.014),
    ]), "Shoe", sides=8, spacing=0.04, power=4.0, caps=(0.2, 0.2))
    ankle = loft(path([(0.115, 0.014, 0.075, 0.046, 0.052), (0.115, 0.012, 0.125, 0.041, 0.047)]), "Shoe", sides=14)

    sleeve = loft(path([
        (0.140, 0.0, 1.418, 0.032, 0.048), (0.188, 0.0, 1.396, 0.052, 0.064), (0.222, 0.0, 1.338, 0.055, 0.058),
        (0.258, 0.0, 1.262, 0.051, 0.051), (0.275, 0.0, 1.222, 0.050, 0.050),
    ]), "Shirt", sides=14, spacing=0.024, caps=(0.7, None))
    cuff = loft(path([(0.268, 0.0, 1.238, 0.054, 0.054), (0.281, 0.0, 1.208, 0.054, 0.054)]), "Accent", sides=14,
                caps=(0.1, 0.1))
    arm = loft(path([
        (0.255, 0.000, 1.270, 0.044, 0.044), (0.285, 0.000, 1.185, 0.043, 0.044), (0.310, 0.000, 1.120, 0.035, 0.037),
        (0.328, -0.004, 1.070, 0.042, 0.043), (0.355, -0.010, 0.995, 0.035, 0.037), (0.392, -0.018, 0.895, 0.022, 0.029),
        (0.402, -0.020, 0.862, 0.021, 0.029),
    ]), "Skin", sides=8, spacing=0.036)

    palm = loft(path([
        (0.399, -0.019, 0.874, 0.019, 0.026), (0.408, -0.022, 0.845, 0.018, 0.037), (0.418, -0.026, 0.815, 0.016, 0.041),
        (0.424, -0.028, 0.798, 0.012, 0.039),
    ]), "Skin", sides=14, spacing=0.016, power=2.5)
    fingers = []
    for y, length, r in ((-0.056, 0.072, 0.0105), (-0.035, 0.082, 0.011), (-0.014, 0.076, 0.0105), (0.006, 0.060, 0.0095)):
        base = (0.422, y, 0.804)
        mid = (0.428, y + (y + 0.025) * 0.15, 0.804 - length * 0.55)
        tip = (0.416, y + (y + 0.025) * 0.25, 0.804 - length)
        fingers.append(loft(path([(*base, r, r * 1.05), (*mid, r * 0.92, r * 0.95), (*tip, r * 0.72, r * 0.75)]),
                            "Skin", sides=7, spacing=0.022, caps=(0.5, 1.0)))
    fingers.append(loft(path([
        (0.400, -0.040, 0.852, 0.015, 0.016), (0.398, -0.066, 0.826, 0.0125, 0.0125), (0.397, -0.075, 0.790, 0.0095, 0.0095),
    ]), "Skin", sides=8, spacing=0.022, caps=(0.5, 1.0)))

    lower = ["UpperLeg." + side, "LowerLeg." + side]
    upper = ["UpperArm." + side, "LowerArm." + side]
    parts = [(leg, ["Hips"] + lower), (shoe, ["Foot." + side]), (sole, ["Foot." + side]),
             (ankle, ["LowerLeg." + side, "Foot." + side]), (sleeve, ["Chest", "UpperArm." + side]),
             (cuff, ["UpperArm." + side]), (arm, upper), (palm, ["Hand." + side, "LowerArm." + side])]
    return parts + [(o, ["Hand." + side]) for o in fingers]


HEAD_ROWS = [
    (1.572, 0.027, 0.023, -0.069), (1.586, 0.051, 0.052, -0.048), (1.610, 0.069, 0.080, -0.027),
    (1.640, 0.074, 0.094, -0.014), (1.672, 0.080, 0.098, -0.008), (1.708, 0.082, 0.101, -0.005),
    (1.740, 0.075, 0.092, -0.001), (1.764, 0.056, 0.069, 0.001), (1.778, 0.028, 0.036, 0.003),
]
EYE_X, EYE_Z, EYE_Y, EYE_R = 0.031, 1.668, -0.0815, 0.0125
LID_W, LID_UP, LID_DOWN = 0.0120, 0.0050, 0.0040  # half width and heights of the eye opening


def bump(x, z, cx, cz, rx, rz):
    return math.exp(-(((x - cx) / rx) ** 2 + ((z - cz) / rz) ** 2))


def step(lo, hi, v):
    t = max(0.0, min(1.0, (v - lo) / (hi - lo)))
    return t * t * (3 - 2 * t)


def relief(x, z):
    """How far the face stands out from the plain skull shape, forward being positive."""
    ax = abs(x)
    out = -0.0115 * bump(ax, z, EYE_X, EYE_Z + 0.001, 0.017, 0.0115)           # eye sockets
    out += 0.0050 * bump(ax, z, 0.028, 1.6855, 0.026, 0.0065)                  # brow ridge
    out += 0.0045 * bump(ax, z, 0.050, 1.650, 0.018, 0.014)                    # cheekbones
    out -= 0.0035 * bump(ax, z, 0.044, 1.618, 0.018, 0.016)                    # hollow cheeks
    # Nose: a bridge that grows down to the tip, then ends sharply above the lip.
    down = max(0.0, min(1.0, (1.683 - z) / 0.039))
    along = step(1.6345, 1.6425, z) * (1 - step(1.678, 1.692, z))
    out += (0.0055 + 0.0165 * down ** 1.4) * along * math.exp(-(x / (0.0052 + 0.0036 * down)) ** 2)
    out += 0.0085 * bump(ax, z, 0.0105, 1.6415, 0.0052, 0.0050)                # wings
    out -= 0.0016 * bump(x, z, 0, 1.628, 0.0030, 0.0060)                       # groove under the nose
    # Mouth.
    wide = max(0.0, 1 - (x / 0.027) ** 2)
    out += 0.0050 * math.exp(-((z - 1.6165) / 0.0034) ** 2) * wide
    out += 0.0056 * math.exp(-((z - 1.6058) / 0.0042) ** 2) * wide
    out -= 0.0034 * math.exp(-((z - 1.6112) / 0.0014) ** 2) * wide
    out -= 0.0030 * bump(x, z, 0, 1.5975, 0.022, 0.0045)
    out += 0.0055 * bump(x, z, 0, 1.5855, 0.020, 0.0085)                       # chin
    return out


def lid_edge(dx, upper):
    arch = max(0.0, 1 - (dx / LID_W) ** 2)
    return LID_UP * arch if upper else -LID_DOWN * arch


def over_eye(x, z, clearance):
    """The y of the surface that lies this far outside the eyeball, or None beside it."""
    d = (abs(x) - EYE_X) ** 2 + (z - EYE_Z) ** 2
    r = (EYE_R + clearance) ** 2
    return EYE_Y - math.sqrt(r - d) if d < r else None


def spread(stops):
    """Values from the first stop to the last, with the given step inside each span."""
    out = []
    for (a, gap), (b, _) in zip(stops, stops[1:]):
        n = max(1, round((b - a) / gap))
        out += [a + (b - a) * i / n for i in range(n)]
    return out + [stops[-1][0]]


def head_mesh():
    """One surface for the whole head: features are shaped into it, with real openings for the eyes."""
    heights = spread([(1.572, 0.007), (1.593, 0.0042), (1.696, 0.014), (1.778, 0)])
    half = spread([(0.0, 0.060), (0.62, 0.15), (1.4, 0.40), (math.pi, 0)])
    angles = [-t for t in reversed(half[1:])] + half[:-1]  # -pi .. just under +pi, 0 is the face
    rows = spline(vertical(HEAD_ROWS), 0.004)

    def shape(z):
        for p, q in zip(rows, rows[1:]):
            if p[2] <= z <= q[2]:
                t = (z - p[2]) / max(q[2] - p[2], 1e-6)
                return [p[i] + (q[i] - p[i]) * t for i in (1, 3, 4)]
        return [rows[-1][i] for i in (1, 3, 4)]

    bm = bmesh.new()
    grid = []
    for z in heights:
        cy, a, b = shape(z)
        ring = []
        for t in angles:
            x, y = a * math.sin(t), cy - b * math.cos(t)
            front = step(0.15, 0.6, math.cos(t))
            y -= relief(x, z) * front
            lid = over_eye(x, z, 0.0013)
            if lid is not None and front > 0.5:
                y = min(y, lid)
            ring.append(bm.verts.new((x, y, z)))
        grid.append(ring)
    uv = bm.loops.layers.uv.new("UVMap")
    n = len(angles)

    def u_of(k):
        return (angles[k % n] + (2 * math.pi if k == n else 0)) / (2 * math.pi) + 0.5

    def v_of(z):
        return (z - 1.56) / 0.23

    for i in range(len(grid) - 1):
        for k in range(n):
            j = (k + 1) % n
            face = bm.faces.new((grid[i][k], grid[i][j], grid[i + 1][j], grid[i + 1][k]))
            for loop, (c, r) in zip(face.loops, ((k, i), (k + 1, i), (k + 1, i + 1), (k, i + 1))):
                loop[uv].uv = (u_of(c), v_of(heights[r]))
    for ring, height, dz in ((grid[0], heights[0], -0.004), (grid[-1], heights[-1], 0.004)):
        cy = shape(height)[0]
        tip = bm.verts.new((0, cy, height + dz))
        for k in range(n):
            j = (k + 1) % n
            face = bm.faces.new((ring[j], ring[k], tip) if dz < 0 else (ring[k], ring[j], tip))
            for loop in face.loops:
                if loop.vert is tip:
                    loop[uv].uv = (u_of(k), v_of(height + dz))
                else:
                    loop[uv].uv = (u_of(k if loop.vert is ring[k] else k + 1), v_of(height))

    # Open the eyes: remove the faces over the opening, then pull the rim exactly onto the almond outline.
    def inside(co):
        dx, dz = abs(co.x) - EYE_X, co.z - EYE_Z
        return co.y < -0.05 and abs(dx) < LID_W and lid_edge(dx, False) < dz < lid_edge(dx, True)

    bmesh.ops.delete(bm, geom=[f for f in bm.faces if inside(f.calc_center_median())], context="FACES")
    for v in bm.verts:
        dx, dz = abs(v.co.x) - EYE_X, v.co.z - EYE_Z
        if v.co.y < -0.05 and v.is_boundary and abs(dx) < LID_W * 1.5 and abs(dz) < 0.012:
            dx = max(-LID_W, min(LID_W, dx))
            dz = lid_edge(dx, dz > 0)
            x = math.copysign(EYE_X + dx, v.co.x)
            v.co = (x, over_eye(x, EYE_Z + dz, 0.0009), EYE_Z + dz)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for face in bm.faces:
        face.smooth = True
    me = bpy.data.meshes.new("head")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material("Face"))
    return link(bpy.data.objects.new("head", me))


def eye_cap(side, radius, angle, rings, sides, mat):
    """A round cap of the eyeball facing forward; its UVs are a flat picture of it."""
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    center = Vector((side * EYE_X, EYE_Y, EYE_Z))
    tip = bm.verts.new(center + Vector((0, -radius, 0)))
    loops = []
    for i in range(1, rings + 1):
        a = angle * i / rings
        turns = [2 * math.pi * k / sides for k in range(sides)]
        loops.append([bm.verts.new(center + radius * Vector((math.sin(a) * math.cos(t), -math.cos(a),
                                                             math.sin(a) * math.sin(t)))) for t in turns])
    faces = [bm.faces.new((tip, loops[0][k], loops[0][(k + 1) % sides])) for k in range(sides)]
    for a, b in zip(loops, loops[1:]):
        faces += [bm.faces.new((a[k], b[k], b[(k + 1) % sides], a[(k + 1) % sides])) for k in range(sides)]
    reach = radius * math.sin(angle)
    for face in faces:
        face.smooth = True
        for loop in face.loops:
            d = loop.vert.co - center
            loop[uv].uv = (0.5 + d.x / reach / 2, 0.5 + d.z / reach / 2)
    bm.normal_update()
    if sum(f.normal.y for f in faces) > 0:
        bmesh.ops.reverse_faces(bm, faces=faces)
    me = bpy.data.meshes.new("eye")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material(mat))
    return link(bpy.data.objects.new("eye", me))


def hair_line(co):
    front = max(0.0, min(1.0, (0.04 - co.y) / 0.12))  # 1 at the forehead, 0 behind the ears
    temple = 0.010 * math.exp(-((abs(co.x) - 0.060) / 0.014) ** 2) * front
    return 1.612 + 0.111 * front ** 0.6 + temple + 0.0018 * math.sin(co.x * 260) + 0.0014 * math.sin(co.x * 610)


def hair_mesh(head):
    """A close cap over the skull, cut along a hairline that is high on the forehead and low at the nape."""
    keys = vertical([(z + 0.004 * step(1.72, 1.77, z), a * 1.05 + 0.0018, b * 1.05 + 0.0018, y)
                     for z, a, b, y in HEAD_ROWS])
    keys[-1] = (0, 0.003, 1.789, 0.040, 0.048)
    hair = loft(keys, "Hair", sides=22, spacing=0.016, caps=(None, 0.28), tile=0.12)
    bm = bmesh.new()
    bm.from_mesh(hair.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v.co.z < hair_line(v.co) for v in f.verts)], context="FACES")
    bm.normal_update()
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons([v.co.copy() for v in head.data.vertices],
                                [list(p.vertices) for p in head.data.polygons])
    for v in bm.verts:
        if v.co.z < hair_line(v.co):
            v.co.z = hair_line(v.co)
    for v in bm.verts:
        if v.is_boundary:  # the edge lies on the skin, so one never looks in between hair and head
            point, normal, _, _ = tree.find_nearest(v.co)
            v.co = point + normal * 0.0008
    bm.to_mesh(hair.data)
    bm.free()
    return hair


def hair_cards(cap):
    """Locks of single hairs lying over the cap, combed from the crown; see-through between the hairs."""
    import random
    from mathutils.bvhtree import BVHTree
    r = random.Random(11)
    tree = BVHTree.FromPolygons([v.co.copy() for v in cap.data.vertices],
                                [list(p.vertices) for p in cap.data.polygons])
    middle = Vector((0, 0.0, 1.675))
    roots = []
    golden = math.pi * (3 - math.sqrt(5))
    for i in range(150):  # evenly spread directions over the upper head
        up = 1 - 1.55 * (i + 0.5) / 150
        flat = math.sqrt(max(0.0, 1 - up * up))
        d = Vector((math.cos(golden * i) * flat, math.sin(golden * i) * flat, up))
        hit = tree.ray_cast(middle + d * 0.3, -d, 0.3)[0]
        if hit is not None and hit.z > hair_line(hit) + 0.004:
            roots.append(hit)
    crown = Vector((0.012, 0.035, 1.79))
    bm = bmesh.new()
    uv = bm.loops.layers.uv.new("UVMap")
    for root in roots:
        point, normal, _, _ = tree.find_nearest(root)
        length = r.uniform(0.048, 0.068)
        column = r.randrange(4)
        width = r.uniform(0.018, 0.026)
        spine = []
        for s in range(4):
            t = s / 3
            flow = point - crown
            flow += Vector((-0.045, -0.02, 0)) * max(0.0, min(1.0, (0.03 - point.y) / 0.08))  # side parting
            flow = (flow - normal * flow.dot(normal)).normalized()
            lift = 0.0008 + 0.0030 * math.sin(math.pi * min(1.0, t * 0.8)) + r.uniform(0, 0.0010)
            spine.append((point + normal * lift, normal.cross(flow).normalized()))
            ahead, normal2, _, _ = tree.find_nearest(point + flow * length / 3)
            if (ahead - point).length < length / 9:  # past the edge of the cap: let the tip hang on
                ahead, normal2 = point + flow * length / 3, normal
            point, normal = ahead, normal2
        rows = []
        for s, (at, side) in enumerate(spine):
            w = width * (1 - 0.45 * s / 3) / 2
            rows.append((bm.verts.new(at - side * w), bm.verts.new(at + side * w)))
        for s in range(3):
            face = bm.faces.new((rows[s][0], rows[s][1], rows[s + 1][1], rows[s + 1][0]))
            face.smooth = True
            for loop, (u, v) in zip(face.loops, ((0, s), (1, s), (1, s + 1), (0, s + 1))):
                loop[uv].uv = ((column + u) / 4, 1 - v / 3)
    bm.normal_update()
    for face in bm.faces:  # all face away from the head, so they are lit like it
        if face.normal.dot(face.calc_center_median() - middle) < 0:
            face.normal_flip()
    me = bpy.data.meshes.new("locks")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material("HairCards"))
    return link(bpy.data.objects.new("locks", me))


def head_parts():
    neck = loft(vertical([(1.440, 0.088, 0.072, 0.006), (1.495, 0.080, 0.071, 0.001), (1.545, 0.064, 0.064, -0.006),
                          (1.605, 0.057, 0.055, -0.008), (1.635, 0.048, 0.050, 0.000)]), "Skin", sides=14)
    head = head_mesh()
    parts = [head]  # hair is a choice of its own (character_extras)
    for s in (1, -1):
        # Ears: a curled rim around a shallow bowl.
        parts.append(loft([(s * x, y, z, a, a) for x, y, z, a in (
            (0.076, -0.006, 1.649, 0.0032), (0.081, 0.004, 1.642, 0.0042), (0.083, 0.012, 1.658, 0.0036),
            (0.0855, 0.013, 1.677, 0.0038), (0.084, 0.003, 1.688, 0.0038), (0.078, -0.006, 1.679, 0.0025))],
            "Skin", sides=7, spacing=0.011))
        parts.append(ball(0.017, (s * 0.0765, 0.004, 1.664), "Skin", (0.28, 0.72, 1.2), sides=10))
        parts.append(eye_cap(s, EYE_R, 1.25, 3, 14, "Eye"))
        parts.append(eye_cap(s, EYE_R + 0.00025, 0.47, 2, 12, "Iris"))
    return [(neck, ["Chest", "Neck", "Head"])] + [(o, ["Head"]) for o in parts]


def patch(source, at, radius, seed, lift=0.0032):
    """A ragged blood stain with a few runs, laid onto the surface of a part."""
    from mathutils.bvhtree import BVHTree
    tree = BVHTree.FromPolygons([v.co.copy() for v in source.data.vertices],
                                [list(p.vertices) for p in source.data.polygons])
    point, normal, _, _ = tree.find_nearest(Vector(at))
    right = Vector((0, 0, 1)).cross(normal).normalized()
    up = normal.cross(right)

    def onto(u, v):
        flat = point + right * u + up * v
        hit, n, _, _ = tree.ray_cast(flat + normal * 0.05, -normal, 0.12)
        if hit is None:
            hit, n, _, _ = tree.find_nearest(flat)
        return hit + n * lift

    bm = bmesh.new()
    spokes, steps = 14, 3
    middle = bm.verts.new(onto(0, 0))
    rings = []
    for step in range(1, steps + 1):
        ring = []
        for k in range(spokes):
            angle = 2 * math.pi * k / spokes
            ragged = 0.84 + 0.15 * math.sin(angle * 3 + seed) + 0.10 * math.sin(angle * 7 + seed * 2.3)
            r = radius * ragged * step / steps
            ring.append(bm.verts.new(onto(math.cos(angle) * r * 0.85, math.sin(angle) * r)))
        rings.append(ring)
    for k in range(spokes):
        j = (k + 1) % spokes
        bm.faces.new((middle, rings[0][k], rings[0][j]))
        for a, b in zip(rings, rings[1:]):
            bm.faces.new((a[k], b[k], b[j], a[j]))
    for i, (off, length) in enumerate(((-0.45, 1.5), (0.1, 2.2), (0.5, 1.1))):  # runs
        u, width = off * radius, radius * 0.11
        left_side, right_side = [], []
        for step in range(6):
            t = step / 5
            v = -radius * (0.4 + length * t)
            w = width * (1 - 0.7 * t)
            sway = radius * 0.06 * math.sin(t * 5 + seed + i)
            left_side.append(bm.verts.new(onto(u + sway - w, v)))
            right_side.append(bm.verts.new(onto(u + sway + w, v)))
        for k in range(5):
            bm.faces.new((left_side[k], left_side[k + 1], right_side[k + 1], right_side[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.faces.ensure_lookup_table()
    if bm.faces[0].normal.dot(normal) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    for face in bm.faces:
        face.smooth = True
    me = bpy.data.meshes.new("patch")
    bm.to_mesh(me)
    bm.free()
    layer = me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        d = me.vertices[loop.vertex_index].co - point
        layer.data[loop.index].uv = (d.dot(right) / 0.2 + seed * 0.37, d.dot(up) / 0.2 + seed * 0.61)
    me.materials.append(material("Wound"))
    return link(bpy.data.objects.new("patch", me))


def gore_parts(parts):
    """Wounds and blood that only zombies show; each stain moves with the part it lies on."""
    def find(bones, z):
        for o, owned in parts:
            zs = [v.co.z for v in o.data.vertices]
            if owned == bones and min(zs) <= z <= max(zs):
                return o, owned
        raise LookupError((bones, z))

    torso, face = ["Hips", "Spine", "Chest"], ["Head"]
    out = []
    for bones, at, radius, seed in (
            (torso, (0.05, -0.11, 1.37), 0.075, 1), (torso, (-0.10, -0.08, 1.14), 0.055, 4),
            (torso, (-0.04, 0.11, 1.30), 0.070, 9), (face, (0.026, -0.092, 1.596), 0.017, 2),
            (["UpperArm.L", "LowerArm.L"], (0.35, -0.04, 1.03), 0.045, 3),
            (["UpperArm.R", "LowerArm.R"], (-0.38, -0.04, 0.93), 0.040, 6),
            (["Hips", "UpperLeg.R", "LowerLeg.R"], (-0.10, -0.07, 0.62), 0.060, 5)):
        source, owned = find(bones, at[2])
        out.append((patch(source, at, radius, seed), owned))
    return out


def skin_weights(obj, bones):
    """Weights among the part's own bones, blending where two of them are about as near."""
    groups = {name: obj.vertex_groups.new(name=name) for name in bones}
    for v in obj.data.vertices:
        near = sorted((segment_distance(v.co, Vector(BONES[n][0]), Vector(BONES[n][1]))[0], n) for n in bones)
        weights = [(name, math.exp(-(d - near[0][0]) / 0.018)) for d, name in near[:3]]
        total = sum(w for _, w in weights)
        for name, w in weights:
            groups[name].add([v.index], w / total, "REPLACE")


def skinned(name, parts, rig):
    bpy.context.view_layer.update()
    for o, bones in parts:
        o.data.transform(o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
        if not o.data.uv_layers:
            cube_uv(o, 0.4)
        o.data.uv_layers[0].name = "UVMap"
        skin_weights(o, bones)
    obj = join(name, [o for o, _ in parts])
    obj.parent = rig
    mod = obj.modifiers.new("armature", "ARMATURE")
    mod.object = rig
    return obj


def armature():
    data = bpy.data.armatures.new("Rig")
    rig = link(bpy.data.objects.new("Rig", data))
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode="EDIT")
    for name, (head, tail, parent, _, _) in BONES.items():
        b = data.edit_bones.new(name)
        b.head, b.tail = head, tail
        if parent:
            b.parent = data.edit_bones[parent]
    bpy.ops.object.mode_set(mode="OBJECT")
    return rig


# Poses are written as rotations in degrees around the armature's axes (X = swing forward/back, negative is
# forward for limbs; positive leans the spine forward), plus the hips' height offset.
def key_pose(rig, frame, pose, drop=0.0):
    for pb in rig.pose.bones:
        rx, ry, rz = pose.get(pb.name, (0, 0, 0))
        rest = pb.bone.matrix_local.to_quaternion()
        world = (Quaternion((0, 0, 1), math.radians(rz)) @ Quaternion((0, 1, 0), math.radians(ry))
                 @ Quaternion((1, 0, 0), math.radians(rx)))
        pb.rotation_mode = "QUATERNION"
        pb.rotation_quaternion = rest.inverted() @ world @ rest
        pb.keyframe_insert("rotation_quaternion", frame=frame)
        if pb.name == "Hips":
            pb.location = rest.inverted() @ Vector((0, 0, drop))
            pb.keyframe_insert("location", frame=frame)


def action(rig, name, keys):
    act = bpy.data.actions.new(name)
    act.use_fake_user = True
    rig.animation_data_create()
    rig.animation_data.action = act
    for frame, pose, drop in keys:
        key_pose(rig, frame, pose, drop)


def mirrored(pose):
    out = {}
    for name, (rx, ry, rz) in pose.items():
        if name.endswith(".L"):
            out[name[:-1] + "R"] = (rx, -ry, -rz)
        elif name.endswith(".R"):
            out[name[:-1] + "L"] = (rx, -ry, -rz)
        else:
            out[name] = (rx, -ry, -rz)
    return out


def cycle(rig, name, length, contact, passing, contact_drop, passing_drop):
    """A walk or run from two poses (left foot leading, then passing); the other half is mirrored."""
    q = length // 4
    action(rig, name, [
        (1, contact, contact_drop), (1 + q, passing, passing_drop), (1 + 2 * q, mirrored(contact), contact_drop),
        (1 + 3 * q, mirrored(passing), passing_drop), (1 + 4 * q, contact, contact_drop),
    ])


def animations(rig):
    relaxed = {"UpperArm.L": (0, 12, 0), "UpperArm.R": (0, -12, 0), "LowerArm.L": (-12, 0, 0), "LowerArm.R": (-12, 0, 0)}
    breathe = dict(relaxed, Chest=(-2.5, 0, 0), Head=(2, 0, 4))
    action(rig, "Idle", [(1, relaxed, 0), (31, breathe, 0.006), (61, relaxed, 0)])

    cycle(rig, "Walk", 28,
          {"UpperLeg.L": (-27, 0, 0), "LowerLeg.L": (6, 0, 0), "UpperLeg.R": (22, 0, 0), "LowerLeg.R": (18, 0, 0),
           "UpperArm.L": (18, 12, 0), "UpperArm.R": (-20, -12, 0), "LowerArm.L": (-12, 0, 0), "LowerArm.R": (-26, 0, 0),
           "Spine": (4, 0, 5)},
          {"UpperLeg.L": (-4, 0, 0), "LowerLeg.L": (8, 0, 0), "UpperLeg.R": (-12, 0, 0), "LowerLeg.R": (58, 0, 0),
           "UpperArm.L": (0, 12, 0), "UpperArm.R": (0, -12, 0), "LowerArm.L": (-14, 0, 0), "LowerArm.R": (-14, 0, 0),
           "Spine": (4, 0, 0)},
          -0.025, 0.012)
    cycle(rig, "Run", 20,
          {"UpperLeg.L": (-52, 0, 0), "LowerLeg.L": (24, 0, 0), "UpperLeg.R": (30, 0, 0), "LowerLeg.R": (62, 0, 0),
           "UpperArm.L": (42, 10, 0), "UpperArm.R": (-48, -10, 0), "LowerArm.L": (-70, 0, 0), "LowerArm.R": (-85, 0, 0),
           "Spine": (14, 0, 8), "Head": (-8, 0, -4)},
          {"UpperLeg.L": (-6, 0, 0), "LowerLeg.L": (30, 0, 0), "UpperLeg.R": (-34, 0, 0), "LowerLeg.R": (100, 0, 0),
           "UpperArm.L": (0, 10, 0), "UpperArm.R": (0, -10, 0), "LowerArm.L": (-78, 0, 0), "LowerArm.R": (-78, 0, 0),
           "Spine": (16, 0, 0), "Head": (-8, 0, 0)},
          -0.06, 0.03)

    # Zombies: on their feet and nearly upright (a deep hunch reads as still bitten), head crooked, arms
    # reaching, dragging one leg.
    reach = {"Spine": (5, 4, 0), "Chest": (3, 0, 0), "Neck": (-2, 0, 0), "Head": (-4, 22, 8),
             "UpperArm.L": (-78, 6, 0), "LowerArm.L": (-14, 0, 0), "Hand.L": (28, 0, 0),
             "UpperArm.R": (-55, -14, 0), "LowerArm.R": (-34, 0, 0), "Hand.R": (35, 0, 0)}
    sway = dict(reach, Spine=(7, -5, 3), Head=(0, -16, -6))
    sway["UpperArm.L"], sway["UpperArm.R"] = (-66, 8, 0), (-68, -10, 0)
    action(rig, "ZombieIdle", [(1, reach, -0.02), (28, sway, -0.035), (55, reach, -0.02)])
    action(rig, "ZombieWalk", [
        (1, dict(reach, **{"UpperLeg.L": (-28, 0, 0), "LowerLeg.L": (14, 0, 0), "UpperLeg.R": (20, 0, 0), "LowerLeg.R": (24, 0, 0)}), -0.06),
        (11, dict(sway, **{"UpperLeg.L": (-4, 0, 0), "LowerLeg.L": (10, 0, 0), "UpperLeg.R": (-2, 0, 0), "LowerLeg.R": (46, 0, 0)}), -0.02),
        (21, dict(reach, **{"UpperLeg.L": (18, 0, 0), "LowerLeg.L": (16, 0, 0), "UpperLeg.R": (-16, 0, 0), "LowerLeg.R": (8, 0, 0)}), -0.05),
        (33, dict(sway, **{"UpperLeg.L": (-8, 0, 0), "LowerLeg.L": (52, 0, 0), "UpperLeg.R": (0, 0, 0), "LowerLeg.R": (8, 0, 0)}), -0.02),
        (43, dict(reach, **{"UpperLeg.L": (-28, 0, 0), "LowerLeg.L": (14, 0, 0), "UpperLeg.R": (20, 0, 0), "LowerLeg.R": (24, 0, 0)}), -0.06),
    ])
    lunge = dict(reach, Spine=(11, 0, 6), Head=(-12, 14, 0))
    lunge["UpperArm.L"], lunge["UpperArm.R"] = (-100, 8, 0), (-88, -8, 0)
    cycle(rig, "ZombieRun", 20,
          dict(lunge, **{"UpperLeg.L": (-48, 0, 0), "LowerLeg.L": (28, 0, 0), "UpperLeg.R": (28, 0, 0), "LowerLeg.R": (55, 0, 0)}),
          dict(lunge, **{"UpperLeg.L": (-8, 0, 0), "LowerLeg.L": (30, 0, 0), "UpperLeg.R": (-30, 0, 0), "LowerLeg.R": (90, 0, 0)}),
          -0.08, -0.01)

    # Freshly infected: down on both knees, shaking.
    kneel = {"UpperLeg.L": (-8, 0, 0), "LowerLeg.L": (95, 0, 0), "UpperLeg.R": (-8, 0, 0), "LowerLeg.R": (95, 0, 0),
             "Spine": (28, 0, 0), "Chest": (22, 0, 0), "Head": (30, 0, 0),
             "UpperArm.L": (-35, -8, 0), "LowerArm.L": (-70, 0, 0), "UpperArm.R": (-35, 8, 0), "LowerArm.R": (-70, 0, 0)}
    shake = dict(kneel, Spine=(32, 3, 4), Head=(18, -9, -8))
    action(rig, "Frozen", [(1, kneel, -0.43), (7, shake, -0.43), (13, kneel, -0.43), (21, shake, -0.425), (31, kneel, -0.43)])

    # Working on a console.
    work = {"Spine": (10, 0, 0), "Head": (16, 0, 0), "UpperArm.L": (-42, 4, 0), "LowerArm.L": (-55, 0, 0),
            "UpperArm.R": (-42, -4, 0), "LowerArm.R": (-55, 0, 0)}
    work2 = dict(work, **{"LowerArm.L": (-68, 0, 0), "LowerArm.R": (-44, 0, 0), "Head": (20, 0, 5)})
    action(rig, "Work", [(1, work, 0), (8, work2, 0), (15, work, 0)])

    # Biting: rears back, drives the head forward and down with both arms grabbing, worries the flesh, lets go.
    wind = {"Spine": (-8, 0, 0), "Chest": (-6, 0, 0), "Head": (-24, 0, 0),
            "UpperArm.L": (-62, 34, 0), "UpperArm.R": (-62, -34, 0), "LowerArm.L": (-50, 0, 0), "LowerArm.R": (-50, 0, 0),
            "Hand.L": (30, 0, 0), "Hand.R": (30, 0, 0)}
    clamp = {"Spine": (16, 0, 0), "Chest": (10, 0, 0), "Neck": (8, 0, 0), "Head": (2, 24, 0),
             "UpperArm.L": (-96, -6, 0), "UpperArm.R": (-90, 6, 0), "LowerArm.L": (-34, 0, -22), "LowerArm.R": (-40, 0, 22),
             "Hand.L": (34, 0, 0), "Hand.R": (34, 0, 0)}
    tear = dict(clamp, Spine=(14, -5, -4), Head=(10, 2, -14), Chest=(9, -4, 0))
    rip = dict(clamp, Spine=(18, 5, 4), Head=(-6, 36, 12), Chest=(11, 4, 0))
    action(rig, "Bite", [(1, reach, -0.02), (6, wind, -0.01), (11, clamp, -0.07), (16, tear, -0.08), (20, rip, -0.06),
                         (24, tear, -0.08), (28, rip, -0.07), (33, clamp, -0.07), (39, wind, -0.03), (46, reach, -0.02)])
    # Being bitten: the head is wrenched aside, the back arches, the arms fight it off, the knees give way.
    caught = {"Spine": (-10, 8, 0), "Chest": (-8, 6, 0), "Neck": (-6, 14, 0), "Head": (-14, 24, 10),
              "UpperArm.L": (-60, 30, 0), "UpperArm.R": (-45, -42, 0), "LowerArm.L": (-85, 0, 0), "LowerArm.R": (-60, 0, 0),
              "UpperLeg.L": (-10, 0, 0), "LowerLeg.L": (20, 0, 0), "UpperLeg.R": (6, 0, 0), "LowerLeg.R": (12, 0, 0)}
    fight = dict(caught, Spine=(-14, -4, -8), Head=(-20, 30, -6))
    fight["UpperArm.L"], fight["UpperArm.R"] = (-40, 48, 0), (-80, -24, 0)
    sag = dict(caught, Spine=(8, 6, 0), Head=(10, 22, 6))
    sag.update({"LowerLeg.L": (70, 0, 0), "LowerLeg.R": (62, 0, 0), "UpperLeg.L": (-26, 0, 0), "UpperLeg.R": (-18, 0, 0)})
    action(rig, "Bitten", [(1, relaxed, 0), (9, caught, -0.02), (15, fight, -0.04), (21, caught, -0.03),
                           (27, fight, -0.05), (33, caught, -0.08), (46, sag, -0.26)])
    rig.animation_data.action = bpy.data.actions["Idle"]


def character():
    rig = armature()
    parts = torso_parts() + head_parts()
    for side, sign in (("L", 1), ("R", -1)):
        parts += limb_parts(side, sign)
    stains = gore_parts(parts)  # copied from the parts before they are merged
    extra = character_extras.pieces(sys.modules[__name__], parts)  # these too
    meshes = [skinned("Body", parts, rig), skinned("Gore", stains, rig)]
    meshes += [skinned(name, owned, rig) for name, owned in extra.items()]
    for o in meshes:
        character_extras.shape_keys(sys.modules[__name__], o)
        if o.name == "Maw":
            character_extras.shut_key(o)
        print("[make]", o.name, "triangles:", sum(len(p.vertices) - 2 for p in o.data.polygons))
    body, gore = meshes[0], meshes[1]
    animations(rig)
    col = bpy.data.collections.new("export:character")
    bpy.context.scene.collection.children.link(col)
    for o in [rig] + meshes:
        col.objects.link(o)
        bpy.context.scene.collection.objects.unlink(o)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30


def save(name):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCES, name), compress=True)


def jaws():
    col = bpy.data.collections.new("export:jaws")
    bpy.context.scene.collection.children.link(col)
    for o in character_extras.jaws(sys.modules[__name__]):
        col.objects.link(o)
        bpy.context.scene.collection.objects.unlink(o)


# A player wears several pieces over a 10k body, and the headset allows 15k for the whole character.
PIECE_TRIANGLES = 500


def lighten(o, most):
    """Thins a mesh down to at most about `most` triangles; weights and UVs follow. Before any shape key."""
    count = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if count <= most:
        return
    thin = o.modifiers.new("thin", "DECIMATE")
    thin.ratio = most / count
    bpy.context.view_layer.objects.active = o
    bpy.ops.object.modifier_move_to_index(modifier=thin.name, index=0)
    bpy.ops.object.modifier_apply(modifier=thin.name)


def costumes():
    """Skins and outfits: every piece on the character's own skeleton, with the same body shapes."""
    rig = armature()
    meshes = []
    for name, owned in costume_pieces.pieces(sys.modules[__name__], character_extras).items():
        o = skinned(name, owned, rig)
        lighten(o, PIECE_TRIANGLES)
        character_extras.shape_keys(sys.modules[__name__], o)
        meshes.append(o)
        print("[make]", name, "triangles:", sum(len(p.vertices) - 2 for p in o.data.polygons))
    col = bpy.data.collections.new("export:costumes")
    bpy.context.scene.collection.children.link(col)
    for o in [rig] + meshes:
        col.objects.link(o)
        bpy.context.scene.collection.objects.unlink(o)


def main():
    os.makedirs(SOURCES, exist_ok=True)
    fresh()
    make_textures.make_all(os.path.join(SOURCES, "textures"))
    make_textures.face(os.path.join(SOURCES, "textures"), HEAD_ROWS)
    for make in (bed, gurney, iv_stand, cabinet, locker, wheelchair, crate, console, ceiling_lamp, pipes, bench,
                 bin_, debris, stone, broken_pipe):
        make()
    wall_details.make(sys.modules[__name__])
    save("hospital_props.blend")
    fresh()
    character()
    save("character.blend")
    fresh()
    jaws()
    save("jaws.blend")
    fresh()
    costumes()
    save("costumes.blend")
    print("[make] done")


if __name__ == "__main__":
    main()
