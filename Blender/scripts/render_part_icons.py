"""Batch-render 256x256 RGBA PNG icons of all 35 TS2 tank parts via headless Blender 5.3 CLI.

Usage:
    "C:\\Program Files\\Blender Foundation\\Blender 5.3\\blender.exe" --background --python Blender/scripts/render_part_icons.py

Reuses the studio lighting, EEVEE settings, AgX color management, exact perspective
auto-framing, and Mat_MasterPalette from Blender/TS2_Assets.blend (read-only),
matching Blender/scripts/render_boss_portraits.py.

Outputs:
    - Tank Survivors 2/Assets/Resources/Icons/Parts/<PartName>.png  (35 RGBA PNGs, 256x256)
    - Blender/Previews/part_icons_preview.png                       (contact sheet with labels)
"""

import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

# ==============================================================================
# QUICK TWEAK PARAMETERS
# ==============================================================================
OUTPUT_SIZE = 256                # Квадратное разрешение иконки PNG (px)
FRAME_FILL = 0.78                # Доля кадра (0.78 -> ~11% отступа с каждой стороны)
FRAME_OFFSET_X = 0.0
FRAME_OFFSET_Y = 0.0

# Единый фиксированный ракурс для каждого типа детали (вперед = -Y, вверх = +Z)
CATEGORY_CAMERA = {
    "Hulls": {
        "azimuth_deg": 38.0,     # Изометрия 3/4 сверху-спереди
        "elevation_deg": 30.0,
        "lens_mm": 50.0,
        "frame_fill": FRAME_FILL,
    },
    "Turrets": {
        "azimuth_deg": 36.0,     # 3/4 чуть ниже: читаются профиль и верхние детали
        "elevation_deg": 22.0,
        "lens_mm": 52.0,
        "frame_fill": FRAME_FILL,
    },
    "Weapons": {
        "azimuth_deg": 56.0,     # 3/4 сбоку-спереди по диагонали: ствол, дуло, силуэт
        "elevation_deg": 16.0,
        "lens_mm": 55.0,
        "frame_fill": FRAME_FILL,
    },
}

# Студийный контрастный свет (key + rim + fill, относительно направления камеры)
KEY_LIGHT_ENERGY = 3.8
KEY_LIGHT_COLOR = (1.00, 0.96, 0.90)
KEY_LIGHT_AZIMUTH_OFFSET_DEG = -42.0
KEY_LIGHT_ELEVATION_DEG = 46.0

RIM_LIGHT_ENERGY = 2.8
RIM_LIGHT_COLOR = (0.64, 0.86, 1.00)
RIM_LIGHT_AZIMUTH_OFFSET_DEG = 148.0
RIM_LIGHT_ELEVATION_DEG = 28.0

FILL_LIGHT_ENERGY = 0.72
FILL_LIGHT_COLOR = (0.58, 0.68, 0.88)
FILL_LIGHT_AZIMUTH_OFFSET_DEG = 68.0
FILL_LIGHT_ELEVATION_DEG = 12.0

WORLD_AMBIENT_COLOR = (0.18, 0.21, 0.27, 1.0)
WORLD_AMBIENT_STRENGTH = 0.35

# Рендер и цветокоррекция (идентично render_boss_portraits.py)
RENDER_SAMPLES = 48
VIEW_TRANSFORM = "AgX"
VIEW_LOOK = "AgX - Medium High Contrast"
EXPOSURE = 0.0

# Контакт-лист
SHEET_COLS = 7
SHEET_PAD = 18
SHEET_LABEL_H = 30
SHEET_HEADER_H = 44
SHEET_BG_RGB = (40, 44, 52)          # Тёмно-серый фон #282C34
SHEET_CELL_BG_RGB = (52, 57, 67)     # Чуть светлее для читаемости границ
SHEET_BORDER_RGB = (74, 82, 96)
SHEET_TEXT_RGB = (232, 236, 244)
SHEET_MUTED_RGB = (158, 170, 188)

