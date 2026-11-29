# What a VR player can change about their character, and the bite marks. Used by blender_make_hospital.py.
# Every piece is its own skinned mesh that Unity shows or hides. Build and face are shape keys on all of them,
# so hair, clothes and bites follow the body they sit on. VR only: the regular game's 2D look is not touched.
import math

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree


def tree_of(obj):
    return BVHTree.FromPolygons([v.co.copy() for v in obj.data.vertices], [list(p.vertices) for p in obj.data.polygons])


def duplicate(h, obj):
    copy = obj.copy()
    copy.data = obj.data.copy()
    return h.link(copy)


def from_bmesh(h, name, bm, mat):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for face in bm.faces:
        face.smooth = True
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(h.material(mat))
    return h.link(bpy.data.objects.new(name, me))


def shell(h, source, keep, offset, mat):
    """The faces of a part that `keep` accepts, lifted off it: a beard on the jaw, a vest on the shirt."""
    bm = bmesh.new()
    bm.from_mesh(source.data)
    bm.normal_update()
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if not keep(f.calc_center_median())], context="FACES")
    bm.normal_update()
    moves = [(v, v.co + v.normal * offset) for v in bm.verts]
    for v, co in moves:
        v.co = co
    for layer in list(bm.loops.layers.uv):
        bm.loops.layers.uv.remove(layer)
    return from_bmesh(h, mat.lower(), bm, mat)


# ---- hair, face fittings, hats ----

def hair_styles(h, head):
    """name -> parts. The close cap and its locks are the short cut; the others build on the cap."""
    head_only = ["Head"]
    cap = h.hair_mesh(head)
    locks = h.hair_cards(cap)
    short = [(cap, head_only), (locks, head_only)]

    def base():
        return [(duplicate(h, cap), head_only)]

    curtain = h.loft([(0, 0.050, 1.735, 0.080, 0.040), (0, 0.078, 1.660, 0.092, 0.030), (0, 0.082, 1.575, 0.098, 0.026),
                      (0, 0.092, 1.500, 0.104, 0.020), (0, 0.104, 1.420, 0.088, 0.012)],
                     "Hair", sides=12, spacing=0.045, caps=(None, 0.3), tile=0.12)
    long = base() + [(duplicate(h, locks), head_only), (curtain, ["Head", "Neck", "Chest"])]
    bun = base() + [(h.ball(0.042, (0, 0.082, 1.752), "Hair", (1.05, 0.95, 0.95), sides=12), head_only)]
    tail = h.loft([(0, 0.085, 1.735, 0.022, 0.022), (0, 0.128, 1.722, 0.034, 0.030), (0, 0.140, 1.650, 0.032, 0.026),
                   (0, 0.132, 1.570, 0.022, 0.018), (0, 0.118, 1.505, 0.006, 0.005)], "Hair", sides=10, spacing=0.03)
    ponytail = base() + [(tail, ["Head", "Neck"]),
                         (h.ball(0.017, (0, 0.092, 1.734), "Frame", (1.0, 0.8, 1.2), sides=8), head_only)]
    # A mohawk stands on a shaved head: a thin ridge with a ragged top.
    ridge = [(0, -0.078, 1.750, 0.006, 0.006), (0, -0.066, 1.790, 0.011, 0.022), (0, -0.034, 1.810, 0.012, 0.034),
             (0, 0.008, 1.815, 0.012, 0.038), (0, 0.050, 1.795, 0.012, 0.034), (0, 0.080, 1.750, 0.010, 0.024),
             (0, 0.088, 1.690, 0.005, 0.008)]
    mohawk = [(h.loft(ridge, "Hair", sides=10, spacing=0.014, power=1.4, tile=0.12), head_only)]
    return {"Hair_Short": short, "Hair_Long": long, "Hair_Bun": bun, "Hair_Tail": ponytail, "Hair_Mohawk": mohawk}


