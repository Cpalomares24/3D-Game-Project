"""
Renders a showcase image of the dragon on the GPU (Cycles).

Run from the project root after build_dragon.py:
    blender --background Tools/Blender/Dragon.blend --python Tools/Blender/render_dragon.py -- <output.png> [samples]
"""

import math
import random
import sys

import bpy
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
OUTPUT = args[0]
SAMPLES = int(args[1]) if len(args) > 1 else 384
# optional third argument: "4k" or "1440" for a bigger image, default 1080p
CAMERA_XY = (-14.0, -19.5)
RES = {"4k": (3840, 2160), "1440": (2560, 1440)}.get(args[2] if len(args) > 2 else "", (1920, 1080))

scene = bpy.context.scene


def use_gpu():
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
                print("RENDER_DEVICE", backend, [d.name for d in gpus])
                return backend
        except TypeError:
            continue
    print("RENDER_DEVICE CPU")
    return None


def look_at(obj, target):
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z", "Y").to_euler()


def area_light(name, location, target, color, energy, size):
    data = bpy.data.lights.new(name, "AREA")
    data.color, data.energy, data.size = color, energy, size
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.location = location
    look_at(obj, target)


def point_light(name, location, color, energy, radius=0.2):
    data = bpy.data.lights.new(name, "POINT")
    data.color, data.energy, data.shadow_soft_size = color, energy, radius
    obj = bpy.data.objects.new(name, data)
    scene.collection.objects.link(obj)
    obj.location = location


def ground():
    bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, 0))
    plane = bpy.context.active_object
    sub = plane.modifiers.new("Sub", "SUBSURF")
    sub.subdivision_type = "SIMPLE"
    sub.levels = sub.render_levels = 6
    mat = bpy.data.materials.new("Ground")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.025, 0.022, 0.022, 1)
    bsdf.inputs["Roughness"].default_value = 0.85

    rock = nodes.new("ShaderNodeTexNoise")
    rock.inputs["Scale"].default_value = 0.6
    rock.inputs["Detail"].default_value = 10.0
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.8
    links.new(rock.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    # lava fissures in the ground, strongest near the dragon and fading out
    coords = nodes.new("ShaderNodeTexCoord")
    cracks = nodes.new("ShaderNodeTexVoronoi")
    cracks.feature = "DISTANCE_TO_EDGE"
    cracks.inputs["Scale"].default_value = 0.22
    links.new(coords.outputs["Object"], cracks.inputs["Vector"])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (1, 1, 1, 1)
    ramp.color_ramp.elements[1].position = 0.012
    ramp.color_ramp.elements[1].color = (0, 0, 0, 1)
    links.new(cracks.outputs["Distance"], ramp.inputs["Fac"])

    distance = nodes.new("ShaderNodeVectorMath")
    distance.operation = "LENGTH"
    links.new(coords.outputs["Object"], distance.inputs[0])
    falloff = nodes.new("ShaderNodeMapRange")
    falloff.inputs["From Min"].default_value = 4.0
    falloff.inputs["From Max"].default_value = 22.0
    falloff.inputs["To Min"].default_value = 1.0
    falloff.inputs["To Max"].default_value = 0.0
    links.new(distance.outputs["Value"], falloff.inputs["Value"])

    # noise breaks the cracks up so they look like fissures, not tiles
    breakup = nodes.new("ShaderNodeTexNoise")
    breakup.inputs["Scale"].default_value = 0.4
    breakup.inputs["Detail"].default_value = 3.0
    links.new(coords.outputs["Object"], breakup.inputs["Vector"])
    breakup_ramp = nodes.new("ShaderNodeValToRGB")
    breakup_ramp.color_ramp.elements[0].position = 0.5
    breakup_ramp.color_ramp.elements[1].position = 0.62
    links.new(breakup.outputs["Fac"], breakup_ramp.inputs["Fac"])

    mask = nodes.new("ShaderNodeMath")
    mask.operation = "MULTIPLY"
    links.new(ramp.outputs["Color"], mask.inputs[0])
    links.new(falloff.outputs["Result"], mask.inputs[1])
    mask2 = nodes.new("ShaderNodeMath")
    mask2.operation = "MULTIPLY"
    links.new(mask.outputs["Value"], mask2.inputs[0])
    links.new(breakup_ramp.outputs["Color"], mask2.inputs[1])
    strength = nodes.new("ShaderNodeMath")
    strength.operation = "MULTIPLY"
    strength.inputs[1].default_value = 16.0
    links.new(mask2.outputs["Value"], strength.inputs[0])
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.25, 0.02, 1)
    links.new(strength.outputs["Value"], bsdf.inputs["Emission Strength"])
    plane.data.materials.append(mat)


