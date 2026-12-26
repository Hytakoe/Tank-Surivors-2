"""Render a 1:1 store icon base (Hull_Heavy + Rocket Launcher) for Tank Survivors 2 (Blender 5.3 CLI).

Usage:
    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python Blender/scripts/render_store_icon.py

Outputs (in Blender/Previews/):
    - icon_heavy_rocket_1024.png  (1024x1024 battle close-up base for Nano Banana 3.0 or direct downscale)
    - icon_heavy_rocket_512.png   (512x512 ready-to-upload clean 3D version without extra post-processing)
    - icon_heavy_rocket_ref.png   (1024x1024 neutral studio reference of exact assembled tank for Nano Banana 3.0)

Does NOT modify any .blend, C#, prefab, or .unity files.
"""

import glob
import math
import os
import sys

import bpy
from mathutils import Euler, Vector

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

OUT_ICON_1024 = os.path.join(OUTPUT_DIR, "icon_heavy_rocket_1024.png")
OUT_ICON_512 = os.path.join(OUTPUT_DIR, "icon_heavy_rocket_512.png")
OUT_ICON_REF = os.path.join(OUTPUT_DIR, "icon_heavy_rocket_ref.png")

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

# ==============================================================================
# ASSET SELECTION (first existing FBX is picked automatically)
# ==============================================================================
HULL_CANDIDATES = [
    "Tank/Hulls/Hull_Heavy.fbx",
]
TURRET_CANDIDATES = [
    "Tank/Turrets/Turret_Storm.fbx",
    "Tank/Turrets/Turret_Command.fbx",
    "Tank/Turrets/Turret_Standard.fbx",
    "Tank/Turrets/Turret_Sniper.fbx",
]
WEAPON_CANDIDATES = [
    "Tank/Weapons/Barrel_Rocket_Salvo.fbx",
    "Tank/Weapons/Barrel_Rocket_Swarm.fbx",
    "Tank/Weapons/Barrel_Rocket_Hunter.fbx",
]

# ==============================================================================
# RENDER & CAMERA TUNABLES (1:1 Heroic Front-3/4 Composition)
# ==============================================================================
ICON_HI_SIZE = 1024
ICON_STORE_SIZE = 512
RENDER_SAMPLES = 48
VIEW_TRANSFORM = "AgX"
VIEW_LOOK = "AgX - Medium High Contrast"
EXPOSURE = 0.20

# Low heroic front-3/4 angle: heavy front armor & tracks on bottom-left/center,
# rocket pod aiming diagonally toward upper-right with fiery salvo launch.
HERO_POS = Vector((-0.38, 0.0, 0.0))
HERO_HULL_YAW_DEG = 38.0            # Faces front-right toward viewer (+X, -Y)
AIM_TARGET = Vector((6.2, -3.4, 2.75))

CAM_POS = Vector((-0.25, -5.85, 2.25))
CAM_TARGET = Vector((0.20, 0.15, 0.92))
CAM_LENS_MM = 44.0
CAM_ROLL_DEG = -3.0


# ==============================================================================
# HELPERS (matched 1:1 with render_splash_scene.py / Blender 5.3)
# ==============================================================================
def _yaw_to_target_rad(origin: Vector, target: Vector) -> float:
    """Return Z rotation (rad) mapping local FBX forward (-Y) onto XY direction origin -> target."""
    dx = target.x - origin.x
    dy = target.y - origin.y
    return math.atan2(dx, -dy)


def _orient_towards(obj, target: Vector, roll_deg: float = 0.0) -> None:
    direction = target - obj.location
    quat = direction.to_track_quat("-Z", "Y")
    if abs(roll_deg) > 1e-4:
        roll_q = Euler((0.0, 0.0, math.radians(roll_deg)), "XYZ").to_quaternion()
        quat = quat @ roll_q
    obj.rotation_euler = quat.to_euler()


def _ensure_collection(name: str, parent=None):
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        (parent or bpy.context.scene.collection).children.link(col)
    return col


def _resolve_fbx(candidates, fallback_glob=None) -> str:
    for rel in candidates:
        full = os.path.join(MODELS_DIR, rel)
        if os.path.isfile(full):
            return rel
    if fallback_glob:
        matches = sorted(glob.glob(os.path.join(MODELS_DIR, fallback_glob)))
        if matches:
            return os.path.relpath(matches[0], MODELS_DIR).replace("\\", "/")
    raise FileNotFoundError(f"None of FBX candidates found in {MODELS_DIR}: {candidates}")


