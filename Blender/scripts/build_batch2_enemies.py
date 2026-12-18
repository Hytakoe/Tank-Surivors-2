"""Generate Batch 2 enemies (Enemy_CrystalSniper, Enemy_CryoInterceptor) for Tank Survivors 2."""

import math
import os
import sys
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(SCRIPT_DIR)
ROOT_DIR = os.path.dirname(BLENDER_DIR)

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u

PAL = u.PALETTE_UV["Mat_MasterPalette"]
COLLECTION_NAME = "Stage3_Enemies"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Enemies")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "batch2_preview.png")
SAVE_BLEND = False  # Поставь True, если захочешь сохранить меши прямо в TS2_Assets.blend


def _signed_area_2d(pts):
    area = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area += x1 * y2 - x2 * y1
    return 0.5 * area


class MeshKit:
    """Builds layered hard-surface low-poly meshes with per-part bevels and palette UVs."""

    def __init__(self):
        self.bm = bmesh.new()
        self.uv_layer = self.bm.loops.layers.uv.verify()

    def _merge(self, sub_bm, uv_default, top_uv=None, bottom_uv=None):
        bmesh.ops.recalc_face_normals(sub_bm, faces=sub_bm.faces)
        sub_bm.verts.index_update()
        vmap = {v.index: self.bm.verts.new(v.co) for v in sub_bm.verts}

        for f in sub_bm.faces:
            try:
                nf = self.bm.faces.new([vmap[v.index] for v in f.verts])
            except ValueError:
                continue
            nf.smooth = False
            nz = f.normal.z
            if top_uv is not None and nz > 0.55:
                uv = top_uv
            elif bottom_uv is not None and nz < -0.55:
                uv = bottom_uv
            else:
                uv = uv_default
            for loop in nf.loops:
                loop[self.uv_layer].uv = uv
        sub_bm.free()

    def _bevel_all(self, sub_bm, amount):
        if amount and amount > 0.0 and sub_bm.edges:
            bmesh.ops.bevel(
                sub_bm,
                geom=list(sub_bm.edges),
                offset=amount,
                offset_type="OFFSET",
                segments=1,
                profile=0.5,
                affect="EDGES",
                clamp_overlap=True,
            )

    def add_prism(
        self,
        pts_2d,
        z0,
        z1,
        uv,
        bevel=0.02,
        top_scale=(1.0, 1.0),
        bottom_scale=(1.0, 1.0),
        top_offset=(0.0, 0.0),
        top_uv=None,
        bottom_uv=None,
        mirror_x=False,
    ):
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            pts = [(-x, y) for x, y in pts_2d] if flip else list(pts_2d)
            if _signed_area_2d(pts) < 0.0:
                pts.reverse()
            cx = sum(p[0] for p in pts) / len(pts)
            cy = sum(p[1] for p in pts) / len(pts)
            ox = -top_offset[0] if flip else top_offset[0]
            oy = top_offset[1]

            sub = bmesh.new()
            bot_v = [
                sub.verts.new((cx + (x - cx) * bottom_scale[0], cy + (y - cy) * bottom_scale[1], z0))
                for x, y in pts
            ]
            top_v = [
                sub.verts.new((cx + (x - cx) * top_scale[0] + ox, cy + (y - cy) * top_scale[1] + oy, z1))
                for x, y in pts
            ]
            n = len(pts)
            sub.faces.new(list(reversed(bot_v)))
            sub.faces.new(top_v)
            for i in range(n):
                j = (i + 1) % n
                sub.faces.new([bot_v[i], bot_v[j], top_v[j], top_v[i]])

            bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
            self._bevel_all(sub, bevel)
            self._merge(sub, uv, top_uv=top_uv, bottom_uv=bottom_uv)

    def add_box(
        self,
        center,
        size,
        uv,
        bevel=0.018,
        rot_deg=(0.0, 0.0, 0.0),
        taper_top=(1.0, 1.0),
        top_uv=None,
        mirror_x=False,
    ):
        sx, sy, sz = size
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            b_pts = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
            t_pts = [(-hx * taper_top[0], -hy * taper_top[1]),
                     (hx * taper_top[0], -hy * taper_top[1]),
                     (hx * taper_top[0], hy * taper_top[1]),
                     (-hx * taper_top[0], hy * taper_top[1])]
            bot_v = [sub.verts.new((x, y, -hz)) for x, y in b_pts]
            top_v = [sub.verts.new((x, y, hz)) for x, y in t_pts]
            sub.faces.new(list(reversed(bot_v)))
            sub.faces.new(top_v)
            for i in range(4):
                j = (i + 1) % 4
                sub.faces.new([bot_v[i], bot_v[j], top_v[j], top_v[i]])

            bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
            self._bevel_all(sub, bevel)

            rx, ry, rz = rot_deg
            if flip:
                ry, rz = -ry, -rz
            rot_m = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            xform = Matrix.Translation(loc) @ rot_m
            bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
            self._merge(sub, uv, top_uv=top_uv)

    def add_cylinder(
        self,
        center,
        radius,
        depth,
        segments,
        uv,
        axis="Z",
        rot_deg=(0.0, 0.0, 0.0),
        r_top=None,
        bevel=0.0,
        mirror_x=False,
    ):
        r2 = radius if r_top is None else r_top
        axis_rot = {
            "Z": (0.0, 0.0, 0.0),
            "Y": (90.0, 0.0, 0.0),
            "X": (0.0, 90.0, 0.0),
        }[axis]
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            bmesh.ops.create_cone(
                sub,
                cap_ends=True,
                cap_tris=False,
                segments=segments,
                radius1=radius,
                radius2=r2,
                depth=depth,
            )
            self._bevel_all(sub, bevel)

            rx = axis_rot[0] + rot_deg[0]
            ry = axis_rot[1] + (-rot_deg[1] if flip else rot_deg[1])
            rz = axis_rot[2] + (-rot_deg[2] if flip else rot_deg[2])
            rot_m = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv)

    def add_crystal_shard(self, base_pos, tip_pos, radius, segments=6, uv=None, mirror_x=False):
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            p0 = Vector((-base_pos[0] if flip else base_pos[0], base_pos[1], base_pos[2]))
            p1 = Vector((-tip_pos[0] if flip else tip_pos[0], tip_pos[1], tip_pos[2]))
            vec = p1 - p0
            length = vec.length
            if length < 1e-4:
                continue

            sub = bmesh.new()
            ring_z0 = 0.0
            ring_z1 = length * 0.72
            bot_ring = []
            mid_ring = []
            for i in range(segments):
                ang = 2.0 * math.pi * i / segments
                ca, sa = math.cos(ang), math.sin(ang)
                bot_ring.append(sub.verts.new((ca * radius * 0.85, sa * radius * 0.85, ring_z0)))
                mid_ring.append(sub.verts.new((ca * radius, sa * radius, ring_z1)))
            tip_v = sub.verts.new((0.0, 0.0, length))

            sub.faces.new(list(reversed(bot_ring)))
            for i in range(segments):
                j = (i + 1) % segments
                sub.faces.new([bot_ring[i], bot_ring[j], mid_ring[j], mid_ring[i]])
                sub.faces.new([mid_ring[i], mid_ring[j], tip_v])

            quat = Vector((0.0, 0.0, 1.0)).rotation_difference(vec.normalized())
            xform = Matrix.Translation(p0) @ quat.to_matrix().to_4x4()
            bmesh.ops.transform(sub, matrix=xform, verts=sub.verts)
            self._merge(sub, uv)

    def add_repulsor(self, x, y, z_bottom, radius, glow_uv, segments=10, mirror_x=False):
        self.add_cylinder((x, y, z_bottom + 0.028), radius, 0.056, segments, PAL["enemy_frame"], mirror_x=mirror_x)
        self.add_cylinder((x, y, z_bottom + 0.014), radius * 0.68, 0.030, segments, glow_uv, mirror_x=mirror_x)

    def build_object(self, name, collection, hover_height=0.50):
        u.clear_objects(name)
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()

        mat = bpy.data.materials.get("Mat_MasterPalette")
        if mat is None:
            raise ValueError("Material 'Mat_MasterPalette' not found in blend file.")
        mesh.materials.append(mat)
        mesh.update()

        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        u.finalize_mesh(obj, pivot_mode="hover", hover_height=hover_height)
        return obj


