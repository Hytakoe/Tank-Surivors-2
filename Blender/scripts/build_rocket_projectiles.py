"""Generate 3 low-poly rocket projectile FBX models for Tank Survivors 2."""

import os
import sys

import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u  # noqa: E402
from build_new_hulls import (  # noqa: E402
    PartMeshBuilder,
    clear_hierarchy,
    export_hierarchy_fbx,
)

REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
EXPORT_DIR = os.path.join(REPO_ROOT, "Tank Survivors 2", "Assets", "Models", "VFX")
COLLECTION_NAME = "TS2_Projectiles"


def build_rocket_swarm(col):
    """Compact micro-missile (forward = -Y)."""
    name = "Projectile_Rocket_Swarm"
    clear_hierarchy(name)
    b = PartMeshBuilder(name)
    # Body
    b.add_cyl(0.055, 0.055, 0.42, segments=6, loc=(0, 0.0, 0.0), rot_deg=(90, 0, 0), uv_key="player_steel_light")
    # Glowing orange warhead nose (-Y)
    b.add_cyl(0.055, 0.012, 0.16, segments=6, loc=(0, -0.29, 0.0), rot_deg=(90, 0, 0), uv_key="glow_orange")
    # 4 tail fins
    for rot_y in (0, 90):
        b.add_box((0.20, 0.12, 0.025), loc=(0, 0.15, 0.0), rot_deg=(0, rot_y, 0), uv_key="dark_steel", bevel=0.0)
    # Thruster glow (+Y)
    b.add_cyl(0.042, 0.032, 0.05, segments=6, loc=(0, 0.23, 0.0), rot_deg=(90, 0, 0), uv_key="glow_orange")
    return b.build(col)


def build_rocket_hunter(col):
    """Long heavy homing missile with cruciform fins (forward = -Y)."""
    name = "Projectile_Rocket_Hunter"
    clear_hierarchy(name)
    b = PartMeshBuilder(name)
    # Main fuselage
    b.add_cyl(0.085, 0.085, 0.76, segments=8, loc=(0, 0.02, 0.0), rot_deg=(90, 0, 0), uv_key="player_steel_base")
    # Accent band & dark collar
    b.add_cyl(0.095, 0.095, 0.10, segments=8, loc=(0, -0.20, 0.0), rot_deg=(90, 0, 0), uv_key="accent_orange_gold")
    b.add_cyl(0.095, 0.095, 0.10, segments=8, loc=(0, 0.26, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
    # Red optical homing nose cone (-Y)
    b.add_cyl(0.085, 0.022, 0.26, segments=8, loc=(0, -0.49, 0.0), rot_deg=(90, 0, 0), uv_key="glow_red")
    # 4 wide rear stabilizing fins
    for rot_y in (0, 90):
        b.add_box((0.34, 0.22, 0.03), loc=(0, 0.29, 0.0), rot_deg=(0, rot_y, 0), uv_key="player_sand_shadow", bevel=0.0)
    # Exhaust core (+Y)
    b.add_cyl(0.062, 0.048, 0.06, segments=8, loc=(0, 0.43, 0.0), rot_deg=(90, 0, 0), uv_key="glow_orange")
    return b.build(col)


def build_rocket_salvo(col):
    """Stubby heavy unguided salvo rocket (forward = -Y)."""
    name = "Projectile_Rocket_Salvo"
    clear_hierarchy(name)
    b = PartMeshBuilder(name)
    # Thick body
    b.add_cyl(0.095, 0.095, 0.56, segments=8, loc=(0, 0.0, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel")
    # High-explosive orange-gold warhead (-Y)
    b.add_cyl(0.098, 0.035, 0.20, segments=8, loc=(0, -0.38, 0.0), rot_deg=(90, 0, 0), uv_key="accent_orange_gold")
    b.add_cyl(0.038, 0.038, 0.04, segments=8, loc=(0, -0.49, 0.0), rot_deg=(90, 0, 0), uv_key="glow_orange")
    # Tail collar & short fins
    b.add_cyl(0.105, 0.088, 0.12, segments=8, loc=(0, 0.28, 0.0), rot_deg=(90, 0, 0), uv_key="player_steel_shadow")
    for rot_y in (0, 90):
        b.add_box((0.28, 0.14, 0.03), loc=(0, 0.24, 0.0), rot_deg=(0, rot_y, 0), uv_key="player_steel_base", bevel=0.0)
    # Rear exhaust glow (+Y)
    b.add_cyl(0.068, 0.055, 0.05, segments=8, loc=(0, 0.36, 0.0), rot_deg=(90, 0, 0), uv_key="glow_orange")
    return b.build(col)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    rockets = [
        build_rocket_swarm(col),
        build_rocket_hunter(col),
        build_rocket_salvo(col),
    ]

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in rockets:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        tris = export_hierarchy_fbx(obj, fbx_path)
        print(f"[TS2] Exported {obj.name}.fbx ({tris} tris)")


if __name__ == "__main__":
    main()