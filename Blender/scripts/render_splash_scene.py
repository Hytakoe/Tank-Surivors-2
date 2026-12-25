"""Render a 3D battle diorama base for Tank Survivors 2 splash screen & cover (headless Blender 5.3 CLI).

Usage:
    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python Blender/scripts/render_splash_scene.py

Outputs (in Blender/Previews/):
    - splash_base_16x9.png           (2560x1440 clean 3D render for Nano Banana 3.0)
    - splash_safezones_preview.png   (2560x1440 copy with 2:1, 800x470, 1:1, logo & loading safe-zone overlays)
    - splash_hero_ref.png            (1024x1024 clean close-up of assembled hero tank + Drone_Nova_Shield)

Does NOT modify any .blend, C#, prefab, or .unity files.
"""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# PATHS
# ==============================================================================
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(SCRIPT_DIR)
ROOT_DIR = os.path.dirname(BLENDER_DIR)
MODELS_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models")
ASSETS_BLEND = os.path.join(BLENDER_DIR, "TS2_Assets.blend")
ENV_BLEND = os.path.join(BLENDER_DIR, "TS2_Environments.blend")
OUTPUT_DIR = os.path.join(BLENDER_DIR, "Previews")

OUT_BASE = os.path.join(OUTPUT_DIR, "splash_base_16x9.png")
OUT_SAFEZONES = os.path.join(OUTPUT_DIR, "splash_safezones_preview.png")
OUT_HERO_REF = os.path.join(OUTPUT_DIR, "splash_hero_ref.png")

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

# ==============================================================================
# RENDER & CAMERA TUNABLES
# ==============================================================================
SPLASH_W, SPLASH_H = 2560, 1440
HERO_REF_SIZE = 1024
RENDER_SAMPLES = 48
VIEW_TRANSFORM = "AgX"
VIEW_LOOK = "AgX - Medium High Contrast"
EXPOSURE = 0.15

# Camera: heroic over-the-shoulder / rear-3/4 view looking down the shot line
CAM_POS = Vector((-2.8, -8.3, 2.65))
CAM_TARGET = Vector((1.2, 12.6, 1.20))
CAM_LENS_MM = 32.0
CAM_ROLL_DEG = -2.8

# Hero & diorama anchor coordinates (camera looks roughly along +Y; right = +X, up = +Z)
HERO_POS = Vector((-1.60, 0.0, 0.0))
HERO_HULL_YAW_DEG = 148.0        # Rear-3/4 hull facing forward-right into the horde
BOSS_POS = Vector((5.40, 23.0, 0.25))
BOSS_SCALE = 1.36
BOSS_ORBIT_Z = 2.46              # Exact value from Boss_ObeliskRavager.prefab / build_boss_obelisk.py
BOSS_ORBIT_RADIUS = 3.05         # Exact value from build_boss_obelisk.py
BOSS_PETAL_COUNT = 6
BOSS_PETAL_TILT_X_DEG = -10.0

# Aim target for Hero Turret + Railgun Beam trajectory
AIM_TARGET = Vector((2.80, 17.5, 1.35))

# ==============================================================================
# SCENE HELPERS
# ==============================================================================
def _yaw_to_target_rad(origin: Vector, target: Vector) -> float:
    """Return Z rotation (rad) mapping local FBX forward (-Y) onto XY direction origin -> target."""
    dx = target.x - origin.x
    dy = target.y - origin.y
    return math.atan2(dx, -dy)


def _ensure_collection(name: str, parent=None):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(col)
    return col


def _load_palette_materials() -> tuple:
    """Load real Mat_MasterPalette & Mat_EnvPalette (with image textures & shaders) read-only."""
    with bpy.data.libraries.load(ASSETS_BLEND, link=False) as (df, dt):
        if "Mat_MasterPalette" not in df.materials:
            raise ValueError(f"Mat_MasterPalette not found in {ASSETS_BLEND}")
        dt.materials = ["Mat_MasterPalette"]
    mat_master = bpy.data.materials["Mat_MasterPalette"]

    with bpy.data.libraries.load(ENV_BLEND, link=False) as (df, dt):
        if "Mat_EnvPalette" not in df.materials:
            raise ValueError(f"Mat_EnvPalette not found in {ENV_BLEND}")
        dt.materials = ["Mat_EnvPalette"]
    mat_env = bpy.data.materials["Mat_EnvPalette"]

    # Force Closest interpolation on atlas textures for crisp low-poly palette colors
    for mat in (mat_master, mat_env):
        if mat.node_tree:
            for node in mat.node_tree.nodes:
                if node.type == "TEX_IMAGE":
                    node.interpolation = "Closest"
    return mat_master, mat_env


def _apply_flat_and_material(objs, material) -> None:
    for obj in objs:
        if obj.type != "MESH" or obj.data is None:
            continue
        mesh = obj.data
        mesh.materials.clear()
        mesh.materials.append(material)
        for poly in mesh.polygons:
            poly.use_smooth = False
        mesh.update()


def _import_fbx(rel_path: str, collection, material, name_prefix: str = ""):
    """Import FBX cleanly into target collection, assign real palette material & Shade Flat."""
    full_path = os.path.join(MODELS_DIR, rel_path)
    if not os.path.isfile(full_path):
        raise FileNotFoundError(f"FBX not found: {full_path}")

    existing = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=full_path)
    new_objs = [o for o in bpy.data.objects if o not in existing]

    for obj in new_objs:
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        collection.objects.link(obj)
        if name_prefix:
            obj.name = f"{name_prefix}_{obj.name}"

    _apply_flat_and_material(new_objs, material)
    roots = [o for o in new_objs if o.parent not in new_objs]
    return new_objs, roots


def _make_empty(name: str, collection, location=(0.0, 0.0, 0.0), rot_deg=(0.0, 0.0, 0.0), scale=(1.0, 1.0, 1.0), parent=None):
    emp = bpy.data.objects.new(name, None)
    emp.location = location
    emp.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
    emp.scale = scale
    collection.objects.link(emp)
    if parent is not None:
        emp.parent = parent
    return emp