def beard(h, head):
    def keep(c):
        jaw = c.z < 1.6005 or (abs(c.x) > 0.034 and c.z < 1.632)
        return c.y < -0.022 and jaw

    return [(shell(h, head, keep, 0.0042, "Hair"), ["Head"])]


def mustache(h, head):
    tree = tree_of(head)
    points = []
    for x, z, width in ((-0.030, 1.6135, 0.0016), (-0.018, 1.6205, 0.0040), (-0.006, 1.6235, 0.0048), (0, 1.6228, 0.0040),
                        (0.006, 1.6235, 0.0048), (0.018, 1.6205, 0.0040), (0.030, 1.6135, 0.0016)):
        hit = tree.ray_cast(Vector((x, -0.3, z)), Vector((0, 1, 0)), 0.4)[0]
        y = hit.y if hit is not None else -0.095
        points.append((x, y - 0.0022, z, width, width * 0.8))
    return [(h.loft(points, "Hair", sides=7, spacing=0.007, tile=0.12), ["Head"])]


def glasses(h):
    parts = []
    for s in (1, -1):
        ring = [(s * 0.033 + math.cos(a) * 0.020, -0.1035, 1.668 + math.sin(a) * 0.015, 0.0017, 0.0017)
                for a in (2 * math.pi * i / 10 for i in range(11))]
        parts.append(h.loft(ring, "Frame", sides=4, spacing=0.03, caps=(None, None)))
        parts.append(h.loft([(s * 0.052, -0.1025, 1.672, 0.0016, 0.0016), (s * 0.077, -0.072, 1.675, 0.0016, 0.0016),
                             (s * 0.087, 0.002, 1.677, 0.0016, 0.0016), (s * 0.083, 0.024, 1.660, 0.0016, 0.0016)],
                            "Frame", sides=4, spacing=0.05))
    parts.append(h.loft([(-0.014, -0.104, 1.673, 0.0016, 0.0016), (0, -0.112, 1.677, 0.0016, 0.0016),
                         (0.014, -0.104, 1.673, 0.0016, 0.0016)], "Frame", sides=4, spacing=0.016))
    return [(o, ["Head"]) for o in parts]


def skull(h, grow, from_z):
    """The head's rings from a height upward, a little larger: what a hat is shaped over."""
    return [(0, y, z, a * grow + 0.004, b * grow + 0.004) for z, a, b, y in h.HEAD_ROWS if z >= from_z]


def cap_hat(h):
    keys = skull(h, 1.10, 1.70) + [(0, 0.003, 1.800, 0.030, 0.036)]
    crown = h.loft(keys, "Hat", sides=16, spacing=0.025, caps=(None, 0.3))
    brim = h.loft([(0, -0.096, 1.722, 0.066, 0.006), (0, -0.140, 1.715, 0.058, 0.005), (0, -0.172, 1.705, 0.030, 0.003)],
                  "Hat", sides=12, spacing=0.02, power=2.6)
    button = h.ball(0.009, (0, 0.003, 1.808), "Hat", (1, 1, 0.6), sides=8)
    return [(o, ["Head"]) for o in (crown, brim, button)]


def beanie(h):
    keys = skull(h, 1.11, 1.70) + [(0, 0.010, 1.805, 0.040, 0.048), (0, 0.018, 1.828, 0.012, 0.016)]
    crown = h.loft(keys, "Hat", sides=16, spacing=0.025, caps=(None, 0.6))
    fold = h.loft([(0, -0.006, 1.694, 0.095, 0.116), (0, -0.006, 1.724, 0.096, 0.117)], "Hat", sides=16,
                  caps=(None, None))
    return [(crown, ["Head"]), (fold, ["Head"])]


# ---- clothes worn over the shirt ----

TORSO = ["Hips", "Spine", "Chest"]


