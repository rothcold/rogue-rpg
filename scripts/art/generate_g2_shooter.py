"""Generate the G2 rigged shooter interface-validation asset.

Run with:
    blender --background --factory-startup --python scripts/art/generate_g2_shooter.py
"""

from __future__ import annotations

import math
from pathlib import Path
import sys

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import generate_g1_player as common


REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
OUTPUT_DIRECTORY = REPOSITORY_ROOT / "assets" / "models" / "g2"
SOURCE_DIRECTORY = OUTPUT_DIRECTORY / "source"
GLB_PATH = OUTPUT_DIRECTORY / "shooter_g2.glb"
BLEND_PATH = SOURCE_DIRECTORY / "shooter_g2.blend"

TISSUE = (0.025, 0.032, 0.052, 1.0)
TISSUE_MID = (0.12, 0.14, 0.18, 1.0)
CERAMIC = (0.61, 0.57, 0.49, 1.0)
CLAMP = (0.17, 0.19, 0.22, 1.0)
CORE_MAGENTA = (0.82, 0.035, 0.72, 1.0)


def add_torus(
    name: str,
    location: tuple[float, float, float],
    major_radius: float,
    minor_radius: float,
    material: bpy.types.Material,
    color: tuple[float, float, float, float],
) -> bpy.types.Object:
    bpy.ops.mesh.primitive_torus_add(
        major_radius=major_radius,
        minor_radius=minor_radius,
        major_segments=16,
        minor_segments=6,
        location=location,
    )
    return common.finish_mesh(bpy.context.object, name, material, color)


def create_armature() -> bpy.types.Object:
    data = bpy.data.armatures.new("ShooterRig")
    armature = bpy.data.objects.new("ShooterRig", data)
    bpy.context.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    armature.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")

    definitions = {
        "Root": ((0.0, 0.0, 0.0), (0.0, 0.0, 0.25), None),
        "Body": ((0.0, 0.02, 0.35), (0.0, -0.05, 1.28), "Root"),
        "Core": ((0.0, -0.23, 0.96), (0.0, -0.23, 1.18), "Body"),
        "WeaponArm": ((0.0, -0.24, 1.22), (0.0, -0.92, 1.03), "Body"),
        "WeaponTip": ((0.0, -1.58, 0.99), (0.0, -1.68, 0.99), "WeaponArm"),
        "Restraint": ((0.0, 0.0, 1.15), (0.0, 0.0, 1.52), "Body"),
        "LegFrontL": ((-0.25, -0.08, 0.72), (-0.62, -0.72, 0.06), "Body"),
        "LegFrontR": ((0.25, -0.08, 0.72), (0.62, -0.72, 0.06), "Body"),
        "LegRear": ((0.0, 0.20, 0.68), (0.0, 0.84, 0.06), "Body"),
        "FootFrontL": ((-0.62, -0.72, 0.06), (-0.62, -0.82, 0.06), "LegFrontL"),
        "FootFrontR": ((0.62, -0.72, 0.06), (0.62, -0.82, 0.06), "LegFrontR"),
        "FootRear": ((0.0, 0.84, 0.06), (0.0, 0.94, 0.06), "LegRear"),
        "Sensor": ((0.0, -0.10, 1.24), (0.0, -0.36, 1.48), "Body"),
    }
    bones: dict[str, bpy.types.EditBone] = {}
    for name, (head, tail, parent_name) in definitions.items():
        bone = data.edit_bones.new(name)
        bone.head = head
        bone.tail = tail
        bone.use_deform = name != "WeaponTip"
        if parent_name:
            bone.parent = bones[parent_name]
        bones[name] = bone

    bpy.ops.object.mode_set(mode="POSE")
    for bone in armature.pose.bones:
        bone.rotation_mode = "XYZ"
    bpy.ops.object.mode_set(mode="OBJECT")
    armature.select_set(False)
    return armature


