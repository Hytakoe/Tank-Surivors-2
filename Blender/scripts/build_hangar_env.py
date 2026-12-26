"""Generate enclosed low-poly sci-fi hangar environment for Tank Survivors 2 (Chat 9A).

Run:
    blender.exe --background --python Blender/scripts/build_hangar_env.py
"""

import math
import os
import sys
import bpy

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(SCRIPT_DIR)
ROOT_DIR = os.path.dirname(BLENDER_DIR)

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u
import hangar_env_parts as parts

BLEND_FILE = os.path.join(BLENDER_DIR, "TS2_Environments.blend")
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Environment", "Hangar")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "hangar_env_preview.png")
COLLECTION_NAME = "Hangar_Environment"
MAT_NAME = "Mat_EnvPalette"

# Verified 8x8 atlas cells from Tex_EnvPalette_256 / Tex_EnvEmission_256
P = {
    "conc_light": (0.0625, 0.9375),
    "conc_mid1": (0.1875, 0.9375),
    "conc_mid2": (0.3125, 0.9375),
    "conc_mid3": (0.4375, 0.9375),
    "conc_dark": (0.5625, 0.9375),
    "ochre": (0.6875, 0.9375),
    "charcoal": (0.8125, 0.9375),
    "red_mark": (0.9375, 0.9375),
    "steel_slate": (0.0625, 0.8125),
    "steel_slate_dk": (0.1875, 0.8125),
    "steel_pale": (0.3125, 0.8125),
    "steel_light": (0.4375, 0.8125),
    "steel_mid": (0.5625, 0.8125),
    "rust": (0.6875, 0.8125),
    "pipe_navy": (0.5625, 0.6875),
    "cable_teal": (0.6875, 0.6875),
    "glow_teal": (0.8125, 0.6875),
    "orange_ind": (0.8125, 0.5625),
    "glow_red": (0.9375, 0.5625),
    "dark_blue_1": (0.0625, 0.4375),
    "dark_blue_2": (0.1875, 0.4375),
    "dark_blue_3": (0.3125, 0.4375),
    "dark_blue_4": (0.4375, 0.4375),
    "glow_cyan": (0.6875, 0.4375),
    "glow_amber": (0.9375, 0.4375),
    "steel_deep": (0.6875, 0.1875),
    "light_ice": (0.9375, 0.1875),
}

# Animated part pivots (Blender world coordinates; Y is depth, Z is up)
FAN_01_LOC = (-9.4, 15.1, 6.2)
FAN_02_LOC = (9.4, 15.1, 6.2)
BEACON_01_LOC = (-5.8, 14.3, 4.9)
BEACON_02_LOC = (5.8, 14.3, 4.9)
SCANNER_LOC = (0.0, 0.0, 9.6)


def ensure_env_palette():
    if bpy.data.materials.get(MAT_NAME) is None:
        bpy.ops.wm.open_mainfile(filepath=BLEND_FILE)
    if bpy.data.materials.get(MAT_NAME) is None:
        raise RuntimeError(f"Material '{MAT_NAME}' not found in {BLEND_FILE}")