def _find_by_suffix(objs, suffix: str):
    for o in objs:
        if o.name == suffix or o.name.endswith(f"_{suffix}"):
            return o
    return None


def _create_emissive_mat(name: str, color_rgba, strength: float):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = color_rgba
    em.inputs["Strength"].default_value = strength
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    nt.links.new(em.outputs["Emission"], out.inputs["Surface"])
    return mat


def _create_beam_cylinder(name: str, p0: Vector, p1: Vector, radius: float, mat, collection):
    vec = p1 - p0
    length = vec.length
    if length < 1e-4:
        return None
    bpy.ops.mesh.primitive_cylinder_add(vertices=12, radius=radius, depth=length, location=0.5 * (p0 + p1))
    obj = bpy.context.active_object
    obj.name = name
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    collection.objects.link(obj)
    quat = Vector((0.0, 0.0, 1.0)).rotation_difference(vec.normalized())
    obj.rotation_euler = quat.to_euler()
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    # Disable shadow casting on light-guide beam
    if hasattr(obj, "visible_shadow"):
        obj.visible_shadow = False
    return obj


# ==============================================================================
# ASSEMBLERS (exact socket & boss hierarchies)
# ==============================================================================
def build_hero_tank(col, mat_master, pos: Vector, hull_yaw_deg: float, aim_target: Vector):
    """Assemble Hull_Heavy -> Turret_Pivot(Z-up) -> Turret_Sniper -> Weapon_Pivot(Z-up) -> Barrel_Rail.

    Preserves FBX import X=90° rotations on each mesh so turret & weapon sit 100% flush and rotate
    cleanly around true Z-up yaw and local X pitch axes (no skewed/tilted turret).
    """
    root = _make_empty("Hero_TankRoot", col, location=pos, rot_deg=(0.0, 0.0, hull_yaw_deg))

    # 1. Hull
    hull_objs, hull_roots = _import_fbx("Tank/Hulls/Hull_Heavy.fbx", col, mat_master, "Hero")
    for r in hull_roots:
        r.parent = root
    sock_turret = _find_by_suffix(hull_objs, "Socket_Turret")
    if sock_turret is None:
        raise RuntimeError("Socket_Turret not found in Hull_Heavy.fbx")
    bpy.context.view_layer.update()
    # Read Socket_Turret position in Hero_TankRoot local Z-up space
    turret_local_pos = root.matrix_world.inverted() @ sock_turret.matrix_world.translation

    # 2. Clean Z-up turret pivot so yaw rotates strictly around vertical Z axis
    turret_pivot = _make_empty("Hero_TurretPivot", col, location=turret_local_pos, parent=root)
    turret_objs, turret_roots = _import_fbx("Tank/Turrets/Turret_Sniper.fbx", col, mat_master, "Hero")
    for r in turret_roots:
        # Keep r's imported FBX rotation_euler intact!
        r.parent = turret_pivot
    sock_weapon = _find_by_suffix(turret_objs, "Socket_Weapon")
    if sock_weapon is None:
        raise RuntimeError("Socket_Weapon not found in Turret_Sniper.fbx")
    bpy.context.view_layer.update()
    weapon_local_pos = turret_pivot.matrix_world.inverted() @ sock_weapon.matrix_world.translation

    # 3. Clean Z-up weapon pivot so pitch tilts strictly up/down around horizontal X axis
    weapon_pivot = _make_empty("Hero_WeaponPivot", col, location=weapon_local_pos, parent=turret_pivot)
    barrel_objs, barrel_roots = _import_fbx("Tank/Weapons/Barrel_Rail.fbx", col, mat_master, "Hero")
    for r in barrel_roots:
        # Keep r's imported FBX rotation_euler intact!
        r.parent = weapon_pivot
    fire_point = _find_by_suffix(barrel_objs, "FirePoint")
    if fire_point is None:
        raise RuntimeError("FirePoint not found in Barrel_Rail.fbx")

    # 4. Aim turret yaw strictly in world XY toward aim_target
    bpy.context.view_layer.update()
    turret_world = turret_pivot.matrix_world.translation
    desired_world_yaw = _yaw_to_target_rad(turret_world, aim_target)
    local_turret_yaw = desired_world_yaw - math.radians(hull_yaw_deg)
    turret_pivot.rotation_euler = (0.0, 0.0, local_turret_yaw)
    bpy.context.view_layer.update()

    # 5. Aim weapon pitch strictly toward aim_target in 3D (negative X tilts -Y forward UP toward +Z)
    wp_world = weapon_pivot.matrix_world.translation
    to_tgt = aim_target - wp_world
    horiz = math.hypot(to_tgt.x, to_tgt.y)
    pitch_rad = math.atan2(to_tgt.z, max(horiz, 1e-4))
    # Clamp to realistic tank gun elevation (-5..+12 deg)
    pitch_rad = max(math.radians(-5.0), min(math.radians(12.0), pitch_rad))
    weapon_pivot.rotation_euler = (-pitch_rad, 0.0, 0.0)
    bpy.context.view_layer.update()

    # Verify actual barrel forward axis matches aim direction
    fp_world = fire_point.matrix_world.translation
    barrel_dir = (fp_world - wp_world).normalized()
    dot_aim = barrel_dir.dot(to_tgt.normalized())
    print(
        f"[HERO AIM] turret_local_pos={tuple(round(x,3) for x in turret_local_pos)} "
        f"weapon_local_pos={tuple(round(x,3) for x in weapon_local_pos)} "
        f"turret_yaw={math.degrees(local_turret_yaw):.1f}deg pitch={math.degrees(pitch_rad):.2f}deg "
        f"barrel_dir={tuple(round(x,3) for x in barrel_dir)} align_dot={dot_aim:.4f}"
    )

    all_objs = [root, turret_pivot, weapon_pivot, *hull_objs, *turret_objs, *barrel_objs]
    return root, all_objs, fire_point, turret_pivot, weapon_pivot, barrel_dir


