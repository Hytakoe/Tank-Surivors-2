"""Render 512x512 stylized UI portraits of all 5 assembled TS2 bosses via headless Blender 5.3 CLI.

Usage:
    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python Blender/scripts/render_boss_portraits.py

Reads materials/textures from Blender/TS2_Assets.blend (without saving or modifying it)
and imports the modular build functions directly from Blender/scripts/build_boss_*.py.
"""

import math
import os
import sys
import tempfile

import bpy
import numpy as np
from mathutils import Euler, Matrix, Vector

# ==============================================================================
# QUICK TWEAK PARAMETERS (подкрутка стиля, фона, угла и кадрирования)
# ==============================================================================
OUTPUT_SIZE = 512                # Квадратное разрешение PNG (px)
BG_COLOR_HEX = "#2E3238"         # Сплошной плоский фон (точный sRGB hex, без градиентов и теней)
TRANSPARENT_BG = False           # True = сохранить прозрачный альфа-канал (RGBA) вместо сплошного фона

# Камера: героический план 3/4 спереди (боссы смотрят вдоль -Y, вверх +Z)
CAMERA_AZIMUTH_DEG = 36.0        # Поворот вокруг босса: 0 = строго спереди (-Y), + = правый борт
CAMERA_ELEVATION_DEG = 26.0      # Угол сверху над горизонтом (градусы)
CAMERA_LENS_MM = 52.0            # Фокусное расстояние (50-65 мм = выразительная, но без искажений перспектива)
FRAME_FILL = 0.80                # Целевая доля кадра (0.78 - 0.82), занимаемая моделью босса
FRAME_OFFSET_X = 0.0             # Сдвиг кадрирования по горизонтали (в долях кадра)
FRAME_OFFSET_Y = 0.0             # Сдвиг кадрирования по вертикали (в долях кадра)

# Необязательные индивидуальные поправки для отдельных боссов (если нужно)
PER_BOSS_OVERRIDES = {
    "Boss_ObeliskRavager": {"azimuth_deg": 18.0, "elevation_deg": 24.0},
    "Boss_PolarLeviathan": {"azimuth_deg": 14.0, "elevation_deg": 30.0},
    "Boss_SwarmMother": {"azimuth_deg": 34.0, "elevation_deg": 36.0},
    "Boss_ArchitectCore": {"azimuth_deg": 34.0, "elevation_deg": 36.0},
}

# Студийный контрастный свет (жёсткий low-poly рельеф, относительно направления камеры)
KEY_LIGHT_ENERGY = 3.8           # Основной рисующий свет
KEY_LIGHT_COLOR = (1.00, 0.96, 0.90)
KEY_LIGHT_AZIMUTH_OFFSET_DEG = -42.0   # Сбоку от камеры для чёткого разделения граней
KEY_LIGHT_ELEVATION_DEG = 46.0

RIM_LIGHT_ENERGY = 2.8           # Контровой свет (выбивает силуэт из фона)
RIM_LIGHT_COLOR = (0.64, 0.86, 1.00)
RIM_LIGHT_AZIMUTH_OFFSET_DEG = 148.0
RIM_LIGHT_ELEVATION_DEG = 28.0

FILL_LIGHT_ENERGY = 0.72         # Слабая холодная подсветка теней (без мутной засветки)
FILL_LIGHT_COLOR = (0.58, 0.68, 0.88)
FILL_LIGHT_AZIMUTH_OFFSET_DEG = 68.0
FILL_LIGHT_ELEVATION_DEG = 12.0

WORLD_AMBIENT_COLOR = (0.18, 0.21, 0.27, 1.0)
WORLD_AMBIENT_STRENGTH = 0.35

# Цветокоррекция / рендер
RENDER_SAMPLES = 48
VIEW_TRANSFORM = "AgX"
VIEW_LOOK = "AgX - Medium High Contrast"  # Резкая графичная контрастность (или "None")
EXPOSURE = 0.0