def embers(count=70):
    mat = bpy.data.materials.new("Ember")
    bsdf = mat.node_tree.nodes["Principled BSDF"]
    bsdf.inputs["Emission Color"].default_value = (1.0, 0.4, 0.05, 1)
    bsdf.inputs["Emission Strength"].default_value = 14.0
    random.seed(7)
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.0)
    template = bpy.context.active_object
    template.data.materials.append(mat)
    for _ in range(count):
        e = template.copy()
        scene.collection.objects.link(e)
        e.location = (random.uniform(-14, 14), random.uniform(-6, 14), random.uniform(0.3, 12))
        s = random.uniform(0.012, 0.03)
        e.scale = (s, s, s * random.uniform(1.5, 3.0))
    bpy.data.objects.remove(template)


def rocks(count=26):
    """Jagged volcanic rocks scattered around the dragon."""
    mat = bpy.data.materials.new("Rock")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    bsdf = nodes["Principled BSDF"]
    bsdf.inputs["Base Color"].default_value = (0.03, 0.027, 0.025, 1)
    bsdf.inputs["Roughness"].default_value = 0.8
    grain = nodes.new("ShaderNodeTexNoise")
    grain.inputs["Scale"].default_value = 6.0
    grain.inputs["Detail"].default_value = 12.0
    bump = nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.7
    links.new(grain.outputs["Fac"], bump.inputs["Height"])
    links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    tex = bpy.data.textures.new("RockShape", "CLOUDS")
    tex.noise_scale = 0.6
    random.seed(11)
    placed = 0
    while placed < count:
        x, y = random.uniform(-20, 20), random.uniform(-14, 22)
        # keep the space around the dragon and the camera's view of it clear
        if abs(x) < 7 and -6 < y < 17:
            continue
        to_target = Vector((1.6 - CAMERA_XY[0], 0.5 - CAMERA_XY[1]))
        offset = Vector((x - CAMERA_XY[0], y - CAMERA_XY[1]))
        along = offset.dot(to_target.normalized())
        if along > 0 and (offset - to_target.normalized() * along).length < 6:
            continue
        size = random.uniform(0.4, 1.8)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=4, radius=size, location=(x, y, size * 0.3))
        rock = bpy.context.active_object
        rock.scale = (random.uniform(0.7, 1.4), random.uniform(0.7, 1.4), random.uniform(0.4, 1.0))
        rock.rotation_euler = (random.uniform(0, 3), random.uniform(0, 3), random.uniform(0, 3))
        disp = rock.modifiers.new("Shape", "DISPLACE")
        disp.texture = tex
        disp.strength = size * 0.6
        rock.data.materials.append(mat)
        placed += 1