def build_obelisk_boss(col, mat_master, pos: Vector, face_target: Vector, scale: float = 1.0):
    """Assemble Boss_ObeliskRavager (Core + 6 Petals) matching build_boss_obelisk.py & prefab."""
    yaw_deg = math.degrees(_yaw_to_target_rad(pos, face_target))
    boss_root = _make_empty(
        "Boss_ObeliskRavager_Root", col, location=pos, rot_deg=(0.0, 0.0, yaw_deg), scale=(scale, scale, scale)
    )

    core_objs, core_roots = _import_fbx("Enemies/Bosses/Boss_ObeliskRavager_Core.fbx", col, mat_master, "Boss")
    for r in core_roots:
        r.parent = boss_root

    orbit_pivot = _make_empty("Boss_OrbitPivot", col, location=(0.0, 0.0, BOSS_ORBIT_Z), parent=boss_root)
    # Import base petal once and instance mesh data for all 6 petals
    petal_objs, petal_roots = _import_fbx("Enemies/Bosses/Boss_ObeliskRavager_Petal.fbx", col, mat_master, "Boss_P0")
    petal_mesh = next(o.data for o in petal_objs if o.type == "MESH")

    for i in range(BOSS_PETAL_COUNT):
        ang_deg = i * (360.0 / BOSS_PETAL_COUNT) + 30.0
        ang_rad = math.radians(ang_deg)
        px = BOSS_ORBIT_RADIUS * math.sin(ang_rad)
        py = -BOSS_ORBIT_RADIUS * math.cos(ang_rad)
        if i == 0:
            p_obj = petal_roots[0]
            p_obj.parent = orbit_pivot
        else:
            p_obj = bpy.data.objects.new(f"Boss_Petal_{i}", petal_mesh)
            col.objects.link(p_obj)
            p_obj.parent = orbit_pivot
        p_obj.location = (px, py, 0.0)
        p_obj.rotation_euler = Euler((math.radians(BOSS_PETAL_TILT_X_DEG), 0.0, ang_rad), "XYZ")

    bpy.context.view_layer.update()
    return boss_root


def build_arena_environment(col, mat_env):
    """Tile Crimson_Wasteland floor and place framing rocks, crystals, drop pod wreck, beacons & stones."""
    def load_mesh_template(rel_path, label):
        objs, _ = _import_fbx(rel_path, col, mat_env, label)
        mesh_obj = next(o for o in objs if o.type == "MESH")
        # Bake FBX import rotation/scale (e.g. X=90 deg) directly into vertex coordinates
        # so instanced objects sit upright with clean identity transforms!
        bpy.ops.object.select_all(action="DESELECT")
        mesh_obj.select_set(True)
        bpy.context.view_layer.objects.active = mesh_obj
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        mesh_data = mesh_obj.data
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
        return mesh_data

    # Import one tile template and instance across a wide grid so zero void is visible
    tile_mesh = load_mesh_template("Environment/Crimson_Wasteland/Tile_RedRock_10x10.fbx", "FloorBase")

    for ix in range(-4, 5):       # X: -45 .. +45 m
        for iy in range(-2, 7):   # Y: -25 .. +65 m
            t = bpy.data.objects.new(f"Floor_{ix}_{iy}", tile_mesh)
            t.location = (ix * 10.0, iy * 10.0, 0.0)
            col.objects.link(t)

    m_spire = load_mesh_template("Environment/Crimson_Wasteland/Obstacle_RedRockSpire.fbx", "Tpl_Spire")
    m_cryst = load_mesh_template("Environment/Crimson_Wasteland/Obstacle_AlienCrystalCluster.fbx", "Tpl_Crystal")
    m_pod = load_mesh_template("Environment/Crimson_Wasteland/Obstacle_DropPodWreck.fbx", "Tpl_Pod")
    m_beacon = load_mesh_template("Environment/Crimson_Wasteland/Decor_AlienBeacon.fbx", "Tpl_Beacon")
    m_stones = load_mesh_template("Environment/Crimson_Wasteland/Decor_SmallStones.fbx", "Tpl_Stones")

    def place(mesh_data, name, loc, rot_deg=(0.0, 0.0, 0.0), scale=1.0):
        o = bpy.data.objects.new(name, mesh_data)
        o.location = loc
        o.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        if isinstance(scale, (int, float)):
            o.scale = (scale, scale, scale)
        else:
            o.scale = scale
        col.objects.link(o)
        return o

    # Red rock spires framing outer edges & distant horizon (low/mid profile in top-center for logo safe zone!)
    spires = [
        ("Spire_LeftMid", (-10.2, 6.5, -0.05), (0, 0, 28), (1.9, 1.8, 2.2)),
        ("Spire_LeftFar", (-15.0, 24.0, -0.10), (0, 0, -40), (3.0, 2.8, 2.8)),
        ("Spire_LeftBack", (-9.0, 34.0, -0.10), (0, 0, 110), (3.2, 2.6, 2.1)),
        ("Spire_CenterHorizon", (0.8, 42.0, -0.15), (0, 0, 52), (4.2, 3.0, 1.9)),
        ("Spire_RightBack", (14.5, 29.0, -0.10), (0, 0, -25), (3.4, 3.0, 2.9)),
        ("Spire_RightFar", (18.5, 19.0, -0.10), (0, 0, 75), (2.7, 2.6, 2.5)),
        ("Spire_RightMid", (12.8, 8.2, -0.05), (0, 0, 15), (1.8, 1.7, 2.0)),
        ("Spire_NearLeftEdge", (-8.8, -2.5, -0.05), (0, 0, 145), (1.35, 1.25, 1.3)),
        ("Spire_BossPedestal", (5.40, 23.6, -0.10), (0, 0, 18), (2.9, 2.7, 0.62)),
    ]
    for name, loc, rot, sc in spires:
        place(m_spire, name, loc, rot, sc)

    # Alien crystal clusters adding teal/purple accent lighting & Crimson Wasteland identity
    crystals = [
        ("Crystal_LeftEdge", (-7.6, 7.2, -0.02), (0, 0, 35), 1.18),
        ("Crystal_RightMid", (9.8, 12.6, -0.02), (0, 0, -60), 1.40),
        ("Crystal_BossLeft", (-0.6, 22.8, -0.02), (0, 0, 115), 1.65),
        ("Crystal_BossRight", (10.2, 20.6, -0.02), (0, 0, 22), 1.78),
        ("Crystal_FarLeft", (-11.8, 19.2, -0.02), (0, 0, -18), 1.50),
    ]
    for name, loc, rot, sc in crystals:
        place(m_cryst, name, loc, rot, sc)

    # Drop pod wrecks for storytelling depth (clearly readable on left & right flanks)
    place(m_pod, "DropPod_MidLeft", (-5.8, 10.6, -0.04), (6.0, -8.0, 42.0), 1.18)
    place(m_pod, "DropPod_FarRight", (11.4, 14.0, -0.04), (-5.0, 7.0, -128.0), 1.15)

    # Alien beacons framing scale near foreground/midground edges
    place(m_beacon, "Beacon_Left", (-6.2, 2.2, 0.0), (0, 0, 25), 1.15)
    place(m_beacon, "Beacon_Right", (8.8, 5.6, 0.0), (0, 0, -35), 1.25)

    # Small stones scattered cleanly (leaving bottom 12% loading bar band uncluttered)
    stones = [
        (-5.8, 3.2, 94, 0.90),
        (3.8, 2.2, -42, 0.85),
        (5.4, 1.8, 128, 0.82),
        (-1.4, 6.8, 55, 1.10),
        (7.4, 4.4, -75, 1.05),
        (3.4, 13.4, 22, 1.22),
        (9.2, 12.6, 148, 1.20),
        (-5.2, 9.2, -16, 1.15),
    ]
    for idx, (x, y, rz, sc) in enumerate(stones):
        place(m_stones, f"Stones_{idx}", (x, y, 0.0), (0, 0, rz), sc)