def build_crystal_sniper(collection):
    """Biome 2 (Crimson_Wasteland): elongated alien-tech hover blade with central crystal rail."""
    k = MeshKit()

    # 1. Нижние репульсоры (2 шт. вдоль киля)
    k.add_repulsor(0.0, -0.58, 0.50, 0.24, PAL["glow_cyan"], segments=10)
    k.add_repulsor(0.0, 0.62, 0.50, 0.28, PAL["glow_cyan"], segments=10)

    # 2. Тёмный силовой киль-подбрюшье
    keel_pts = [
        (-0.15, -1.32), (0.15, -1.32),
        (0.40, -0.35), (0.45, 0.85),
        (0.28, 1.24), (-0.28, 1.24),
        (-0.45, 0.85), (-0.40, -0.35),
    ]
    k.add_prism(
        keel_pts, 0.54, 0.72, PAL["enemy_frame"],
        bevel=0.018, bottom_scale=(0.86, 0.94), top_scale=(0.98, 0.98),
    )

    # 3. Основной многоуровневый корпус (задне-центральная броня)
    hull_pts = [
        (-0.30, -0.48), (0.30, -0.48),
        (0.52, 0.12), (0.48, 0.92),
        (0.26, 1.18), (-0.26, 1.18),
        (-0.48, 0.92), (-0.52, 0.12),
    ]
    k.add_prism(
        hull_pts, 0.69, 0.91, PAL["enemy_dreadnought"],
        bevel=0.022, top_scale=(0.80, 0.88), top_uv=PAL["enemy_base"],
    )

    # Верхний кормовой кожух реактора
    cowling_pts = [
        (-0.22, 0.28), (0.22, 0.28),
        (0.30, 0.65), (0.22, 1.06),
        (-0.22, 1.06), (-0.30, 0.65),
    ]
    k.add_prism(
        cowling_pts, 0.88, 1.03, PAL["enemy_shadow"],
        bevel=0.018, top_scale=(0.76, 0.84), top_uv=PAL["enemy_highlight"],
    )

    # 4. Две передние броневые «челюсти» рельсотрона (свободный канал по центру X=0)
    jaw_frame_pts = [
        (0.14, -1.52), (0.26, -1.46),
        (0.32, -0.30), (0.14, -0.30),
    ]
    k.add_prism(
        jaw_frame_pts, 0.62, 0.84, PAL["enemy_frame"],
        bevel=0.015, top_scale=(0.90, 0.96), mirror_x=True,
    )

    jaw_armor_pts = [
        (0.18, -1.42), (0.30, -1.30),
        (0.42, -0.22), (0.22, -0.22),
    ]
    k.add_prism(
        jaw_armor_pts, 0.68, 0.92, PAL["enemy_dreadnought"],
        bevel=0.020, top_scale=(0.82, 0.94), top_uv=PAL["enemy_highlight"], mirror_x=True,
    )

    # Светящаяся энергетическая полоса вдоль внешней грани челюстей
    k.add_box((0.33, -0.82, 0.78), (0.04, 0.68, 0.05), PAL["glow_magenta"], bevel=0.0, rot_deg=(0.0, 0.0, 5.5), mirror_x=True)

    # 5. Стреловидные крылья-стабилизаторы (двухслойные)
    wing_main_pts = [
        (0.42, -0.22), (1.02, 0.48),
        (0.98, 0.90), (0.44, 0.76),
    ]
    k.add_prism(
        wing_main_pts, 0.64, 0.81, PAL["enemy_dreadnought"],
        bevel=0.020, top_scale=(0.90, 0.92), top_uv=PAL["enemy_base"], mirror_x=True,
    )

    wing_cap_pts = [
        (0.48, 0.02), (0.88, 0.50),
        (0.84, 0.78), (0.46, 0.66),
    ]
    k.add_prism(
        wing_cap_pts, 0.79, 0.89, PAL["enemy_shadow"],
        bevel=0.016, top_scale=(0.84, 0.86), top_uv=PAL["enemy_highlight"], mirror_x=True,
    )

    # Светящийся канал на крыле + наклонный законцовочный киль
    k.add_box((0.70, 0.36, 0.86), (0.05, 0.56, 0.04), PAL["glow_cyan"], bevel=0.0, rot_deg=(0.0, 0.0, -39.0), mirror_x=True)
    k.add_box((1.01, 0.72, 0.78), (0.07, 0.46, 0.30), PAL["enemy_shadow"], bevel=0.014, rot_deg=(0.0, 18.0, -6.0), taper_top=(0.6, 0.75), mirror_x=True)

    # 6. Центральный кристаллический рельс-излучатель + боковые кристаллы-накопители
    k.add_crystal_shard((0.0, 0.32, 0.85), (0.0, -1.68, 0.84), radius=0.12, segments=6, uv=PAL["glow_magenta"])
    k.add_crystal_shard((0.0, 0.58, 0.93), (0.0, -0.62, 1.07), radius=0.105, segments=6, uv=PAL["glow_purple"])
    k.add_crystal_shard((0.24, 0.56, 0.89), (0.46, 0.20, 1.13), radius=0.072, segments=6, uv=PAL["glow_magenta"], mirror_x=True)

    # Тёмные бронехомуты, фиксирующие кристалл в стволе
    for y_pos, width in [(-1.02, 0.40), (-0.42, 0.48), (0.14, 0.52)]:
        k.add_box((0.0, y_pos, 0.94), (width, 0.11, 0.06), PAL["enemy_frame"], bevel=0.012, top_uv=PAL["black"])

    # 7. Спаренные кормовые ховер-сопла
    k.add_box((0.33, 1.18, 0.77), (0.28, 0.40, 0.24), PAL["enemy_frame"], bevel=0.020, taper_top=(0.86, 0.92), top_uv=PAL["enemy_shadow"], mirror_x=True)
    k.add_box((0.33, 1.38, 0.77), (0.22, 0.05, 0.16), PAL["black"], bevel=0.0, mirror_x=True)
    k.add_box((0.33, 1.40, 0.77), (0.16, 0.03, 0.11), PAL["glow_cyan"], bevel=0.0, mirror_x=True)

    return k.build_object("Enemy_CrystalSniper", collection, hover_height=0.50)


