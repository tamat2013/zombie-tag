# The survivors' flashlight (VR only).
#   blender --background --python Tools/blender_make_flashlight.py
# Writes Art/Blender/flashlight.blend. In the game it points along +Z (Blender's -Y), the origin where the fist holds it.
import math
import os

import bmesh
import bpy
from mathutils import Matrix

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
COLORS = {"DarkMetal": (0.12, 0.13, 0.14), "Metal": (0.45, 0.47, 0.48), "Rubber": (0.03, 0.03, 0.03),
          "Light": (0.95, 0.97, 1.0), "Red": (0.55, 0.03, 0.03)}


def material(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
        m.diffuse_color = (*COLORS[name], 1)
    return m


def finish(name, bm, mat, bevel=0.0):
    if bevel:
        bmesh.ops.bevel(bm, geom=[e for e in bm.edges if e.calc_face_angle(0) > 0.7], offset=bevel,
                        segments=2, affect="EDGES", clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material(mat))
    obj = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def tube(name, start, end, radius, mat, radius_end=None, sides=24, bevel=0.0012):
    """A round section of the flashlight from `start` to `end` meters along it (toward the lens)."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=sides, radius1=radius,
                          radius2=radius if radius_end is None else radius_end, depth=end - start)
    turn = Matrix.Rotation(math.radians(90), 4, "X")  # the cone's +Z becomes -Y
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, -(start + end) / 2, 0)) @ turn, verts=bm.verts)
    return finish(name, bm, mat, bevel)


def block(name, size, at, mat, bevel):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(at) @ Matrix.Diagonal((*size, 1)), verts=bm.verts)
    return finish(name, bm, mat, bevel)


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    parts = [
        tube("tail", -0.082, -0.064, 0.0150, "DarkMetal"),
        tube("tail_ring", -0.064, -0.060, 0.0128, "Metal"),
        tube("body", -0.060, 0.048, 0.0128, "DarkMetal"),
        tube("neck", 0.048, 0.066, 0.0130, "DarkMetal", radius_end=0.0225),
        tube("head", 0.066, 0.094, 0.0230, "DarkMetal"),
        tube("bezel", 0.094, 0.101, 0.0242, "Metal"),
        tube("lens", 0.1005, 0.1025, 0.0195, "Light", bevel=0),
        # The switch, on top (Blender +Z), by the thumb.
        block("switch_base", (0.012, 0.022, 0.004), (0, -0.030, 0.0135), "Metal", 0.001),
        block("switch", (0.008, 0.012, 0.005), (0, -0.030, 0.0165), "Red", 0.0018),
    ]
    # Rubber grip rings.
    for i in range(7):
        at = -0.052 + i * 0.010
        parts.append(tube(f"grip{i}", at, at + 0.006, 0.0140, "Rubber"))
    bpy.ops.object.select_all(action="DESELECT")
    for part in parts:
        part.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    torch = parts[0]
    torch.name = "Flashlight"
    for face in torch.data.polygons:
        face.use_smooth = True
    torch.data.set_sharp_from_angle(angle=math.radians(38))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(island_margin=0.01)
    bpy.ops.object.mode_set(mode="OBJECT")

    col = bpy.data.collections.new("export:flashlight")
    bpy.context.scene.collection.children.link(col)
    bpy.context.scene.collection.objects.unlink(torch)
    col.objects.link(torch)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Art", "Blender", "flashlight.blend"), compress=True)
    print(f"[flashlight] {sum(len(p.vertices) - 2 for p in torch.data.polygons)} triangles")


build()
