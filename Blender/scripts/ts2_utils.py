"""Reusable Blender utilities for Tank Survivors 2 (TS2) asset generation."""

import math
import os
import tempfile
import bpy
import bmesh
from mathutils import Vector

PALETTE_UV = {
    "Mat_MasterPalette": {
        "player_sand_light": (0.0625, 0.9375),
        "player_sand_base": (0.1875, 0.9375),
        "player_sand_shadow": (0.3125, 0.9375),
        "player_steel_light": (0.0625, 0.8125),
        "player_steel_base": (0.1875, 0.8125),
        "player_steel_shadow": (0.3125, 0.8125),
        "enemy_highlight": (0.5625, 0.3125),
        "enemy_base": (0.0625, 0.3125),
        "enemy_shadow": (0.1875, 0.3125),
        "enemy_slate": (0.8125, 0.3125),
        "enemy_dreadnought": (0.6875, 0.3125),
        "enemy_frame": (0.4375, 0.3125),
        "black": (0.9375, 0.3125),
        "dark_steel": (0.4375, 0.8125),
        "dark_steel_deep": (0.6875, 0.8125),
        "accent_orange_gold": (0.9375, 0.9375),
        "accent_bronze": (0.8125, 0.8125),
        "glow_red": (0.0625, 0.1875),
        "glow_orange": (0.1875, 0.1875),
        "glow_cyan": (0.3125, 0.1875),
        "glow_blue": (0.4375, 0.1875),
        "glow_magenta": (0.5625, 0.1875),
        "glow_purple": (0.6875, 0.1875),
        "glow_lime": (0.8125, 0.1875),
        "glow_ice_white": (0.9375, 0.1875),
        "rarity_common": (0.0625, 0.5625),
        "rarity_uncommon": (0.1875, 0.5625),
        "rarity_rare": (0.3125, 0.5625),
        "rarity_epic": (0.4375, 0.5625),
        "rarity_legendary": (0.5625, 0.5625),
        "rarity_mythic": (0.6875, 0.5625),
        "ground_sand": (0.0625, 0.0625),
        "ground_earth": (0.1875, 0.0625),
        "ground_stone_light": (0.3125, 0.0625),
        "ground_stone_dark": (0.4375, 0.0625),
        "ground_olive": (0.5625, 0.0625),
        "ground_mud": (0.6875, 0.0625),
    },
    "Mat_EnvPalette": {
        "concrete_light": (0.0625, 0.9375),
        "concrete_dark": (0.5625, 0.9375),
        "metal": (0.5625, 0.8125),
        "metal_light": (0.4375, 0.8125),
        "ochre": (0.6875, 0.9375),
        "red_mark": (0.9375, 0.9375),
        "rust": (0.6875, 0.8125),
        "bark_1": (0.5625, 0.3125),
        "bark_2": (0.3125, 0.1875),
        "bark_3": (0.5625, 0.1875),
        "foliage_dark": (0.4375, 0.3125),
        "foliage_olive": (0.6875, 0.3125),
        "grass_olive": (0.8125, 0.8125),
        "crimson_rock_light": (0.0625, 0.6875),
        "crimson_rock_dark": (0.4375, 0.6875),
        "crimson_glow_teal": (0.8125, 0.6875),
        "crimson_glow_purple": (0.9375, 0.6875),
        "arctic_snow": (0.0625, 0.5625),
        "arctic_ice_light": (0.1875, 0.5625),
        "arctic_ice_dark": (0.6875, 0.5625),
        "arctic_orange": (0.8125, 0.5625),
        "arctic_beacon_red": (0.9375, 0.5625),
        "hive_floor_light": (0.0625, 0.4375),
        "hive_floor_dark": (0.5625, 0.4375),
        "hive_glow_cyan": (0.6875, 0.4375),
        "hive_glow_purple": (0.8125, 0.4375),
        "hive_glow_amber": (0.9375, 0.4375),
        "swamp_mud_light": (0.0625, 0.3125),
        "swamp_mud_dark": (0.6875, 0.3125),
        "swamp_glow_toxic_1": (0.8125, 0.3125),
        "swamp_glow_toxic_2": (0.9375, 0.3125),
    },
}


def get_or_create_collection(name: str):
    """Return existing collection by name or create and link it to the active scene."""
    col = bpy.data.collections.get(name)
    if col is None:
        col = bpy.data.collections.new(name)
        bpy.context.scene.collection.children.link(col)
    return col


def clear_objects(names) -> None:
    """Safely remove objects by name and purge their orphan mesh data."""
    if isinstance(names, str):
        names = [names]
    for name in names:
        obj = bpy.data.objects.get(name)
        if obj is None:
            continue
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and data.users == 0 and isinstance(data, bpy.types.Mesh):
            bpy.data.meshes.remove(data)