# ==============================================================================
# PATHS
# ==============================================================================
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(SCRIPT_DIR)
ROOT_DIR = os.path.dirname(BLENDER_DIR)
BLEND_PATH = os.path.join(BLENDER_DIR, "TS2_Assets.blend")
OUTPUT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Resources", "Portraits")
TEMP_COLLECTION_NAME = "_TS2_BossPortraitTemp"

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)


# ==============================================================================
# HELPERS
# ==============================================================================
def _hex_to_rgb01(hex_str: str) -> tuple[float, float, float]:
    h = hex_str.strip().lstrip("#")
    if len(h) == 3:
        h = "".join(ch * 2 for ch in h)
    if len(h) != 6:
        raise ValueError(f"Invalid hex color: {hex_str!r}")
    return (
        int(h[0:2], 16) / 255.0,
        int(h[2:4], 16) / 255.0,
        int(h[4:6], 16) / 255.0,
    )


def _direction_from_angles(azimuth_deg: float, elevation_deg: float) -> Vector:
    """Unit vector pointing from origin toward camera/light (azimuth 0 = front -Y, + = +X)."""
    az = math.radians(azimuth_deg)
    el = math.radians(elevation_deg)
    ce = math.cos(el)
    return Vector((math.sin(az) * ce, -math.cos(az) * ce, math.sin(el))).normalized()


def _orient_towards(obj, target: Vector) -> None:
    direction = target - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _ensure_assets_blend_loaded() -> None:
    """Open TS2_Assets.blend read-only if Mat_MasterPalette is not already available."""
    if bpy.data.materials.get("Mat_MasterPalette") is None:
        if not os.path.isfile(BLEND_PATH):
            raise FileNotFoundError(f"Assets blend file not found: {BLEND_PATH}")
        bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    if bpy.data.materials.get("Mat_MasterPalette") is None:
        raise ValueError("Material 'Mat_MasterPalette' not found after loading TS2_Assets.blend")


def _configure_scene(scene) -> None:
    """Configure EEVEE, square resolution, transparent film, and studio color management."""
    scene.render.engine = "BLENDER_EEVEE"
    scene.render.resolution_x = OUTPUT_SIZE
    scene.render.resolution_y = OUTPUT_SIZE
    scene.render.resolution_percentage = 100
    scene.render.pixel_aspect_x = 1.0
    scene.render.pixel_aspect_y = 1.0
    scene.render.film_transparent = True
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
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

    # Минимальный фоновый свет мира (чтобы тени не проваливались в чёрное; фон потом заменяется точно)
    if scene.world is None:
        scene.world = bpy.data.worlds.new("_TS2_PortraitWorld")
    world = scene.world
    if world.node_tree is None:
        world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Color"].default_value = WORLD_AMBIENT_COLOR
    bg.inputs["Strength"].default_value = WORLD_AMBIENT_STRENGTH
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])


def _hide_all_except(keep_objs: set) -> None:
    for obj in bpy.data.objects:
        obj.hide_render = obj not in keep_objs
        obj.hide_viewport = obj not in keep_objs


def _create_sun_light(name: str, collection, direction_from_origin: Vector, energy: float, color, angle_deg: float):
    data = bpy.data.lights.new(name, type="SUN")
    data.energy = energy
    data.color = color
    data.angle = math.radians(angle_deg)
    obj = bpy.data.objects.new(name, data)
    obj.location = direction_from_origin * 12.0
    _orient_towards(obj, Vector((0.0, 0.0, 0.0)))
    collection.objects.link(obj)
    return obj


def _setup_lighting(collection, cam_azimuth_deg: float) -> list:
    lights = [
        _create_sun_light(
            "_TS2_KeyLight",
            collection,
            _direction_from_angles(cam_azimuth_deg + KEY_LIGHT_AZIMUTH_OFFSET_DEG, KEY_LIGHT_ELEVATION_DEG),
            KEY_LIGHT_ENERGY,
            KEY_LIGHT_COLOR,
            angle_deg=0.6,
        ),
        _create_sun_light(
            "_TS2_RimLight",
            collection,
            _direction_from_angles(cam_azimuth_deg + RIM_LIGHT_AZIMUTH_OFFSET_DEG, RIM_LIGHT_ELEVATION_DEG),
            RIM_LIGHT_ENERGY,
            RIM_LIGHT_COLOR,
            angle_deg=1.0,
        ),
        _create_sun_light(
            "_TS2_FillLight",
            collection,
            _direction_from_angles(cam_azimuth_deg + FILL_LIGHT_AZIMUTH_OFFSET_DEG, FILL_LIGHT_ELEVATION_DEG),
            FILL_LIGHT_ENERGY,
            FILL_LIGHT_COLOR,
            angle_deg=3.0,
        ),
    ]
    return lights