def build_horde_and_props(col, mat_master, fire_point_world: Vector, barrel_dir: Vector):
    """Place Drone_Nova_Shield, Loot_PartCrate, 7 Crimson_Wasteland enemies & EXACT barrel-aligned beam."""
    # Drone Nova lowered beside the hero turret against the clean open crimson ground backdrop
    drone_pos = Vector((-2.35, 1.25, 1.38))
    drone_objs, drone_roots = _import_fbx("Drones/Drone_Nova_Shield.fbx", col, mat_master, "HeroDrone")
    drone_yaw = math.degrees(_yaw_to_target_rad(drone_pos, AIM_TARGET))
    drone_root = _make_empty("Hero_DroneNova_Root", col, location=drone_pos, rot_deg=(4.0, 8.0, drone_yaw), scale=(1.22, 1.22, 1.22))
    for r in drone_roots:
        r.parent = drone_root

    # Loot crate cleanly separated on open ground ahead-right of hero tank (roguelite cue)
    crate_pos = Vector((1.75, 2.40, 0.0))
    crate_objs, crate_roots = _import_fbx("Props/Loot_PartCrate.fbx", col, mat_master, "LootCrate")
    crate_root = _make_empty("Loot_PartCrate_Root", col, location=crate_pos, rot_deg=(0.0, 0.0, -38.0), scale=(1.12, 1.12, 1.12))
    for r in crate_roots:
        r.parent = crate_root
    lid = _find_by_suffix(crate_objs, "Lid")
    if lid is not None:
        lid.location.y += 0.05
        lid.location.z += 0.04
        lid.rotation_euler = Euler((math.radians(-18.0), 0.0, 0.0), "XYZ")

    # Beam strictly follows the ACTUAL Barrel_Rail forward axis (zero mismatch!)
    beam_dir = barrel_dir.normalized()
    t_hit1 = 6.2    # Close Kamikaze
    t_hit2 = 12.6   # Mid HoverTank
    p_hit1 = fire_point_world + beam_dir * t_hit1
    p_hit2 = fire_point_world + beam_dir * t_hit2
    beam_end = fire_point_world + beam_dir * 16.5

    # Exact WaveConfig_Level_2.asset / Level_2_Crimson_Wasteland.asset enemy roster (7 units, clean arc!)
    enemies_spec = [
        # (label, fbx_rel, pos, look_target, scale, extra_pitch_roll_deg)
        ("Enemy_Kamikaze_BeamHit1", "Enemies/Enemy_Kamikaze.fbx", Vector((p_hit1.x, p_hit1.y, max(0.0, p_hit1.z - 0.62))), HERO_POS, 1.05, (-6.0, 14.0)),
        ("Enemy_HoverTank_BeamHit2", "Enemies/Enemy_HoverTank.fbx", Vector((p_hit2.x, p_hit2.y, max(0.0, p_hit2.z - 0.92))), HERO_POS, 1.12, (0.0, -4.0)),
        ("Enemy_HoverRam_Right", "Enemies/Enemy_HoverRam.fbx", Vector((5.15, 7.60, 0.05)), HERO_POS, 1.14, (2.0, -8.0)),
        ("Enemy_CrystalSniper_Mid", "Enemies/Enemy_CrystalSniper.fbx", Vector((-1.95, 13.4, 0.15)), HERO_POS, 1.16, (0.0, 6.0)),
        ("Enemy_CrystalSniper_Right", "Enemies/Enemy_CrystalSniper.fbx", Vector((7.65, 14.2, 0.15)), HERO_POS, 1.15, (-2.0, -8.0)),
        ("Enemy_HoverSkiff_Left", "Enemies/Enemy_HoverSkiff.fbx", Vector((-4.20, 11.4, 0.35)), HERO_POS, 1.12, (-4.0, 14.0)),
        ("Enemy_Kamikaze_Flank", "Enemies/Enemy_Kamikaze.fbx", Vector((6.20, 10.6, 0.95)), HERO_POS, 1.02, (-10.0, -20.0)),
    ]

    enemy_roots = []
    for label, rel_fbx, epos, look_tgt, sc, (pitch_d, roll_d) in enemies_spec:
        objs, roots = _import_fbx(rel_fbx, col, mat_master, label)
        yaw_deg = math.degrees(_yaw_to_target_rad(epos, look_tgt))
        eroot = _make_empty(f"{label}_Root", col, location=epos, rot_deg=(pitch_d, roll_d, yaw_deg), scale=(sc, sc, sc))
        for r in roots:
            r.parent = eroot
        enemy_roots.append((label, eroot))

    # Thin glowing geometric trajectory marker from FirePoint piercing Kamikaze #1 & HoverTank
    beam_core_mat = _create_emissive_mat("Mat_RailBeamCore", (0.78, 0.98, 1.0, 1.0), 14.0)
    beam_halo_mat = _create_emissive_mat("Mat_RailBeamHalo", (0.12, 0.85, 1.0, 1.0), 5.0)
    _create_beam_cylinder("Railgun_Beam_Core", fire_point_world, beam_end, 0.032, beam_core_mat, col)
    _create_beam_cylinder("Railgun_Beam_Halo", fire_point_world, beam_end, 0.068, beam_halo_mat, col)

    # Small glowing muzzle core at FirePoint
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=0.14, location=fire_point_world)
    muzzle = bpy.context.active_object
    muzzle.name = "Railgun_MuzzleMarker"
    for c in list(muzzle.users_collection):
        c.objects.unlink(muzzle)
    col.objects.link(muzzle)
    muzzle.data.materials.append(beam_core_mat)
    if hasattr(muzzle, "visible_shadow"):
        muzzle.visible_shadow = False

    # Subtle loot glow inside cracked crate
    crate_glow_mat = _create_emissive_mat("Mat_CrateLootGlow", (1.0, 0.62, 0.14, 1.0), 6.0)
    bpy.ops.mesh.primitive_cube_add(size=0.32, location=crate_pos + Vector((0.0, 0.0, 0.36)))
    loot_core = bpy.context.active_object
    loot_core.name = "LootCrate_GlowCore"
    loot_core.rotation_euler = Euler((0.0, 0.0, math.radians(-32.0)), "XYZ")
    loot_core.scale = (1.6, 1.1, 0.35)
    for c in list(loot_core.users_collection):
        c.objects.unlink(loot_core)
    col.objects.link(loot_core)
    loot_core.data.materials.append(crate_glow_mat)

    bpy.context.view_layer.update()
    return drone_root, drone_objs, crate_root, enemy_roots, beam_end