def build_cryo_interceptor(collection):
    """Biome 3 (Arctic_Base): sharp diamond-wedge interceptor with armored flank cryo tanks."""
    k = MeshKit()

    # 1. Нижние репульсоры (3 шт.: 1 носовой, 2 кормовых)
    k.add_repulsor(0.0, -0.68, 0.50, 0.23, PAL["glow_cyan"], segments=10)
    k.add_repulsor(0.44, 0.54, 0.50, 0.24, PAL["glow_cyan"], segments=10, mirror_x=True)

    # 2. Тёмный ромбовидный силовой каркас
    chassis_pts = [
        (-0.18, -1.24), (0.18, -1.24),
        (0.60, -0.22), (0.56, 0.72),
        (0.34, 1.06), (-0.34, 1.06),
        (-0.56, 0.72), (-0.60, -0.22),
    ]
    k.add_prism(
        chassis_pts, 0.54, 0.72, PAL["enemy_frame"],
        bevel=0.018, bottom_scale=(0.88, 0.92),
    )

    # 3. Основной стремительный клиновидно-ромбовидный корпус
    hull_pts = [
        (-0.15, -1.40), (0.15, -1.40),
        (0.64, -0.34), (0.56, 0.68),
        (0.36, 1.02), (-0.36, 1.02),
        (-0.56, 0.68), (-0.64, -0.34),
    ]
    k.add_prism(
        hull_pts, 0.69, 0.93, PAL["enemy_base"],
        bevel=0.022, top_scale=(0.80, 0.87), top_uv=PAL["enemy_highlight"],
    )

    # Слоистая носовая бронеплита + оранжевая арктическая маркировка
    nose_pts = [
        (-0.12, -1.32), (0.12, -1.32),
        (0.40, -0.44), (0.34, -0.18),
        (-0.34, -0.18), (-0.40, -0.44),
    ]
    k.add_prism(
        nose_pts, 0.90, 1.01, PAL["enemy_slate"],
        bevel=0.018, top_scale=(0.82, 0.86), top_uv=PAL["player_steel_light"],
    )
    k.add_box((0.0, -1.04, 1.015), (0.34, 0.16, 0.03), PAL["accent_orange_gold"], bevel=0.0)

    # Носовые воздухозаборники на скулах
    k.add_box((0.40, -0.78, 0.80), (0.12, 0.34, 0.11), PAL["black"], bevel=0.0, rot_deg=(0.0, 0.0, -24.0), mirror_x=True)

    # 4. Бронированная рубка-сенсор со светящимся ледяным визором
    cockpit_pts = [
        (-0.24, -0.42), (0.24, -0.42),
        (0.34, 0.02), (0.28, 0.42),
        (-0.28, 0.42), (-0.34, 0.02),
    ]
    k.add_prism(
        cockpit_pts, 0.90, 1.11, PAL["enemy_slate"],
        bevel=0.020, top_scale=(0.74, 0.78), top_uv=PAL["enemy_highlight"],
    )
    k.add_box((0.0, -0.36, 1.00), (0.36, 0.08, 0.07), PAL["glow_ice_white"], bevel=0.0, rot_deg=(-22.0, 0.0, 0.0))

    # 5. Два боковых крио-бака в бронескобах (главная читаемая фишка биома)
    # Светящаяся колба-цилиндр
    k.add_cylinder((0.78, 0.08, 0.77), 0.21, 0.92, 8, PAL["glow_cyan"], axis="Y", mirror_x=True)
    # Передняя и задняя торцевые заглушки бака
    k.add_cylinder((0.78, -0.40, 0.77), 0.24, 0.14, 8, PAL["enemy_frame"], axis="Y", bevel=0.014, mirror_x=True)
    k.add_cylinder((0.78, 0.56, 0.77), 0.24, 0.14, 8, PAL["enemy_frame"], axis="Y", bevel=0.014, mirror_x=True)
    # Три тёмных стяжных хомута по длине колбы
    for y_band in (-0.18, 0.08, 0.34):
        k.add_cylinder((0.78, y_band, 0.77), 0.232, 0.065, 8, PAL["black"], axis="Y", mirror_x=True)
    # Силовой пилон крепления бака к корпусу
    k.add_box((0.56, 0.08, 0.76), (0.28, 0.62, 0.18), PAL["enemy_frame"], bevel=0.014, mirror_x=True)
    # Внешний скошенный бронещиток-отбойник с оранжевым акцентом
    guard_pts = [
        (0.92, -0.34), (1.12, -0.14),
        (1.12, 0.38), (0.92, 0.52),
    ]
    k.add_prism(
        guard_pts, 0.66, 0.92, PAL["enemy_base"],
        bevel=0.018, top_scale=(0.82, 0.86), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    k.add_box((1.01, 0.10, 0.935), (0.09, 0.30, 0.03), PAL["accent_orange_gold"], bevel=0.0, mirror_x=True)

    # 6. Компактный наклонный радарный плавник на корме
    fin_pts = [
        (-0.08, 0.32), (0.08, 0.32),
        (0.08, 0.92), (-0.08, 0.92),
    ]
    k.add_prism(
        fin_pts, 0.92, 1.33, PAL["enemy_slate"],
        bevel=0.014, top_scale=(0.45, 0.62), top_offset=(0.0, 0.16), top_uv=PAL["enemy_highlight"],
    )
    k.add_box((0.0, 0.78, 1.34), (0.05, 0.26, 0.04), PAL["glow_ice_white"], bevel=0.0)

    # 7. Крупные кормовые двигатели + радиаторные прорези
    k.add_box((0.35, 1.04, 0.78), (0.34, 0.48, 0.28), PAL["enemy_frame"], bevel=0.020, taper_top=(0.86, 0.90), top_uv=PAL["enemy_base"], mirror_x=True)
    k.add_box((0.35, 1.27, 0.78), (0.26, 0.05, 0.20), PAL["black"], bevel=0.0, mirror_x=True)
    k.add_box((0.35, 1.29, 0.78), (0.20, 0.03, 0.13), PAL["glow_ice_white"], bevel=0.0, mirror_x=True)

    for y_vent in (0.58, 0.72, 0.86):
        k.add_box((0.0, y_vent, 0.935), (0.26, 0.07, 0.03), PAL["black"], bevel=0.0)

    return k.build_object("Enemy_CryoInterceptor", collection, hover_height=0.50)


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    sniper = build_crystal_sniper(col)
    interceptor = build_cryo_interceptor(col)

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (sniper, interceptor):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    if bpy.data.objects.get("Enemy_HoverTank") is not None:
        u.render_comparison_preview([sniper, interceptor], "Enemy_HoverTank", PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    else:
        print("[WARN] Reference 'Enemy_HoverTank' not found — preview skipped.")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()