def assign_palette_uv(
    obj,
    uv_coord: tuple[float, float],
    material_name: str = "Mat_MasterPalette",
    face_indices=None,
    only_selected: bool = False,
) -> None:
    """Assign palette material and collapse target polygon UVs to a single palette cell."""
    if obj.type != "MESH":
        raise TypeError(f"Expected MESH object, got {obj.type}")

    mat = bpy.data.materials.get(material_name)
    if mat is None:
        raise ValueError(f"Material '{material_name}' not found in blend file")

    mesh = obj.data
    mat_idx = next((i for i, m in enumerate(mesh.materials) if m == mat), None)
    if mat_idx is None:
        mesh.materials.append(mat)
        mat_idx = len(mesh.materials) - 1

    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")

    is_edit = obj.mode == "EDIT"
    bm = bmesh.from_edit_mesh(mesh) if is_edit else bmesh.new()
    if not is_edit:
        bm.from_mesh(mesh)

    uv_layer = bm.loops.layers.uv.verify()
    bm.faces.ensure_lookup_table()

    if face_indices is not None:
        idx_set = set(face_indices)
        target_faces = [f for f in bm.faces if f.index in idx_set]
    elif only_selected:
        target_faces = [f for f in bm.faces if f.select]
    else:
        target_faces = list(bm.faces)

    for face in target_faces:
        face.material_index = mat_idx
        for loop in face.loops:
            loop[uv_layer].uv = uv_coord

    if is_edit:
        bmesh.update_edit_mesh(mesh)
    else:
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()


def finalize_mesh(obj, pivot_mode: str = "hover", hover_height: float = 0.51) -> None:
    """Recalc normals, enforce flat shading, apply R/S transforms, and align local pivot."""
    if obj.type != "MESH":
        raise TypeError(f"Expected MESH object, got {obj.type}")
    if pivot_mode not in {"hover", "center", "ground"}:
        raise ValueError(f"Unsupported pivot_mode: {pivot_mode}")

    view_layer = bpy.context.view_layer
    prev_active = view_layer.objects.active
    prev_sel = list(bpy.context.selected_objects)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    view_layer.objects.active = obj
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

    mesh = obj.data
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    if bm.verts:
        xs = [v.co.x for v in bm.verts]
        ys = [v.co.y for v in bm.verts]
        zs = [v.co.z for v in bm.verts]
        cx = 0.5 * (min(xs) + max(xs))
        cy = 0.5 * (min(ys) + max(ys))
        if pivot_mode == "center":
            cz = 0.5 * (min(zs) + max(zs))
        elif pivot_mode == "ground":
            cz = min(zs)
        else:  # "hover"
            cz = min(zs) - hover_height

        offset = Vector((-cx, -cy, -cz))
        for v in bm.verts:
            v.co += offset

    for face in bm.faces:
        face.smooth = False

    bm.to_mesh(mesh)
    bm.free()
    mesh.update()
    obj.location = (0.0, 0.0, 0.0)

    bpy.ops.object.select_all(action="DESELECT")
    for s in prev_sel:
        if s.name in bpy.data.objects:
            s.select_set(True)
    if prev_active and prev_active.name in bpy.data.objects:
        view_layer.objects.active = prev_active


def export_clean_fbx(obj, filepath: str) -> None:
    """Export only the given mesh object to FBX without cameras, lights, or embedded textures."""
    out_dir = os.path.dirname(os.path.abspath(filepath))
    if out_dir:
        os.makedirs(out_dir, exist_ok=True)

    view_layer = bpy.context.view_layer
    prev_active = view_layer.objects.active
    prev_sel = list(bpy.context.selected_objects)

    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    view_layer.objects.active = obj

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH"},
        apply_scale_options="FBX_SCALE_ALL",
        embed_textures=False,
        path_mode="AUTO",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
    )

    bpy.ops.object.select_all(action="DESELECT")
    for s in prev_sel:
        if s.name in bpy.data.objects:
            s.select_set(True)
    if prev_active and prev_active.name in bpy.data.objects:
        view_layer.objects.active = prev_active


def _world_bbox(obj) -> tuple[Vector, Vector]:
    corners = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    min_v = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    max_v = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    return min_v, max_v


def _look_at(cam_obj, target: Vector) -> None:
    direction = target - cam_obj.location
    cam_obj.rotation_euler = direction.to_track_quat("-Z", "Y").to_euler()


