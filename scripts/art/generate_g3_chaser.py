"""Generate the G3 final low-poly chaser and its authored attack clips."""

from __future__ import annotations

import math
from pathlib import Path
import sys

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import generate_g1_player as common


ROOT = Path(__file__).resolve().parents[2]
OUTPUT = ROOT / "assets" / "models" / "g3"
SOURCE = OUTPUT / "source"
GLB = OUTPUT / "chaser_g3.glb"
BLEND = SOURCE / "chaser_g3.blend"

TISSUE = (0.032, 0.025, 0.033, 1.0)
TISSUE_MID = (0.15, 0.11, 0.12, 1.0)
CERAMIC = (0.62, 0.56, 0.47, 1.0)
CLAMP = (0.20, 0.18, 0.18, 1.0)
CORE_RED = (0.95, 0.035, 0.06, 1.0)


def create_armature() -> bpy.types.Object:
    data = bpy.data.armatures.new("ChaserRig")
    armature = bpy.data.objects.new("ChaserRig", data)
    bpy.context.collection.objects.link(armature)
    bpy.context.view_layer.objects.active = armature
    armature.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    definitions = {
        "Root": ((0.0, 0.0, 0.0), (0.0, 0.0, 0.22), None),
        "Body": ((0.0, 0.04, 0.30), (0.0, -0.10, 0.90), "Root"),
        "Core": ((0.0, -0.28, 0.58), (0.0, -0.28, 0.80), "Body"),
        "WeaponArm": ((0.0, -0.18, 0.72), (0.0, -0.68, 0.48), "Body"),
        "WeaponTip": ((0.0, -1.88, 0.36), (0.0, -1.98, 0.34), "WeaponArm"),
        "Restraint": ((0.0, 0.02, 0.76), (0.0, 0.02, 1.02), "Body"),
        "LegFrontL": ((-0.34, -0.08, 0.52), (-0.62, -0.57, 0.06), "Body"),
        "LegFrontR": ((0.34, -0.08, 0.52), (0.62, -0.57, 0.06), "Body"),
        "LegRearL": ((-0.32, 0.16, 0.48), (-0.57, 0.60, 0.06), "Body"),
        "LegRearR": ((0.32, 0.16, 0.48), (0.57, 0.60, 0.06), "Body"),
    }
    bones: dict[str, bpy.types.EditBone] = {}
    for name, (head, tail, parent_name) in definitions.items():
        bone = data.edit_bones.new(name)
        bone.head = head
        bone.tail = tail
        # G3's outer ram is skinned to WeaponTip so the authored sweep visibly
        # telescopes with the gameplay reach, not just the attachment socket.
        bone.use_deform = True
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
    entries: list[tuple[bpy.types.Object, str]] = []

    def add(obj: bpy.types.Object, bone: str) -> None:
        entries.append((obj, bone))

    add(common.add_ico("BodyMass", (0.0, 0.06, 0.62), (0.67, 0.57, 0.34),
                        body_material, TISSUE, 2), "Body")
    add(common.add_ico("ShoulderMass", (0.0, -0.26, 0.72), (0.78, 0.39, 0.25),
                        body_material, TISSUE, 1), "Body")
    add(common.add_cube("BackCarapace", (0.0, 0.35, 0.74), (0.48, 0.20, 0.14),
                         (-0.12, 0.0, 0.0), body_material, CERAMIC), "Body")
    for side in (-1.0, 1.0):
        add(common.add_cube(
            f"ShoulderPlate{'L' if side < 0 else 'R'}",
            (0.47 * side, -0.24, 0.77), (0.27, 0.17, 0.11),
            (0.03, 0.16 * side, -0.12 * side), body_material, CERAMIC), "Body")
    add(common.add_ico("CoreGlow", (0.0, -0.55, 0.67), (0.20, 0.11, 0.17),
                        core_material, None, 2), "Core")
    add(common.add_ico("CoreBeacon", (0.0, 0.05, 0.95), (0.13, 0.11, 0.07),
                        core_material, None, 1), "Core")
    add(common.add_segment("RestraintYoke", (-0.50, 0.03, 0.92),
                            (0.50, 0.03, 0.92), 0.055, body_material, CLAMP, 8),
        "Restraint")
    add(common.add_segment("RestraintSpine", (0.0, 0.04, 0.67),
                            (0.0, 0.04, 1.08), 0.045, body_material, CLAMP, 8),
        "Restraint")

    legs = {
        "LegFrontL": ((-0.34, -0.07, 0.52), (-0.63, -0.58, 0.07)),
        "LegFrontR": ((0.34, -0.07, 0.52), (0.63, -0.58, 0.07)),
        "LegRearL": ((-0.31, 0.16, 0.48), (-0.58, 0.61, 0.07)),
        "LegRearR": ((0.31, 0.16, 0.48), (0.58, 0.61, 0.07)),
    }
    for bone, (start, end) in legs.items():
        add(common.add_segment(f"{bone}Tissue", start, end, 0.12,
                                body_material, TISSUE, 8), bone)
        add(common.add_cube(f"{bone}Clamp", end, (0.19, 0.25, 0.055),
                             (0.0, 0.0, 0.0), body_material, CLAMP, 0.025), bone)

    add(common.add_segment("RamTendon", (0.0, -0.20, 0.71),
                            (0.0, -0.82, 0.48), 0.17, body_material, TISSUE_MID, 10),
        "WeaponArm")
    for side in (-1.0, 1.0):
        suffix = "L" if side < 0 else "R"
        add(common.add_segment(
            f"InnerRam{suffix}", (0.18 * side, -0.52, 0.52),
            (0.18 * side, -1.17, 0.40), 0.10, body_material, CLAMP, 8), "WeaponArm")
        # This 1.3 m outer rail overlaps the inner ram at rest, then translates
        # with WeaponTip during attack_sweep to form a continuous extension.
        add(common.add_segment(
            f"TelescopingRam{suffix}", (0.18 * side, -0.68, 0.44),
            (0.18 * side, -1.92, 0.34), 0.085, body_material, CERAMIC, 8),
            "WeaponTip")
    add(common.add_cube("RamCrossClamp", (0.0, -0.72, 0.46), (0.30, 0.10, 0.09),
                         (0.0, 0.0, 0.0), body_material, CLAMP, 0.025), "WeaponArm")

    output: list[bpy.types.Object] = []
    for obj, bone in entries:
        common.bind_to_bone(obj, armature, bone)
        output.append(obj)

    # Keep the two authored material families as two skinned mesh nodes. The
    # individual construction parts remain independently weighted, but do not
    # become 23 runtime nodes/draw calls that all need releasing together when
    # a wave dies during the arena transition.
    body_meshes = [
        obj for obj in output
        if obj.data.materials[0] == body_material
    ]
    core_meshes = [
        obj for obj in output
        if obj.data.materials[0] == core_material
    ]
    return [
        join_meshes(body_meshes, "ChaserBody"),
        join_meshes(core_meshes, "CoreBeacon"),
    ]