# ==============================================================================
# PATHS
# ==============================================================================
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(SCRIPT_DIR)
ROOT_DIR = os.path.dirname(BLENDER_DIR)
BLEND_PATH = os.path.join(BLENDER_DIR, "TS2_Assets.blend")
MODELS_ROOT = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank")
OUTPUT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Resources", "Icons", "Parts")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "part_icons_preview.png")
TEMP_COLLECTION_NAME = "_TS2_PartIconTemp"
MASTER_MATERIAL_NAME = "Mat_MasterPalette"

CATEGORIES = [
    ("Hulls", os.path.join(MODELS_ROOT, "Hulls")),
    ("Turrets", os.path.join(MODELS_ROOT, "Turrets")),
    ("Weapons", os.path.join(MODELS_ROOT, "Weapons")),
]

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)


# ==============================================================================
# BITMAP FONT (5x7 uppercase ASCII) for contact sheet labels without PIL
# ==============================================================================
_FONT_5X7 = {
    "A": ["01110", "10001", "10001", "11111", "10001", "10001", "10001"],
    "B": ["11110", "10001", "10001", "11110", "10001", "10001", "11110"],
    "C": ["01111", "10000", "10000", "10000", "10000", "10000", "01111"],
    "D": ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
    "E": ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
    "F": ["11111", "10000", "10000", "11110", "10000", "10000", "10000"],
    "G": ["01111", "10000", "10000", "10111", "10001", "10001", "01111"],
    "H": ["10001", "10001", "10001", "11111", "10001", "10001", "10001"],
    "I": ["11111", "00100", "00100", "00100", "00100", "00100", "11111"],
    "J": ["00111", "00010", "00010", "00010", "10010", "10010", "01100"],
    "K": ["10001", "10010", "10100", "11000", "10100", "10010", "10001"],
    "L": ["10000", "10000", "10000", "10000", "10000", "10000", "11111"],
    "M": ["10001", "11011", "10101", "10101", "10001", "10001", "10001"],
    "N": ["10001", "11001", "10101", "10011", "10001", "10001", "10001"],
    "O": ["01110", "10001", "10001", "10001", "10001", "10001", "01110"],
    "P": ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
    "Q": ["01110", "10001", "10001", "10001", "10101", "10010", "01101"],
    "R": ["11110", "10001", "10001", "11110", "10100", "10010", "10001"],
    "S": ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
    "T": ["11111", "00100", "00100", "00100", "00100", "00100", "00100"],
    "U": ["10001", "10001", "10001", "10001", "10001", "10001", "01110"],
    "V": ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
    "W": ["10001", "10001", "10001", "10101", "10101", "11011", "10001"],
    "X": ["10001", "10001", "01010", "00100", "01010", "10001", "10001"],
    "Y": ["10001", "10001", "01010", "00100", "00100", "00100", "00100"],
    "Z": ["11111", "00001", "00010", "00100", "01000", "10000", "11111"],
    "0": ["01110", "10011", "10101", "10101", "11001", "10001", "01110"],
    "1": ["00100", "01100", "00100", "00100", "00100", "00100", "01110"],
    "2": ["01110", "10001", "00001", "00110", "01000", "10000", "11111"],
    "3": ["11110", "00001", "00001", "01110", "00001", "00001", "11110"],
    "4": ["00010", "00110", "01010", "10010", "11111", "00010", "00010"],
    "5": ["11111", "10000", "11110", "00001", "00001", "10001", "01110"],
    "6": ["01110", "10000", "11110", "10001", "10001", "10001", "01110"],
    "7": ["11111", "00001", "00010", "00100", "01000", "01000", "01000"],
    "8": ["01110", "10001", "10001", "01110", "10001", "10001", "01110"],
    "9": ["01110", "10001", "10001", "01111", "00001", "00001", "01110"],
    "_": ["00000", "00000", "00000", "00000", "00000", "00000", "11111"],
    "-": ["00000", "00000", "00000", "11111", "00000", "00000", "00000"],
    ".": ["00000", "00000", "00000", "00000", "00000", "00100", "00100"],
    ":": ["00000", "00100", "00100", "00000", "00100", "00100", "00000"],
    "/": ["00001", "00010", "00010", "00100", "01000", "01000", "10000"],
    "(": ["00010", "00100", "01000", "01000", "01000", "00100", "00010"],
    ")": ["01000", "00100", "00010", "00010", "00010", "00100", "01000"],
    " ": ["00000", "00000", "00000", "00000", "00000", "00000", "00000"],
}