def _world_mesh_vertices(obj) -> list[Vector]:
    mw = obj.matrix_world
    return [mw @ v.co for v in obj.data.vertices]


def _frame_camera_exact(cam_obj, mesh_obj, azimuth_deg: float, elevation_deg: float, lens_mm: float, frame_fill: float) -> None:
    """Auto-frame camera using exact perspective projection of all mesh vertices."""
    cam_data = cam_obj.data
    cam_data.type = "PERSP"
    cam_data.sensor_fit = "AUTO"
    cam_data.sensor_width = 36.0
    cam_data.lens = lens_mm
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0

    # Half-angle tangent for square 1:1 sensor
    tan_half = (cam_data.sensor_width * 0.5) / lens_mm

    verts = _world_mesh_vertices(mesh_obj)
    if not verts:
        raise ValueError(f"Object {mesh_obj.name} has no vertices")

    # World-space bounding box center as initial target
    xs = [v.x for v in verts]
    ys = [v.y for v in verts]
    zs = [v.z for v in verts]
    target = Vector((0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys)), 0.5 * (min(zs) + max(zs))))

    view_dir = _direction_from_angles(azimuth_deg, elevation_deg)
    # Build orthonormal camera basis (right, up, back=view_dir)
    world_up = Vector((0.0, 0.0, 1.0))
    right = world_up.cross(view_dir).normalized()
    up = view_dir.cross(right).normalized()

    # Transform vertices into basis relative to origin (cam looks along -view_dir)
    coords = np.array([[v.dot(right), v.dot(up), v.dot(view_dir)] for v in verts], dtype=np.float64)

    # Iteratively center projected NDC bounds and solve exact distance for frame_fill
    tx, ty, tz = target.dot(right), target.dot(up), target.dot(view_dir)
    dist = 15.0

    for _ in range(10):
        rel_x = coords[:, 0] - tx
        rel_y = coords[:, 1] - ty
        # Depth in front of camera (camera is at +dist along view_dir)
        depth = (tz + dist) - coords[:, 2]
        depth = np.maximum(depth, 0.01)

        # Normalized screen coordinates in [-1, 1]
        ndc_x = rel_x / (depth * tan_half)
        ndc_y = rel_y / (depth * tan_half)

        min_x, max_x = float(ndc_x.min()), float(ndc_x.max())
        min_y, max_y = float(ndc_y.min()), float(ndc_y.max())

        span_x = max_x - min_x
        span_y = max_y - min_y
        max_span = max(span_x, span_y)
        target_span = 2.0 * frame_fill

        # Shift target in camera right/up plane to visually center the projected silhouette
        cx_ndc = 0.5 * (min_x + max_x) - (FRAME_OFFSET_X * 2.0)
        cy_ndc = 0.5 * (min_y + max_y) - (FRAME_OFFSET_Y * 2.0)
        avg_depth = max(dist, 0.5)
        tx += cx_ndc * avg_depth * tan_half * 0.65
        ty += cy_ndc * avg_depth * tan_half * 0.65

        # Scale distance to match desired frame fill
        if max_span > 1e-6:
            dist *= max_span / target_span

    final_target = right * tx + up * ty + view_dir * tz
    cam_obj.location = final_target + view_dir * dist
    _orient_towards(cam_obj, final_target)