def join_meshes(meshes: list[bpy.types.Object], name: str) -> bpy.types.Object:
    bpy.ops.object.select_all(action="DESELECT")
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
    joined = meshes[0]
    joined.name = name
    joined.data.name = f"{name}_Mesh"
    bpy.ops.object.material_slot_remove_unused()
    joined.select_set(False)
    return joined


def create_animations(armature: bpy.types.Object) -> list[bpy.types.Action]:
    armature.animation_data_create()
    actions = [
        common.create_action(
            armature, "idle",
            [(1, {"Body": (0.0, 0.0, -0.025)}, {}),
             (16, {"Body": (0.0, 0.0, 0.025)}, {"Body": (0.0, 0.0, 0.018)}),
             (31, {"Body": (0.0, 0.0, -0.025)}, {})], True),
        common.create_action(
            armature, "move",
            [(1, {"LegFrontL": (0.16, 0.0, 0.0), "LegRearR": (0.13, 0.0, 0.0),
                  "LegFrontR": (-0.14, 0.0, 0.0), "LegRearL": (-0.12, 0.0, 0.0)}, {}),
             (9, {"LegFrontL": (-0.14, 0.0, 0.0), "LegRearR": (-0.12, 0.0, 0.0),
                  "LegFrontR": (0.16, 0.0, 0.0), "LegRearL": (0.13, 0.0, 0.0)},
              {"Body": (0.0, 0.0, 0.025)}),
             (17, {"LegFrontL": (0.16, 0.0, 0.0), "LegRearR": (0.13, 0.0, 0.0),
                   "LegFrontR": (-0.14, 0.0, 0.0), "LegRearL": (-0.12, 0.0, 0.0)}, {})],
            True),
        common.create_action(
            armature, "windup",
            [(1, {}, {}), (8, {"Body": (0.10, 0.0, 0.0),
                               "WeaponArm": (0.08, 0.0, 0.0)}, {}),
             (16, {"Body": (0.16, 0.0, 0.0),
                   "WeaponArm": (0.13, 0.0, 0.0)}, {})], False),
        common.create_action(
            armature, "attack",
            [(1, {}, {}), (4, {"Body": (-0.10, 0.0, 0.0)}, {}),
             (7, {"Body": (-0.04, 0.0, 0.0)}, {}), (12, {}, {})], False),
        common.create_action(
            armature, "attack_sweep",
            [(1, {}, {"WeaponTip": (0.0, 1.30, 0.0)}),
             (4, {"Body": (0.0, 0.0, 0.18)}, {"WeaponTip": (0.0, 1.30, 0.0)}),
             (7, {"Body": (0.0, 0.0, -0.18)}, {"WeaponTip": (0.0, 1.30, 0.0)}),
             (12, {}, {})], False),
        common.create_action(
            armature, "hurt",
            [(1, {}, {}), (3, {"Body": (0.10, 0.0, 0.20)}, {}), (8, {}, {})], False),
        common.create_action(
            armature, "death",
            [(1, {}, {}), (13, {"Body": (0.0, 1.18, 0.18)}, {}),
             (25, {"Body": (0.0, 1.50, 0.25)}, {})], False),
    ]
    armature.animation_data.action = None
    return actions


def main() -> None:
    common.clear_scene()
    body, core = common.create_materials()
    body.name = "MAT_ChaserBodyAtlas"
    core.name = "MAT_ChaserCore"
    core.diffuse_color = CORE_RED
    principled = core.node_tree.nodes.get("Principled BSDF")
    common.principled_input(principled, "Base Color").default_value = CORE_RED
    common.principled_input(principled, "Emission Color", "Emission").default_value = CORE_RED
    armature = create_armature()
    meshes = create_meshes(armature, body, core)
    actions = create_animations(armature)
    armature.rotation_euler[2] = math.pi
    common.OUTPUT_DIRECTORY = OUTPUT
    common.SOURCE_DIRECTORY = SOURCE
    common.GLB_PATH = GLB
    common.BLEND_PATH = BLEND
    common.save_and_export(armature, meshes)
    triangles = 0
    for obj in meshes:
        obj.data.calc_loop_triangles()
        triangles += len(obj.data.loop_triangles)
    print(
        "G3_CHASER_EXPORT_PASS "
        f"glb={GLB} blend={BLEND} meshes={len(meshes)} triangles={triangles} "
        f"bones={len(armature.data.bones)} materials={len(bpy.data.materials)} "
        f"animations={len(actions)}"
    )


if __name__ == "__main__":
    main()
