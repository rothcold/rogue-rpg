"""Generate the selected humanoid Strider player and export it as glTF 2.0.

Run with:
    blender --background --factory-startup --python scripts/art/generate_g1_player.py

The mesh is authored Z-up along Blender -Y, then the complete rig receives the
single root correction required for Godot Y-up, local -Z-forward at unit scale.
"""

from __future__ import annotations

import math
from pathlib import Path

import bpy
from mathutils import Vector


REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
OUTPUT_DIRECTORY = REPOSITORY_ROOT / "assets" / "models" / "g1"
SOURCE_DIRECTORY = OUTPUT_DIRECTORY / "source"
BLEND_PATH = SOURCE_DIRECTORY / "player_g1.blend"
GLB_PATH = OUTPUT_DIRECTORY / "player_g1.glb"

BODY_DARK = (0.018, 0.028, 0.045, 1.0)
BODY_MID = (0.11, 0.14, 0.17, 1.0)
CERAMIC = (0.64, 0.61, 0.53, 1.0)
CLAMP = (0.19, 0.21, 0.22, 1.0)
CORE_CYAN = (0.01, 0.78, 0.92, 1.0)
SOCKET_BONES = {"WeaponBase", "WhirlingBladeBase", "WhirlingBladeTip"}


def clear_scene() -> None:
    bpy.ops.object.mode_set(mode="OBJECT") if bpy.context.object and bpy.context.object.mode != "OBJECT" else None
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.object.delete(use_global=False)
    for collection in (
        bpy.data.meshes,
        bpy.data.curves,
        bpy.data.armatures,
        bpy.data.materials,
        bpy.data.actions,
    ):
        for block in list(collection):
            collection.remove(block)


def principled_input(node: bpy.types.Node, *names: str):
    for name in names:
        if name in node.inputs:
            return node.inputs[name]
    raise KeyError(f"Missing Principled input: {names}")


def create_materials() -> tuple[bpy.types.Material, bpy.types.Material]:
    body = bpy.data.materials.new("MAT_PlayerBodyAtlas")
    body.use_nodes = True
    body.diffuse_color = BODY_DARK
    nodes = body.node_tree.nodes
    links = body.node_tree.links
    principled = nodes.get("Principled BSDF")
    vertex_color = nodes.new("ShaderNodeVertexColor")
    vertex_color.layer_name = "Color"
    links.new(vertex_color.outputs["Color"], principled_input(principled, "Base Color"))
    principled_input(principled, "Roughness").default_value = 0.68
    principled_input(principled, "Metallic").default_value = 0.12

    core = bpy.data.materials.new("MAT_PlayerCore")
    core.use_nodes = True
    core.diffuse_color = CORE_CYAN
    core_principled = core.node_tree.nodes.get("Principled BSDF")
    principled_input(core_principled, "Base Color").default_value = CORE_CYAN
    principled_input(core_principled, "Roughness").default_value = 0.24
    principled_input(core_principled, "Metallic").default_value = 0.08
    principled_input(core_principled, "Emission Color", "Emission").default_value = CORE_CYAN
    principled_input(core_principled, "Emission Strength").default_value = 4.0
    return body, core


def apply_vertex_color(mesh: bpy.types.Mesh, color: tuple[float, float, float, float]) -> None:
    attribute = mesh.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
    for datum in attribute.data:
        if hasattr(datum, "color_srgb"):
            datum.color_srgb = color
        else:
            datum.color = color


def finish_mesh(
    obj: bpy.types.Object,
    name: str,
    material: bpy.types.Material,
    color: tuple[float, float, float, float] | None,
) -> bpy.types.Object:
    obj.name = name
    obj.data.name = f"{name}_Mesh"
    obj.data.materials.append(material)
    if color is not None:
        apply_vertex_color(obj.data, color)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.shade_smooth()
    obj.select_set(False)
    return obj


def add_ico(
    name: str,
    location: tuple[float, float, float],
    scale: tuple[float, float, float],
    material: bpy.types.Material,
    color: tuple[float, float, float, float] | None,
    subdivisions: int = 2,
) -> bpy.types.Object:
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=1.0, location=location)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish_mesh(obj, name, material, color)


def add_cube(
    name: str,
    location: tuple[float, float, float],
    scale: tuple[float, float, float],
    rotation: tuple[float, float, float],
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
    bevel: float = 0.04,
) -> bpy.types.Object:
    bpy.ops.mesh.primitive_cube_add(size=2.0, location=location, rotation=rotation)
    obj = bpy.context.object
    obj.scale = scale
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0.0:
        modifier = obj.modifiers.new("EdgeSoftening", "BEVEL")
        modifier.width = bevel
        modifier.segments = 1
        bpy.context.view_layer.objects.active = obj
        bpy.ops.object.modifier_apply(modifier=modifier.name)
    return finish_mesh(obj, name, material, color)