def _combine_horizontal_png(left_path: str, right_path: str, out_path: str) -> None:
    img_l = bpy.data.images.load(left_path)
    img_r = bpy.data.images.load(right_path)
    w, h = img_l.size[0], img_l.size[1]
    px_l = list(img_l.pixels)
    px_r = list(img_r.pixels)

    combined = bpy.data.images.new("_TS2_PreviewCombined", width=w * 2, height=h, alpha=True)
    out_px = [0.0] * (w * 2 * h * 4)
    row_l = w * 4
    row_c = w * 2 * 4
    for y in range(h):
        src = y * row_l
        dst = y * row_c
        out_px[dst : dst + row_l] = px_l[src : src + row_l]
        out_px[dst + row_l : dst + row_c] = px_r[src : src + row_l]

    combined.pixels.foreach_set(out_px)
    combined.filepath_raw = out_path
    combined.file_format = "PNG"
    combined.save()

    bpy.data.images.remove(img_l)
    bpy.data.images.remove(img_r)
    bpy.data.images.remove(combined)


def render_comparison_preview(objects_list, ref_obj_name: str, out_png_path: str) -> None:
    """Place objects beside a reference mesh and render 45-deg top & 3/4 side views into one PNG."""
    ref_obj = bpy.data.objects.get(ref_obj_name)
    if ref_obj is None:
        raise ValueError(f"Reference object '{ref_obj_name}' not found")

    all_objs = [ref_obj] + [o for o in objects_list if o is not None and o != ref_obj]
    saved_locs = {o: o.location.copy() for o in all_objs}
    saved_hide = {o: o.hide_render for o in bpy.data.objects}

    scene = bpy.context.scene
    saved_cam = scene.camera
    saved_res = (scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage)
    saved_filepath = scene.render.filepath

    cam_data = bpy.data.cameras.new("_TS2_PreviewCam")
    cam_obj = bpy.data.objects.new("_TS2_PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)

    light_data = bpy.data.lights.new("_TS2_PreviewSun", type="SUN")
    light_data.energy = 3.0
    light_obj = bpy.data.objects.new("_TS2_PreviewSun", light_data)
    light_obj.rotation_euler = (math.radians(40), math.radians(15), math.radians(-35))
    scene.collection.objects.link(light_obj)

    tmp_dir = tempfile.mkdtemp(prefix="ts2_preview_")
    left_png = os.path.join(tmp_dir, "top45.png")
    right_png = os.path.join(tmp_dir, "side34.png")

    try:
        for o in bpy.data.objects:
            if o not in all_objs and o != light_obj:
                o.hide_render = True
        for o in all_objs:
            o.hide_render = False

        cursor_x = 0.0
        for o in all_objs:
            mn, mx = _world_bbox(o)
            width = max(mx.x - mn.x, 0.5)
            o.location = (cursor_x + width * 0.5, 0.0, o.location.z)
            cursor_x += width + 1.0

        bpy.context.view_layer.update()
        bounds = [_world_bbox(o) for o in all_objs]
        g_min = Vector((min(b[0].x for b in bounds), min(b[0].y for b in bounds), min(b[0].z for b in bounds)))
        g_max = Vector((max(b[1].x for b in bounds), max(b[1].y for b in bounds), max(b[1].z for b in bounds)))
        center = 0.5 * (g_min + g_max)
        span = max((g_max - g_min).length, 2.0)

        scene.camera = cam_obj
        scene.render.resolution_x = 640
        scene.render.resolution_y = 480
        scene.render.resolution_percentage = 100

        # View 1: 45 deg top-down
        cam_obj.location = center + Vector((0.0, -span * 1.15, span * 1.15))
        _look_at(cam_obj, center)
        scene.render.filepath = left_png
        bpy.ops.render.render(write_still=True)

        # View 2: 3/4 side view
        cam_obj.location = center + Vector((span * 0.95, -span * 1.15, span * 0.45))
        _look_at(cam_obj, center)
        scene.render.filepath = right_png
        bpy.ops.render.render(write_still=True)

        out_dir = os.path.dirname(os.path.abspath(out_png_path))
        if out_dir:
            os.makedirs(out_dir, exist_ok=True)
        _combine_horizontal_png(left_png, right_png, out_png_path)
    finally:
        for o, loc in saved_locs.items():
            o.location = loc
        for o, hide in saved_hide.items():
            if o.name in bpy.data.objects:
                o.hide_render = hide
        scene.camera = saved_cam
        scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = saved_res
        scene.render.filepath = saved_filepath
        bpy.data.objects.remove(cam_obj, do_unlink=True)
        bpy.data.cameras.remove(cam_data)
        bpy.data.objects.remove(light_obj, do_unlink=True)
        bpy.data.lights.remove(light_data)
        for p in (left_png, right_png):
            if os.path.exists(p):
                os.remove(p)
        if os.path.isdir(tmp_dir):
            os.rmdir(tmp_dir)