def torso_shell(h, bottom, grow, mat, open_front=False):
    rows = [(0.98, 0.156, 0.111, 0), (1.045, 0.147, 0.103, 0), (1.12, 0.134, 0.094, 0), (1.215, 0.150, 0.104, -0.002),
            (1.325, 0.173, 0.118, -0.007), (1.385, 0.192, 0.108, -0.002), (1.43, 0.190, 0.092, 0.003),
            (1.462, 0.150, 0.078, 0.004), (1.496, 0.082, 0.072, 0.002)]
    keys = [(0, y, z, a + grow, b + grow) for z, a, b, y in rows if z >= bottom]
    obj = h.loft(keys, mat, sides=16, spacing=0.06, power=2.4, caps=(None, None))
    if open_front:  # a narrow V at the neck and a parting below, so the shirt shows
        bm = bmesh.new()
        bm.from_mesh(obj.data)

        def parting(c):
            return c.y < -0.06 and abs(c.x) < (0.045 if c.z > 1.34 else 0.017)

        bmesh.ops.delete(bm, geom=[f for f in bm.faces if parting(f.calc_center_median())], context="FACES")
        bm.to_mesh(obj.data)
        bm.free()
    return obj


def long_sleeve(h, s, side, mat):
    keys = [(s * x, y, z, a, b) for x, y, z, a, b in (
        (0.150, 0.0, 1.420, 0.040, 0.056), (0.192, 0.0, 1.395, 0.061, 0.072), (0.230, 0.0, 1.325, 0.062, 0.065),
        (0.270, 0.0, 1.235, 0.057, 0.058), (0.310, 0.0, 1.120, 0.046, 0.048), (0.330, -0.004, 1.065, 0.050, 0.052),
        (0.362, -0.012, 0.975, 0.042, 0.044), (0.390, -0.018, 0.900, 0.033, 0.038))]
    sleeve = h.loft(keys, mat, sides=8, spacing=0.075, caps=(0.7, None))
    return (sleeve, ["Chest", "UpperArm." + side, "LowerArm." + side])


def coat(h):
    parts = [(torso_shell(h, 0.98, 0.0085, "Coat", True), TORSO)]
    skirt = h.loft([(0, 0.004, 0.62, 0.188, 0.140), (0, 0.004, 0.80, 0.176, 0.126), (0, 0.003, 0.93, 0.168, 0.122),
                    (0, 0, 0.995, 0.166, 0.120)], "Coat", sides=14, spacing=0.07, power=2.3, caps=(None, None))
    bm = bmesh.new()
    bm.from_mesh(skirt.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces
                               if f.calc_center_median().y < -0.07 and abs(f.calc_center_median().x) < 0.028],
                     context="FACES")
    bm.to_mesh(skirt.data)
    bm.free()
    parts.append((skirt, ["Hips", "UpperLeg.L", "UpperLeg.R"]))
    for side, s in (("L", 1), ("R", -1)):
        parts.append(long_sleeve(h, s, side, "Coat"))
    for s in (1, -1):  # lapels
        parts.append((h.loft([(s * 0.050, -0.128, 1.345, 0.010, 0.004), (s * 0.070, -0.124, 1.405, 0.024, 0.004),
                              (s * 0.056, -0.092, 1.470, 0.014, 0.004)], "Coat", sides=6), ["Chest"]))
    return parts


def hoodie(h):
    parts = [(torso_shell(h, 0.98, 0.0085, "Coat"), TORSO)]
    for side, s in (("L", 1), ("R", -1)):
        parts.append(long_sleeve(h, s, side, "Coat"))
    hood = h.loft([(0, 0.060, 1.500, 0.095, 0.030), (0, 0.105, 1.465, 0.105, 0.042), (0, 0.125, 1.400, 0.080, 0.034),
                   (0, 0.118, 1.345, 0.030, 0.012)], "Coat", sides=10, spacing=0.045)
    pocket = h.loft([(0, -0.118, 1.075, 0.090, 0.008), (0, -0.114, 1.135, 0.082, 0.010), (0, -0.118, 1.180, 0.055, 0.006)],
                    "Coat", sides=8, spacing=0.05, power=3.0)
    parts += [(hood, ["Chest", "Neck"]), (pocket, ["Hips", "Spine"])]
    for s in (1, -1):  # drawstrings
        parts.append((h.loft([(s * 0.025, -0.085, 1.485, 0.003, 0.003), (s * 0.030, -0.130, 1.390, 0.003, 0.003),
                              (s * 0.032, -0.132, 1.310, 0.004, 0.004)], "Frame", sides=5, spacing=0.04), ["Chest"]))
    return parts