# ==============================================================================
# LIGHTING, WORLD & CAMERA
# ==============================================================================
def _orient_towards(obj, target: Vector, roll_deg: float = 0.0) -> None:
    direction = target - obj.location
    quat = direction.to_track_quat("-Z", "Y")
    if abs(roll_deg) > 1e-4:
        roll_q = Euler((0.0, 0.0, math.radians(roll_deg)), "XYZ").to_quaternion()
        quat = quat @ roll_q
    obj.rotation_euler = quat.to_euler()


def setup_world_and_lighting(col, fire_point_world: Vector, drone_pos: Vector, crate_pos: Vector):
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("_TS2_SplashWorld")
    world = scene.world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()

    # Martian crimson-amber dusk sky gradient (rich calm top zone for logo & boss silhouette contrast)
    tex_coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (0.48, 0.115, 0.065, 1.0)  # Warm Martian amber-red horizon glow
    e_mid = ramp.color_ramp.elements.new(0.11)
    e_mid.color = (0.20, 0.048, 0.050, 1.0)                        # Deep crimson dusk behind boss
    ramp.color_ramp.elements[1].position = 0.28
    ramp.color_ramp.elements[1].color = (0.042, 0.022, 0.048, 1.0) # Calm deep plum upper sky for logo!

    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Strength"].default_value = 0.92
    out = nt.nodes.new("ShaderNodeOutputWorld")

    nt.links.new(tex_coord.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])

    # Enable subtle distance mist pass (composited cleanly for zero-noise depth haze)
    world.mist_settings.use_mist = True
    world.mist_settings.start = 12.0
    world.mist_settings.depth = 42.0
    world.mist_settings.falloff = "QUADRATIC"
    scene.view_layers[0].use_pass_mist = True

    def add_sun(name, loc, target, energy, color, angle_deg):
        data = bpy.data.lights.new(name, type="SUN")
        data.energy = energy
        data.color = color
        data.angle = math.radians(angle_deg)
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        _orient_towards(obj, target)
        col.objects.link(obj)
        return obj

    def add_point(name, loc, energy, color, radius=0.4):
        data = bpy.data.lights.new(name, type="POINT")
        data.energy = energy
        data.color = color
        data.shadow_soft_size = radius
        data.use_shadow = False
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        col.objects.link(obj)
        return obj

    lights = []
    # 1. Warm Martian sunset backlight / side-back key carving crisp low-poly silhouettes
    lights.append(add_sun("Sun_MartianBackKey", Vector((18.0, 26.0, 10.5)), Vector((0.0, 4.0, 1.0)), 5.2, (1.00, 0.44, 0.20), 1.2))
    # 2. Front-left warm bounce key (moderate so dramatic shadows stay punchy)
    lights.append(add_sun("Sun_HeroFrontKey", Vector((-14.0, -10.0, 9.5)), Vector((-1.0, 0.0, 0.8)), 1.25, (1.00, 0.78, 0.62), 2.5))
    # 3. Cool cyan-blue rim light from the railgun/Nova side separating hero & enemies from crimson terrain
    lights.append(add_sun("Sun_CoolRim", Vector((-12.0, 12.0, 8.5)), Vector((1.0, 2.0, 1.0)), 3.0, (0.22, 0.78, 1.00), 1.6))

    # Practical accents (shadowless to avoid EEVEE shadow buffer overflow):
    lights.append(add_point("Pt_MuzzleCyan", fire_point_world, 340.0, (0.20, 0.92, 1.0), 0.35))
    lights.append(add_point("Pt_NovaCyan", drone_pos + Vector((0.2, -0.35, 0.1)), 150.0, (0.25, 0.85, 1.0), 0.45))
    lights.append(add_point("Pt_CrateAmber", crate_pos + Vector((0.0, 0.0, 0.72)), 110.0, (1.0, 0.60, 0.16), 0.35))
    lights.append(add_point("Pt_BossMagenta", BOSS_POS + Vector((-0.8, -2.6, 3.8)), 1100.0, (0.95, 0.24, 0.88), 1.4))
    lights.append(add_point("Pt_BossBackRim", BOSS_POS + Vector((2.5, 4.2, 5.2)), 1600.0, (1.0, 0.38, 0.18), 2.2))
    return lights


