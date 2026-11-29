# The player's own hands (VR only): a rigged right and left hand with a "Clench" action from open to fist.
#   blender --background --python Tools/blender_make_hands.py
# Writes Art/Blender/hand_r.blend and hand_l.blend. Coordinates below are the game's, for the right hand, with the
# controller's grip at the origin: x = back of the hand, y = thumb side, z = toward the fingertips.
import math
import os

import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

# name: knuckle, direction, bone lengths, radius at the knuckle
FINGERS = {
    "Index": ((0.014, 0.034, 0.026), (0.0, 0.07, 1.0), (0.040, 0.025, 0.022), 0.0095),
    "Middle": ((0.015, 0.011, 0.030), (0.0, 0.02, 1.0), (0.044, 0.028, 0.023), 0.0098),
    "Ring": ((0.014, -0.012, 0.027), (0.0, -0.04, 1.0), (0.041, 0.026, 0.022), 0.0092),
    "Little": ((0.012, -0.033, 0.018), (0.0, -0.11, 1.0), (0.032, 0.021, 0.020), 0.0083),
    "Thumb": ((0.004, 0.030, -0.036), (-0.30, 0.62, 0.72), (0.040, 0.032, 0.025), 0.0125),
}
CURL = {"Thumb": (30, 48, 66)}
FIST = (90, 110, 76)


def b(side, p):
    """Game coordinates to Blender's (the export turns them back)."""
    return Vector((-p[0] * side, -p[2], p[1]))


def chain(side, name):
    knuckle, direction, lengths, radius = FINGERS[name]
    d = Vector(direction).normalized()
    points = [Vector(knuckle)]
    for length in lengths:
        points.append(points[-1] + d * length)
    return [b(side, p) for p in points], radius


def ball(bm, at, radius, scale=(1, 1, 1)):
    made = bmesh.ops.create_icosphere(bm, subdivisions=2, radius=radius)
    for v in made["verts"]:
        v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2])) + at


def tube(bm, a, c, ra, rc):
    steps = max(2, int((c - a).length / (min(ra, rc) * 0.4)))
    for i in range(steps + 1):
        t = i / steps
        ball(bm, a.lerp(c, t), ra + (rc - ra) * t)


def hand_mesh(side):
    bm = bmesh.new()
    wrist = b(side, (0.012, -0.004, -0.058))
    # Forearm stub, reaching back into the body's arm.
    tube(bm, b(side, (0.012, -0.006, -0.105)), wrist, 0.027, 0.024)
    for name in FINGERS:
        points, radius = chain(side, name)
        # The bones of the palm run from the wrist to every knuckle.
        if name == "Thumb":
            tube(bm, wrist, points[0], 0.022, radius * 1.25)
        else:
            tube(bm, wrist + (points[0] - wrist) * 0.12, points[0], 0.0165, radius * 1.08)
        for i in range(3):
            tube(bm, points[i], points[i + 1], radius * (1 - 0.11 * i), radius * (1 - 0.11 * (i + 1)))
        for i in (1, 2):
            ball(bm, points[i], radius * (1.05 - 0.11 * i))  # joints
    ball(bm, b(side, (0.008, 0.018, -0.026)), 0.019, (0.8, 1.2, 1.0))  # ball of the thumb
    ball(bm, b(side, (0.010, -0.024, -0.022)), 0.017, (0.8, 1.3, 1.0))
    me = bpy.data.meshes.new("hand")
    bm.to_mesh(me)
    bm.free()
    obj = bpy.data.objects.new("Hand", me)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    remesh = obj.modifiers.new("remesh", "REMESH")
    remesh.mode, remesh.voxel_size = "VOXEL", 0.0022
    bpy.ops.object.modifier_apply(modifier=remesh.name)
    smooth = obj.modifiers.new("smooth", "SMOOTH")
    smooth.factor, smooth.iterations = 0.6, 4
    bpy.ops.object.modifier_apply(modifier=smooth.name)
    thin = obj.modifiers.new("thin", "DECIMATE")
    thin.ratio = min(1.0, 2600 / (len(obj.data.polygons) * 2))
    bpy.ops.object.modifier_apply(modifier=thin.name)
    return obj


def nails(side):
    made = []
    for name in FINGERS:
        points, radius = chain(side, name)
        along = (points[3] - points[2]).normalized()
        back = b(side, (1, 0.9 if name == "Thumb" else 0, 0))
        back = (back - along * back.dot(along)).normalized()
        across = along.cross(back)
        tip = radius * 0.72
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
        frame = Matrix((across * radius * 0.55, along * radius * 0.85, back * radius * 0.2)).transposed()
        for v in bm.verts:
            v.co = frame @ v.co + points[3] - along * radius * 0.75 + back * tip
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        me = bpy.data.meshes.new("nail")
        bm.to_mesh(me)
        bm.free()
        obj = bpy.data.objects.new("Nail" + name, me)
        bpy.context.scene.collection.objects.link(obj)
        made.append((obj, name))
    return made