def create_meshes(
    armature: bpy.types.Object,
    body_material: bpy.types.Material,
    core_material: bpy.types.Material,
) -> list[bpy.types.Object]:
    meshes: list[tuple[bpy.types.Object, str]] = []

    def add(obj: bpy.types.Object, bone: str) -> None:
        meshes.append((obj, bone))

    add(common.add_ico("BodyMass", (0.0, 0.04, 0.88), (0.42, 0.48, 0.54),
                        body_material, TISSUE, 2), "Body")
    add(common.add_ico("ShoulderMass", (0.0, -0.20, 1.18), (0.50, 0.32, 0.28),
                        body_material, TISSUE, 1), "Body")
    add(common.add_cube("ChestCeramic", (0.0, -0.43, 1.03), (0.31, 0.09, 0.27),
                         (0.08, 0.0, 0.0), body_material, CERAMIC), "Body")
    add(common.add_cube("BackClamp", (0.0, 0.36, 0.93), (0.25, 0.10, 0.31),
                         (-0.10, 0.0, 0.0), body_material, CLAMP), "Body")
    add(common.add_ico("CoreGlow", (0.0, -0.51, 1.02), (0.18, 0.10, 0.18),
                        core_material, None, 2), "Core")
    add(common.add_ico("CoreBeacon", (0.0, 0.03, 1.41), (0.12, 0.10, 0.08),
                        core_material, None, 1), "Core")

    add(add_torus("RestraintHoop", (0.0, 0.0, 1.35), 0.52, 0.045,
                  body_material, CERAMIC), "Restraint")
    add(common.add_segment("BraceHorizontal", (-0.49, 0.0, 1.35),
                            (0.49, 0.0, 1.35), 0.035, body_material, CLAMP, 6),
        "Restraint")
    add(common.add_segment("BraceVertical", (0.0, 0.0, 0.94),
                            (0.0, 0.0, 1.73), 0.032, body_material, CLAMP, 6),
        "Restraint")

    legs = {
        "LegFrontL": ((-0.23, -0.05, 0.72), (-0.64, -0.74, 0.08)),
        "LegFrontR": ((0.23, -0.05, 0.72), (0.64, -0.74, 0.08)),
        "LegRear": ((0.0, 0.18, 0.68), (0.0, 0.86, 0.08)),
    }
    for bone, (start, end) in legs.items():
        foot_bone = bone.replace("Leg", "Foot")
        add(common.add_segment(f"{bone}Tissue", start, end, 0.105,
                                body_material, TISSUE, 8), bone)
        add(common.add_cube(f"{bone}Foot", end, (0.18, 0.24, 0.055),
                             (0.0, 0.0, 0.0), body_material, CLAMP, 0.025), foot_bone)
        add(common.add_cube(f"{bone}Plate", tuple((a + b) * 0.5 for a, b in zip(start, end)),
                             (0.13, 0.10, 0.12), (0.0, 0.0, 0.0),
                             body_material, CERAMIC, 0.025), bone)

    add(common.add_ico("Sensor", (0.0, -0.31, 1.49), (0.20, 0.24, 0.16),
                        body_material, TISSUE_MID, 1), "Sensor")
    add(common.add_cube("SensorShield", (0.0, -0.49, 1.50), (0.17, 0.08, 0.10),
                         (0.0, 0.0, 0.0), body_material, CERAMIC, 0.025), "Sensor")

    add(common.add_segment("CannonTendon", (0.0, -0.25, 1.21),
                            (0.0, -1.12, 1.02), 0.13, body_material, TISSUE_MID, 8),
        "WeaponArm")
    for side in (-1.0, 1.0):
        add(common.add_segment(
            f"CannonFork{'L' if side < 0 else 'R'}",
            (0.14 * side, -0.62, 1.10), (0.14 * side, -1.57, 1.00),
            0.075, body_material, CERAMIC, 6), "WeaponArm")
    add(common.add_cube("MuzzleClamp", (0.0, -1.48, 1.00), (0.24, 0.10, 0.10),
                         (0.0, 0.0, 0.0), body_material, CLAMP, 0.025), "WeaponArm")
    add(common.add_ico("MuzzleGlow", (0.0, -1.59, 1.00), (0.11, 0.07, 0.11),
                        core_material, None, 1), "WeaponArm")

    output: list[bpy.types.Object] = []
    for obj, bone in meshes:
        common.bind_to_bone(obj, armature, bone)
        output.append(obj)
    return output


