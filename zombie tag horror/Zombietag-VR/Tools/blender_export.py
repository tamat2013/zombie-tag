# Exports every .blend in Art/Blender to Assets/Art (the only way exported files are produced):
#   blender --background --python Tools/blender_export.py
# Name .blend files after "--" to export only their models (textures are always copied): ... -- mall_props.blend
# Each collection named "export:<name>" becomes Assets/Art/Models/<name>.fbx; textures are copied as they are.
import os
import shutil
import sys

import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCES = os.path.join(ROOT, "Art", "Blender")
MODELS = os.path.join(ROOT, "Assets", "Art", "Models")
TEXTURES = os.path.join(ROOT, "Assets", "Art", "Textures")


def export_collection(col, path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in col.objects:
        o.select_set(True)
    animated = any(o.type == "ARMATURE" for o in col.objects)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"MESH", "ARMATURE"}, apply_scale_options="FBX_SCALE_ALL",
        add_leaf_bones=False, mesh_smooth_type="FACE", use_mesh_modifiers=not animated,
        bake_anim=animated, bake_anim_use_all_actions=animated, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.3,
    )


def main():
    os.makedirs(MODELS, exist_ok=True)
    os.makedirs(TEXTURES, exist_ok=True)
    only = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    for file in sorted(os.listdir(SOURCES)):
        if not file.endswith(".blend") or only and file not in only:
            continue
        bpy.ops.wm.open_mainfile(filepath=os.path.join(SOURCES, file))
        for col in bpy.data.collections:
            if col.name.startswith("export:"):
                export_collection(col, os.path.join(MODELS, col.name[len("export:"):] + ".fbx"))
    textures = os.path.join(SOURCES, "textures")
    for file in sorted(os.listdir(textures)):
        if file.endswith(".png"):
            shutil.copyfile(os.path.join(textures, file), os.path.join(TEXTURES, file))
    print("[export] done")


main()
