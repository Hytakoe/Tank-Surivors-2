"""Generate 9 Sci-Fi Weapons (3 Plasma, 3 Rocket, 3 Laser) for Tank Survivors 2."""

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
EXPORT_DIR = os.path.join(REPO_ROOT, "Tank Survivors 2", "Assets", "Models", "Tank", "Weapons")
PREVIEW_DIR = os.path.join(REPO_ROOT, "Blender", "Previews")
COLLECTION_NAME = "TS2_NewWeapons"


def _add_mount_breech(b: PartMeshBuilder, width: float = 0.48, height: float = 0.28):
    """Armored breech fitting cleanly into any turret Socket_Weapon (<= 0.50 m wide)."""
    b.add_box((width, 0.60, height), loc=(0, 0.04, 0.0), uv_key="dark_steel", bevel=0.015)
    b.add_box((width - 0.12, 0.36, 0.07), loc=(0, 0.02, height * 0.52), uv_key="player_steel_shadow", bevel=0.008)


# ============================================================================
# PLASMA BRANCH (3)
# ============================================================================

def build_plasma_pulse(col):
    """Quad-barrel (2x2) ribbed rapid plasma accelerator with twin dorsal capacitors (Ref 2 & 3)."""
    name = "Barrel_Plasma_Pulse"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.48, height=0.28)
    # Armored forward receiver block clearing turret mantlet
    b.add_box((0.52, 0.56, 0.34), loc=(0, -0.46, 0.02), uv_key="player_sand_base", bevel=0.018)
    b.add_box((0.40, 0.38, 0.08), loc=(0, -0.46, 0.21), uv_key="player_sand_light", bevel=0.008)
    # Twin angled dorsal capacitor cylinders on receiver (Ref 3)
    for s in (-1, 1):
        b.add_cyl(0.068, 0.058, 0.44, segments=8, loc=(s * 0.16, -0.34, 0.24), rot_deg=(82, 0, 0), uv_key="dark_steel")
        b.add_cyl(0.048, 0.048, 0.06, segments=8, loc=(s * 0.16, -0.57, 0.21), rot_deg=(82, 0, 0), uv_key="glow_cyan")

    # 2x2 ribbed heavy plasma barrels (Ref 2 silhouette)
    for sx in (-1, 1):
        for sz in (-1, 1):
            bx, bz = sx * 0.14, sz * 0.10 + 0.02
            b.add_cyl(0.058, 0.054, 1.06, segments=8, loc=(bx, -1.12, bz), rot_deg=(90, 0, 0), uv_key="player_steel_base")
            b.add_cyl(0.036, 0.036, 1.10, segments=8, loc=(bx, -1.15, bz), rot_deg=(90, 0, 0), uv_key="glow_cyan")
            # 6 sharp cooling ribs along each barrel
            for idx in range(6):
                ry = -0.78 - idx * 0.125
                b.add_cyl(0.074, 0.074, 0.045, segments=8, loc=(bx, ry, bz), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
            # Thick beveled muzzle collar
            b.add_cyl(0.078, 0.064, 0.14, segments=8, loc=(bx, -1.64, bz), rot_deg=(90, 0, 0), uv_key="player_steel_light")

    # Mid clamp bridge uniting the 4 barrels
    b.add_box((0.46, 0.16, 0.30), loc=(0, -1.04, 0.02), uv_key="dark_steel", bevel=0.012)
    root = b.build(col)

    add_socket("FirePoint", (0.0, -1.76, 0.02), root, col)
    add_socket("FirePoint_L", (0.14, -1.76, 0.02), root, col)
    add_socket("FirePoint_R", (-0.14, -1.76, 0.02), root, col)
    return root


def build_plasma_mortar(col):
    """Heavy rectangular plasma cannon with stacked glowing muzzle cooling fins & top sensor (Ref 5)."""
    name = "Barrel_Plasma_Mortar"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.50, height=0.30)
    # Chunky stepped armored main barrel block (Ref 5)
    b.add_box((0.52, 1.24, 0.34), loc=(0, -0.84, 0.0), uv_key="dark_steel", bevel=0.02)
    b.add_box((0.42, 0.96, 0.10), loc=(0, -0.86, 0.19), uv_key="player_sand_base", bevel=0.012)
    # Side recessed armor plates
    for s in (-1, 1):
        b.add_box((0.08, 0.84, 0.22), loc=(s * 0.28, -0.74, 0.0), uv_key="player_steel_shadow", bevel=0.008)

    # Signature top-mounted wide glowing sensor pod near breech (Ref 5!)
    b.add_box((0.42, 0.44, 0.18), loc=(0, -0.36, 0.28), uv_key="dark_steel_deep", bevel=0.014)
    b.add_box((0.32, 0.06, 0.12), loc=(0, -0.59, 0.28), uv_key="glow_cyan", bevel=0.004)
    b.add_box((0.22, 0.05, 0.06), loc=(0, -0.60, 0.28), uv_key="dark_steel", bevel=0.002)

    # Signature stacked horizontal glowing cooling fins at muzzle corners & flanks (Ref 5!)
    for s in (-1, 1):
        # 5 vertical-stack glowing cyan flank vents before muzzle
        for idx in range(5):
            fy = -1.10 - idx * 0.085
            b.add_box((0.09, 0.048, 0.22), loc=(s * 0.29, fy, -0.02), uv_key="glow_lime", bevel=0.003)
        # Heavy protruding muzzle jaw + 4 stacked horizontal glowing muzzle fins
        b.add_box((0.18, 0.34, 0.34), loc=(s * 0.22, -1.56, 0.0), uv_key="dark_steel_deep", bevel=0.014)
        for z_fin in (-0.11, -0.036, 0.036, 0.11):
            b.add_box((0.20, 0.26, 0.038), loc=(s * 0.25, -1.62, z_fin), uv_key="glow_lime", bevel=0.003)

    # Deep glowing central mortar discharge chamber
    b.add_box((0.26, 0.22, 0.22), loc=(0, -1.52, 0.0), uv_key="glow_lime", bevel=0.006)
    b.add_box((0.36, 0.18, 0.06), loc=(0, -1.60, 0.15), uv_key="player_steel_light", bevel=0.006)
    b.add_box((0.36, 0.18, 0.06), loc=(0, -1.60, -0.15), uv_key="player_steel_light", bevel=0.006)

    root = b.build(col)
    add_socket("FirePoint", (0.0, -1.78, 0.0), root, col)
    return root


