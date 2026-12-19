"""Generate 3 Sci-Fi Tactical Turrets (TwinSync, PulseCore, Orbital) with 3D skin sockets for TS2."""

import os
import sys

import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u  # noqa: E402
from build_new_hulls import (  # noqa: E402
    PartMeshBuilder,
    add_socket,
    clear_hierarchy,
    export_hierarchy_fbx,
    render_hierarchy_preview,
)

REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
EXPORT_DIR = os.path.join(REPO_ROOT, "Tank Survivors 2", "Assets", "Models", "Tank", "Turrets")
PREVIEW_PATH = os.path.join(REPO_ROOT, "Blender", "Previews", "new_turrets_preview.png")
COLLECTION_NAME = "TS2_NewTurrets"

# Exact weapon mount point from STYLE_GUIDE.md; all turrets keep >= 0.66 m clear front slot
WEAPON_SOCKET = (0.0, -0.55, 0.25)


def build_turret_twinsync(col):
    """Sleek unmanned stealth echo-synchronizer turret with Top & Rear skin sockets."""
    name = "Turret_TwinSync"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Tapered pedestal neck & armored base collar (Z = 0.0..0.16)
    b.add_cyl(0.64, 0.56, 0.08, segments=12, loc=(0, 0.02, 0.04), uv_key="dark_steel_deep")
    b.add_box((1.06, 1.18, 0.14), loc=(0, 0.14, 0.12), uv_key="dark_steel", bevel=0.018, taper_top=0.84)

    # Central low-profile rear chassis behind weapon breech (Y >= -0.18)
    b.add_box((0.96, 1.12, 0.34), loc=(0, 0.38, 0.34), uv_key="player_sand_base", bevel=0.022, taper_top=0.82)
    b.add_box((0.72, 0.88, 0.10), loc=(0, 0.44, 0.52), uv_key="player_sand_light", bevel=0.014, taper_top=0.84)
    # Long predatory overhanging rear counterweight tail (+Y)
    b.add_box((0.80, 0.62, 0.26), loc=(0, 1.06, 0.38), rot_deg=(-8, 0, 0), uv_key="player_sand_shadow", bevel=0.02, taper_top=0.78)
    b.add_box((0.52, 0.12, 0.16), loc=(0, 1.38, 0.40), uv_key="dark_steel_deep", bevel=0.008)
    b.add_box((0.36, 0.05, 0.08), loc=(0, 1.44, 0.40), uv_key="glow_cyan", bevel=0.004)

    # Swept stealth side armor cheeks & integrated echo-capacitor wings (clear slot |X| >= 0.34)
    for s in (-1, 1):
        b.add_box((0.18, 0.86, 0.28), loc=(s * 0.43, -0.26, 0.32), uv_key="dark_steel", bevel=0.014, taper_y=0.72)
        b.add_box((0.05, 0.56, 0.14), loc=(s * 0.34, -0.34, 0.30), uv_key="glow_cyan", bevel=0.004)

        b.add_box((0.36, 1.38, 0.30), loc=(s * 0.66, 0.16, 0.34), rot_deg=(0, s * -16, s * -8), uv_key="player_sand_base", bevel=0.02, taper_y=0.58)
        b.add_box((0.24, 0.96, 0.12), loc=(s * 0.64, 0.24, 0.48), rot_deg=(0, s * -12, s * -6), uv_key="player_sand_light", bevel=0.012, taper_y=0.68)

        b.add_box((0.10, 0.88, 0.12), loc=(s * 0.84, 0.22, 0.34), rot_deg=(0, s * -16, s * -8), uv_key="dark_steel_deep", bevel=0.006)
        b.add_box((0.05, 0.68, 0.06), loc=(s * 0.88, 0.20, 0.34), rot_deg=(0, s * -16, s * -8), uv_key="glow_cyan", bevel=0.003)
        b.add_cyl(0.085, 0.075, 0.18, segments=8, loc=(s * 0.62, -0.52, 0.32), rot_deg=(90, 0, 0), uv_key="player_steel_base")
        b.add_cyl(0.055, 0.055, 0.05, segments=8, loc=(s * 0.62, -0.62, 0.32), rot_deg=(90, 0, 0), uv_key="glow_cyan")

        b.add_cyl(0.10, 0.08, 0.24, segments=8, loc=(s * 0.56, 1.06, 0.36), rot_deg=(90, 0, 0), uv_key="dark_steel")
        b.add_cyl(0.065, 0.065, 0.05, segments=8, loc=(s * 0.56, 1.19, 0.36), rot_deg=(90, 0, 0), uv_key="glow_cyan")

    # Sleek dorsal spine & forward recessed optics (flat top Z = 0.61 for skin mount)
    b.add_box((0.36, 0.78, 0.08), loc=(0, 0.42, 0.57), uv_key="player_steel_base", bevel=0.01, taper_y=0.72)
    b.add_box((0.20, 0.14, 0.08), loc=(0, 0.02, 0.57), uv_key="dark_steel_deep", bevel=0.006)
    b.add_box((0.14, 0.04, 0.04), loc=(0, -0.05, 0.57), uv_key="glow_cyan", bevel=0.002)

    root = b.build(col)
    add_socket("Socket_Weapon", WEAPON_SOCKET, root, col)
    add_socket("Socket_Skin_TurretTop", (0.0, 0.34, 0.61), root, col)
    add_socket("Socket_Skin_TurretRear", (0.0, 1.42, 0.40), root, col)
    return root