def _composite_solid_bg_and_save(src_rgba_png: str, dst_png: str, bg_hex: str) -> None:
    """Alpha-composite rendered RGBA PNG over an exact flat sRGB hex color without AgX shift."""
    bg_r, bg_g, bg_b = _hex_to_rgb01(bg_hex)

    img = bpy.data.images.load(src_rgba_png, check_existing=False)
    try:
        # Non-Color ensures Blender exposes raw stored sRGB PNG byte values as [0..1]
        img.colorspace_settings.name = "Non-Color"
        w, h = img.size[0], img.size[1]
        pixels = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(pixels)
        rgba = pixels.reshape((h, w, 4))

        alpha = rgba[:, :, 3:4]
        bg = np.array([bg_r, bg_g, bg_b], dtype=np.float32).reshape((1, 1, 3))
        out_rgb = rgba[:, :, :3] * alpha + bg * (1.0 - alpha)
        out_rgba = np.empty_like(rgba)
        out_rgba[:, :, :3] = np.clip(out_rgb, 0.0, 1.0)
        out_rgba[:, :, 3] = 1.0

        out_img = bpy.data.images.new("_TS2_PortraitOut", width=w, height=h, alpha=False)
        try:
            out_img.colorspace_settings.name = "Non-Color"
            out_img.pixels.foreach_set(out_rgba.ravel())
            out_img.filepath_raw = dst_png
            out_img.file_format = "PNG"

            # Save directly with Raw color management so #2E3238 stays byte-for-byte exact
            scene = bpy.context.scene
            prev_vt = scene.view_settings.view_transform
            prev_look = scene.view_settings.look
            prev_exp = scene.view_settings.exposure
            prev_cm = scene.render.image_settings.color_mode
            try:
                scene.view_settings.view_transform = "Raw"
                scene.view_settings.look = "None"
                scene.view_settings.exposure = 0.0
                scene.render.image_settings.color_mode = "RGB"
                out_img.save_render(filepath=dst_png, scene=scene)
            finally:
                scene.view_settings.view_transform = prev_vt
                scene.view_settings.look = prev_look
                scene.view_settings.exposure = prev_exp
                scene.render.image_settings.color_mode = prev_cm
        finally:
            bpy.data.images.remove(out_img)
    finally:
        bpy.data.images.remove(img)


def _cleanup_collection(col) -> None:
    if col is None:
        return
    for obj in list(col.objects):
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and data.users == 0:
            if isinstance(data, bpy.types.Mesh):
                bpy.data.meshes.remove(data)
            elif isinstance(data, bpy.types.Camera):
                bpy.data.cameras.remove(data)
            elif isinstance(data, bpy.types.Light):
                bpy.data.lights.remove(data)
    bpy.data.collections.remove(col)


# ==============================================================================
# BOSS ASSEMBLERS (reuses build_boss_*.py directly without altering them)
# ==============================================================================
def _assemble_skycarrier(col):
    import build_boss_skycarrier as mod

    hull, sockets = mod.build_skycarrier_hull(col)
    turret, _ = mod.build_skycarrier_turret(col)
    return mod.make_assembled_preview_copy(hull, turret, sockets, col)


def _assemble_obelisk(col):
    import build_boss_obelisk as mod

    core, orbit_z = mod.build_obelisk_core(col)
    petal = mod.build_obelisk_petal(col)
    return mod.make_assembled_preview_copy(core, petal, orbit_radius=3.05, orbit_z=orbit_z, petal_count=6, collection=col)


def _assemble_leviathan(col):
    import build_boss_leviathan as mod

    hull, orbit_z = mod.build_polar_leviathan_hull(col)
    shield = mod.build_polar_leviathan_shield(col)
    return mod.make_assembled_preview_copy(hull, shield, orbit_radius=3.55, orbit_z=orbit_z, count=6, collection=col)


def _assemble_swarmmother(col):
    import build_boss_swarmmother as mod

    hull, sockets = mod.build_swarm_mother_hull(col)
    tentacle, _ = mod.build_swarm_mother_tentacle(col)
    return mod.make_assembled_preview_copy(hull, tentacle, sockets, col)