def _draw_text_top_down(canvas: np.ndarray, text: str, x0: int, y0: int, color_rgb, scale: int = 2) -> None:
    """Draw bitmap text into a top-down HxWx3 uint8 array."""
    h, w, _ = canvas.shape
    cx = x0
    for ch in text.upper():
        glyph = _FONT_5X7.get(ch, _FONT_5X7[" "])
        for ry, row in enumerate(glyph):
            for rx, bit in enumerate(row):
                if bit == "1":
                    py0 = y0 + ry * scale
                    px0 = cx + rx * scale
                    py1 = min(h, py0 + scale)
                    px1 = min(w, px0 + scale)
                    if py0 >= 0 and px0 >= 0 and py0 < h and px0 < w:
                        canvas[py0:py1, px0:px1] = color_rgb
        cx += 6 * scale


# ==============================================================================
# HELPERS (reused from render_boss_portraits.py)
# ==============================================================================
def _direction_from_angles(azimuth_deg: float, elevation_deg: float) -> Vector:
    """Unit vector pointing from origin toward camera/light (azimuth 0 = front -Y, + = +X)."""
    az = math.radians(azimuth_deg)
    el = math.radians(elevation_deg)
    ce = math.cos(el)
    return Vector((math.sin(az) * ce, -math.cos(az) * ce, math.sin(el))).normalized()


def _orient_towards(obj, target: Vector) -> None:
    direction = target - obj.location
    obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _ensure_assets_blend_loaded():
    """Open TS2_Assets.blend read-only and return Mat_MasterPalette."""
    if bpy.data.materials.get(MASTER_MATERIAL_NAME) is None:
        if not os.path.isfile(BLEND_PATH):
            raise FileNotFoundError(f"Assets blend file not found: {BLEND_PATH}")
        bpy.ops.wm.open_mainfile(filepath=BLEND_PATH)
    mat = bpy.data.materials.get(MASTER_MATERIAL_NAME)
    if mat is None:
        raise ValueError(f"Material '{MASTER_MATERIAL_NAME}' not found after loading TS2_Assets.blend")
    return mat


def _configure_scene(scene) -> None:
    """Configure EEVEE, 256x256 transparent RGBA PNG output, and AgX color management."""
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

    if scene.world is None:
        scene.world = bpy.data.worlds.new("_TS2_PartIconWorld")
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
        keep = obj in keep_objs
        obj.hide_render = not keep
        obj.hide_viewport = not keep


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
    return [
        _create_sun_light(
            "_TS2_IconKeyLight",
            collection,
            _direction_from_angles(cam_azimuth_deg + KEY_LIGHT_AZIMUTH_OFFSET_DEG, KEY_LIGHT_ELEVATION_DEG),
            KEY_LIGHT_ENERGY,
            KEY_LIGHT_COLOR,
            angle_deg=0.6,
        ),
        _create_sun_light(
            "_TS2_IconRimLight",
            collection,
            _direction_from_angles(cam_azimuth_deg + RIM_LIGHT_AZIMUTH_OFFSET_DEG, RIM_LIGHT_ELEVATION_DEG),
            RIM_LIGHT_ENERGY,
            RIM_LIGHT_COLOR,
            angle_deg=1.0,
        ),
        _create_sun_light(
            "_TS2_IconFillLight",
            collection,
            _direction_from_angles(cam_azimuth_deg + FILL_LIGHT_AZIMUTH_OFFSET_DEG, FILL_LIGHT_ELEVATION_DEG),
            FILL_LIGHT_ENERGY,
            FILL_LIGHT_COLOR,
            angle_deg=3.0,
        ),
    ]