def vest(h):
    parts = [(torso_shell(h, 1.045, 0.0095, "Coat", True), TORSO)]
    for s in (1, -1):  # pockets
        parts.append((h.box((0.060, 0.014, 0.055), (s * 0.082, -0.113, 1.135), "Coat", 0.004), ["Spine", "Hips"]))
        parts.append((h.box((0.064, 0.016, 0.014), (s * 0.082, -0.115, 1.168), "Frame", 0.003), ["Spine", "Hips"]))
    return parts


# ---- bite marks ----

def tree_of_all(objects):
    verts, polys = [], []
    for o in objects:
        start = len(verts)
        verts += [o.matrix_world @ v.co for v in o.data.vertices]
        polys += [[start + i for i in p.vertices] for p in o.data.polygons]
    return BVHTree.FromPolygons(verts, polys)


def bite(h, source, at, seed, skin_lift, covers, size=1.0):
    """Two swollen crescents with a row of tooth holes in each, torn flesh and blood running from it. The materials
    turn into scar tissue after healing and the "Healed" key takes the blood away. `covers` is key name -> clothes
    the mark moves out onto."""
    tree = tree_of(source)
    point, normal, _, _ = tree.find_nearest(Vector(at))
    right = Vector((0, 0, 1)).cross(normal).normalized()
    up = normal.cross(right)
    tilt = 0.5 * math.sin(seed * 2.1)
    right, up = right * math.cos(tilt) + up * math.sin(tilt), up * math.cos(tilt) - right * math.sin(tilt)
    trees = {key: tree_of_all(objects) for key, objects in covers.items()}

    def shape(corners, faces, mat, healed=None):
        """corners are (u, v, height above the skin); faces index into them. `healed` is corner index -> the
        corner it shrinks onto once the wound has closed."""
        moved = {key: [] for key in trees}
        placed = []
        bm = bmesh.new()
        verts = []
        for u, v, lift in corners:
            flat = point + (right * u + up * v) * size
            hit, n, _, _ = tree.ray_cast(flat + normal * 0.05, -normal, 0.12)
            if hit is None:
                hit, n, _, _ = tree.find_nearest(flat)
            placed.append(hit + n * (skin_lift + lift))
            verts.append(bm.verts.new(placed[-1]))
            for key, outer in trees.items():
                # The cloth here is the first one met coming in from outside.
                top = outer.ray_cast(hit + normal * 0.06, -normal, 0.075)[0]
                rise = max(0.0, (top - hit).dot(normal) + 0.0025 - skin_lift) if top is not None else 0.0
                moved[key].append(normal * rise)
        moved["Healed"] = [placed[(healed or {}).get(i, i)] - placed[i] for i in range(len(placed))]
        for face in faces:
            made = bm.faces.new([verts[i] for i in face])
            made.normal_update()
            if made.normal.dot(normal) < 0:
                made.normal_flip()
        me = bpy.data.meshes.new(mat)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(h.material(mat))
        for key, offsets in moved.items():
            attribute = me.attributes.new(key, "FLOAT_VECTOR", "POINT")
            for item, offset in zip(attribute.data, offsets):
                item.vector = offset
        return h.link(bpy.data.objects.new(mat, me))

    def jaw_point(jaw, degrees):
        a = math.radians(degrees)
        return (math.sin(a) * 0.040, jaw * (0.008 + math.cos(a) * 0.026)), (math.sin(a), jaw * math.cos(a))

    # The swelling: one crescent for each jaw, highest along its middle, thinning to nothing at the ends.
    corners, faces = [], []
    for jaw in (1, -1):
        first = len(corners)
        for i in range(7):
            (u, v), (du, dv) = jaw_point(jaw, -78 + 26 * i)
            taper = math.sin(math.pi * (i + 0.5) / 7)
            wide = 0.0105 * taper * (1 + 0.25 * math.sin(i * 2.3 + seed + jaw))
            corners += [(u - du * wide, v - dv * wide, 0.0004), (u, v, 0.0015 + 0.0045 * taper),
                        (u + du * wide * 1.25, v + dv * wide * 1.25, 0.0004)]
        for i in range(6):
            k = first + i * 3
            faces += [(k, k + 1, k + 4, k + 3), (k + 1, k + 2, k + 5, k + 4)]
    swelling = shape(corners, faces, "Bruise")

    # Tooth holes: narrow, pointing into the wound; the canines are longer.
    corners, faces = [], []
    for jaw in (1, -1):
        for i in range(5):
            (u, v), (du, dv) = jaw_point(jaw, -58 + 29 * i)
            long, wide = (0.0090, 0.0036) if i in (1, 3) else (0.0058, 0.0030)
            k = len(corners)
            corners += [(u - du * long, v - dv * long, 0.0066), (u - dv * wide, v + du * wide, 0.0070),
                        (u + du * long * 0.6, v + dv * long * 0.6, 0.0066), (u + dv * wide, v - du * wide, 0.0070)]
            faces.append((k, k + 1, k + 2, k + 3))
    # Flesh torn where the lower jaw pulled away.
    k = len(corners)
    corners += [(-0.017, -0.017, 0.003), (-0.006, -0.011, 0.005), (0.001, -0.021, 0.004), (0.012, -0.014, 0.005),
                (0.019, -0.022, 0.003), (0.004, -0.027, 0.003)]
    faces += [(k, k + 1, k + 2), (k + 2, k + 3, k + 4), (k + 4, k + 5, k + 2), (k + 5, k, k + 2)]
    # Blood running down from two of the lower holes; it is gone after healing.
    gone = {}
    for u, length, width in ((-0.012, 0.062, 0.0030), (0.014, 0.034, 0.0022)):
        k = len(corners)
        for step, thin in enumerate((1.0, 0.55, 0.45, 0.8)):
            v = -0.033 - length * step / 3
            sway = 0.0018 * math.sin(step * 2.0 + seed)
            corners += [(u + sway - width * thin, v, 0.0045), (u + sway + width * thin, v, 0.0045)]
        for step in range(3):
            faces.append((k + step * 2, k + step * 2 + 1, k + step * 2 + 3, k + step * 2 + 2))
        gone.update({i: k for i in range(k, len(corners))})
    holes = shape(corners, faces, "Bite", gone)
    return [swelling, holes]