def build_turret_pulsecore(col):
    """Heavy industrial reactor turret with exposed rear core, bustle rack & 3D skin sockets."""
    name = "Turret_PulseCore"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Heavy base ring + glowing 360-deg pulse discharge collar
    b.add_cyl(0.68, 0.64, 0.08, segments=12, loc=(0, 0.04, 0.04), uv_key="dark_steel_deep")
    b.add_cyl(0.74, 0.74, 0.07, segments=12, loc=(0, 0.04, 0.11), uv_key="glow_orange")

    # Wide industrial flat-topped main armored body behind weapon slot (Y >= -0.18)
    b.add_box((1.44, 1.08, 0.34), loc=(0, 0.36, 0.31), uv_key="player_sand_base", bevel=0.022, taper_top=0.92)
    b.add_box((1.24, 0.84, 0.08), loc=(0, 0.34, 0.50), uv_key="player_sand_light", bevel=0.012)

    # Heavy angled front mantlet cheeks framing 0.68 m clear weapon slot (|X| >= 0.34)
    for s in (-1, 1):
        b.add_box((0.36, 0.78, 0.34), loc=(s * 0.52, -0.26, 0.31), uv_key="player_sand_shadow", bevel=0.02, taper_y=0.76)
        b.add_box((0.18, 0.56, 0.12), loc=(s * 0.56, -0.22, 0.49), uv_key="player_steel_base", bevel=0.01)
        b.add_box((0.22, 0.86, 0.26), loc=(s * 0.80, 0.36, 0.30), uv_key="player_steel_shadow", bevel=0.014)
        b.add_box((0.06, 0.60, 0.08), loc=(s * 0.92, 0.36, 0.28), uv_key="glow_orange", bevel=0.004)

        # Twin circular flush armored reactor hatches on roof
        b.add_cyl(0.24, 0.22, 0.06, segments=10, loc=(s * 0.44, 0.16, 0.54), uv_key="player_steel_base")
        b.add_cyl(0.16, 0.16, 0.08, segments=10, loc=(s * 0.44, 0.16, 0.55), uv_key="dark_steel")
        b.add_cyl(0.08, 0.08, 0.09, segments=8, loc=(s * 0.44, 0.16, 0.55), uv_key="player_sand_light")

    # Exposed horizontal cylindrical rear energy reactor drum
    b.add_cyl(0.26, 0.26, 0.84, segments=12, loc=(0, 0.84, 0.42), rot_deg=(90, 0, 0), uv_key="player_steel_base")
    for y_band in (0.58, 0.84, 1.10):
        b.add_cyl(0.29, 0.29, 0.08, segments=12, loc=(0, y_band, 0.42), rot_deg=(90, 0, 0), uv_key="dark_steel")
    b.add_cyl(0.21, 0.17, 0.10, segments=10, loc=(0, 1.28, 0.42), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
    b.add_cyl(0.12, 0.12, 0.06, segments=10, loc=(0, 1.34, 0.42), rot_deg=(90, 0, 0), uv_key="glow_orange")
    b.add_box((0.20, 0.62, 0.08), loc=(0, 0.84, 0.65), uv_key="dark_steel", bevel=0.008)

    # 3-tier tubular steel cooling bustle cage wrapping around flanks & rear
    for z_bar in (0.24, 0.34, 0.44):
        for s in (-1, 1):
            b.add_box((0.045, 0.96, 0.04), loc=(s * 0.96, 0.64, z_bar), uv_key="player_steel_light", bevel=0.004)
            b.add_box((0.68, 0.045, 0.04), loc=(s * 0.64, 1.12, z_bar), uv_key="player_steel_light", bevel=0.004)
    for s in (-1, 1):
        for py in (0.20, 0.68, 1.12):
            b.add_box((0.07, 0.07, 0.30), loc=(s * 0.96, py, 0.34), uv_key="dark_steel_deep", bevel=0.005)
        b.add_box((0.07, 0.07, 0.30), loc=(s * 0.34, 1.12, 0.34), uv_key="dark_steel_deep", bevel=0.005)

    # Low-profile forward optics (leaves clean central roof deck at Z = 0.55 for 3D skins) & whip antenna
    b.add_cyl(0.13, 0.11, 0.09, segments=8, loc=(0, 0.06, 0.55), uv_key="dark_steel")
    b.add_box((0.11, 0.07, 0.05), loc=(0, -0.02, 0.56), uv_key="glow_orange", bevel=0.003)
    b.add_cyl(0.018, 0.010, 0.56, segments=6, loc=(0.60, 0.70, 0.78), rot_deg=(-8, 4, 0), uv_key="dark_steel_deep")

    root = b.build(col)
    add_socket("Socket_Weapon", WEAPON_SOCKET, root, col)
    add_socket("Socket_Skin_TurretTop", (0.0, 0.32, 0.55), root, col)
    add_socket("Socket_Skin_TurretRear", (0.0, 1.34, 0.42), root, col)
    return root


def build_turret_orbital(col):
    """Faceted stealth wedge command turret with Orbital_Dish & clear central/rear 3D skin sockets."""
    name = "Turret_Orbital"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Base ring
    b.add_cyl(0.64, 0.60, 0.08, segments=12, loc=(0, 0.04, 0.04), uv_key="dark_steel_deep")

    # Sharp faceted stealth main hull behind weapon breech (Y >= -0.18)
    b.add_box((1.38, 1.10, 0.34), loc=(0, 0.36, 0.26), uv_key="player_sand_base", bevel=0.02, taper_top=0.82)
    b.add_box((1.08, 0.88, 0.10), loc=(0, 0.38, 0.45), uv_key="player_sand_light", bevel=0.014, taper_top=0.88)

    # Aggressive faceted forward wedge cheeks framing 0.66 m weapon slot
    for s in (-1, 1):
        b.add_box((0.36, 0.92, 0.32), loc=(s * 0.51, -0.22, 0.26), rot_deg=(0, s * -16, s * -10), uv_key="player_sand_base", bevel=0.018, taper_y=0.58)
        b.add_box((0.24, 0.64, 0.10), loc=(s * 0.52, -0.16, 0.42), rot_deg=(6, s * -12, s * -10), uv_key="player_sand_light", bevel=0.01, taper_y=0.65)
        b.add_box((0.18, 0.78, 0.22), loc=(s * 0.78, 0.32, 0.26), rot_deg=(0, s * -14, 0), uv_key="player_steel_shadow", bevel=0.012)
        for y_slot in (0.04, 0.22, 0.40, 0.58):
            b.add_box((0.06, 0.10, 0.12), loc=(s * 0.87, y_slot, 0.26), rot_deg=(0, s * -14, 0), uv_key="dark_steel_deep", bevel=0.004)
        b.add_box((0.04, 0.46, 0.04), loc=(s * 0.84, 0.32, 0.16), uv_key="glow_cyan", bevel=0.002)

    # Long flat overhanging rear command bustle
    b.add_box((1.16, 0.68, 0.22), loc=(0, 1.06, 0.34), uv_key="player_sand_shadow", bevel=0.018, taper_top=0.92)
    b.add_box((0.96, 0.46, 0.08), loc=(0, 1.08, 0.46), uv_key="player_steel_base", bevel=0.01)
    b.add_box((0.64, 0.06, 0.08), loc=(0, 1.40, 0.34), uv_key="glow_blue", bevel=0.004)

    # Twin rear micro-optics pods + twin swept comms antennas on bustle
    for s in (-1, 1):
        b.add_box((0.18, 0.20, 0.12), loc=(s * 0.42, 1.14, 0.54), uv_key="dark_steel", bevel=0.008)
        b.add_box((0.10, 0.05, 0.06), loc=(s * 0.42, 1.03, 0.55), uv_key="glow_cyan", bevel=0.003)
        b.add_cyl(0.016, 0.008, 0.54, segments=6, loc=(s * 0.50, 1.26, 0.70), rot_deg=(-18, s * -6, 0), uv_key="dark_steel_deep")

    # Centered flush commander cupola (clean central pad for 3D skin top overlays)
    b.add_cyl(0.24, 0.22, 0.06, segments=10, loc=(0.0, 0.26, 0.51), uv_key="player_steel_base")
    b.add_cyl(0.16, 0.16, 0.08, segments=10, loc=(0.0, 0.26, 0.52), uv_key="dark_steel")

    # Offset laser designator (-X) and Orbital_Dish pedestal (+X) outward to keep center roof clear
    b.add_box((0.26, 0.44, 0.18), loc=(-0.48, 0.30, 0.53), uv_key="dark_steel", bevel=0.012)
    b.add_cyl(0.062, 0.062, 0.08, segments=8, loc=(-0.48, 0.06, 0.54), rot_deg=(90, 0, 0), uv_key="glow_red")

    b.add_cyl(0.14, 0.12, 0.14, segments=8, loc=(0.48, 0.44, 0.51), uv_key="dark_steel_deep")

    root = b.build(col)
    add_socket("Socket_Weapon", WEAPON_SOCKET, root, col)
    add_socket("Socket_Skin_TurretTop", (0.0, 0.26, 0.56), root, col)
    add_socket("Socket_Skin_TurretRear", (0.0, 1.40, 0.36), root, col)

    # Separate child mesh for procedural scanning dish rotation in Unity
    dish = PartMeshBuilder("Orbital_Dish")
    dish.add_box((0.11, 0.14, 0.16), loc=(0, 0, 0.06), uv_key="dark_steel", bevel=0.008)
    dish.add_cyl(0.34, 0.17, 0.09, segments=6, loc=(0, -0.06, 0.24), rot_deg=(-46, 0, 0), uv_key="player_steel_light")
    dish.add_cyl(0.24, 0.11, 0.04, segments=6, loc=(0, -0.10, 0.26), rot_deg=(-46, 0, 0), uv_key="dark_steel")
    dish.add_cyl(0.036, 0.022, 0.22, segments=6, loc=(0, -0.16, 0.31), rot_deg=(-46, 0, 0), uv_key="dark_steel_deep")
    dish.add_cyl(0.052, 0.052, 0.05, segments=6, loc=(0, -0.24, 0.39), rot_deg=(-46, 0, 0), uv_key="glow_cyan")
    dish.build(col, parent=root, loc=(0.48, 0.44, 0.57))

    return root


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    turrets = [
        build_turret_twinsync(col),
        build_turret_pulsecore(col),
        build_turret_orbital(col),
    ]

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in turrets:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        tris = export_hierarchy_fbx(obj, fbx_path)
        print(f"[TS2] Exported {obj.name}.fbx ({tris} tris)")

    render_hierarchy_preview(
        turrets,
        "Turret_Standard",
        PREVIEW_PATH,
        res_x=960,
        res_y=640,
        cam_dist_mult=0.80,
    )
    print(f"[TS2] Preview saved: {PREVIEW_PATH}")


if __name__ == "__main__":
    main()