def setup_splash_camera(col):
    cam_data = bpy.data.cameras.new("Cam_Splash")
    cam_data.type = "PERSP"
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.sensor_width = 36.0
    cam_data.lens = CAM_LENS_MM
    cam_data.clip_start = 0.1
    cam_data.clip_end = 250.0

    cam_obj = bpy.data.objects.new("Cam_Splash", cam_data)
    cam_obj.location = CAM_POS
    _orient_towards(cam_obj, CAM_TARGET, roll_deg=CAM_ROLL_DEG)
    col.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj
    return cam_obj


def configure_render_engine(width: int, height: int):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = width
    scene.render.resolution_y = height
    scene.render.resolution_percentage = 100
    scene.render.pixel_aspect_x = 1.0
    scene.render.pixel_aspect_y = 1.0
    scene.render.film_transparent = False
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.color_depth = "8"
    scene.render.image_settings.compression = 15

    if hasattr(scene, "eevee"):
        if hasattr(scene.eevee, "taa_render_samples"):
            scene.eevee.taa_render_samples = RENDER_SAMPLES
        if hasattr(scene.eevee, "use_shadows"):
            scene.eevee.use_shadows = True

    scene.view_settings.view_transform = VIEW_TRANSFORM
    try:
        scene.view_settings.look = VIEW_LOOK
    except Exception:
        scene.view_settings.look = "None"
    scene.view_settings.exposure = EXPOSURE
    scene.view_settings.gamma = 1.0


def apply_mist_compositor(enable: bool = True):
    """Toggle subtle atmospheric Martian mist compositor (fully disabled when enable=False)."""
    scene = bpy.context.scene
    if not enable:
        scene.use_nodes = False
        if hasattr(scene, "compositing_node_group"):
            scene.compositing_node_group = None
        return
    try:
        scene.use_nodes = True
        nt = getattr(scene, "compositing_node_group", None)
        if nt is None:
            nt = bpy.data.node_groups.new("_TS2_SplashComp", "CompositorNodeTree")
            scene.compositing_node_group = nt
        nt.nodes.clear()
        rl = nt.nodes.new("CompositorNodeRLayers")
        map_r = nt.nodes.new("ShaderNodeMapRange")
        map_r.inputs["From Min"].default_value = 0.0
        map_r.inputs["From Max"].default_value = 1.0
        map_r.inputs["To Min"].default_value = 0.0
        map_r.inputs["To Max"].default_value = 0.42
        map_r.clamp = True

        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.inputs[7].default_value = (0.38, 0.11, 0.08, 1.0)  # Warm dusty crimson fog

        comp_out = nt.nodes.new("NodeGroupOutput")
        if hasattr(nt, "interface") and not any(s.name == "Image" for s in nt.interface.items_tree):
            nt.interface.new_socket(name="Image", in_out="OUTPUT", socket_type="NodeSocketColor")

        nt.links.new(rl.outputs["Mist"], map_r.inputs["Value"])
        nt.links.new(map_r.outputs["Result"], mix.inputs["Factor"])
        nt.links.new(rl.outputs["Image"], mix.inputs[6])
        nt.links.new(mix.outputs[2], comp_out.inputs["Image"])
        print("[COMP] Atmospheric Martian mist pass enabled.")
    except Exception as exc:
        print(f"[COMP WARN] Skipping mist compositor: {exc}")
        scene.use_nodes = False
        if hasattr(scene, "compositing_node_group"):
            scene.compositing_node_group = None


def log_screen_projections(cam_obj, points_dict: dict):
    """Print exact normalized screen coords (x: 0 left..1 right, y: 0 top..1 bottom)."""
    from bpy_extras.object_utils import world_to_camera_view
    scene = bpy.context.scene
    print("=== SCREEN PROJECTIONS (0..1, origin top-left) ===")
    for label, pt in points_dict.items():
        co = world_to_camera_view(scene, cam_obj, pt)
        sx, sy = co.x, 1.0 - co.y
        in_11 = 0.21875 <= sx <= 0.78125
        in_mid = 0.20 <= sy <= 0.88
        print(f"  {label:28s} -> x={sx:.3f}, y={sy:.3f}, depth={co.z:.1f}m | 1:1={in_11} safeY={in_mid}")


# ==============================================================================
# SAFE-ZONE OVERLAY (pure numpy + tiny 5x7 bitmap font, no PIL required)
# ==============================================================================
_FONT = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
    "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "G": ["01111", "10000", "10000", "10011", "10001", "10001", "01111"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "W": ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
    "X": ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "Z": ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    ":": ["00000", "00100", "00100", "00000", "00100", "00100", "00000"],
    "%": ["11001", "11010", "00100", "00100", "01011", "10011", "00000"],
    " ": ["00000"] * 7,
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
}


def _draw_text(arr: np.ndarray, text: str, x_top: int, y_top: int, color_rgb, scale: int = 3):
    h, w, _ = arr.shape
    cx = x_top
    col = np.array(color_rgb, dtype=np.float32)
    for ch in text.upper():
        glyph = _FONT.get(ch, _FONT[" "])
        for ry, row_str in enumerate(glyph):
            for rx, bit in enumerate(row_str):
                if bit == "1":
                    y0 = y_top + ry * scale
                    y1 = min(y0 + scale, h)
                    x0 = cx + rx * scale
                    x1 = min(x0 + scale, w)
                    if 0 <= y0 < h and 0 <= x0 < w:
                        arr[y0:y1, x0:x1, :3] = col
        cx += 6 * scale