def create_animations(armature: bpy.types.Object) -> list[bpy.types.Action]:
    armature.animation_data_create()
    actions = [
        common.create_action(
            armature, "idle",
            [(1, {"Body": (0.0, 0.0, -0.02)}, {}),
             (16, {"Body": (0.0, 0.0, 0.02), "Sensor": (0.0, 0.0, 0.04)}, {}),
             (31, {"Body": (0.0, 0.0, -0.02)}, {})], True),
        common.create_action(
            armature, "move",
            [(1, {"LegFrontL": (0.0, 0.035, 0.0),
                  "LegFrontR": (0.0, -0.035, 0.0)}, {}),
             (9, {"LegFrontL": (0.0, -0.035, 0.0),
                  "LegFrontR": (0.0, 0.035, 0.0)}, {"Body": (0.0, 0.0, 0.025)}),
             (17, {"LegFrontL": (0.0, 0.035, 0.0),
                   "LegFrontR": (0.0, -0.035, 0.0)}, {})], True),
        common.create_action(
            armature, "aim",
            [(1, {"WeaponArm": (0.0, 0.0, 0.0)}, {}),
             (12, {"WeaponArm": (0.0, 0.0, 0.08),
                   "Restraint": (0.0, 0.0, -0.06)}, {}),
             (25, {"WeaponArm": (0.0, 0.0, 0.12),
                   "Restraint": (0.0, 0.0, -0.10)}, {})], False),
        common.create_action(
            armature, "fire",
            [(1, {}, {}), (3, {"WeaponArm": (-0.10, 0.0, 0.0)}, {}),
             (7, {"WeaponArm": (0.04, 0.0, 0.0)}, {}), (12, {}, {})], False),
        common.create_action(
            armature, "hurt",
            [(1, {}, {}), (3, {"Body": (0.12, 0.0, 0.14)}, {}), (8, {}, {})], False),
        common.create_action(
            armature, "death",
            [(1, {}, {}), (14, {"Body": (0.0, 1.20, 0.20),
                                "WeaponArm": (0.25, 0.0, 0.20)}, {}),
             (25, {"Body": (0.0, 1.48, 0.28),
                   "WeaponArm": (0.35, 0.0, 0.28)}, {})], False),
    ]
    armature.animation_data.action = None
    return actions


def main() -> None:
    common.clear_scene()
    body_material, core_material = common.create_materials()
    body_material.name = "MAT_ShooterBodyAtlas"
    core_material.name = "MAT_ShooterCore"
    core_material.diffuse_color = CORE_MAGENTA
    principled = core_material.node_tree.nodes.get("Principled BSDF")
    common.principled_input(principled, "Base Color").default_value = CORE_MAGENTA
    common.principled_input(principled, "Emission Color", "Emission").default_value = CORE_MAGENTA

    armature = create_armature()
    meshes = create_meshes(armature, body_material, core_material)
    actions = create_animations(armature)
    armature.rotation_euler[2] = math.pi

    common.OUTPUT_DIRECTORY = OUTPUT_DIRECTORY
    common.SOURCE_DIRECTORY = SOURCE_DIRECTORY
    common.GLB_PATH = GLB_PATH
    common.BLEND_PATH = BLEND_PATH
    common.save_and_export(armature, meshes)

    triangles = 0
    for obj in meshes:
        obj.data.calc_loop_triangles()
        triangles += len(obj.data.loop_triangles)
    print(
        "G2_SHOOTER_EXPORT_PASS "
        f"glb={GLB_PATH} blend={BLEND_PATH} meshes={len(meshes)} "
        f"triangles={triangles} bones={len(armature.data.bones)} "
        f"materials={len(bpy.data.materials)} animations={len(actions)}"
    )


if __name__ == "__main__":
    main()