def _load_palette_materials() -> tuple:
    """Load real Mat_MasterPalette & Mat_EnvPalette read-only with crisp Closest sampling."""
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


def _create_flat_mat(name: str, color_rgba, roughness: float = 0.55, metallic: float = 0.2):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = color_rgba
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = metallic
    return mat


# ==============================================================================
# HERO TANK (Hull_Heavy + Turret + Rocket Pod) & SALVO ROCKETS
# ==============================================================================
def build_heavy_rocket_tank(col, mat_master, pos: Vector, hull_yaw_deg: float, aim_target: Vector):
    hull_fbx = _resolve_fbx(HULL_CANDIDATES)
    turret_fbx = _resolve_fbx(TURRET_CANDIDATES)
    weapon_fbx = _resolve_fbx(WEAPON_CANDIDATES, fallback_glob="Tank/Weapons/*Rocket*.fbx")
    print(f"[ICON TANK] Hull={hull_fbx} | Turret={turret_fbx} | Weapon={weapon_fbx}")

    root = _make_empty("Icon_TankRoot", col, location=pos, rot_deg=(0.0, 0.0, hull_yaw_deg))

    hull_objs, hull_roots = _import_fbx(hull_fbx, col, mat_master, "Hero")
    for r in hull_roots:
        r.parent = root
    sock_turret = _find_by_suffix(hull_objs, "Socket_Turret")
    if sock_turret is None:
        raise RuntimeError(f"Socket_Turret not found in {hull_fbx}")
    bpy.context.view_layer.update()
    turret_local_pos = root.matrix_world.inverted() @ sock_turret.matrix_world.translation

    turret_pivot = _make_empty("Icon_TurretPivot", col, location=turret_local_pos, parent=root)
    turret_objs, turret_roots = _import_fbx(turret_fbx, col, mat_master, "Hero")
    for r in turret_roots:
        r.parent = turret_pivot
    sock_weapon = _find_by_suffix(turret_objs, "Socket_Weapon")
    if sock_weapon is None:
        raise RuntimeError(f"Socket_Weapon not found in {turret_fbx}")
    bpy.context.view_layer.update()
    weapon_local_pos = turret_pivot.matrix_world.inverted() @ sock_weapon.matrix_world.translation

    weapon_pivot = _make_empty("Icon_WeaponPivot", col, location=weapon_local_pos, parent=turret_pivot)
    barrel_objs, barrel_roots = _import_fbx(weapon_fbx, col, mat_master, "Hero")
    for r in barrel_roots:
        r.parent = weapon_pivot

    # Aim turret yaw & upward rocket-pod pitch toward aim_target
    bpy.context.view_layer.update()
    turret_world = turret_pivot.matrix_world.translation
    desired_world_yaw = _yaw_to_target_rad(turret_world, aim_target)
    local_turret_yaw = desired_world_yaw - math.radians(hull_yaw_deg)
    turret_pivot.rotation_euler = (0.0, 0.0, local_turret_yaw)
    bpy.context.view_layer.update()

    wp_world = weapon_pivot.matrix_world.translation
    to_tgt = aim_target - wp_world
    horiz = math.hypot(to_tgt.x, to_tgt.y)
    pitch_rad = max(math.radians(4.0), min(math.radians(16.0), math.atan2(to_tgt.z, max(horiz, 1e-4))))
    weapon_pivot.rotation_euler = (-pitch_rad, 0.0, 0.0)
    bpy.context.view_layer.update()

    # Collect fire points (FirePoint / FirePoint_L / FirePoint_R)
    fire_points = []
    for suffix in ("FirePoint", "FirePoint_L", "FirePoint_R"):
        fp = _find_by_suffix(barrel_objs, suffix)
        if fp is not None:
            fire_points.append(fp.matrix_world.translation.copy())

    barrel_dir = (weapon_pivot.matrix_world.to_3x3() @ Vector((0.0, -1.0, 0.0))).normalized()
    if not fire_points:
        fire_points.append(wp_world + barrel_dir * 1.15)

    all_objs = [root, turret_pivot, weapon_pivot, *hull_objs, *turret_objs, *barrel_objs]
    return root, all_objs, fire_points, barrel_dir