def _draw_rect_border(arr: np.ndarray, x0: int, y0: int, x1: int, y1: int, color_rgb, alpha: float, thick: int = 4):
    h, w, _ = arr.shape
    c = np.array(color_rgb, dtype=np.float32)
    x0, y0 = max(0, x0), max(0, y0)
    x1, y1 = min(w, x1), min(h, y1)
    for sy0, sy1, sx0, sx1 in (
        (y0, y0 + thick, x0, x1),
        (y1 - thick, y1, x0, x1),
        (y0, y1, x0, x0 + thick),
        (y0, y1, x1 - thick, x1),
    ):
        sy0, sy1 = max(0, sy0), min(h, sy1)
        sx0, sx1 = max(0, sx0), min(w, sx1)
        if sy1 > sy0 and sx1 > sx0:
            arr[sy0:sy1, sx0:sx1, :3] = arr[sy0:sy1, sx0:sx1, :3] * (1.0 - alpha) + c * alpha


def _fill_rect(arr: np.ndarray, x0: int, y0: int, x1: int, y1: int, color_rgb, alpha: float):
    h, w, _ = arr.shape
    c = np.array(color_rgb, dtype=np.float32)
    x0, y0, x1, y1 = max(0, x0), max(0, y0), min(w, x1), min(h, y1)
    if y1 > y0 and x1 > x0:
        arr[y0:y1, x0:x1, :3] = arr[y0:y1, x0:x1, :3] * (1.0 - alpha) + c * alpha


def generate_safezones_preview(src_png: str, dst_png: str):
    """Overlay semi-transparent crop & safe-zone guides (top-down coordinates, exact colors)."""
    img = bpy.data.images.load(src_png, check_existing=False)
    try:
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size[0], img.size[1]
        buf = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(buf)
        # Flip vertically into standard top-down image space for clean drawing
        arr = buf.reshape((h, w, 4))[::-1].copy()

        # 1. Top 20% Logo Zone (warm amber tint)
        logo_h = int(h * 0.20)
        _fill_rect(arr, 0, 0, w, logo_h, (1.0, 0.72, 0.18), 0.18)
        _draw_rect_border(arr, 0, 0, w, logo_h, (1.0, 0.78, 0.22), 0.85, thick=5)
        _draw_text(arr, "LOGO ZONE 20%", 36, 28, (1.0, 0.90, 0.55), scale=4)

        # 2. Bottom 12% Loading Bar Zone (cyan tint)
        load_y = int(h * 0.88)
        _fill_rect(arr, 0, load_y, w, h, (0.15, 0.85, 1.0), 0.18)
        _draw_rect_border(arr, 0, load_y, w, h, (0.20, 0.92, 1.0), 0.85, thick=5)
        _draw_text(arr, "LOADING BAR 12%", 36, load_y + 24, (0.70, 0.96, 1.0), scale=4)

        # 3. Wide 2:1 Crop (2560 x 1280 centered vertically)
        h_21 = int(round(w / 2.0))
        y_21 = (h - h_21) // 2
        _draw_rect_border(arr, 4, y_21, w - 4, y_21 + h_21, (0.35, 1.0, 0.45), 0.90, thick=5)
        _draw_text(arr, "2:1", w - 120, y_21 + 16, (0.55, 1.0, 0.62), scale=4)

        # 4. Yandex Games 800x470 Cover Crop (aspect 1.7021, centered horizontally inside 2560x1440)
        w_ya = int(round(h * (800.0 / 470.0)))
        x_ya = (w - w_ya) // 2
        _draw_rect_border(arr, x_ya, 8, x_ya + w_ya, h - 8, (1.0, 0.35, 0.35), 0.92, thick=5)
        _draw_text(arr, "800X470", x_ya + 18, logo_h + 20, (1.0, 0.62, 0.62), scale=4)

        # 5. Square 1:1 Icon Crop (1440 x 1440 centered horizontally)
        x_11 = (w - h) // 2
        _draw_rect_border(arr, x_11, 2, x_11 + h, h - 2, (1.0, 0.95, 0.25), 0.92, thick=6)
        _draw_text(arr, "1:1 ICON", x_11 + 20, logo_h + 68, (1.0, 0.96, 0.55), scale=4)

        # Flip back to Blender bottom-up pixel order and save Raw sRGB without double transform
        out_img = bpy.data.images.new("_TS2_SafeZonesOut", width=w, height=h, alpha=False)
        try:
            out_img.colorspace_settings.name = "Non-Color"
            out_img.pixels.foreach_set(arr[::-1].ravel())
            scene = bpy.context.scene
            prev_vt, prev_lk, prev_exp = scene.view_settings.view_transform, scene.view_settings.look, scene.view_settings.exposure
            try:
                scene.view_settings.view_transform = "Raw"
                scene.view_settings.look = "None"
                scene.view_settings.exposure = 0.0
                out_img.save_render(filepath=dst_png, scene=scene)
            finally:
                scene.view_settings.view_transform, scene.view_settings.look, scene.view_settings.exposure = prev_vt, prev_lk, prev_exp
        finally:
            bpy.data.images.remove(out_img)
    finally:
        bpy.data.images.remove(img)