def build_plasma_arc(col):
    """Open split-rail heavy plasma wave accelerator with glowing internal coils & conduits (Ref 3)."""
    name = "Barrel_Plasma_Arc"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.48, height=0.28)
    # Wide angular rear capacitor collar + twin angled dorsal energy pods (Ref 3)
    b.add_box((0.56, 0.52, 0.30), loc=(0, -0.44, 0.0), uv_key="player_sand_base", bevel=0.018)
    for s in (-1, 1):
        b.add_cyl(0.08, 0.065, 0.56, segments=8, loc=(s * 0.22, -0.34, 0.20), rot_deg=(85, 0, s * -8), uv_key="dark_steel")
        b.add_cyl(0.052, 0.052, 0.06, segments=8, loc=(s * 0.24, -0.63, 0.18), rot_deg=(85, 0, s * -8), uv_key="glow_cyan")

    # Twin heavy split-rail accelerator jaws with open glowing central channel (Ref 3 signature!)
    for s in (-1, 1):
        # Main long armored rail jaw
        b.add_box((0.17, 1.38, 0.26), loc=(s * 0.26, -1.16, 0.0), uv_key="dark_steel", bevel=0.016, taper_y=0.84)
        # Upper beveled contrast armor cap
        b.add_box((0.14, 1.06, 0.08), loc=(s * 0.28, -1.10, 0.14), uv_key="player_steel_light", bevel=0.008)
        # Heavy protruding accelerator tip block
        b.add_box((0.18, 0.34, 0.24), loc=(s * 0.26, -1.74, 0.0), uv_key="player_sand_light", bevel=0.012)
        # Signature under-rail yellow-gold energy conduit pipe (Ref 3!)
        b.add_box((0.055, 1.02, 0.055), loc=(s * 0.34, -0.96, -0.13), uv_key="accent_orange_gold", bevel=0.005)
        b.add_box((0.055, 0.055, 0.18), loc=(s * 0.34, -1.46, -0.06), uv_key="accent_orange_gold", bevel=0.005)

        # 6 glowing plasma emitter nodes lined up inside the open split channel (Ref 3!)
        for idx in range(6):
            ny = -0.78 - idx * 0.17
            b.add_box((0.06, 0.09, 0.14), loc=(s * 0.15, ny, 0.0), uv_key="glow_cyan", bevel=0.004)
            b.add_box((0.04, 0.04, 0.18), loc=(s * 0.16, ny - 0.07, 0.0), uv_key="dark_steel_deep", bevel=0.003)

    # Rear recessed plasma arc core + forward thin horizontal arc stabilizer bar
    b.add_box((0.26, 0.20, 0.18), loc=(0, -0.66, 0.0), uv_key="glow_blue", bevel=0.006)
    b.add_cyl(0.032, 0.032, 0.38, segments=8, loc=(0, -1.74, 0.0), rot_deg=(0, 90, 0), uv_key="glow_cyan")

    root = b.build(col)
    add_socket("FirePoint", (0.0, -1.94, 0.0), root, col)
    return root