def build_rocket_salvo_fx(col, fire_points, barrel_dir: Vector):
    """Build 3 crisp low-poly launching rockets with glowing exhaust plumes & muzzle flashes."""
    mat_body = _create_flat_mat("Mat_RocketBody", (0.20, 0.24, 0.30, 1.0), roughness=0.45, metallic=0.35)
    mat_warhead = _create_flat_mat("Mat_RocketTip", (0.94, 0.34, 0.09, 1.0), roughness=0.40, metallic=0.15)
    mat_flame_core = _create_emissive_mat("Mat_RocketFlameCore", (1.0, 0.94, 0.65, 1.0), 16.0)
    mat_flame_outer = _create_emissive_mat("Mat_RocketFlameOuter", (1.0, 0.42, 0.06, 1.0), 9.0)

    fwd = barrel_dir.normalized()
    right = fwd.cross(Vector((0.0, 0.0, 1.0))).normalized()
    up = right.cross(fwd).normalized()
    rot_q = Vector((0.0, 0.0, 1.0)).rotation_difference(fwd)

    base_fp = sum(fire_points, Vector((0.0, 0.0, 0.0))) / len(fire_points)
    fx_objs = []

    def _add_mesh(op_fn, name, mat, loc, rot_euler, scale=(1.0, 1.0, 1.0), shadow=True):
        op_fn()
        obj = bpy.context.active_object
        obj.name = name
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)
        obj.location = loc
        obj.rotation_euler = rot_euler
        obj.scale = scale
        obj.data.materials.clear()
        obj.data.materials.append(mat)
        for poly in obj.data.polygons:
            poly.use_smooth = False
        if hasattr(obj, "visible_shadow"):
            obj.visible_shadow = shadow
        fx_objs.append(obj)
        return obj

    # Staggered 3-rocket salvo flying out of the launcher toward upper-right
    rockets_spec = [
        # (fwd_dist, right_off, up_off, trail_len, scale)
        (0.75,  0.18,  0.16, 0.85, 1.05),
        (1.60, -0.14,  0.34, 1.35, 1.00),
        (2.45,  0.22,  0.02, 1.65, 0.92),
    ]
    for idx, (df, dr, du, tlen, sc) in enumerate(rockets_spec):
        origin = base_fp + fwd * df + right * dr + up * du
        euler = rot_q.to_euler()
        # Rocket fuselage
        _add_mesh(
            lambda: bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.075 * sc, depth=0.46 * sc),
            f"Rocket_{idx}_Body", mat_body, origin, euler,
        )
        # Warhead cone
        _add_mesh(
            lambda: bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.078 * sc, radius2=0.0, depth=0.22 * sc),
            f"Rocket_{idx}_Tip", mat_warhead, origin + fwd * (0.34 * sc), euler,
        )
        # Bright inner core jet
        _add_mesh(
            lambda: bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.070 * sc, radius2=0.0, depth=tlen * 0.55),
            f"Rocket_{idx}_CoreJet", mat_flame_core,
            origin - fwd * (0.23 * sc + tlen * 0.275),
            (Vector((0.0, 0.0, 1.0)).rotation_difference(-fwd)).to_euler(),
            shadow=False,
        )
        # Outer orange exhaust plume
        _add_mesh(
            lambda: bpy.ops.mesh.primitive_cone_add(vertices=8, radius1=0.115 * sc, radius2=0.015, depth=tlen),
            f"Rocket_{idx}_OuterJet", mat_flame_outer,
            origin - fwd * (0.23 * sc + tlen * 0.50),
            (Vector((0.0, 0.0, 1.0)).rotation_difference(-fwd)).to_euler(),
            shadow=False,
        )

    # Muzzle flash bursts right at launcher ports
    for i, fp in enumerate(fire_points):
        _add_mesh(
            lambda: bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.16),
            f"Rocket_MuzzleFlash_{i}", mat_flame_core, fp + fwd * 0.06, (0.0, 0.0, 0.0),
            scale=(1.2, 1.2, 1.2), shadow=False,
        )

    return fx_objs, base_fp