def bites(h, find, clothes):
    """One mark for every place a zombie can get hold of. `clothes` holds the coat, hoodie and vest parts."""
    out = {}
    bpy.context.view_layer.update()
    covers = {"OverCoat": [o for o, _ in clothes["Top_Coat"] + clothes["Top_Hoodie"]],
              "OverVest": [o for o, _ in clothes["Top_Vest"]]}
    spots = [("Bite_Neck_L", (["Chest", "Neck", "Head"], 1.52), (0.070, -0.020, 1.555), 0.002),
             ("Bite_Neck_R", (["Chest", "Neck", "Head"], 1.52), (-0.070, -0.020, 1.555), 0.002),
             ("Bite_Chest", (TORSO, 1.30), (0.075, -0.14, 1.275), 0.004),
             ("Bite_Back", (TORSO, 1.34), (-0.060, 0.14, 1.34), 0.004)]
    for side, s in (("L", 1), ("R", -1)):
        spots += [("Bite_Shoulder_" + side, (["Chest", "UpperArm." + side], 1.33), (s * 0.31, -0.035, 1.330), 0.004),
                  ("Bite_Arm_" + side, (["UpperArm." + side, "LowerArm." + side], 1.0), (s * 0.40, -0.050, 1.000), 0.003),
                  ("Bite_Leg_" + side, (["Hips", "UpperLeg." + side, "LowerLeg." + side], 0.66),
                   (s * 0.12, -0.12, 0.660), 0.004)]
    for seed, (name, (bones, z), at, lift) in enumerate(spots):
        source, owned = find(bones, z)
        out[name] = [(o, owned) for o in bite(h, source, at, seed + 1, lift, {} if "Leg" in name else covers,
                                           0.6 if "Arm" in name or "Neck" in name else 0.8 if "Leg" in name else 1.0)]
    return out


