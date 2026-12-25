"""Export the model in the open .blend file to Unity.

Run it in Blender's Scripting tab with the .blend saved under ArtSource/<Category>/.
Writes Assets/Models/<Category>/<Category_Theme_NN>.fbx, named like the .blend. For rigged models only: map props are
GLB files, written by props_glb.py.
Files in ArtSource/Animations are different: every action in them is exported, with
the skeleton but no mesh, to Assets/HideSeek/Art/Animations.
Anything in the "_Preview" collection (lights, camera, floor) is left out.

Models face -Y in Blender. Unity would import them facing backwards, so the
mesh and skeleton are turned around for the export, then turned back.
The skeleton is always called "Rig" in the FBX, whatever it is called here, so
the same animations play on every character.
In Unity, "Bake Axis Conversion" must be ticked on a model with a skeleton, and
not ticked on props: those are written in Unity's axes straight away, so a prop's
mesh can be used on its own without any rotation.
"""
import math
import os

import bpy
from mathutils import Matrix


def export_to_unity():
    blend = bpy.data.filepath
    assert blend, "Save the .blend file first"
    folder, name = os.path.split(os.path.splitext(blend)[0])
    source, category = os.path.split(folder)
    animations = category == "Animations"
    art = os.path.join(os.path.dirname(source), "Assets", "HideSeek", "Art")
    target = os.path.join(art, category) if animations else os.path.join(os.path.dirname(source), "Assets", "Models", name.split("_")[0])
    assert os.path.isdir(target), f"No such Unity folder: {target}"

    if bpy.context.object and bpy.context.object.mode != 'OBJECT':
        bpy.ops.object.mode_set(mode='OBJECT')
    preview = bpy.data.collections.get("_Preview")
    skip = set(preview.all_objects) if preview else set()
    models = [o for o in bpy.context.scene.objects if o.type in {'MESH', 'ARMATURE'} and o not in skip]
    for o in bpy.context.scene.objects:
        o.select_set(o in models)

    turn = Matrix.Rotation(math.pi, 4, 'Z')
    data = {o.data for o in models}
    rig = next((o for o in models if o.type == 'ARMATURE'), None)
    rig_name = rig.name if rig else None
    path = os.path.join(target, name + ".fbx")
    turned = data if rig else ()
    for d in turned:
        d.transform(turn)
    if rig:
        rig.name = "Rig"
    try:
        bpy.ops.export_scene.fbx(
            filepath=path, use_selection=True, object_types={'ARMATURE'} if animations else {'ARMATURE', 'MESH'},
            apply_scale_options='FBX_SCALE_ALL', axis_forward='-Z', axis_up='Y', bake_space_transform=rig is None,
            add_leaf_bones=False, mesh_smooth_type='FACE', path_mode='RELATIVE',
            bake_anim=animations, bake_anim_use_nla_strips=False, bake_anim_use_all_actions=True,
            bake_anim_simplify_factor=0.0)
    finally:
        for d in turned:
            d.transform(turn.inverted())
        if rig:
            rig.name = rig_name
    print("Exported", path)


if __name__ == "__main__":
    export_to_unity()