# ==============================================================================
# HERO REFERENCE CLOSE-UP (1024x1024)
# ==============================================================================
def render_hero_reference(hero_objs, drone_objs, col):
    """Render clean 1024x1024 studio close-up of Hull_Heavy + Turret_Sniper + Barrel_Rail + Drone_Nova_Shield."""
    scene = bpy.context.scene
    apply_mist_compositor(False)
    configure_render_engine(HERO_REF_SIZE, HERO_REF_SIZE)

    keep_set = set(hero_objs) | set(drone_objs)
    # Include parent roots of drone
    for o in list(keep_set):
        p = o.parent
        while p is not None:
            keep_set.add(p)
            p = p.parent

    saved_hide = {o: o.hide_render for o in bpy.data.objects}
    for o in bpy.data.objects:
        o.hide_render = o not in keep_set

    # Neutral dark slate studio background so every detail of tank & drone pops cleanly for Nano Banana 3.0
    world = scene.world
    nt = world.node_tree
    saved_links = [(lk.from_socket, lk.to_socket) for lk in nt.links]
    bg = next((n for n in nt.nodes if n.type == "BACKGROUND"), None)
    out = next((n for n in nt.nodes if n.type == "OUTPUT_WORLD"), None)
    flat_bg = nt.nodes.new("ShaderNodeBackground")
    flat_bg.inputs["Color"].default_value = (0.09, 0.105, 0.13, 1.0)
    flat_bg.inputs["Strength"].default_value = 1.0
    nt.links.new(flat_bg.outputs["Background"], out.inputs["Surface"])

    # Dedicated clean studio 3-point lights
    studio_lights = []
    for name, loc, energy, color in (
        ("RefKey", HERO_POS + Vector((-4.5, -5.5, 5.2)), 4.0, (1.0, 0.96, 0.90)),
        ("RefRim", HERO_POS + Vector((5.0, 5.0, 4.0)), 3.0, (0.55, 0.85, 1.0)),
        ("RefFill", HERO_POS + Vector((4.5, -4.0, 2.0)), 1.0, (0.70, 0.78, 0.95)),
    ):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        _orient_towards(lo, HERO_POS + Vector((0.4, 0.0, 0.9)))
        col.objects.link(lo)
        lo.hide_render = False
        studio_lights.append(lo)

    # Temporarily bring Drone_Nova closer & nicely framed beside the turret for the ref sheet
    drone_root = bpy.data.objects.get("Hero_DroneNova_Root")
    saved_drone_loc = drone_root.location.copy() if drone_root else None
    if drone_root:
        drone_root.location = HERO_POS + Vector((1.75, 0.55, 2.05))

    cam_data = bpy.data.cameras.new("Cam_HeroRef")
    cam_data.lens = 50.0
    cam_data.sensor_width = 36.0
    cam_obj = bpy.data.objects.new("Cam_HeroRef", cam_data)
    target = HERO_POS + Vector((0.45, 0.25, 0.95))
    cam_obj.location = HERO_POS + Vector((-0.95, -7.25, 3.15))
    _orient_towards(cam_obj, target)
    col.objects.link(cam_obj)
    prev_cam = scene.camera
    scene.camera = cam_obj

    bpy.context.view_layer.update()
    scene.render.filepath = OUT_HERO_REF
    bpy.ops.render.render(write_still=True)

    # Restore state
    if drone_root and saved_drone_loc is not None:
        drone_root.location = saved_drone_loc
    scene.camera = prev_cam
    for o, h in saved_hide.items():
        if o.name in bpy.data.objects:
            o.hide_render = h
    for lo in studio_lights:
        bpy.data.objects.remove(lo, do_unlink=True)
    bpy.data.objects.remove(cam_obj, do_unlink=True)
    if bg and out:
        nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    nt.nodes.remove(flat_bg)


# ==============================================================================
# MAIN
# ==============================================================================
def main():
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    col_env = _ensure_collection("Splash_Environment")
    col_actors = _ensure_collection("Splash_Actors")
    col_fx = _ensure_collection("Splash_FX_Lights")

    mat_master, mat_env = _load_palette_materials()
    build_arena_environment(col_env, mat_env)

    hero_root, hero_objs, fire_point, sock_turret, sock_weapon, barrel_dir = build_hero_tank(
        col_actors, mat_master, HERO_POS, HERO_HULL_YAW_DEG, AIM_TARGET
    )
    fire_point_world = fire_point.matrix_world.translation.copy()

    boss_root = build_obelisk_boss(col_actors, mat_master, BOSS_POS, HERO_POS, scale=BOSS_SCALE)
    drone_root, drone_objs, crate_root, enemy_roots, beam_end = build_horde_and_props(
        col_actors, mat_master, fire_point_world, barrel_dir
    )

    setup_world_and_lighting(col_fx, fire_point_world, drone_root.location, crate_root.location)
    cam_obj = setup_splash_camera(col_fx)

    configure_render_engine(SPLASH_W, SPLASH_H)
    apply_mist_compositor(False)
    bpy.context.view_layer.update()

    # Diagnostic raycast straight along camera center to verify clear sightline
    scene = bpy.context.scene
    depsgraph = bpy.context.evaluated_depsgraph_get()
    cam_fwd = (CAM_TARGET - CAM_POS).normalized()
    hit, loc, norm, idx, hit_obj, mat = scene.ray_cast(depsgraph, CAM_POS, cam_fwd, distance=100.0)
    print(f"[CAM CHECK] pos={tuple(round(c,2) for c in CAM_POS)} hit={hit} obj={hit_obj.name if hit_obj else None} dist={(loc - CAM_POS).length if hit else -1:.2f}m")

    # Log exact projected screen coordinates for fast composition validation
    log_screen_projections(
        cam_obj,
        {
            "Hero_HullCenter": HERO_POS + Vector((0, 0, 0.5)),
            "Hero_Turret": sock_turret.matrix_world.translation,
            "Hero_FirePoint": fire_point_world,
            "Hero_DroneNova": drone_root.location,
            "Loot_PartCrate": crate_root.location + Vector((0, 0, 0.3)),
            "Beam_End": beam_end,
            "Boss_Base": BOSS_POS + Vector((0, 0, 0.7 * BOSS_SCALE)),
            "Boss_Center": BOSS_POS + Vector((0, 0, 2.5 * BOSS_SCALE)),
            "Boss_Apex": BOSS_POS + Vector((0, 0, 5.15 * BOSS_SCALE)),
            **{lbl: er.location + Vector((0, 0, 0.7)) for lbl, er in enemy_roots},
        },
    )

    # 1. Main clean 16:9 render (2560x1440)
    scene = bpy.context.scene
    scene.render.filepath = OUT_BASE
    bpy.ops.render.render(write_still=True)
    print(f"[OK] Splash base rendered -> {OUT_BASE} ({os.path.getsize(OUT_BASE)} bytes)")

    # 2. Safe-zone preview overlay (2560x1440)
    generate_safezones_preview(OUT_BASE, OUT_SAFEZONES)
    print(f"[OK] Safe-zones preview -> {OUT_SAFEZONES} ({os.path.getsize(OUT_SAFEZONES)} bytes)")

    # 3. Hero + Drone close-up reference (1024x1024)
    render_hero_reference(hero_objs, drone_objs, col_fx)
    print(f"[OK] Hero reference -> {OUT_HERO_REF} ({os.path.getsize(OUT_HERO_REF)} bytes)")


if __name__ == "__main__":
    main()
