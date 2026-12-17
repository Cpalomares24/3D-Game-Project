"""
Turns Dragon.blend into a rigged, animated, game-ready model for Unity.

Blender's procedural materials (lava cracks, wing veins, scale bumps) don't carry
over to Unity, so this bakes them into three image textures first:
    color, emission (the glowing parts) and a normal map (the bumps).
Then it adds the skeleton and animations from rig_dragon.py.

Run from the project root after build_dragon.py:
    blender --background Tools/Blender/Dragon.blend --python Tools/Blender/export_dragon.py

Output:
    Assets/Boss/Models/CinderWyrm.fbx
    Assets/Boss/Models/Textures/CinderWyrm_Albedo.png
    Assets/Boss/Models/Textures/CinderWyrm_Emission.png
    Assets/Boss/Models/Textures/CinderWyrm_Normal.png
"""

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rig_dragon  # noqa: E402

ROOT = os.path.abspath(os.path.join(os.path.dirname(bpy.data.filepath), "..", ".."))
MODEL_DIR = os.path.join(ROOT, "Assets", "Boss", "Models")
TEXTURE_DIR = os.path.join(MODEL_DIR, "Textures")
FBX_PATH = os.path.join(MODEL_DIR, "CinderWyrm.fbx")
SIZE = 2048


def use_gpu():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    prefs = bpy.context.preferences.addons["cycles"].preferences
    for backend in ("OPTIX", "CUDA"):
        try:
            prefs.compute_device_type = backend
            prefs.get_devices()
            gpus = [d for d in prefs.devices if d.type == backend]
            if gpus:
                for d in prefs.devices:
                    d.use = d in gpus
                scene.cycles.device = "GPU"
                return
        except TypeError:
            continue


def to_single_mesh():
    """Applies every modifier and joins all the parts into one mesh."""
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    for obj in meshes:
        # the real scale bumps are too fine for a game mesh, the normal map covers them
        bump = obj.modifiers.get("ScaleBumps")
        if bump:
            obj.modifiers.remove(bump)
        for mod in obj.modifiers:
            if mod.type == "SUBSURF":
                # the body and wings bend, so they need more vertices than the hard parts
                mod.levels = 2 if obj.name == "DragonBody" else 3 if obj.name.startswith("DragonWing") else 1

    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.convert(target="MESH")

    # unparent while keeping the world positions, then join
    bpy.ops.object.parent_clear(type="CLEAR_KEEP_TRANSFORM")
    bpy.context.view_layer.objects.active = bpy.data.objects["DragonBody"]
    bpy.ops.object.join()
    dragon = bpy.context.active_object
    dragon.name = "CinderWyrm"
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    empty = bpy.data.objects.get("Dragon")
    if empty:
        bpy.data.objects.remove(empty)
    return dragon


def unwrap(obj):
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.002)
    bpy.ops.uv.pack_islands(margin=0.002)
    bpy.ops.object.mode_set(mode="OBJECT")


def bake(obj, name, bake_type, colorspace="sRGB", **settings):
    image = bpy.data.images.new(name, SIZE, SIZE, alpha=False, float_buffer=False)
    image.colorspace_settings.name = colorspace
    for slot in obj.material_slots:
        nodes = slot.material.node_tree.nodes
        target = nodes.get("BakeTarget") or nodes.new("ShaderNodeTexImage")
        target.name = "BakeTarget"
        target.image = image
        nodes.active = target

    bake_settings = bpy.context.scene.render.bake
    bake_settings.margin = 12
    for key, value in settings.items():
        setattr(bake_settings, key, value)
    bpy.ops.object.bake(type=bake_type)

    image.filepath_raw = os.path.join(TEXTURE_DIR, name + ".png")
    image.file_format = "PNG"
    image.save()
    print("BAKED", name)


def main():
    os.makedirs(TEXTURE_DIR, exist_ok=True)
    use_gpu()
    bpy.context.scene.cycles.samples = 16

    dragon = to_single_mesh()
    unwrap(dragon)
    bpy.ops.object.select_all(action="DESELECT")
    dragon.select_set(True)
    bpy.context.view_layer.objects.active = dragon

    bake(dragon, "CinderWyrm_Albedo", "DIFFUSE", use_pass_direct=False, use_pass_indirect=False, use_pass_color=True)
    bake(dragon, "CinderWyrm_Emission", "EMIT")
    bake(dragon, "CinderWyrm_Normal", "NORMAL", colorspace="Non-Color", normal_space="TANGENT")

    # one material for the whole dragon using the baked images (Unity builds its own from them)
    dragon.data.materials.clear()
    dragon.data.materials.append(baked_material())

    rig = rig_dragon.build_rig(dragon)
    clips = rig_dragon.animate(rig)
    bpy.context.scene.render.fps = rig_dragon.FPS

    # export from the rest pose (wings spread) so Unity's default pose matches the bones;
    # every animation is still baked from its own action
    rig.animation_data.action = None
    for pb in rig.pose.bones:
        pb.location = (0, 0, 0)
        pb.rotation_euler = (0, 0, 0)
        pb.scale = (1, 1, 1)
    bpy.context.scene.frame_set(0)

    bpy.ops.object.select_all(action="DESELECT")
    rig.select_set(True)
    dragon.select_set(True)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.export_scene.fbx(
        filepath=FBX_PATH,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
        primary_bone_axis="Y",
        secondary_bone_axis="X",
        bake_anim=True,
        bake_anim_use_all_bones=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=True,
        bake_anim_force_startend_keying=True,
        bake_anim_simplify_factor=0.0,
        path_mode="STRIP",
    )
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, "Tools", "Blender", "DragonRigged.blend"))
    print(f"EXPORT_OK tris={sum(len(p.vertices) - 2 for p in dragon.data.polygons)} clips={clips}")


def baked_material():
    mat = bpy.data.materials.new("CinderWyrm")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    images = {n: bpy.data.images[f"CinderWyrm_{n}"] for n in ("Albedo", "Emission", "Normal")}
    albedo = nodes.new("ShaderNodeTexImage")
    albedo.image = images["Albedo"]
    links.new(albedo.outputs["Color"], bsdf.inputs["Base Color"])
    glow = nodes.new("ShaderNodeTexImage")
    glow.image = images["Emission"]
    links.new(glow.outputs["Color"], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 3.0
    normal_tex = nodes.new("ShaderNodeTexImage")
    normal_tex.image = images["Normal"]
    normal_map = nodes.new("ShaderNodeNormalMap")
    links.new(normal_tex.outputs["Color"], normal_map.inputs["Color"])
    links.new(normal_map.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.45
    return mat


if __name__ == "__main__":
    try:
        main()
    except Exception:
        import traceback
        traceback.print_exc()
        sys.exit(1)