def ground_smoke():
    """Low smoke hugging the floor, lit orange by the lava."""
    bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 2, 0.9))
    box = bpy.context.active_object
    box.scale = (60, 60, 1.8)
    mat = bpy.data.materials.new("Smoke")
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    nodes.remove(nodes["Principled BSDF"])
    vol = nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Color"].default_value = (0.5, 0.45, 0.42, 1)
    coords = nodes.new("ShaderNodeTexCoord")
    noise = nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = 0.18
    noise.inputs["Detail"].default_value = 6.0
    links.new(coords.outputs["Object"], noise.inputs["Vector"])
    ramp = nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.45
    ramp.color_ramp.elements[1].position = 0.75
    links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
    # thicker near the ground, fading out toward the top of the box
    height = nodes.new("ShaderNodeSeparateXYZ")
    links.new(coords.outputs["Object"], height.inputs["Vector"])
    fade = nodes.new("ShaderNodeMapRange")
    fade.inputs["From Min"].default_value = -0.5
    fade.inputs["From Max"].default_value = 0.5
    fade.inputs["To Min"].default_value = 1.0
    fade.inputs["To Max"].default_value = 0.0
    links.new(height.outputs["Z"], fade.inputs["Value"])
    density = nodes.new("ShaderNodeMath")
    density.operation = "MULTIPLY"
    links.new(ramp.outputs["Color"], density.inputs[0])
    links.new(fade.outputs["Result"], density.inputs[1])
    scale = nodes.new("ShaderNodeMath")
    scale.operation = "MULTIPLY"
    scale.inputs[1].default_value = 0.2
    links.new(density.outputs["Value"], scale.inputs[0])
    links.new(scale.outputs["Value"], vol.inputs["Density"])
    links.new(vol.outputs["Volume"], nodes["Material Output"].inputs["Volume"])
    box.data.materials.append(mat)


def world():
    w = bpy.data.worlds.new("World")
    scene.world = w
    nodes, links = w.node_tree.nodes, w.node_tree.links
    nodes["Background"].inputs["Color"].default_value = (0.006, 0.008, 0.014, 1)
    vol = nodes.new("ShaderNodeVolumePrincipled")
    vol.inputs["Density"].default_value = 0.0035
    vol.inputs["Color"].default_value = (0.55, 0.5, 0.5, 1)
    links.new(vol.outputs["Volume"], nodes["World Output"].inputs["Volume"])


def main():
    backend = use_gpu()
    scene.render.engine = "CYCLES"
    scene.cycles.samples = SAMPLES
    scene.cycles.use_denoising = True
    if backend == "OPTIX":
        scene.cycles.denoiser = "OPTIX"
    scene.cycles.volume_step_rate = 2.0
    scene.render.resolution_x, scene.render.resolution_y = RES
    scene.cycles.adaptive_threshold = 0.005
    scene.cycles.max_bounces = 16
    scene.cycles.volume_bounces = 2
    scene.cycles.transmission_bounces = 16
    scene.render.resolution_percentage = 100
    scene.view_settings.view_transform = "AgX"
    try:
        scene.view_settings.look = "AgX - Punchy"
    except TypeError:
        pass

    world()
    ground()
    rocks()
    ground_smoke()
    embers()

    # warm backlight makes the wing membranes glow, cool moonlight from the front-left
    area_light("Rim", (3, 16, 13), (0, 0, 6), (1.0, 0.45, 0.15), 22000, 12)
    area_light("Key", (-12, -12, 11), (0, -2, 5), (0.45, 0.6, 1.0), 5500, 8)
    area_light("Fill", (12, -8, 3), (0, -2, 4), (1.0, 0.5, 0.25), 900, 6)
    point_light("MouthFire", (0, -6.9, 7.35), (1.0, 0.45, 0.1), 900, 0.3)
    point_light("LavaGlow", (0, -4, 0.6), (1.0, 0.3, 0.05), 2500, 1.5)

    cam_data = bpy.data.cameras.new("Camera")
    cam_data.lens = 24
    cam = bpy.data.objects.new("Camera", cam_data)
    scene.collection.objects.link(cam)
    cam.location = (*CAMERA_XY, 1.4)
    look_at(cam, (1.6, 0.5, 5.0))
    scene.camera = cam
    # focus on the head so the far wing and background soften a little
    cam_data.dof.use_dof = True
    cam_data.dof.focus_distance = (Vector((0.0, -5.5, 7.6)) - cam.location).length
    cam_data.dof.aperture_fstop = 2.8

    scene.render.filepath = OUTPUT
    bpy.ops.render.render(write_still=True)
    print("RENDER_OK", OUTPUT)


main()