def build_shell(collection):
    """Enclosed sci-fi hangar shell: 34m wide x 36m deep x 12.6m tall."""
    k = parts.HangarKit()
    w = 34.0       # X: -17..+17
    y_min = -18.0  # behind hangar camera
    y_max = 16.0   # massive blast-door wall
    d = y_max - y_min
    cy = 0.5 * (y_min + y_max)
    h = 12.6

    # 1. Outer floor slabs around recessed central landing bay (top at Z = 0.000).
    # Splitting the floor around [-5.10, +5.10] eliminates coplanar Z=0 faces under the landing pad
    # (prevents 16-bit mobile WebGL Z-fighting & pad clipping through tank hull) while keeping
    # all walls, lane markings, and Hangar_Props flush on Z = 0.000.
    x_lo, x_hi = -(w * 0.5 + 0.5), (w * 0.5 + 0.5)
    y_lo, y_hi = y_min - 0.5, y_max + 0.5
    pit_half = 5.10

    k.box((0.5 * (x_lo - pit_half), cy, -0.25), (-pit_half - x_lo, d + 1.0, 0.50),
          P["conc_dark"], bevel=0.0, top_uv=P["dark_blue_2"])
    k.box((0.5 * (pit_half + x_hi), cy, -0.25), (x_hi - pit_half, d + 1.0, 0.50),
          P["conc_dark"], bevel=0.0, top_uv=P["dark_blue_2"])
    k.box((0.0, 0.5 * (y_lo - pit_half), -0.25), (2.0 * pit_half, -pit_half - y_lo, 0.50),
          P["conc_dark"], bevel=0.0, top_uv=P["dark_blue_2"])
    k.box((0.0, 0.5 * (pit_half + y_hi), -0.25), (2.0 * pit_half, y_hi - pit_half, 0.50),
          P["conc_dark"], bevel=0.0, top_uv=P["dark_blue_2"])

    # Side floor grating strips & yellow lane markings (clean vertical separation for 16-bit depth)
    for sx in (-1.0, 1.0):
        k.box((sx * 10.6, cy, 0.005), (6.0, d - 2.0, 0.018), P["dark_blue_3"], bevel=0.0)
        for y in range(-12, 16, 4):
            k.box((sx * 10.6, float(y), 0.017), (5.6, 0.14, 0.014), P["steel_mid"], bevel=0.0)
        # Loading bay yellow lane markings (X = +-5.6, strictly outside pit_half = 5.10)
        k.box((sx * 5.6, 2.0, 0.007), (0.34, 24.0, 0.018), P["ochre"], bevel=0.0)
        k.box((sx * 6.05, 2.0, 0.007), (0.14, 24.0, 0.018), P["steel_light"], bevel=0.0)

    # Recessed central bay sub-floor (top at Z = -0.070, 4cm below landing pad, zero overlap with Z=0)
    k.box((0.0, 0.0, -0.320), (2.0 * pit_half + 0.08, 2.0 * pit_half + 0.08, 0.50),
          P["conc_dark"], bevel=0.0, top_uv=P["dark_blue_2"])

    # Central octagonal landing pad around (0,0,0):
    # Top at Z = -0.030 (4cm above pit sub-floor, 3cm below tank contact plane Z = 0.000 ->
    # ~7x 16-bit depth-buffer clearance on mobile WebGL so the light-gray pad never clips the hull).
    k.cyl((0.0, 0.0, -0.070), 4.85, 0.08, 8, P["conc_mid3"], bevel=0.02, top_uv=P["conc_mid2"])
    k.ring((0.0, 0.0, -0.024), 4.75, 4.30, 0.018, 8, P["ochre"])
    k.ring((0.0, 0.0, -0.024), 4.10, 3.88, 0.018, 8, P["dark_blue_3"])
    # Subtle glowing edge ticks around central pad (top at Z = -0.012, cleanly below Z = 0.000)
    for i in range(4):
        ang = 45.0 + i * 90.0
        rad = math.radians(ang)
        k.box((4.18 * math.cos(rad), 4.18 * math.sin(rad), -0.022),
              (0.95, 0.14, 0.020), P["glow_cyan"], bevel=0.0, rot_deg=(0, 0, ang + 90.0))

    # 2. Rear massive wall & closed blast-door gate (Y = +16.0)
    k.box((0.0, y_max + 0.5, h * 0.5), (w + 1.0, 1.0, h), P["dark_blue_2"], bevel=0.0)
    # Recessed blast-door frame
    k.box((0.0, y_max - 0.35, 8.9), (12.8, 1.1, 1.4), P["steel_mid"], bevel=0.08)
    for sx in (-1.0, 1.0):
        k.box((sx * 6.0, y_max - 0.45, 4.4), (1.4, 1.2, 8.8), P["dark_blue_1"], bevel=0.06)
        k.box((sx * 5.25, y_max - 0.72, 4.4), (0.30, 0.45, 8.4), P["ochre"], bevel=0.02)
        # Blast door halves (angled armored ribs)
        k.box((sx * 2.48, y_max - 0.18, 4.15), (4.92, 0.56, 8.3), P["steel_slate_dk"], bevel=0.06)
        for z_rib in (1.4, 3.0, 4.6, 6.2, 7.6):
            k.box((sx * 2.48, y_max - 0.48, z_rib), (4.3, 0.22, 0.42), P["dark_blue_3"], bevel=0.03)
        # Hazard chevron stripes near bottom of blast door
        for zi in range(3):
            k.box((sx * (1.2 + zi * 1.1), y_max - 0.50, 0.55), (0.62, 0.14, 0.72),
                  P["ochre"] if zi % 2 == 0 else P["charcoal"], bevel=0.01)
    # Central door seal & subtle cyan lock bar
    k.box((0.0, y_max - 0.50, 4.15), (0.28, 0.34, 8.3), P["charcoal"], bevel=0.02)
    k.box((0.0, y_max - 0.62, 4.2), (0.12, 0.12, 5.4), P["glow_cyan"], bevel=0.0)
    # Beacon mount brackets flanking the door
    for bx, by, bz in ((BEACON_01_LOC[0], BEACON_01_LOC[1], BEACON_01_LOC[2]),
                       (BEACON_02_LOC[0], BEACON_02_LOC[1], BEACON_02_LOC[2])):
        k.box((bx, by + 0.55, bz - 0.32), (0.58, 1.35, 0.24), P["steel_mid"], bevel=0.02)

    # Rear exhaust fan housings (centered on FAN_01_LOC / FAN_02_LOC)
    for fx, fy, fz in (FAN_01_LOC, FAN_02_LOC):
        k.box((fx, y_max - 0.25, fz), (5.2, 1.2, 5.2), P["dark_blue_3"], bevel=0.06)
        k.ring((fx, fy + 0.18, fz), 2.48, 2.04, 0.85, 12, P["steel_mid"], rot_deg=(90.0, 0.0, 0.0))
        k.ring((fx, fy - 0.22, fz), 2.28, 2.06, 0.18, 12, P["ochre"], rot_deg=(90.0, 0.0, 0.0))
        # Dark recessed backing cavity behind spinning blades
        k.cyl((fx, y_max - 0.15, fz), 2.06, 0.20, 12, P["charcoal"], rot_deg=(90.0, 0.0, 0.0))

    # Rear high observation band above blast doors
    k.box((0.0, y_max - 0.45, 10.6), (26.0, 0.8, 0.34), P["steel_light"], bevel=0.03)
    k.box((0.0, y_max - 0.82, 10.6), (8.0, 0.14, 0.20), P["glow_amber"], bevel=0.0)

    # 3. Sloped armored side walls & structural ribs (X = +-17.0)
    for sx in (-1.0, 1.0):
        k.box((sx * (w * 0.5 + 0.5), cy, h * 0.5), (1.0, d + 1.0, h), P["dark_blue_2"], bevel=0.0)
        # Sloped lower armor skirt
        k.box((sx * (w * 0.5 - 0.75), cy, 1.35), (1.5, d - 0.8, 2.7), P["dark_blue_3"], bevel=0.06,
              rot_deg=(0.0, sx * 12.0, 0.0))
        # Upper sloped chamfer wall toward ceiling
        k.box((sx * (w * 0.5 - 1.1), cy, h - 1.35), (2.4, d - 0.8, 2.9), P["dark_blue_3"], bevel=0.06,
              rot_deg=(0.0, -sx * 18.0, 0.0))
        # Recessed mid-wall light strip
        k.box((sx * (w * 0.5 - 0.18), 3.0, 6.2), (0.14, 24.0, 0.22), P["glow_cyan"], bevel=0.0)
        # Massive structural buttress ribs every 6m along depth
        for y in (-12.0, -6.0, 0.0, 6.0, 12.0):
            k.box((sx * (w * 0.5 - 1.05), y, 5.8), (1.85, 1.15, 11.6), P["steel_mid"], bevel=0.06)
            k.box((sx * (w * 0.5 - 2.0), y, 1.25), (0.85, 1.05, 2.5), P["steel_slate_dk"], bevel=0.04,
                  rot_deg=(0.0, sx * 18.0, 0.0))
            # Angled side floodlight housing high on each rib
            k.box((sx * (w * 0.5 - 2.35), y, 9.4), (0.95, 1.25, 0.58), P["dark_blue_3"], bevel=0.03,
                  rot_deg=(0.0, -sx * 32.0, 0.0))
            k.box((sx * (w * 0.5 - 2.65), y, 9.18), (0.62, 0.98, 0.12), P["light_ice"], bevel=0.0,
                  rot_deg=(0.0, -sx * 32.0, 0.0))

    # 4. Front enclosure wall behind the camera (Y = -18.0) so no void exists at any angle
    k.box((0.0, y_min - 0.5, h * 0.5), (w + 1.0, 1.0, h), P["dark_blue_3"], bevel=0.0)
    for sx in (-1.0, 1.0):
        k.box((sx * 10.5, y_min + 0.55, 5.8), (1.6, 1.1, 11.6), P["steel_mid"], bevel=0.06)

    # 5. High ceiling slab, trusses & ventilation ducts (Z = 12.6, well above camera sightline)
    k.box((0.0, cy, h + 0.4), (w + 1.2, d + 1.2, 0.8), P["dark_blue_4"], bevel=0.0)
    for y in (-12.0, -6.0, 0.0, 6.0, 12.0):
        # High cross-bay girder
        k.box((0.0, y, h - 0.85), (w - 2.0, 1.05, 1.35), P["dark_blue_2"], bevel=0.05)
        k.box((0.0, y, h - 1.56), (w - 6.0, 0.65, 0.24), P["steel_mid"], bevel=0.02)
    # Longitudinal side ventilation ducts
    for sx in (-1.0, 1.0):
        k.box((sx * 10.2, cy, h - 1.65), (1.65, d - 1.5, 1.25), P["steel_slate_dk"], bevel=0.05)
        for y in (-9.0, -3.0, 3.0, 9.0):
            k.box((sx * 10.2, y, h - 2.30), (1.20, 0.85, 0.16), P["charcoal"], bevel=0.01)
    # Central overhead light ring frame (above scanner ring)
    k.ring((0.0, 0.0, h - 0.65), 6.2, 5.3, 0.55, 12, P["steel_mid"])
    k.ring((0.0, 0.0, h - 0.96), 5.95, 5.55, 0.10, 12, P["light_ice"])

    return k.to_object("Hangar_Shell", collection)


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    ensure_env_palette()
    col = u.get_or_create_collection(COLLECTION_NAME)

    shell = build_shell(col)
    props = parts.build_props(col, P)
    fan1 = parts.build_vent_fan("Hangar_VentFan_01", col, P, FAN_01_LOC)
    fan2 = parts.build_vent_fan("Hangar_VentFan_02", col, P, FAN_02_LOC)
    beacon1 = parts.build_beacon("Hangar_Beacon_01", col, P, BEACON_01_LOC)
    beacon2 = parts.build_beacon("Hangar_Beacon_02", col, P, BEACON_02_LOC)
    scanner = parts.build_scanner_ring("Hangar_ScannerRing", col, P, SCANNER_LOC)

    assets = [shell, props, fan1, fan2, beacon1, beacon2, scanner]
    os.makedirs(EXPORT_DIR, exist_ok=True)

    print("=== HANGAR EXPORT SUMMARY ===")
    for obj in assets:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        size_kb = os.path.getsize(fbx_path) / 1024.0
        print(f"[OK] {obj.name}.fbx | {count_tris(obj)} tris | {size_kb:.1f} KB | loc={tuple(round(v, 2) for v in obj.location)}")

    parts.render_hangar_preview(PREVIEW_PATH, assets)
    print(f"[PREVIEW] {PREVIEW_PATH}")


if __name__ == "__main__":
    main()