# ---- the open mouth of a biting zombie ----

MAW_Z, MAW_W, MAW_H = 1.608, 0.025, 0.021  # the middle of the open mouth and its half sizes


def turn_toward(obj, sign):
    """Makes an open surface face along +Y (sign 1) or -Y (sign -1)."""
    if sum(p.normal.y * p.area for p in obj.data.polygons) * sign < 0:
        obj.data.flip_normals()
    return obj


def tooth(h, base, tip, radius):
    """A crooked cone from the gum to its point."""
    bm = bmesh.new()
    axis = (tip - base).normalized()
    side = axis.orthogonal().normalized()
    other = axis.cross(side)
    ring = [bm.verts.new(base + (side * math.cos(a) + other * math.sin(a)) * radius)
            for a in (k * math.tau / 5 for k in range(5))]
    point = bm.verts.new(tip)
    for k in range(5):
        bm.faces.new((ring[k], ring[(k + 1) % 5], point))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return from_bmesh(h, "tooth", bm, "Tooth")


def maw(h, head):
    """A dark gaping mouth over the painted one, ragged teeth around it and blood off the chin. Shown only while the
    zombie bites; the "Shut" key (added after the others) closes it so the jaws can snap."""
    tree = tree_of(head)

    def on_face(x, z, lift):
        hit = tree.ray_cast(Vector((x, -0.3, z)), Vector((0, 1, 0)), 0.4)[0]
        if hit is None:
            hit = tree.find_nearest(Vector((x, -0.11, z)))[0]
        return hit + Vector((0, -lift, 0))

    def facing_out(bm):
        bm.normal_update()
        if sum(f.normal.y for f in bm.faces) > 0:
            bmesh.ops.reverse_faces(bm, faces=bm.faces[:])

    def patch(mat, half_w, half_h, z, lift, sides=20, rings=3):
        bm = bmesh.new()
        middle = bm.verts.new(on_face(0, z, lift))
        last = None
        for i in range(1, rings + 1):
            r = i / rings
            now = []
            for k in range(sides):
                a = k * math.tau / sides
                jag = 1 + (0.09 * math.sin(a * 7 + 1) if i == rings else 0)
                now.append(bm.verts.new(on_face(math.cos(a) * half_w * r * jag, z + math.sin(a) * half_h * r * jag, lift)))
            for k in range(sides):
                j = (k + 1) % sides
                bm.faces.new((middle, now[k], now[j]) if last is None else (last[k], now[k], now[j], last[j]))
            last = now
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        facing_out(bm)
        return turn_toward(from_bmesh(h, "maw", bm, mat), -1)

    out = [patch("Bite", MAW_W * 1.16, MAW_H * 1.18, MAW_Z, 0.0016),  # bloody lips
           patch("Maw", MAW_W * 0.95, MAW_H * 0.93, MAW_Z, 0.0026)]
    for upper in (True, False):
        sign = 1 if upper else -1
        for k in range(8):
            x = (k - 3.5) / 3.5 * MAW_W * 0.78
            rim = MAW_H * 0.9 * math.sqrt(1 - (x / MAW_W) ** 2)
            fang = k in (1, 6)
            length = (0.0135 if fang else 0.007 + 0.002 * math.sin(k * 2.7 + sign)) * (1 if upper else 0.85)
            z = MAW_Z + sign * rim
            base = on_face(x, z, 0.0034)
            tip = on_face(x + 0.001 * math.sin(k * 5), z - sign * length, 0.0062)
            out.append(tooth(h, base, tip, 0.0036 if fang else 0.0028))
    # Blood running off the lower lip and down the chin.
    for x, end, wide in ((-0.011, 1.576, 0.0035), (0.006, 1.566, 0.0045), (0.016, 1.583, 0.0025)):
        bm = bmesh.new()
        rows = []
        top = MAW_Z - MAW_H * 0.95
        for i in range(5):
            t = i / 4
            z = top + (end - top) * t
            half = wide * (1 - 0.65 * t)
            rows.append((bm.verts.new(on_face(x - half, z, 0.0022)), bm.verts.new(on_face(x + half, z, 0.0022))))
        for (a, b), (c, d) in zip(rows, rows[1:]):
            bm.faces.new((a, c, d, b))
        facing_out(bm)
        out.append(from_bmesh(h, "drip", bm, "Bite"))
    return [(o, ["Head"]) for o in out]