def _frame_camera_exact(cam_obj, mesh_objs: list, azimuth_deg: float, elevation_deg: float, lens_mm: float, frame_fill: float) -> None:
    """Auto-frame camera using exact perspective projection of all MESH vertices only."""
    cam_data = cam_obj.data
    cam_data.type = "PERSP"
    cam_data.sensor_fit = "AUTO"
    cam_data.sensor_width = 36.0
    cam_data.lens = lens_mm
    cam_data.clip_start = 0.05
    cam_data.clip_end = 500.0

    tan_half = (cam_data.sensor_width * 0.5) / lens_mm

    verts = []
    for obj in mesh_objs:
        mw = obj.matrix_world
        verts.extend(mw @ v.co for v in obj.data.vertices)
    if not verts:
        raise ValueError("No vertices found in imported MESH objects")

    xs = [v.x for v in verts]
    ys = [v.y for v in verts]
    zs = [v.z for v in verts]
    target = Vector((0.5 * (min(xs) + max(xs)), 0.5 * (min(ys) + max(ys)), 0.5 * (min(zs) + max(zs))))

    view_dir = _direction_from_angles(azimuth_deg, elevation_deg)
    world_up = Vector((0.0, 0.0, 1.0))
    right = world_up.cross(view_dir).normalized()
    up = view_dir.cross(right).normalized()

    coords = np.array([[v.dot(right), v.dot(up), v.dot(view_dir)] for v in verts], dtype=np.float64)

    tx, ty, tz = target.dot(right), target.dot(up), target.dot(view_dir)
    dist = 12.0

    for _ in range(12):
        rel_x = coords[:, 0] - tx
        rel_y = coords[:, 1] - ty
        depth = np.maximum((tz + dist) - coords[:, 2], 0.01)

        ndc_x = rel_x / (depth * tan_half)
        ndc_y = rel_y / (depth * tan_half)

        min_x, max_x = float(ndc_x.min()), float(ndc_x.max())
        min_y, max_y = float(ndc_y.min()), float(ndc_y.max())

        span_x = max_x - min_x
        span_y = max_y - min_y
        max_span = max(span_x, span_y)
        target_span = 2.0 * frame_fill

        cx_ndc = 0.5 * (min_x + max_x) - (FRAME_OFFSET_X * 2.0)
        cy_ndc = 0.5 * (min_y + max_y) - (FRAME_OFFSET_Y * 2.0)
        avg_depth = max(dist, 0.5)
        tx += cx_ndc * avg_depth * tan_half * 0.65
        ty += cy_ndc * avg_depth * tan_half * 0.65

        if max_span > 1e-6:
            dist *= max_span / target_span

    final_target = right * tx + up * ty + view_dir * tz
    cam_obj.location = final_target + view_dir * dist
    _orient_towards(cam_obj, final_target)


def _apply_master_material_and_flat_shading(mesh_objs: list, master_mat) -> None:
    """Force Mat_MasterPalette on all material slots and enforce Shade Flat with clean normals."""
    for obj in mesh_objs:
        mesh = obj.data
        mesh.materials.clear()
        mesh.materials.append(master_mat)
        for poly in mesh.polygons:
            poly.material_index = 0
            poly.use_smooth = False
        # Clear any imported custom split normals that can cause dark shading artifacts
        if hasattr(mesh, "has_custom_normals") and mesh.has_custom_normals:
            prev_active = bpy.context.view_layer.objects.active
            bpy.context.view_layer.objects.active = obj
            try:
                bpy.ops.mesh.customdata_custom_splitnormals_clear()
            except Exception:
                pass
            bpy.context.view_layer.objects.active = prev_active
        mesh.update()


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


def _import_fbx_into_collection(fbx_path: str, col):
    """Import FBX and move newly created objects into col; return (mesh_objs, all_new_objs)."""
    before_objs = set(bpy.data.objects)
    before_mats = set(bpy.data.materials)

    bpy.ops.import_scene.fbx(filepath=fbx_path, use_custom_normals=False)

    new_objs = [o for o in bpy.data.objects if o not in before_objs]
    for obj in new_objs:
        for c in list(obj.users_collection):
            c.objects.unlink(obj)
        col.objects.link(obj)

    mesh_objs = [o for o in new_objs if o.type == "MESH" and len(o.data.vertices) > 0]
    new_mats = [m for m in bpy.data.materials if m not in before_mats]
    return mesh_objs, new_objs, new_mats


def _purge_unused_materials(candidates: list) -> None:
    for mat in candidates:
        if mat is not None and mat.name != MASTER_MATERIAL_NAME and mat.users == 0:
            bpy.data.materials.remove(mat)