def _assemble_architect(col):
    import build_boss_architect as mod

    center, equator_z = mod.build_architect_center(col)
    ring = mod.build_architect_ring(col)
    cannon, _ = mod.build_architect_orbital_cannon(col)
    return mod.make_assembled_preview_copy(
        center, ring, cannon, equator_z=equator_z, orbit_radius=3.90, cannon_count=4, collection=col
    )


BOSS_SPECS = [
    ("Boss_SkyCarrier", "Portrait_Boss_SkyCarrier.png", _assemble_skycarrier),
    ("Boss_ObeliskRavager", "Portrait_Boss_ObeliskRavager.png", _assemble_obelisk),
    ("Boss_PolarLeviathan", "Portrait_Boss_PolarLeviathan.png", _assemble_leviathan),
    ("Boss_SwarmMother", "Portrait_Boss_SwarmMother.png", _assemble_swarmmother),
    ("Boss_ArchitectCore", "Portrait_Boss_ArchitectCore.png", _assemble_architect),
]


# ==============================================================================
# MAIN
# ==============================================================================
def render_boss_portrait(boss_id: str, out_filename: str, assembler_fn) -> str:
    scene = bpy.context.scene
    _configure_scene(scene)

    existing = bpy.data.collections.get(TEMP_COLLECTION_NAME)
    if existing is not None:
        _cleanup_collection(existing)

    col = bpy.data.collections.new(TEMP_COLLECTION_NAME)
    scene.collection.children.link(col)

    tmp_dir = tempfile.mkdtemp(prefix="ts2_boss_portrait_")
    tmp_rgba = os.path.join(tmp_dir, f"{boss_id}_rgba.png")
    out_path = os.path.join(OUTPUT_DIR, out_filename)

    try:
        assembled_obj = assembler_fn(col)
        bpy.context.view_layer.update()

        overrides = PER_BOSS_OVERRIDES.get(boss_id, {})
        az_deg = float(overrides.get("azimuth_deg", CAMERA_AZIMUTH_DEG))
        el_deg = float(overrides.get("elevation_deg", CAMERA_ELEVATION_DEG))
        lens_mm = float(overrides.get("lens_mm", CAMERA_LENS_MM))
        frame_fill = float(overrides.get("frame_fill", FRAME_FILL))

        cam_data = bpy.data.cameras.new("_TS2_PortraitCam")
        cam_obj = bpy.data.objects.new("_TS2_PortraitCam", cam_data)
        col.objects.link(cam_obj)
        scene.camera = cam_obj

        _frame_camera_exact(cam_obj, assembled_obj, az_deg, el_deg, lens_mm, frame_fill)
        lights = _setup_lighting(col, az_deg)

        _hide_all_except({assembled_obj, cam_obj, *lights})
        bpy.context.view_layer.update()

        os.makedirs(OUTPUT_DIR, exist_ok=True)
        if TRANSPARENT_BG:
            scene.render.filepath = out_path
            bpy.ops.render.render(write_still=True)
        else:
            scene.render.filepath = tmp_rgba
            bpy.ops.render.render(write_still=True)
            _composite_solid_bg_and_save(tmp_rgba, out_path, BG_COLOR_HEX)

        size_bytes = os.path.getsize(out_path) if os.path.isfile(out_path) else 0
        print(f"[PORTRAIT OK] {boss_id} -> {out_path} ({size_bytes} bytes)")
        return out_path
    finally:
        scene.camera = None
        _cleanup_collection(col)
        if os.path.isfile(tmp_rgba):
            os.remove(tmp_rgba)
        if os.path.isdir(tmp_dir):
            os.rmdir(tmp_dir)


def main() -> None:
    _ensure_assets_blend_loaded()
    os.makedirs(OUTPUT_DIR, exist_ok=True)

    rendered = []
    for boss_id, out_filename, assembler_fn in BOSS_SPECS:
        rendered.append(render_boss_portrait(boss_id, out_filename, assembler_fn))

    print(f"[DONE] Rendered {len(rendered)}/{len(BOSS_SPECS)} boss portraits into: {OUTPUT_DIR}")


if __name__ == "__main__":
    main()