def shut_key(obj):
    """The jaws snapped shut: everything between the lips squeezed to a slit."""
    k = obj.shape_key_add(name="Shut", from_mix=False)
    for v in obj.data.vertices:
        if abs(v.co.z - MAW_Z) < MAW_H * 1.3:
            k.data[v.index].co.z = MAW_Z + (v.co.z - MAW_Z) * 0.16


def jaws(h):
    """Your own teeth, seen from inside while you bite: an upper and a lower row on a curved gum."""
    out = []
    for name, sign in (("Jaw_Upper", 1), ("Jaw_Lower", -1)):
        def arc(x, z, back=0.0):
            return Vector((x, 2.2 * x * x + back, z))

        bm = bmesh.new()
        columns = []
        for i in range(33):
            x = (i / 32 - 0.5) * 0.46
            edge = sign * (0.030 + 0.9 * x * x + abs(0.006 * math.sin(i * 1.9)))
            columns.append((bm.verts.new(arc(x, edge)), bm.verts.new(arc(x, edge + sign * 0.015, -0.006)),
                            bm.verts.new(arc(x, edge + sign * 0.034, 0.012))))
        for a, b in zip(columns, columns[1:]):
            # The side that faces the eyes (+Y in Blender, toward the back of the mouth) is the outer side.
            for quad in ((a[0], b[0], b[1], a[1]), (a[1], b[1], b[2], a[2])):
                face = bm.faces.new(quad)
                face.normal_update()
                if face.normal.y < 0:
                    face.normal_flip()
        parts = [turn_toward(from_bmesh(h, "gum", bm, "Gum"), 1)]
        for k in range(15):
            x = (k - 7) / 7 * 0.2
            fang = abs(k - 7) == 4
            length = (0.040 if fang else 0.022 + 0.006 * math.sin(k * 2.3 + sign)) * (1 if sign > 0 else 0.8)
            z = sign * (0.034 + 0.9 * x * x)
            parts.append(tooth(h, arc(x, z), arc(x + 0.003 * math.sin(k * 4), z - sign * length, -0.004),
                               0.012 if fang else 0.0095))
        out.append(h.join(name, parts))
    return out


# ---- build and face shape keys ----

# How far each bone's flesh moves out from the bone when heavy, as a share of its distance from it.
HEAVY = {"Hips": 0.46, "Spine": 0.78, "Chest": 0.38, "Neck": 0.30, "Head": 0.09, "UpperArm": 0.50, "LowerArm": 0.32,
         "Hand": 0.10, "UpperLeg": 0.44, "LowerLeg": 0.28, "Foot": 0.0}


