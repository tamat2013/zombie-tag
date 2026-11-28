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

# Material name -> preview color. Unity builds the real materials by these names.
COLORS = {
    "Metal": (0.45, 0.47, 0.48), "DarkMetal": (0.12, 0.13, 0.14), "Paint": (0.62, 0.66, 0.62),
    "Mattress": (0.55, 0.62, 0.60), "Sheet": (0.80, 0.78, 0.72), "Wood": (0.40, 0.26, 0.13),
    "Rubber": (0.03, 0.03, 0.03), "Plastic": (0.20, 0.22, 0.22), "Screen": (0.1, 0.9, 0.4),
    "Glass": (0.35, 0.55, 0.55), "Red": (0.55, 0.03, 0.03), "Light": (0.95, 0.97, 1.0),
    "Paper": (0.75, 0.72, 0.62), "Fluid": (0.55, 0.12, 0.10), "Hazard": (0.9, 0.65, 0.05),
    "Skin": (0.72, 0.52, 0.40), "Shirt": (0.3, 0.5, 0.9), "Accent": (0.1, 0.2, 0.5), "Pants": (0.10, 0.11, 0.14),
    "Hair": (0.08, 0.05, 0.03), "Shoe": (0.05, 0.04, 0.04), "Eye": (0.9, 0.9, 0.85), "Pupil": (0.02, 0.02, 0.02),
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
    o = ball(0.09, (0, 0, 0.07), "DarkMetal", (1.2, 1.0, 0.75), sides=8)
    prop("stone", [o])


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


def body_mesh():
    parts = []
    for name, (head, tail, _, r0, r1) in BONES.items():
        a, b = Vector(head), Vector(tail)
        steps = max(3, int((b - a).length / 0.025) + 1)
        for i in range(steps + 1):
            t = i / steps
            r = r0 + (r1 - r0) * t
            flat = (1.0, 0.72, 1.0) if name in ("Hips", "Spine", "Chest") else (1.0, 1.0, 1.0)
            if name in ("Hips", "Spine", "Chest"):
                flat = (1.12, 0.74, 1.0)
            parts.append(ball(r, a.lerp(b, t), "Skin", flat, sides=10))
    # Shoulders and head shape.
    for s in (1, -1):
        parts.append(ball(0.082, (s * 0.15, 0, 1.40), "Skin", sides=10))
    parts.append(ball(0.105, (0, -0.005, 1.66), "Skin", (0.95, 1.05, 1.15), sides=16))
    parts.append(ball(0.06, (0, -0.055, 1.595), "Skin", (1.0, 0.9, 0.8), sides=10))
    parts.append(ball(0.022, (0, -0.115, 1.645), "Skin", (0.8, 1.0, 1.2), sides=8))
    body = join("Body", parts)

    mod = body.modifiers.new("remesh", "REMESH")
    mod.mode = "VOXEL"
    mod.voxel_size = 0.016
    bpy.ops.object.modifier_apply(modifier=mod.name)
    mod = body.modifiers.new("smooth", "SMOOTH")
    mod.factor, mod.iterations = 0.6, 4
    bpy.ops.object.modifier_apply(modifier=mod.name)
    mod = body.modifiers.new("decimate", "DECIMATE")
    tris = sum(len(p.vertices) - 2 for p in body.data.polygons)
    mod.ratio = min(1.0, 11000 / tris)
    bpy.ops.object.modifier_apply(modifier=mod.name)
    return body


def nearest_bones(co):
    found = []
    for name, (head, tail, _, r0, r1) in BONES.items():
        d, t = segment_distance(co, Vector(head), Vector(tail))
        found.append((d - (r0 + (r1 - r0) * t), name))
    found.sort()
    return found


def dress(body):
    """Colors the body by region: hair, skin, shirt, trim, trousers, shoes."""
    me = body.data
    me.materials.clear()
    order = ["Skin", "Shirt", "Accent", "Pants", "Hair", "Shoe"]
    for m in order:
        me.materials.append(material(m))
    for poly in me.polygons:
        c = poly.center
        bone = nearest_bones(c)[0][1].split(".")[0]
        if bone == "Head":
            hair = c.z > 1.725 or (c.y > 0.01 and c.z > 1.63)
            mat = "Hair" if hair else "Skin"
        elif bone in ("Neck", "Hand"):
            mat = "Skin"
        elif bone == "LowerArm":
            mat = "Shirt" if c.z > 1.04 else "Skin"
        elif bone in ("Chest", "Spine", "UpperArm"):
            mat = "Accent" if 1.285 < c.z < 1.325 or c.z > 1.435 else "Shirt"
        elif bone == "Hips":
            mat = "Accent" if c.z > 1.0 else "Pants"
        elif bone == "Foot" or c.z < 0.11:
            mat = "Shoe"
        else:
            mat = "Pants"
        poly.material_index = order.index(mat)
        poly.use_smooth = True


def skin_weights(obj, rig, only=None):
    groups = {name: obj.vertex_groups.new(name=name) for name in BONES}
    for v in obj.data.vertices:
        if only:
            groups[only].add([v.index], 1.0, "REPLACE")
            continue
        near = nearest_bones(v.co)
        best = near[0][0]
        weights = [(name, math.exp(-(d - best) / 0.022)) for d, name in near[:3]]
        total = sum(w for _, w in weights)
        for name, w in weights:
            groups[name].add([v.index], w / total, "REPLACE")
    obj.parent = rig
    mod = obj.modifiers.new("armature", "ARMATURE")
    mod.object = rig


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

    # Zombies: hunched, head crooked, arms reaching, dragging one leg.
    reach = {"Spine": (18, 4, 0), "Chest": (12, 0, 0), "Neck": (-8, 0, 0), "Head": (-14, 22, 8),
             "UpperArm.L": (-78, 6, 0), "LowerArm.L": (-14, 0, 0), "Hand.L": (28, 0, 0),
             "UpperArm.R": (-55, -14, 0), "LowerArm.R": (-34, 0, 0), "Hand.R": (35, 0, 0)}
    sway = dict(reach, Spine=(22, -5, 3), Head=(-6, -16, -6))
    sway["UpperArm.L"], sway["UpperArm.R"] = (-66, 8, 0), (-68, -10, 0)
    action(rig, "ZombieIdle", [(1, reach, -0.02), (28, sway, -0.035), (55, reach, -0.02)])
    action(rig, "ZombieWalk", [
        (1, dict(reach, **{"UpperLeg.L": (-28, 0, 0), "LowerLeg.L": (14, 0, 0), "UpperLeg.R": (20, 0, 0), "LowerLeg.R": (24, 0, 0)}), -0.06),
        (11, dict(sway, **{"UpperLeg.L": (-4, 0, 0), "LowerLeg.L": (10, 0, 0), "UpperLeg.R": (-2, 0, 0), "LowerLeg.R": (46, 0, 0)}), -0.02),
        (21, dict(reach, **{"UpperLeg.L": (18, 0, 0), "LowerLeg.L": (16, 0, 0), "UpperLeg.R": (-16, 0, 0), "LowerLeg.R": (8, 0, 0)}), -0.05),
        (33, dict(sway, **{"UpperLeg.L": (-8, 0, 0), "LowerLeg.L": (52, 0, 0), "UpperLeg.R": (0, 0, 0), "LowerLeg.R": (8, 0, 0)}), -0.02),
        (43, dict(reach, **{"UpperLeg.L": (-28, 0, 0), "LowerLeg.L": (14, 0, 0), "UpperLeg.R": (20, 0, 0), "LowerLeg.R": (24, 0, 0)}), -0.06),
    ])
    lunge = dict(reach, Spine=(30, 0, 6), Head=(-30, 14, 0))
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
    rig.animation_data.action = bpy.data.actions["Idle"]


def character():
    rig = armature()
    body = body_mesh()
    dress(body)
    skin_weights(body, rig)
    face = []
    for s in (1, -1):
        face.append(ball(0.019, (s * 0.038, -0.098, 1.672), "Eye", sides=10))
        face.append(ball(0.008, (s * 0.038, -0.116, 1.672), "Pupil", sides=8))
    face.append(box((0.05, 0.012, 0.012), (0, -0.108, 1.603), "Pupil", 0.003))
    head = join("Face", face)
    skin_weights(head, rig, only="Head")
    animations(rig)
    col = bpy.data.collections.new("export:character")
    bpy.context.scene.collection.children.link(col)
    for o in (rig, body, head):
        col.objects.link(o)
        bpy.context.scene.collection.objects.unlink(o)


def fresh():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = 30


def save(name):
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(SOURCES, name), compress=True)


def main():
    os.makedirs(SOURCES, exist_ok=True)
    fresh()
    make_textures.make_all(os.path.join(SOURCES, "textures"))
    for make in (bed, gurney, iv_stand, cabinet, locker, wheelchair, crate, console, ceiling_lamp, pipes, bench,
                 bin_, debris, stone):
        make()
    save("hospital_props.blend")
    fresh()
    character()
    save("character.blend")
    print("[make] done")


main()