# ==============================================================================
# COMPACT FRAMING ENVIRONMENT & HIGH-CONTRAST ICON LIGHTING
# ==============================================================================
def build_icon_backdrop_env(col, mat_env):
    def load_mesh_template(rel_path, label):
        objs, _ = _import_fbx(rel_path, col, mat_env, label)
        mesh_obj = next(o for o in objs if o.type == "MESH")
        bpy.ops.object.select_all(action="DESELECT")
        mesh_obj.select_set(True)
        bpy.context.view_layer.objects.active = mesh_obj
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        mesh_data = mesh_obj.data
        for o in objs:
            bpy.data.objects.remove(o, do_unlink=True)
        return mesh_data

    tile_mesh = load_mesh_template("Environment/Crimson_Wasteland/Tile_RedRock_10x10.fbx", "IconFloor")
    for ix in range(-2, 3):
        for iy in range(-1, 4):
            t = bpy.data.objects.new(f"IconFloor_{ix}_{iy}", tile_mesh)
            t.location = (ix * 10.0, iy * 10.0, 0.0)
            col.objects.link(t)

    m_spire = load_mesh_template("Environment/Crimson_Wasteland/Obstacle_RedRockSpire.fbx", "IconSpire")
    m_cryst = load_mesh_template("Environment/Crimson_Wasteland/Obstacle_AlienCrystalCluster.fbx", "IconCryst")
    m_stones = load_mesh_template("Environment/Crimson_Wasteland/Decor_SmallStones.fbx", "IconStones")

    def place(mesh_data, name, loc, rot_deg=(0.0, 0.0, 0.0), scale=1.0):
        o = bpy.data.objects.new(name, mesh_data)
        o.location = loc
        o.rotation_euler = Euler([math.radians(a) for a in rot_deg], "XYZ")
        o.scale = (scale, scale, scale) if isinstance(scale, (int, float)) else scale
        col.objects.link(o)

    # Low framing spires & teal crystals pushed behind flanks so the tank silhouette stays 100% clean
    place(m_spire, "Icon_SpireLeft", (-5.8, 8.8, -0.05), (0, 0, 24), (1.7, 1.5, 1.9))
    place(m_spire, "Icon_SpireRight", (6.8, 12.2, -0.05), (0, 0, -35), (2.1, 1.9, 1.8))
    place(m_cryst, "Icon_CrystalLeft", (-3.8, 4.9, -0.02), (0, 0, 42), 0.95)
    place(m_cryst, "Icon_CrystalRight", (4.9, 7.6, -0.02), (0, 0, -52), 1.05)
    place(m_stones, "Icon_StonesNearL", (-2.2, -1.6, 0.0), (0, 0, 38), 0.65)
    place(m_stones, "Icon_StonesNearR", (2.4, -1.4, 0.0), (0, 0, -64), 0.60)


def setup_world_and_lights(col, muzzle_pos: Vector):
    scene = bpy.context.scene
    if scene.world is None:
        scene.world = bpy.data.worlds.new("_TS2_IconWorld")
    world = scene.world
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()

    # Deep slate-navy upper sky -> warm crimson-amber horizon for huge icon contrast
    tex_coord = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.0
    ramp.color_ramp.elements[0].color = (0.42, 0.11, 0.06, 1.0)
    e_mid = ramp.color_ramp.elements.new(0.14)
    e_mid.color = (0.12, 0.055, 0.095, 1.0)
    ramp.color_ramp.elements[1].position = 0.34
    ramp.color_ramp.elements[1].color = (0.028, 0.055, 0.11, 1.0)

    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Strength"].default_value = 0.95
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(tex_coord.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])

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

    def add_point(name, loc, energy, color, radius=0.35):
        data = bpy.data.lights.new(name, type="POINT")
        data.energy = energy
        data.color = color
        data.shadow_soft_size = radius
        data.use_shadow = False
        obj = bpy.data.objects.new(name, data)
        obj.location = loc
        col.objects.link(obj)
        return obj

    # 1. Punchy front-left warm key revealing bevels on heavy armor
    add_sun("Icon_FrontKey", Vector((-8.0, -7.5, 6.8)), HERO_POS + Vector((0, 0, 0.9)), 3.2, (1.0, 0.88, 0.72), 1.8)
    # 2. Strong cool cyan rim from rear-left to pop silhouette off the background
    add_sun("Icon_CoolRim", Vector((-9.0, 8.0, 5.5)), HERO_POS + Vector((0, 0, 1.0)), 4.6, (0.20, 0.82, 1.0), 1.4)
    # 3. Warm sunset backlight from rear-right
    add_sun("Icon_WarmRim", Vector((9.0, 9.0, 4.8)), HERO_POS + Vector((0, 0, 0.8)), 3.6, (1.0, 0.48, 0.16), 1.5)
    # 4. Fiery rocket-launch glow bathing turret & front glacis
    add_point("Icon_RocketGlow", muzzle_pos + Vector((0.4, -0.2, 0.2)), 420.0, (1.0, 0.50, 0.10), 0.45)


def setup_camera(col):
    cam_data = bpy.data.cameras.new("Cam_Icon")
    cam_data.type = "PERSP"
    cam_data.sensor_fit = "HORIZONTAL"
    cam_data.sensor_width = 36.0
    cam_data.lens = CAM_LENS_MM
    cam_data.clip_start = 0.1
    cam_data.clip_end = 150.0

    cam_obj = bpy.data.objects.new("Cam_Icon", cam_data)
    cam_obj.location = CAM_POS
    _orient_towards(cam_obj, CAM_TARGET, roll_deg=CAM_ROLL_DEG)
    col.objects.link(cam_obj)
    bpy.context.scene.camera = cam_obj
    return cam_obj