def heavy(h, co, bone):
    head, tail = Vector(h.BONES[bone][0]), Vector(h.BONES[bone][1])
    base, _, side = bone.partition(".")
    axis = tail - head
    t = max(0.0, min(1.0, (co - head).dot(axis) / axis.length_squared))
    radial = co - (head + axis * t)
    if base in ("Hips", "Spine", "Chest"):
        radial = Vector((co.x, co.y, 0))
    move = radial * HEAVY[base]
    if base in ("Hips", "Spine") and co.y < 0:  # the belly
        move.y += co.y * 0.6 * math.exp(-((co.z - 1.10) / 0.11) ** 2)
    s = 1 if side == "L" else -1
    if base in ("UpperArm", "LowerArm", "Hand"):  # arms make room for a wider chest
        move.x += s * 0.056
    elif base in ("UpperLeg", "LowerLeg", "Foot"):
        move.x += s * 0.02
    return move


def face_move(h, co, key):
    if co.z < 1.55:
        return Vector((0, 0, 0))
    front = h.step(0.0, 0.06, -co.y)
    if key == "FaceWide":
        return Vector((co.x * 0.11 * (1 - h.step(1.74, 1.79, co.z)), 0, 0))
    if key == "FaceSlim":
        return Vector((co.x * -0.09 * (1 - h.step(1.72, 1.78, co.z)), 0, 0))
    if key == "BigNose":
        n = math.exp(-((co.x / 0.016) ** 2 + ((co.z - 1.640) / 0.017) ** 2)) * h.step(0.07, 0.095, -co.y)
        return Vector((co.x * 0.5 * n, -0.013 * n, 0))
    jaw = 1 - h.step(1.600, 1.640, co.z)  # StrongJaw
    chin = math.exp(-((co.x / 0.030) ** 2 + ((co.z - 1.585) / 0.014) ** 2)) * front
    return Vector((co.x * 0.17 * jaw, -0.009 * chin, -0.004 * chin))


FACE_KEYS = ("FaceWide", "FaceSlim", "BigNose", "StrongJaw")


def shape_keys(h, obj):
    """Heavy, Thin and the face keys, each weighted by the bones the vertex follows."""
    me = obj.data
    groups = {g.index: g.name for g in obj.vertex_groups}
    weights = [[(groups[g.group], g.weight) for g in v.groups] for v in me.vertices]
    obj.shape_key_add(name="Basis", from_mix=False)

    def key(name, move):
        k = obj.shape_key_add(name=name, from_mix=False)
        for v, w in zip(me.vertices, weights):
            k.data[v.index].co = v.co + move(v.co, w)

    def build(co, w):
        total = Vector((0, 0, 0))
        for bone, weight in w:
            total += heavy(h, co, bone) * weight
        return total

    # Bite marks carry how far they move out when worn over clothes.
    for name in ("OverCoat", "OverVest", "Healed"):
        attribute = me.attributes.get(name)
        if attribute:
            offsets = [Vector(item.vector) for item in attribute.data]
            k = obj.shape_key_add(name=name, from_mix=False)
            for v, offset in zip(me.vertices, offsets):
                k.data[v.index].co = v.co + offset
    key("Heavy", build)
    key("Thin", lambda co, w: build(co, w) * -0.30)
    if any(bone == "Head" for w in weights for bone, _ in w):
        for name in FACE_KEYS:
            key(name, lambda co, w, n=name: face_move(h, co, n) * sum(weight for bone, weight in w if bone == "Head"))


def pieces(h, parts):
    """name -> [(object, bones)] for everything that is shown by choice or by what happened in the match."""
    def find(bones, z):
        for o, owned in parts:
            zs = [v.co.z for v in o.data.vertices]
            if owned == bones and min(zs) <= z <= max(zs):
                return o, owned
        raise LookupError((bones, z))

    head = find(["Head"], 1.60)[0]
    bpy.context.view_layer.update()
    out = dict(hair_styles(h, head))
    out["Beard"] = beard(h, head)
    out["Mustache"] = mustache(h, head)
    out["Glasses"] = glasses(h)
    out["Hat_Cap"] = cap_hat(h)
    out["Hat_Beanie"] = beanie(h)
    out["Top_Coat"] = coat(h)
    out["Top_Hoodie"] = hoodie(h)
    out["Top_Vest"] = vest(h)
    out.update(bites(h, find, out))
    out["Maw"] = maw(h, head)
    return out