def render_part_icon(category: str, fbx_path: str, master_mat) -> tuple[str, int]:
    """Render a single tank part FBX to a 256x256 RGBA PNG icon."""
    part_name = os.path.splitext(os.path.basename(fbx_path))[0]
    out_path = os.path.join(OUTPUT_DIR, f"{part_name}.png")

    scene = bpy.context.scene
    _configure_scene(scene)

    existing = bpy.data.collections.get(TEMP_COLLECTION_NAME)
    if existing is not None:
        _cleanup_collection(existing)

    col = bpy.data.collections.new(TEMP_COLLECTION_NAME)
    scene.collection.children.link(col)

    imported_mats = []
    try:
        mesh_objs, all_new_objs, imported_mats = _import_fbx_into_collection(fbx_path, col)
        if not mesh_objs:
            raise ValueError(f"No MESH objects found in {fbx_path}")

        _apply_master_material_and_flat_shading(mesh_objs, master_mat)
        bpy.context.view_layer.update()

        cam_cfg = CATEGORY_CAMERA[category]
        cam_data = bpy.data.cameras.new("_TS2_IconCam")
        cam_obj = bpy.data.objects.new("_TS2_IconCam", cam_data)
        col.objects.link(cam_obj)
        scene.camera = cam_obj

        _frame_camera_exact(
            cam_obj,
            mesh_objs,
            cam_cfg["azimuth_deg"],
            cam_cfg["elevation_deg"],
            cam_cfg["lens_mm"],
            cam_cfg["frame_fill"],
        )
        lights = _setup_lighting(col, cam_cfg["azimuth_deg"])

        # Exclude EMPTY sockets and any pre-existing scene objects from render
        _hide_all_except({*mesh_objs, cam_obj, *lights})
        bpy.context.view_layer.update()

        os.makedirs(OUTPUT_DIR, exist_ok=True)
        scene.render.filepath = out_path
        bpy.ops.render.render(write_still=True)

        size_bytes = os.path.getsize(out_path) if os.path.isfile(out_path) else 0
        print(f"[ICON OK] {category:7s} | {part_name:24s} -> {size_bytes:7d} bytes (meshes={len(mesh_objs)})")
        return out_path, size_bytes
    finally:
        scene.camera = None
        _cleanup_collection(col)
        _purge_unused_materials(imported_mats)