def configure_render(size: int):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = size
    scene.render.resolution_y = size
    scene.render.resolution_percentage = 100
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


def render_studio_ref(hero_objs, fx_objs, col):
    """Render clean dark-slate studio close-up for Nano Banana 3.0 geometry reference."""
    scene = bpy.context.scene
    configure_render(ICON_HI_SIZE)
    keep_set = set(hero_objs) | set(fx_objs)
    for o in list(keep_set):
        p = o.parent
        while p is not None:
            keep_set.add(p)
            p = p.parent

    saved_hide = {o: o.hide_render for o in bpy.data.objects}
    for o in bpy.data.objects:
        o.hide_render = o not in keep_set

    world = scene.world
    nt = world.node_tree
    bg = next((n for n in nt.nodes if n.type == "BACKGROUND"), None)
    out = next((n for n in nt.nodes if n.type == "OUTPUT_WORLD"), None)
    flat_bg = nt.nodes.new("ShaderNodeBackground")
    flat_bg.inputs["Color"].default_value = (0.08, 0.10, 0.13, 1.0)
    flat_bg.inputs["Strength"].default_value = 1.0
    nt.links.new(flat_bg.outputs["Background"], out.inputs["Surface"])

    studio_lights = []
    for name, loc, energy, color in (
        ("RefKey", Vector((-5.0, -6.0, 5.0)), 3.6, (1.0, 0.96, 0.90)),
        ("RefRim", Vector((5.5, 5.5, 4.2)), 3.2, (0.45, 0.85, 1.0)),
        ("RefFill", Vector((5.0, -4.5, 2.2)), 1.2, (0.78, 0.82, 0.95)),
    ):
        ld = bpy.data.lights.new(name, type="SUN")
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        lo.location = loc
        _orient_towards(lo, HERO_POS + Vector((0.2, 0.0, 0.9)))
        col.objects.link(lo)
        lo.hide_render = False
        studio_lights.append(lo)

    bpy.context.view_layer.update()
    scene.render.filepath = OUT_ICON_REF
    bpy.ops.render.render(write_still=True)

    for o, h in saved_hide.items():
        if o.name in bpy.data.objects:
            o.hide_render = h
    for lo in studio_lights:
        bpy.data.objects.remove(lo, do_unlink=True)
    if bg and out:
        nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    nt.nodes.remove(flat_bg)


def main():
    os.makedirs(OUTPUT_DIR, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)

    col_env = _ensure_collection("Icon_Env")
    col_actors = _ensure_collection("Icon_Actors")
    col_fx = _ensure_collection("Icon_FX_Lights")

    mat_master, mat_env = _load_palette_materials()
    build_icon_backdrop_env(col_env, mat_env)

    _, hero_objs, fire_points, barrel_dir = build_heavy_rocket_tank(
        col_actors, mat_master, HERO_POS, HERO_HULL_YAW_DEG, AIM_TARGET
    )
    fx_objs, muzzle_pos = build_rocket_salvo_fx(col_fx, fire_points, barrel_dir)

    setup_world_and_lights(col_fx, muzzle_pos)
    setup_camera(col_fx)

    bpy.context.view_layer.update()

    # 1. 1024x1024 base for Nano Banana 3.0
    configure_render(ICON_HI_SIZE)
    bpy.context.scene.render.filepath = OUT_ICON_1024
    bpy.ops.render.render(write_still=True)
    print(f"[OK] Icon 1024 base -> {OUT_ICON_1024} ({os.path.getsize(OUT_ICON_1024)} bytes)")

    # 2. Direct 512x512 clean 3D icon (usable as-is without AI post-processing)
    configure_render(ICON_STORE_SIZE)
    bpy.context.scene.render.filepath = OUT_ICON_512
    bpy.ops.render.render(write_still=True)
    print(f"[OK] Icon 512 direct -> {OUT_ICON_512} ({os.path.getsize(OUT_ICON_512)} bytes)")

    # 3. 1024x1024 studio reference for Nano Banana 3.0
    render_studio_ref(hero_objs, fx_objs, col_fx)
    print(f"[OK] Icon studio ref -> {OUT_ICON_REF} ({os.path.getsize(OUT_ICON_REF)} bytes)")


if __name__ == "__main__":
    main()