def add_segment(
    name: str,
    start: tuple[float, float, float],
    end: tuple[float, float, float],
    radius: float,
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
    vertices: int = 8,
) -> bpy.types.Object:
    start_vector = Vector(start)
    end_vector = Vector(end)
    direction = end_vector - start_vector
    midpoint = (start_vector + end_vector) * 0.5
    bpy.ops.mesh.primitive_cylinder_add(
        vertices=vertices,
        radius=radius,
        depth=direction.length,
        location=midpoint,
    )
    obj = bpy.context.object
    obj.rotation_mode = "QUATERNION"
    obj.rotation_quaternion = direction.to_track_quat("Z", "Y")
    obj.rotation_mode = "XYZ"
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    return finish_mesh(obj, name, material, color)


def add_broken_collar(
    material: bpy.types.Material,
) -> bpy.types.Object:
    segments = 14
    start_angle = math.radians(36.0)
    end_angle = math.radians(324.0)
    outer_radius = 0.34
    inner_radius = 0.27
    half_height = 0.045
    center_y = -0.03
    center_z = 1.72
    vertices: list[tuple[float, float, float]] = []
    faces: list[tuple[int, int, int, int]] = []
    for index in range(segments + 1):
        angle = start_angle + ((end_angle - start_angle) * index / segments)
        cosine = math.cos(angle)
        sine = math.sin(angle)
        for radius, z in (
            (outer_radius, -half_height),
            (outer_radius, half_height),
            (inner_radius, -half_height),
            (inner_radius, half_height),
        ):
            vertices.append((radius * cosine, center_y + radius * sine, center_z + z))
    for index in range(segments):
        base = index * 4
        next_base = (index + 1) * 4
        faces.extend(
            [
                (base, next_base, next_base + 1, base + 1),
                (base + 2, base + 3, next_base + 3, next_base + 2),
                (base + 1, next_base + 1, next_base + 3, base + 3),
                (base, base + 2, next_base + 2, next_base),
            ]
        )
    faces.extend([(0, 1, 3, 2), (segments * 4, segments * 4 + 2, segments * 4 + 3, segments * 4 + 1)])
    mesh = bpy.data.meshes.new("BrokenCollar_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("BrokenCollar", mesh)
    bpy.context.collection.objects.link(obj)
    return finish_mesh(obj, "BrokenCollar", material, CERAMIC)


def add_blade(material: bpy.types.Material) -> bpy.types.Object:
    profile = [
        (-0.70, 1.14),
        (-1.02, 1.16),
        (-1.62, 1.08),
        (-2.22, 0.96),
        (-2.72, 0.88),
        (-2.48, 0.82),
        (-1.52, 0.90),
        (-0.96, 1.00),
        (-0.70, 1.05),
    ]
    x_min = 0.38
    x_max = 0.66
    vertices = [(x, y, z) for x in (x_min, x_max) for y, z in profile]
    count = len(profile)
    faces: list[tuple[int, ...]] = []
    faces.append(tuple(range(count)))
    faces.append(tuple(range(count, count * 2)))
    for index in range(count):
        next_index = (index + 1) % count
        faces.append((index, next_index, count + next_index, count + index))
    mesh = bpy.data.meshes.new("CeramicBlade_Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new("CeramicBlade", mesh)
    bpy.context.collection.objects.link(obj)
    bevel = obj.modifiers.new("BladeEdge", "BEVEL")
    bevel.width = 0.035
    bevel.segments = 1
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    obj.select_set(False)
    return finish_mesh(obj, "CeramicBlade", material, CERAMIC)


def create_armature() -> bpy.types.Object:
    armature_data = bpy.data.armatures.new("PlayerRig")
    armature = bpy.data.objects.new("PlayerRig", armature_data)
    bpy.context.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    armature.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")

    definitions = {
        "Root": ((0.0, 0.0, 0.0), (0.0, 0.0, 0.24), None),
        "Body": ((0.0, 0.0, 0.82), (0.0, -0.02, 1.55), "Root"),
        "Core": ((0.0, -0.20, 1.37), (0.0, -0.24, 1.58), "Body"),
        "Sensor": ((0.0, -0.02, 1.62), (0.0, -0.08, 1.92), "Body"),
        "Restraint": ((0.0, 0.0, 1.60), (0.0, 0.0, 1.82), "Body"),
        "WeaponArm": ((0.38, -0.01, 1.52), (0.55, -0.73, 1.02), "Body"),
        "WeaponBase": ((0.52, -0.70, 1.05), (0.52, -0.80, 1.03), "WeaponArm"),
        "WeaponTip": ((0.52, -2.72, 0.90), (0.52, -2.82, 0.88), "WeaponArm"),
        "NormalArm": ((-0.38, -0.01, 1.52), (-0.52, -0.08, 1.13), "Body"),
        "NormalForearm": ((-0.52, -0.08, 1.13), (-0.54, -0.24, 0.86), "NormalArm"),
        "UpperLegL": ((-0.22, 0.0, 0.88), (-0.27, -0.02, 0.49), "Body"),
        "LowerLegL": ((-0.27, -0.02, 0.49), (-0.29, -0.07, 0.13), "UpperLegL"),
        "FootL": ((-0.29, -0.07, 0.13), (-0.29, -0.32, 0.06), "LowerLegL"),
        "UpperLegR": ((0.22, 0.0, 0.88), (0.27, -0.02, 0.49), "Body"),
        "LowerLegR": ((0.27, -0.02, 0.49), (0.29, -0.07, 0.13), "UpperLegR"),
        "FootR": ((0.29, -0.07, 0.13), (0.29, -0.32, 0.06), "LowerLegR"),
        "MutationWhirl": ((0.52, -0.68, 1.06), (0.52, -0.98, 1.01), "WeaponArm"),
        "WhirlingBladeBase": ((0.52, -0.68, 1.06), (0.52, -0.78, 1.04), "MutationWhirl"),
        "WhirlingBladeTip": ((0.4875, 2.2768, 0.9044), (0.4875, 2.1782, 0.8880), "MutationWhirl"),
        "MutationPierce": ((0.52, -0.68, 1.06), (0.52, -0.98, 1.01), "WeaponArm"),
        "AftershockEmitter": ((0.0, 0.18, 1.34), (0.0, 0.18, 1.58), "Restraint"),
    }
    bones: dict[str, bpy.types.EditBone] = {}
    for name, (head, tail, parent_name) in definitions.items():
        bone = armature_data.edit_bones.new(name)
        bone.head = head
        bone.tail = tail
        bone.use_deform = name not in {
            "WeaponTip",
            "WeaponBase",
            "WhirlingBladeBase",
            "WhirlingBladeTip",
            "MutationWhirl",
            "MutationPierce",
            "AftershockEmitter",
        }
        if parent_name:
            bone.parent = bones[parent_name]
        bones[name] = bone

    bpy.ops.object.mode_set(mode="POSE")
    for pose_bone in armature.pose.bones:
        pose_bone.rotation_mode = "XYZ"
    bpy.ops.object.mode_set(mode="OBJECT")
    armature.select_set(False)
    return armature


def bind_to_bone(obj: bpy.types.Object, armature: bpy.types.Object, bone_name: str) -> None:
    group = obj.vertex_groups.new(name=bone_name)
    group.add(range(len(obj.data.vertices)), 1.0, "REPLACE")
    modifier = obj.modifiers.new("PlayerRig", "ARMATURE")
    modifier.object = armature
    obj.parent = armature


def create_player_meshes(
    armature: bpy.types.Object,
    body_material: bpy.types.Material,
    core_material: bpy.types.Material,
) -> list[bpy.types.Object]:
    meshes: list[tuple[bpy.types.Object, str]] = []

    def add(obj: bpy.types.Object, bone: str) -> None:
        meshes.append((obj, bone))

    add(add_ico("PelvisMass", (0.0, 0.0, 0.88), (0.30, 0.23, 0.22), body_material, BODY_DARK), "Body")
    add(add_ico("AbdomenMass", (0.0, 0.01, 1.13), (0.27, 0.22, 0.30), body_material, BODY_MID), "Body")
    add(add_ico("ChestMass", (0.0, -0.01, 1.43), (0.43, 0.27, 0.34), body_material, BODY_DARK), "Body")
    add(add_cube("BackSpinePlate", (0.0, 0.25, 1.40), (0.18, 0.08, 0.27), (0.08, 0.0, 0.0), body_material, CLAMP), "Body")
    add(add_cube("ShoulderPlateL", (-0.39, -0.03, 1.54), (0.22, 0.19, 0.12), (0.06, 0.12, -0.08), body_material, CERAMIC), "Body")
    add(add_cube("ShoulderPlateR", (0.39, -0.03, 1.54), (0.22, 0.19, 0.12), (0.06, -0.12, 0.08), body_material, CERAMIC), "Body")
    add(add_cube("ChestPlateL", (-0.19, -0.25, 1.46), (0.17, 0.07, 0.20), (0.05, -0.08, -0.06), body_material, CERAMIC), "Body")
    add(add_cube("ChestPlateR", (0.19, -0.25, 1.46), (0.17, 0.07, 0.20), (0.05, 0.08, 0.06), body_material, CERAMIC), "Body")
    add(add_cube("PelvisPlate", (0.0, -0.20, 0.90), (0.25, 0.07, 0.12), (0.04, 0.0, 0.0), body_material, CERAMIC), "Body")

    add(add_ico("CoreGlow", (0.0, -0.32, 1.45), (0.16, 0.09, 0.16), core_material, None, 2), "Core")
    add(add_ico("CoreBeacon", (0.0, -0.01, 1.66), (0.12, 0.11, 0.07), core_material, None, 2), "Core")
    add(add_segment("CoreCageTop", (-0.23, -0.31, 1.61), (0.23, -0.31, 1.61), 0.028, body_material, CLAMP, 6), "Body")
    add(add_segment("CoreCageBottom", (-0.22, -0.31, 1.28), (0.22, -0.31, 1.28), 0.028, body_material, CLAMP, 6), "Body")

    add(add_ico("SensorHead", (0.0, -0.04, 1.82), (0.17, 0.18, 0.23), body_material, BODY_DARK, 1), "Sensor")
    add(add_cube("SensorFacePlate", (0.0, -0.18, 1.83), (0.13, 0.06, 0.18), (0.0, 0.0, 0.0), body_material, CERAMIC, 0.025), "Sensor")
    add(add_cube("SensorSlit", (0.0, -0.245, 1.84), (0.08, 0.015, 0.018), (0.0, 0.0, 0.0), core_material, CORE_CYAN, 0.008), "Sensor")
    add(add_cube("CalibrationRod", (-0.20, 0.02, 1.86), (0.025, 0.025, 0.17), (0.0, 0.0, -0.08), body_material, CLAMP, 0.012), "Restraint")
    add(add_broken_collar(body_material), "Restraint")
    add(add_cube("BrokenCollarClampL", (-0.32, -0.03, 1.72), (0.07, 0.08, 0.07), (0.0, 0.0, 0.18), body_material, CLAMP, 0.018), "Restraint")
    add(add_cube("BrokenCollarClampR", (0.30, -0.08, 1.75), (0.06, 0.07, 0.06), (0.0, 0.0, -0.28), body_material, CLAMP, 0.018), "Restraint")

    legs = {
        "L": {
            "upper_bone": "UpperLegL",
            "lower_bone": "LowerLegL",
            "foot_bone": "FootL",
            "hip": (-0.22, 0.0, 0.88),
            "knee": (-0.27, -0.02, 0.49),
            "ankle": (-0.29, -0.07, 0.13),
        },
        "R": {
            "upper_bone": "UpperLegR",
            "lower_bone": "LowerLegR",
            "foot_bone": "FootR",
            "hip": (0.22, 0.0, 0.88),
            "knee": (0.27, -0.02, 0.49),
            "ankle": (0.29, -0.07, 0.13),
        },
    }
    for side, leg in legs.items():
        add(add_segment(f"UpperLeg{side}Tissue", leg["hip"], leg["knee"], 0.13, body_material, BODY_DARK, 8), leg["upper_bone"])
        add(add_cube(f"ThighPlate{side}", tuple(Vector(leg["hip"]).lerp(Vector(leg["knee"]), 0.46)), (0.12, 0.10, 0.18), (0.0, 0.0, 0.0), body_material, CERAMIC, 0.025), leg["upper_bone"])
        add(add_segment(f"LowerLeg{side}Tissue", leg["knee"], leg["ankle"], 0.105, body_material, BODY_MID, 8), leg["lower_bone"])
        add(add_cube(f"ShinPlate{side}", tuple(Vector(leg["knee"]).lerp(Vector(leg["ankle"]), 0.54)), (0.10, 0.09, 0.16), (0.0, 0.0, 0.0), body_material, CERAMIC, 0.022), leg["lower_bone"])
        foot = (leg["ankle"][0], -0.22, 0.075)
        add(add_cube(f"FootClamp{side}", foot, (0.14, 0.23, 0.07), (0.0, 0.0, 0.0), body_material, CLAMP, 0.025), leg["foot_bone"])

    add(add_segment("NormalUpperArmTissue", (-0.38, -0.01, 1.51), (-0.52, -0.08, 1.13), 0.12, body_material, BODY_DARK, 8), "NormalArm")
    add(add_cube("NormalShoulderClamp", (-0.42, -0.03, 1.45), (0.14, 0.11, 0.10), (0.0, 0.0, -0.12), body_material, CLAMP), "NormalArm")
    add(add_segment("NormalForearmTissue", (-0.52, -0.08, 1.13), (-0.54, -0.24, 0.87), 0.095, body_material, BODY_MID, 8), "NormalForearm")
    add(add_cube("NormalForearmPlate", (-0.53, -0.17, 1.00), (0.10, 0.09, 0.14), (0.0, 0.0, 0.0), body_material, CERAMIC, 0.022), "NormalForearm")
    add(add_ico("NormalHand", (-0.54, -0.27, 0.82), (0.10, 0.12, 0.13), body_material, CLAMP, 1), "NormalForearm")

    add(add_segment("WeaponUpperArmTissue", (0.38, -0.01, 1.51), (0.53, -0.28, 1.21), 0.15, body_material, BODY_DARK, 10), "WeaponArm")
    add(add_segment("WeaponForearmTendon", (0.53, -0.25, 1.22), (0.52, -0.78, 1.03), 0.125, body_material, BODY_MID, 8), "WeaponArm")
    add(add_cube("WeaponArmClamp", (0.52, -0.66, 1.08), (0.16, 0.14, 0.11), (0.10, 0.0, -0.06), body_material, CLAMP), "WeaponArm")
    add(add_blade(body_material), "WeaponArm")

    output: list[bpy.types.Object] = []
    for obj, bone in meshes:
        bind_to_bone(obj, armature, bone)
        output.append(obj)
    return output


def reset_pose(armature: bpy.types.Object) -> None:
    for bone in armature.pose.bones:
        bone.location = (0.0, 0.0, 0.0)
        bone.rotation_euler = (0.0, 0.0, 0.0)
        bone.scale = (1.0, 1.0, 1.0)


def key_pose(
    armature: bpy.types.Object,
    frame: int,
    rotations: dict[str, tuple[float, float, float]] | None = None,
    locations: dict[str, tuple[float, float, float]] | None = None,
) -> None:
    reset_pose(armature)
    rotations = rotations or {}
    locations = locations or {}
    for name, rotation in rotations.items():
        armature.pose.bones[name].rotation_euler = rotation
    for name, location in locations.items():
        armature.pose.bones[name].location = location
    for bone in armature.pose.bones:
        if bone.name in SOCKET_BONES:
            continue
        bone.keyframe_insert("rotation_euler", frame=frame, group=bone.name)
        bone.keyframe_insert("location", frame=frame, group=bone.name)


def create_action(
    armature: bpy.types.Object,
    name: str,
    poses: list[tuple[int, dict[str, tuple[float, float, float]], dict[str, tuple[float, float, float]]]],
    loop: bool,
) -> bpy.types.Action:
    action = bpy.data.actions.new(name)
    action.use_fake_user = True
    action["loop"] = loop
    armature.animation_data.action = action
    for frame, rotations, locations in poses:
        key_pose(armature, frame, rotations, locations)
    return action


def create_animations(armature: bpy.types.Object) -> list[bpy.types.Action]:
    armature.animation_data_create()
    move_forward_a = {
        "UpperLegL": (0.46, 0.0, 0.0),
        "LowerLegL": (-0.22, 0.0, 0.0),
        "UpperLegR": (-0.42, 0.0, 0.0),
        "LowerLegR": (0.18, 0.0, 0.0),
        "NormalArm": (-0.28, 0.0, 0.0),
        "NormalForearm": (-0.08, 0.0, 0.0),
        "WeaponArm": (0.12, 0.0, 0.0),
    }
    move_forward_b = {
        "UpperLegL": (-0.42, 0.0, 0.0),
        "LowerLegL": (0.18, 0.0, 0.0),
        "UpperLegR": (0.46, 0.0, 0.0),
        "LowerLegR": (-0.22, 0.0, 0.0),
        "NormalArm": (0.28, 0.0, 0.0),
        "NormalForearm": (0.08, 0.0, 0.0),
        "WeaponArm": (-0.12, 0.0, 0.0),
    }
    move_back_a = {
        name: (-value[0] * 0.78, value[1], value[2])
        for name, value in move_forward_a.items()
    }
    move_back_b = {
        name: (-value[0] * 0.78, value[1], value[2])
        for name, value in move_forward_b.items()
    }

    actions = [
        create_action(
            armature,
            "idle",
            [
                (
                    1,
                    {
                        "Body": (0.025, 0.0, 0.0),
                        "Sensor": (-0.015, 0.0, 0.0),
                        "NormalArm": (-0.035, 0.0, 0.0),
                        "WeaponArm": (0.025, 0.0, 0.0),
                    },
                    {},
                ),
                (
                    16,
                    {
                        "Body": (-0.018, 0.0, 0.0),
                        "Sensor": (0.012, 0.0, 0.0),
                        "NormalArm": (0.025, 0.0, 0.0),
                        "WeaponArm": (-0.018, 0.0, 0.0),
                    },
                    {"Body": (0.0, 0.0, 0.018)},
                ),
                (
                    31,
                    {
                        "Body": (0.025, 0.0, 0.0),
                        "Sensor": (-0.015, 0.0, 0.0),
                        "NormalArm": (-0.035, 0.0, 0.0),
                        "WeaponArm": (0.025, 0.0, 0.0),
                    },
                    {},
                ),
            ],
            True,
        ),
        create_action(
            armature,
            "move_fwd",
            [(1, move_forward_a, {}), (9, move_forward_b, {"Body": (0.0, 0.0, 0.035)}), (17, move_forward_a, {})],
            True,
        ),
        create_action(
            armature,
            "move_back",
            [(1, move_back_a, {}), (9, move_back_b, {"Body": (0.0, 0.0, 0.025)}), (17, move_back_a, {})],
            True,
        ),
        create_action(
            armature,
            "move_strafe_l",
            [
                (
                    1,
                    {
                        "Body": (0.0, 0.0, 0.13),
                        "UpperLegL": (0.20, 0.0, 0.24),
                        "LowerLegL": (-0.14, 0.0, 0.0),
                        "UpperLegR": (-0.17, 0.0, -0.16),
                        "NormalArm": (-0.12, 0.0, -0.08),
                        "WeaponArm": (0.08, 0.0, -0.06),
                    },
                    {},
                ),
                (
                    9,
                    {
                        "Body": (0.0, 0.0, -0.09),
                        "UpperLegL": (-0.17, 0.0, -0.18),
                        "UpperLegR": (0.20, 0.0, 0.22),
                        "LowerLegR": (-0.14, 0.0, 0.0),
                        "NormalArm": (0.10, 0.0, 0.07),
                        "WeaponArm": (-0.07, 0.0, 0.05),
                    },
                    {"Body": (0.0, 0.0, 0.025)},
                ),
                (
                    17,
                    {
                        "Body": (0.0, 0.0, 0.13),
                        "UpperLegL": (0.20, 0.0, 0.24),
                        "LowerLegL": (-0.14, 0.0, 0.0),
                        "UpperLegR": (-0.17, 0.0, -0.16),
                        "NormalArm": (-0.12, 0.0, -0.08),
                        "WeaponArm": (0.08, 0.0, -0.06),
                    },
                    {},
                ),
            ],
            True,
        ),
        create_action(
            armature,
            "move_strafe_r",
            [
                (
                    1,
                    {
                        "Body": (0.0, 0.0, -0.13),
                        "UpperLegR": (0.20, 0.0, -0.24),
                        "LowerLegR": (-0.14, 0.0, 0.0),
                        "UpperLegL": (-0.17, 0.0, 0.16),
                        "NormalArm": (-0.12, 0.0, 0.08),
                        "WeaponArm": (0.08, 0.0, 0.06),
                    },
                    {},
                ),
                (
                    9,
                    {
                        "Body": (0.0, 0.0, 0.09),
                        "UpperLegR": (-0.17, 0.0, 0.18),
                        "UpperLegL": (0.20, 0.0, -0.22),
                        "LowerLegL": (-0.14, 0.0, 0.0),
                        "NormalArm": (0.10, 0.0, -0.07),
                        "WeaponArm": (-0.07, 0.0, -0.05),
                    },
                    {"Body": (0.0, 0.0, 0.025)},
                ),
                (
                    17,
                    {
                        "Body": (0.0, 0.0, -0.13),
                        "UpperLegR": (0.20, 0.0, -0.24),
                        "LowerLegR": (-0.14, 0.0, 0.0),
                        "UpperLegL": (-0.17, 0.0, 0.16),
                        "NormalArm": (-0.12, 0.0, 0.08),
                        "WeaponArm": (0.08, 0.0, 0.06),
                    },
                    {},
                ),
            ],
            True,
        ),
        # Horizontal slash, right to left, driven by the weapon arm alone.
        #
        # `Body` parents Core, Sensor, Restraint, WeaponArm, NormalArm and both
        # legs, so any yaw on it rotates the whole character -- that reads as
        # the body sliding sideways, not as a swing. `WeaponArm` parents only
        # the weapon and its mutation sockets, so the sweep belongs there and
        # `Body` keeps a small forward pitch (index 0) for weight only. Its yaw
        # (index 1, world up) and roll (index 2) stay at zero.
        #
        # `WeaponArm` has no world-aligned local axis, so a small-angle
        # decomposition drifts badly across a 135 deg swing. These values are
        # the exact solution of B = M^-1 * Rz(yaw) * M against the bone's rest
        # matrix; the trailing comment on each key is the world yaw it encodes.
        # Frames 5..13 are the spec damage window.
        create_action(
            armature,
            "attack",
            [
                (
                    1,
                    {
                        "Body": (-0.03, 0.0, 0.0),
                        "WeaponArm": (-0.1502, 0.1817, 0.1729),  # -17 deg
                    },
                    {},
                ),
                (
                    4,
                    {
                        "Body": (-0.05, 0.0, 0.0),
                        "WeaponArm": (-0.4379, 0.7934, 0.5773),  # -66 deg, wind-up
                    },
                    {},
                ),
                (
                    7,
                    {
                        "Body": (-0.02, 0.0, 0.0),
                        "WeaponArm": (-0.1725, 0.2143, 0.1995),  # -20 deg
                    },
                    {},
                ),
                (
                    10,
                    {
                        "Body": (0.03, 0.0, 0.0),
                        "WeaponArm": (0.4717, -0.2844, -0.5134),  # +40 deg
                    },
                    {},
                ),
                (
                    13,
                    {
                        "Body": (0.04, 0.0, 0.0),
                        "WeaponArm": (0.9206, -0.3026, -0.9912),  # +72 deg, follow-through
                    },
                    {},
                ),
                (
                    16,
                    {
                        "Body": (0.02, 0.0, 0.0),
                        "WeaponArm": (0.3568, -0.2449, -0.3903),  # +32 deg
                    },
                    {},
                ),
                (19, {}, {}),
            ],
            False,
        ),
        create_action(
            armature,
            "attack_piercing",
            [
                (
                    1,
                    {
                        "Body": (-0.08, 0.0, 0.0),
                        "WeaponArm": (0.04, 0.02, 0.0),
                        "NormalArm": (-0.08, 0.0, -0.06),
                    },
                    {"WeaponTip": (-0.52, 0.0, 0.0)},
                ),
                (
                    3,
                    {
                        "UpperLegR": (-0.10, 0.0, 0.0),
                        "UpperLegL": (0.06, 0.0, 0.0),
                    },
                    {"WeaponTip": (-0.52, 0.72, 0.0)},
                ),
                (
                    7,
                    {
                        "MutationPierce": (0.0, 0.0, 0.04),
                        "NormalArm": (0.06, 0.0, 0.04),
                    },
                    {"Body": (0.0, -0.025, 0.0), "WeaponTip": (-0.52, 0.72, 0.0)},
                ),
                (
                    14,
                    {"MutationPierce": (0.0, 0.0, -0.03)},
                    {"WeaponTip": (-0.52, 0.72, 0.0)},
                ),
                (19, {}, {"WeaponTip": (-0.52, 0.0, 0.0)}),
            ],
            False,
        ),
        create_action(
            armature,
            "roll",
            [
                (1, {"Body": (0.0, 0.0, 0.0)}, {}),
                (
                    5,
                    {
                        "Body": (-0.70, 0.0, 0.0),
                        "UpperLegL": (0.82, 0.0, 0.0),
                        "LowerLegL": (-1.12, 0.0, 0.0),
                        "UpperLegR": (0.82, 0.0, 0.0),
                        "LowerLegR": (-1.12, 0.0, 0.0),
                        "NormalArm": (0.62, 0.0, 0.20),
                        "NormalForearm": (-0.75, 0.0, 0.0),
                        "WeaponArm": (0.58, 0.0, -0.18),
                    },
                    {"Body": (0.0, 0.0, -0.20)},
                ),
                (
                    10,
                    {
                        "Body": (-2.90, 0.0, 0.0),
                        "UpperLegL": (1.00, 0.0, 0.0),
                        "LowerLegL": (-1.30, 0.0, 0.0),
                        "UpperLegR": (1.00, 0.0, 0.0),
                        "LowerLegR": (-1.30, 0.0, 0.0),
                        "NormalArm": (0.80, 0.0, 0.22),
                        "NormalForearm": (-0.86, 0.0, 0.0),
                        "WeaponArm": (0.78, 0.0, -0.22),
                    },
                    {"Body": (0.0, 0.0, -0.04)},
                ),
                (
                    16,
                    {
                        "Body": (-5.70, 0.0, 0.0),
                        "UpperLegL": (0.52, 0.0, 0.0),
                        "LowerLegL": (-0.68, 0.0, 0.0),
                        "UpperLegR": (0.52, 0.0, 0.0),
                        "LowerLegR": (-0.68, 0.0, 0.0),
                        "NormalArm": (0.38, 0.0, 0.12),
                        "NormalForearm": (-0.45, 0.0, 0.0),
                        "WeaponArm": (0.34, 0.0, -0.12),
                    },
                    {"Body": (0.0, 0.0, -0.12)},
                ),
                (21, {"Body": (-math.tau, 0.0, 0.0)}, {}),
            ],
            False,
        ),
        create_action(
            armature,
            "hurt",
            [
                (1, {}, {}),
                (
                    3,
                    {
                        "Body": (0.12, 0.0, 0.24),
                        "Sensor": (-0.10, 0.0, -0.12),
                        "WeaponArm": (0.18, 0.0, 0.12),
                        "NormalArm": (-0.20, 0.0, -0.18),
                    },
                    {"Body": (0.0, 0.035, 0.0)},
                ),
                (8, {}, {}),
            ],
            False,
        ),
        create_action(
            armature,
            "death",
            [
                (1, {}, {}),
                (
                    10,
                    {
                        "Body": (0.0, 1.12, 0.30),
                        "Sensor": (0.18, 0.0, 0.0),
                        "WeaponArm": (0.28, 0.0, 0.35),
                        "NormalArm": (-0.35, 0.0, -0.18),
                        "UpperLegL": (0.24, 0.0, 0.0),
                        "UpperLegR": (-0.18, 0.0, 0.0),
                    },
                    {"Body": (0.0, 0.0, -0.20)},
                ),
                (
                    24,
                    {
                        "Body": (0.0, 1.50, 0.42),
                        "Sensor": (0.28, 0.0, 0.0),
                        "WeaponArm": (0.40, 0.0, 0.50),
                        "NormalArm": (-0.48, 0.0, -0.28),
                        "UpperLegL": (0.30, 0.0, 0.0),
                        "LowerLegL": (-0.22, 0.0, 0.0),
                        "UpperLegR": (-0.22, 0.0, 0.0),
                    },
                    {"Body": (0.0, 0.0, -0.43)},
                ),
                (
                    31,
                    {
                        "Body": (0.0, 1.50, 0.42),
                        "Sensor": (0.28, 0.0, 0.0),
                        "WeaponArm": (0.40, 0.0, 0.50),
                        "NormalArm": (-0.48, 0.0, -0.28),
                        "UpperLegL": (0.30, 0.0, 0.0),
                        "LowerLegL": (-0.22, 0.0, 0.0),
                        "UpperLegR": (-0.22, 0.0, 0.0),
                    },
                    {"Body": (0.0, 0.0, -0.43)},
                ),
            ],
            False,
        ),
        create_action(
            armature,
            "whirl_second_hit",
            [
                (1, {"WeaponArm": (0.0, 0.0, 0.18), "MutationWhirl": (0.0, 0.0, 0.62)}, {}),
                (
                    4,
                    {
                        "Body": (0.0, 0.0, 0.12),
                        "WeaponArm": (0.0, 0.0, 0.82),
                        "MutationWhirl": (0.0, 0.0, 0.18),
                    },
                    {},
                ),
                (
                    8,
                    {
                        "Body": (0.0, 0.0, -0.12),
                        "WeaponArm": (0.0, 0.0, -0.82),
                        "MutationWhirl": (0.0, 0.0, -0.18),
                    },
                    {},
                ),
                (12, {"WeaponArm": (0.0, 0.0, 0.18), "MutationWhirl": (0.0, 0.0, 0.62)}, {}),
            ],
            False,
        ),
        create_action(
            armature,
            "aftershock_burst",
            [
                (1, {}, {}),
                (
                    4,
                    {"Restraint": (0.0, 0.0, 0.28), "AftershockEmitter": (0.0, 0.0, 0.42)},
                    {"AftershockEmitter": (0.0, 0.04, 0.06)},
                ),
                (
                    7,
                    {"Restraint": (0.0, 0.0, -0.18), "AftershockEmitter": (0.0, 0.0, -0.26)},
                    {},
                ),
                (11, {}, {}),
            ],
            False,
        ),
    ]
    armature.animation_data.action = None
    return actions


def save_and_export(
    armature: bpy.types.Object,
    meshes: list[bpy.types.Object],
) -> None:
    OUTPUT_DIRECTORY.mkdir(parents=True, exist_ok=True)
    SOURCE_DIRECTORY.mkdir(parents=True, exist_ok=True)

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    scene.frame_start = 1
    scene.frame_end = 31
    bpy.ops.wm.save_as_mainfile(filepath=str(BLEND_PATH))

    bpy.ops.object.select_all(action="DESELECT")
    armature.select_set(True)
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = armature

    properties = set(bpy.ops.export_scene.gltf.get_rna_type().properties.keys())
    arguments = {
        "filepath": str(GLB_PATH),
        "export_format": "GLB",
        "use_selection": True,
        "export_yup": True,
        "export_apply": False,
        "export_skins": True,
        "export_animations": True,
        "export_morph": False,
        "export_cameras": False,
        "export_lights": False,
    }
    if "export_animation_mode" in properties:
        arguments["export_animation_mode"] = "ACTIONS"
    else:
        arguments["export_nla_strips"] = False
        arguments["export_all_actions"] = True
    arguments = {key: value for key, value in arguments.items() if key in properties or key == "filepath"}
    bpy.ops.export_scene.gltf(**arguments)


def main() -> None:
    clear_scene()
    body_material, core_material = create_materials()
    armature = create_armature()
    meshes = create_player_meshes(armature, body_material, core_material)
    actions = create_animations(armature)
    # Blender's glTF basis conversion maps the authored -Y axis to Godot +Z.
    # Rotate the complete rig once at its root so the exported asset's visible
    # forward axis follows the project contract: Godot local -Z.
    armature.rotation_euler[2] = math.pi
    save_and_export(armature, meshes)

    triangle_count = 0
    for obj in meshes:
        obj.data.calc_loop_triangles()
        triangle_count += len(obj.data.loop_triangles)
    print(
        "G1_PLAYER_EXPORT_PASS "
        f"glb={GLB_PATH} blend={BLEND_PATH} meshes={len(meshes)} "
        f"triangles={triangle_count} bones={len(armature.data.bones)} "
        f"materials={len(bpy.data.materials)} animations={len(actions)}"
    )


if __name__ == "__main__":
    main()