# ============================================================================
# ROCKET BRANCH (3)
# ============================================================================

def build_rocket_swarm(col):
    """Armored 3x3 micro-missile cassette launcher pod (Ref 2 missile box)."""
    name = "Barrel_Rocket_Swarm"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.48, height=0.28)
    # Heavy boxy armored missile box ahead of mantlet (Y = -0.34..-1.32)
    b.add_box((0.68, 0.94, 0.56), loc=(0, -0.82, 0.04), uv_key="player_sand_base", bevel=0.022)
    # Armored side reinforcement cheeks & front bevel collar (Ref 2)
    for s in (-1, 1):
        b.add_box((0.12, 0.72, 0.44), loc=(s * 0.37, -0.80, 0.04), uv_key="player_sand_shadow", bevel=0.014)
        b.add_box((0.05, 0.52, 0.08), loc=(s * 0.43, -0.80, 0.04), uv_key="accent_orange_gold", bevel=0.004)
    # Front armored cell frame bezel
    b.add_box((0.72, 0.16, 0.60), loc=(0, -1.26, 0.04), uv_key="dark_steel", bevel=0.016)
    b.add_box((0.60, 0.08, 0.48), loc=(0, -1.32, 0.04), uv_key="dark_steel_deep", bevel=0.005)
    # Dorsal guidance optics strip
    b.add_box((0.36, 0.32, 0.10), loc=(0, -0.68, 0.35), uv_key="dark_steel", bevel=0.008)
    b.add_box((0.24, 0.04, 0.05), loc=(0, -0.85, 0.35), uv_key="glow_orange", bevel=0.003)

    # 3x3 recessed launch tubes with rounded glowing orange warhead tips (Ref 2!)
    for rz in (-0.11, 0.04, 0.19):
        for rx in (-0.18, 0.0, 0.18):
            b.add_cyl(0.068, 0.068, 0.10, segments=8, loc=(rx, -1.33, rz), rot_deg=(90, 0, 0), uv_key="player_steel_shadow")
            b.add_cyl(0.050, 0.018, 0.10, segments=8, loc=(rx, -1.39, rz), rot_deg=(90, 0, 0), uv_key="glow_orange")

    root = b.build(col)
    add_socket("FirePoint", (0.0, -1.48, 0.04), root, col)
    add_socket("FirePoint_L", (0.18, -1.48, 0.04), root, col)
    add_socket("FirePoint_R", (-0.18, -1.48, 0.04), root, col)
    return root