def build_contact_sheet(entries: list[tuple[str, str, str]], out_path: str) -> None:
    """Build a labeled dark-gray contact sheet PNG from rendered RGBA part icons."""
    count = len(entries)
    if count == 0:
        return

    cols = SHEET_COLS
    rows = math.ceil(count / cols)
    cell_w = OUTPUT_SIZE
    cell_h = OUTPUT_SIZE + SHEET_LABEL_H
    sheet_w = SHEET_PAD + cols * (cell_w + SHEET_PAD)
    sheet_h = SHEET_HEADER_H + SHEET_PAD + rows * (cell_h + SHEET_PAD)

    canvas = np.empty((sheet_h, sheet_w, 3), dtype=np.uint8)
    canvas[:, :] = SHEET_BG_RGB

    header = f"TS2 TANK PART ICONS ({count}) - 256X256 RGBA - MAT_MASTERPALETTE"
    _draw_text_top_down(canvas, header, SHEET_PAD, 15, SHEET_TEXT_RGB, scale=2)

    for idx, (category, part_name, png_path) in enumerate(entries):
        row = idx // cols
        col = idx % cols
        x0 = SHEET_PAD + col * (cell_w + SHEET_PAD)
        y0 = SHEET_HEADER_H + SHEET_PAD + row * (cell_h + SHEET_PAD)

        # Cell background + subtle 1px border
        canvas[y0 : y0 + OUTPUT_SIZE, x0 : x0 + cell_w] = SHEET_CELL_BG_RGB
        canvas[y0 : y0 + 1, x0 : x0 + cell_w] = SHEET_BORDER_RGB
        canvas[y0 + OUTPUT_SIZE - 1 : y0 + OUTPUT_SIZE, x0 : x0 + cell_w] = SHEET_BORDER_RGB
        canvas[y0 : y0 + OUTPUT_SIZE, x0 : x0 + 1] = SHEET_BORDER_RGB
        canvas[y0 : y0 + OUTPUT_SIZE, x0 + cell_w - 1 : x0 + cell_w] = SHEET_BORDER_RGB

        img = bpy.data.images.load(png_path, check_existing=False)
        try:
            img.colorspace_settings.name = "Non-Color"
            w, h = img.size[0], img.size[1]
            px = np.empty(w * h * 4, dtype=np.float32)
            img.pixels.foreach_get(px)
            # Blender image pixels are bottom-up; flip vertically for top-down canvas
            rgba = px.reshape((h, w, 4))[::-1]
            alpha = rgba[:, :, 3:4]
            fg = rgba[:, :, :3] * 255.0
            bg = canvas[y0 : y0 + h, x0 : x0 + w].astype(np.float32)
            comp = np.clip(fg * alpha + bg * (1.0 - alpha), 0.0, 255.0).astype(np.uint8)
            canvas[y0 : y0 + h, x0 : x0 + w] = comp
        finally:
            bpy.data.images.remove(img)

        # Label centered below icon
        label = part_name
        scale = 1 if len(label) * 12 > cell_w else 2
        char_w = 6 * scale
        text_w = len(label) * char_w
        tx = x0 + max(0, (cell_w - text_w) // 2)
        ty = y0 + OUTPUT_SIZE + (9 if scale == 2 else 12)
        _draw_text_top_down(canvas, label, tx, ty, SHEET_TEXT_RGB, scale=scale)

        # Small category tag top-left inside cell
        cat_tag = category[:-1] if category.endswith("s") else category
        _draw_text_top_down(canvas, cat_tag, x0 + 8, y0 + 8, SHEET_MUTED_RGB, scale=1)

    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    # Flip back to bottom-up RGBA float32 for Blender image saving with Raw view transform
    out_rgba = np.empty((sheet_h, sheet_w, 4), dtype=np.float32)
    out_rgba[:, :, :3] = canvas[::-1].astype(np.float32) / 255.0
    out_rgba[:, :, 3] = 1.0

    out_img = bpy.data.images.new("_TS2_PartIconsSheet", width=sheet_w, height=sheet_h, alpha=False)
    try:
        out_img.colorspace_settings.name = "Non-Color"
        out_img.pixels.foreach_set(out_rgba.ravel())
        out_img.filepath_raw = out_path
        out_img.file_format = "PNG"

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
            out_img.save_render(filepath=out_path, scene=scene)
        finally:
            scene.view_settings.view_transform = prev_vt
            scene.view_settings.look = prev_look
            scene.view_settings.exposure = prev_exp
            scene.render.image_settings.color_mode = prev_cm
    finally:
        bpy.data.images.remove(out_img)

    print(f"[SHEET OK] Contact sheet -> {out_path} ({sheet_w}x{sheet_h}, {os.path.getsize(out_path)} bytes)")


def main() -> None:
    master_mat = _ensure_assets_blend_loaded()
    os.makedirs(OUTPUT_DIR, exist_ok=True)

    counts = {}
    total_bytes = 0
    entries = []

    for category, folder in CATEGORIES:
        if not os.path.isdir(folder):
            raise FileNotFoundError(f"Model directory not found: {folder}")
        fbx_files = sorted(
            os.path.join(folder, f)
            for f in os.listdir(folder)
            if f.lower().endswith(".fbx")
        )
        counts[category] = len(fbx_files)
        for fbx_path in fbx_files:
            part_name = os.path.splitext(os.path.basename(fbx_path))[0]
            out_path, size_bytes = render_part_icon(category, fbx_path, master_mat)
            total_bytes += size_bytes
            entries.append((category, part_name, out_path))

    build_contact_sheet(entries, PREVIEW_PATH)

    print(
        f"[DONE] Rendered {len(entries)} icons "
        f"(Hulls={counts.get('Hulls', 0)}, Turrets={counts.get('Turrets', 0)}, Weapons={counts.get('Weapons', 0)}), "
        f"total={total_bytes} bytes ({total_bytes / 1024.0:.1f} KB) -> {OUTPUT_DIR}"
    )


if __name__ == "__main__":
    main()