def weights(side, obj):
    """Every vertex follows its nearest finger, blending only along that finger so neighbors never tear."""
    wrist = b(side, (0.012, -0.004, -0.058))
    chains = {name: chain(side, name) for name in FINGERS}
    groups = {}

    def group(name):
        if name not in groups:
            groups[name] = obj.vertex_groups.new(name=name)
        return groups[name]

    def distance(p, a, c):
        t = max(0.0, min(1.0, (p - a).dot(c - a) / (c - a).length_squared))
        return (p - a.lerp(c, t)).length

    for v in obj.data.vertices:
        p = v.co
        best, near = None, 1e9
        for name, (points, radius) in chains.items():
            d = min(distance(p, points[i], points[i + 1]) for i in range(3)) - radius
            if d < near:
                best, near = name, d
        points, radius = chains[best]
        # How far along the finger, counted from the knuckle.
        along = -((points[0] - p).dot((points[1] - points[0]).normalized()))
        if near > 0.006 or along < -0.008:
            group("Wrist").add([v.index], 1.0, "REPLACE")
            continue
        names = ["Wrist"] + [f"{best}{i}" for i in (1, 2, 3)]
        starts = [0.0]
        for i in range(2):
            starts.append(starts[-1] + (points[i + 1] - points[i]).length)
        share = [1.0, 0.0, 0.0, 0.0]
        for joint, start in enumerate(starts):
            t = max(0.0, min(1.0, (along - start + 0.008) / 0.016))
            moved = sum(share[:joint + 1]) * t
            for k in range(joint + 1):
                share[k] *= 1 - t
            share[joint + 1] += moved
        for name, w in zip(names, share):
            if w > 0.001:
                group(name).add([v.index], w, "REPLACE")


def rig(side):
    arm = bpy.data.armatures.new("HandBones")
    obj = bpy.data.objects.new("HandRig", arm)
    bpy.context.scene.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.mode_set(mode="EDIT")
    root = arm.edit_bones.new("Wrist")
    root.head, root.tail = b(side, (0.012, -0.004, -0.058)), b(side, (0.012, -0.004, -0.02))
    for name in FINGERS:
        points, _ = chain(side, name)
        parent = root
        for i in range(3):
            bone = arm.edit_bones.new(f"{name}{i + 1}")
            bone.head, bone.tail, bone.parent = points[i], points[i + 1], parent
            parent = bone
    bpy.ops.object.mode_set(mode="OBJECT")
    return obj


def clench(side, arm):
    action = bpy.data.actions.new("Clench")
    arm.animation_data_create().action = action
    for name in FINGERS:
        points, _ = chain(side, name)
        along = (points[1] - points[0]).normalized()
        # Fingers curl toward the palm; the thumb folds across them.
        toward = b(side, (-1.0, -0.75, 0.1) if name == "Thumb" else (-1, 0, 0))
        axis = along.cross(toward).normalized()
        for i in range(3):
            pose = arm.pose.bones[f"{name}{i + 1}"]
            pose.rotation_mode = "QUATERNION"
            rest = pose.bone.matrix_local.to_quaternion()
            relaxed = 6 if name == "Thumb" else 9
            full = CURL.get(name, FIST)[i]
            for frame, angle in ((1, relaxed), (11, relaxed + (full - relaxed) * 0.5), (21, full)):
                turn = Quaternion(axis, math.radians(angle))
                pose.rotation_quaternion = rest.inverted() @ turn @ rest
                pose.keyframe_insert("rotation_quaternion", frame=frame)
    bpy.context.scene.frame_start, bpy.context.scene.frame_end = 1, 21


def build(side, file):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    skin = bpy.data.materials.new("Skin")
    hand = hand_mesh(side)
    weights(side, hand)
    parts = [hand]
    for nail, name in nails(side):
        nail.vertex_groups.new(name=f"{name}3").add(range(len(nail.data.vertices)), 1.0, "REPLACE")
        parts.append(nail)
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.data.materials.clear()
        part.data.materials.append(skin)
        part.select_set(True)
    bpy.context.view_layer.objects.active = hand
    bpy.ops.object.join()
    for face in hand.data.polygons:
        face.use_smooth = True
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")
    arm = rig(side)
    hand.parent = arm
    hand.modifiers.new("rig", "ARMATURE").object = arm
    clench(side, arm)

    name = os.path.splitext(file)[0]
    col = bpy.data.collections.new("export:" + name)
    bpy.context.scene.collection.children.link(col)
    for o in (arm, hand):
        bpy.context.scene.collection.objects.unlink(o)
        col.objects.link(o)
    bpy.context.scene.frame_set(1)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", file), compress=True)
    print(f"[hands] {name}: {sum(len(p.vertices) - 2 for p in hand.data.polygons)} triangles")


build(1, "hand_r.blend")
build(-1, "hand_l.blend")