def build_rocket_hunter(col):
    """Central targeting core with twin oversized 2x2 angled heavy homing missile racks (Ref 4)."""
    name = "Barrel_Rocket_Hunter"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.48, height=0.28)
    # Central armored sensor & fire-control spine
    b.add_box((0.34, 1.16, 0.30), loc=(0, -0.78, 0.02), uv_key="dark_steel", bevel=0.016)
    b.add_box((0.24, 0.80, 0.10), loc=(0, -0.76, 0.20), uv_key="player_sand_light", bevel=0.01)
    # Target-lock red optical dome in front
    b.add_cyl(0.09, 0.075, 0.14, segments=8, loc=(0, -1.40, 0.04), rot_deg=(90, 0, 0), uv_key="player_steel_base")
    b.add_cyl(0.06, 0.06, 0.06, segments=8, loc=(0, -1.48, 0.04), rot_deg=(90, 0, 0), uv_key="glow_red")

    # Twin side-mounted heavy homing missile racks (2 stacked heavy missiles per side, Ref 4!)
    for s in (-1, 1):
        # Armored pylon arm + outer blast wing
        b.add_box((0.18, 0.64, 0.16), loc=(s * 0.24, -0.74, 0.02), uv_key="player_steel_shadow", bevel=0.01)
        b.add_box((0.08, 1.08, 0.40), loc=(s * 0.44, -0.86, 0.04), uv_key="player_sand_base", bevel=0.012)
        for z_m in (-0.09, 0.16):
            mx = s * 0.31
            # Heavy launch rail tube
            b.add_cyl(0.095, 0.095, 1.12, segments=8, loc=(mx, -0.86, z_m), rot_deg=(90, 0, 0), uv_key="player_steel_base")
            b.add_cyl(0.108, 0.108, 0.12, segments=8, loc=(mx, -0.52, z_m), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
            b.add_cyl(0.108, 0.108, 0.12, segments=8, loc=(mx, -1.32, z_m), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
            # Prominent yellow-gold homing warhead nose cone (Ref 4!)
            b.add_cyl(0.082, 0.025, 0.28, segments=8, loc=(mx, -1.52, z_m), rot_deg=(90, 0, 0), uv_key="accent_orange_gold")
            b.add_cyl(0.028, 0.028, 0.05, segments=8, loc=(mx, -1.67, z_m), rot_deg=(90, 0, 0), uv_key="glow_red")

    root = b.build(col)
    add_socket("FirePoint", (0.0, -1.72, 0.04), root, col)
    add_socket("FirePoint_L", (0.31, -1.72, 0.04), root, col)
    add_socket("FirePoint_R", (-0.31, -1.72, 0.04), root, col)
    return root


def build_rocket_salvo(col):
    """Heavy 4-tube wide unguided salvo rocket battery with blast shields & cage (Ref 2 & 4)."""
    name = "Barrel_Rocket_Salvo"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.50, height=0.30)
    # Wide brutal battery cradle ahead of turret mantlet
    b.add_box((0.84, 0.86, 0.36), loc=(0, -0.78, 0.02), uv_key="dark_steel", bevel=0.018)
    b.add_box((0.76, 0.52, 0.12), loc=(0, -0.78, 0.22), uv_key="player_sand_base", bevel=0.012)
    # Heavy side armored blast deflectors with hazard orange trim (Ref 4)
    for s in (-1, 1):
        b.add_box((0.10, 1.10, 0.44), loc=(s * 0.46, -0.92, 0.03), uv_key="player_steel_base", bevel=0.014)
        b.add_box((0.05, 0.24, 0.30), loc=(s * 0.51, -1.24, 0.03), uv_key="accent_orange_gold", bevel=0.004)
        b.add_box((0.05, 0.52, 0.08), loc=(s * 0.51, -0.72, 0.06), uv_key="glow_red", bevel=0.004)

    # 4 heavy horizontal salvo rocket tubes with ribbed jackets
    for x in (-0.30, -0.10, 0.10, 0.30):
        b.add_cyl(0.084, 0.084, 0.82, segments=8, loc=(x, -1.20, 0.02), rot_deg=(90, 0, 0), uv_key="player_steel_shadow")
        for ry in (-1.28, -1.42):
            b.add_cyl(0.096, 0.096, 0.06, segments=8, loc=(x, ry, 0.02), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
        b.add_cyl(0.058, 0.058, 0.06, segments=8, loc=(x, -1.62, 0.02), rot_deg=(90, 0, 0), uv_key="glow_orange")

    # Forward upper/lower blast cage bars spanning the 4 tubes
    for sz in (-1, 1):
        b.add_box((0.86, 0.14, 0.06), loc=(0, -1.52, sz * 0.16 + 0.02), uv_key="player_sand_shadow", bevel=0.006)

    root = b.build(col)
    add_socket("FirePoint", (0.0, -1.70, 0.02), root, col)
    add_socket("FirePoint_L", (0.20, -1.70, 0.02), root, col)
    add_socket("FirePoint_R", (-0.20, -1.70, 0.02), root, col)
    return root


# ============================================================================
# LASER BRANCH (3)
# ============================================================================

def build_laser_beam(col):
    """Long sleek faceted stealth thermal laser shroud with side radiator louvers (Ref 1!)."""
    name = "Barrel_Laser_Beam"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.46, height=0.28)
    # Heavy rear armored collar with contrast side cheeks (Ref 1 tan/steel accent block)
    b.add_box((0.46, 0.56, 0.32), loc=(0, -0.44, 0.0), uv_key="dark_steel", bevel=0.018)
    for s in (-1, 1):
        b.add_box((0.10, 0.42, 0.22), loc=(s * 0.25, -0.46, 0.0), uv_key="player_sand_light", bevel=0.01)

    # Signature long faceted hexagonal/chamfered stealth barrel shroud (Ref 1!)
    b.add_box((0.36, 1.56, 0.28), loc=(0, -1.40, 0.0), uv_key="dark_steel_deep", bevel=0.045, taper_y=0.86)
    # Stepped light-steel upper spine armor panels along the barrel (Ref 1!)
    b.add_box((0.24, 0.48, 0.07), loc=(0, -0.92, 0.15), uv_key="player_steel_light", bevel=0.01)
    b.add_box((0.20, 0.44, 0.06), loc=(0, -1.94, 0.14), uv_key="player_steel_light", bevel=0.008)
    # Fine horizontal side radiator ribs recessed along the lower flanks (Ref 1!)
    for s in (-1, 1):
        b.add_box((0.05, 1.12, 0.10), loc=(s * 0.18, -1.34, -0.04), uv_key="glow_red", bevel=0.003)
        for idx in range(11):
            ry = -0.84 - idx * 0.10
            b.add_box((0.07, 0.045, 0.14), loc=(s * 0.19, ry, -0.04), uv_key="player_steel_shadow", bevel=0.004)

    # Recessed faceted octagonal emitter muzzle with glowing thermal core
    b.add_cyl(0.085, 0.085, 0.12, segments=8, loc=(0, -2.18, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel")
    b.add_cyl(0.058, 0.058, 0.05, segments=8, loc=(0, -2.23, 0.0), rot_deg=(90, 0, 0), uv_key="glow_red")

    root = b.build(col)
    add_socket("FirePoint", (0.0, -2.28, 0.0), root, col)
    return root


def build_laser_burst(col):
    """Segmented heavy pulse laser with armored cage muzzle brake & triple emitter (Ref 4!)."""
    name = "Barrel_Laser_Burst"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.46, height=0.28)
    # Segmented angular industrial barrel blocks with hazard accent band (Ref 4!)
    b.add_box((0.44, 0.62, 0.30), loc=(0, -0.50, 0.0), uv_key="player_sand_base", bevel=0.018)
    b.add_box((0.46, 0.14, 0.32), loc=(0, -0.84, 0.0), uv_key="accent_orange_gold", bevel=0.01)
    b.add_box((0.38, 0.68, 0.26), loc=(0, -1.22, 0.0), uv_key="dark_steel", bevel=0.016)
    # Side cooling ports (3 glowing square emitter vents like Ref 4!)
    for s in (-1, 1):
        for vy in (-1.02, -1.18, -1.34):
            b.add_box((0.06, 0.09, 0.09), loc=(s * 0.20, vy, 0.0), uv_key="glow_magenta", bevel=0.003)

    # Triple triangular optical emitter lenses inside forward cage
    for ex, ez in ((0.0, 0.075), (0.085, -0.06), (-0.085, -0.06)):
        b.add_cyl(0.048, 0.042, 0.34, segments=8, loc=(ex, -1.68, ez), rot_deg=(90, 0, 0), uv_key="player_steel_base")
        b.add_cyl(0.032, 0.032, 0.06, segments=8, loc=(ex, -1.86, ez), rot_deg=(90, 0, 0), uv_key="glow_magenta")

    # Signature open armored cage muzzle brake framing the optics (Ref 4!)
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.add_box((0.055, 0.44, 0.055), loc=(sx * 0.18, -1.76, sz * 0.12), uv_key="player_sand_light", bevel=0.005)
    # Front square muzzle cage frame
    for sz in (-1, 1):
        b.add_box((0.40, 0.07, 0.055), loc=(0, -1.96, sz * 0.12), uv_key="player_sand_light", bevel=0.005)
    for sx in (-1, 1):
        b.add_box((0.055, 0.07, 0.26), loc=(sx * 0.18, -1.96, 0.0), uv_key="player_sand_light", bevel=0.005)

    root = b.build(col)
    add_socket("FirePoint", (0.0, -2.02, 0.0), root, col)
    return root


def build_laser_prism(col):
    """Heavy split-jaw prismatic splitter laser with glowing crystal & cooling ribs (Ref 3 & 5)."""
    name = "Barrel_Laser_Prism"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    _add_mount_breech(b, width=0.48, height=0.28)
    # Heavy prismatic emitter housing + dorsal optic block (Ref 5)
    b.add_box((0.50, 0.56, 0.32), loc=(0, -0.46, 0.0), uv_key="player_steel_base", bevel=0.018)
    b.add_box((0.30, 0.34, 0.14), loc=(0, -0.40, 0.23), uv_key="dark_steel_deep", bevel=0.01)
    b.add_box((0.20, 0.05, 0.08), loc=(0, -0.58, 0.23), uv_key="glow_cyan", bevel=0.003)

    # Central suspended faceted crystal prism (glow_ice_white + glow_cyan)
    b.add_cyl(0.03, 0.13, 0.38, segments=6, loc=(0, -0.96, 0.0), rot_deg=(90, 0, 0), uv_key="glow_ice_white")
    b.add_cyl(0.13, 0.025, 0.54, segments=6, loc=(0, -1.42, 0.0), rot_deg=(90, 0, 0), uv_key="glow_cyan")

    # Twin heavy armored side focusing jaws with stacked cyan cooling ribs (Ref 3 & 5!)
    for s in (-1, 1):
        b.add_box((0.15, 1.16, 0.24), loc=(s * 0.25, -1.24, 0.0), uv_key="dark_steel", bevel=0.014, taper_y=0.82)
        b.add_box((0.12, 0.84, 0.07), loc=(s * 0.26, -1.16, 0.13), uv_key="player_sand_base", bevel=0.008)
        for z_fin in (-0.07, 0.0, 0.07):
            b.add_box((0.06, 0.42, 0.032), loc=(s * 0.33, -1.52, z_fin), uv_key="glow_cyan", bevel=0.003)

    # Upper & lower slim crystal containment rails
    for sz in (-1, 1):
        b.add_box((0.10, 0.96, 0.06), loc=(0, -1.18, sz * 0.17), uv_key="player_steel_light", bevel=0.006)
        b.add_box((0.06, 0.44, 0.035), loc=(0, -1.42, sz * 0.14), uv_key="glow_ice_white", bevel=0.003)

    root = b.build(col)
    add_socket("FirePoint", (0.0, -1.86, 0.0), root, col)
    return root


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    plasma = [build_plasma_pulse(col), build_plasma_mortar(col), build_plasma_arc(col)]
    rockets = [build_rocket_swarm(col), build_rocket_hunter(col), build_rocket_salvo(col)]
    lasers = [build_laser_beam(col), build_laser_burst(col), build_laser_prism(col)]
    weapons = plasma + rockets + lasers

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in weapons:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        tris = export_hierarchy_fbx(obj, fbx_path)
        print(f"[TS2] Exported {obj.name}.fbx ({tris} tris)")

    render_hierarchy_preview(weapons, "Barrel_Standard", os.path.join(PREVIEW_DIR, "new_weapons_preview.png"))
    for label, group in (("plasma", plasma), ("rocket", rockets), ("laser", lasers)):
        out = os.path.join(PREVIEW_DIR, f"weapons_{label}_preview.png")
        render_hierarchy_preview(group, "Barrel_Standard", out, res_x=960, res_y=640, cam_dist_mult=0.78)
        print(f"[TS2] Branch preview saved: {out}")


if __name__ == "__main__":
    main()