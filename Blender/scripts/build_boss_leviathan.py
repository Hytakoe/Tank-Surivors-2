"""Generate Boss 4C (Boss_PolarLeviathan_Hull + Boss_PolarLeviathan_ShieldSegment) for Arctic_Base."""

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
COLLECTION_NAME = "Stage3_Bosses"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Enemies", "Bosses")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "boss_leviathan_preview.png")
SAVE_BLEND = False


def _signed_area_2d(pts):
    area = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area += x1 * y2 - x2 * y1
    return 0.5 * area


def _hex_pts(radius, rot_deg=30.0, scale_x=1.0, scale_y=1.0):
    """Regular hexagon 2D points (rot_deg=30 puts vertices at -Y prow and +Y stern)."""
    pts = []
    for i in range(6):
        ang = math.radians(rot_deg + i * 60.0)
        pts.append((math.cos(ang) * radius * scale_x, math.sin(ang) * radius * scale_y))
    return pts


class MeshKit:
    """Hard-surface low-poly mesh builder with baked bevels and Mat_MasterPalette UVs."""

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
        bevel=0.026,
        top_scale=(1.0, 1.0),
        bottom_scale=(1.0, 1.0),
        top_offset=(0.0, 0.0),
        top_uv=None,
        bottom_uv=None,
        rot_z_deg=0.0,
        mirror_x=False,
    ):
        variants = [False, True] if mirror_x else [False]
        rot_m = Euler((0.0, 0.0, math.radians(rot_z_deg)), "XYZ").to_matrix().to_4x4()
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
            if rot_z_deg != 0.0:
                bmesh.ops.transform(sub, matrix=rot_m, verts=sub.verts)
            self._merge(sub, uv, top_uv=top_uv, bottom_uv=bottom_uv)

    def add_box(
        self,
        center,
        size,
        uv,
        bevel=0.020,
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
            t_pts = [
                (-hx * taper_top[0], -hy * taper_top[1]),
                (hx * taper_top[0], -hy * taper_top[1]),
                (hx * taper_top[0], hy * taper_top[1]),
                (-hx * taper_top[0], hy * taper_top[1]),
            ]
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
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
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
        rot_z_offset=0.0,
        mirror_x=False,
    ):
        r2 = radius if r_top is None else r_top
        axis_rot = {"Z": (0.0, 0.0, 0.0), "Y": (90.0, 0.0, 0.0), "X": (0.0, 90.0, 0.0)}[axis]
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
            rz = axis_rot[2] + rot_z_offset + (-rot_deg[2] if flip else rot_deg[2])
            rot_m = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv)

    def add_hollow_ring(
        self,
        center,
        r_in,
        r_out,
        half_h,
        segments,
        uv,
        top_uv=None,
        bevel=0.020,
        rot_z_deg=0.0,
    ):
        sub = bmesh.new()
        rot_rad = math.radians(rot_z_deg)
        bi, bo, to, ti = [], [], [], []
        for i in range(segments):
            ang = rot_rad + 2.0 * math.pi * i / segments
            ca, sa = math.cos(ang), math.sin(ang)
            bi.append(sub.verts.new((ca * r_in, sa * r_in, -half_h)))
            bo.append(sub.verts.new((ca * r_out, sa * r_out, -half_h)))
            to.append(sub.verts.new((ca * r_out, sa * r_out, half_h)))
            ti.append(sub.verts.new((ca * r_in, sa * r_in, half_h)))

        for i in range(segments):
            j = (i + 1) % segments
            sub.faces.new([bo[i], bi[i], bi[j], bo[j]])
            sub.faces.new([ti[i], to[i], to[j], ti[j]])
            sub.faces.new([bo[i], bo[j], to[j], to[i]])
            sub.faces.new([bi[j], bi[i], ti[i], ti[j]])

        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
        self._bevel_all(sub, bevel)
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)), verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def add_dome_core(self, center, radius, height, segments, uv_base, uv_top, rot_z_deg=30.0):
        """2-tier faceted reactor dome core."""
        cx, cy, cz = center
        pts = _hex_pts(radius, rot_deg=rot_z_deg) if segments == 6 else [
            (math.cos(math.radians(rot_z_deg) + 2.0 * math.pi * i / segments) * radius,
             math.sin(math.radians(rot_z_deg) + 2.0 * math.pi * i / segments) * radius)
            for i in range(segments)
        ]
        pts_shifted = [(x + cx, y + cy) for x, y in pts]
        self.add_prism(
            pts_shifted, cz, cz + height * 0.56, uv_base,
            bevel=0.016, top_scale=(0.82, 0.82), top_uv=uv_top,
        )
        self.add_prism(
            pts_shifted, cz + height * 0.52, cz + height, uv_top,
            bevel=0.016, bottom_scale=(0.80, 0.80), top_scale=(0.42, 0.42), top_uv=uv_top,
        )

    def add_repulsor(self, x, y, z_bottom, radius, glow_uv, segments=10):
        self.add_cylinder((x, y, z_bottom + 0.05), radius, 0.10, segments, PAL["enemy_frame"])
        self.add_cylinder((x, y, z_bottom + 0.02), radius * 0.68, 0.045, segments, glow_uv)

    def build_object(self, name, collection, pivot_mode="hover", hover_height=0.70):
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

        xs = [v.co.x for v in mesh.vertices]
        ys = [v.co.y for v in mesh.vertices]
        zs = [v.co.z for v in mesh.vertices]
        cx = 0.5 * (min(xs) + max(xs))
        cy = 0.5 * (min(ys) + max(ys))
        if pivot_mode == "hover":
            cz = min(zs) - hover_height
        elif pivot_mode == "center":
            cz = 0.5 * (min(zs) + max(zs))
        else:
            cz = min(zs)
        shift = Vector((-cx, -cy, -cz))

        u.finalize_mesh(obj, pivot_mode=pivot_mode, hover_height=hover_height)
        return obj, shift


def build_polar_leviathan_hull(collection):
    """Biome 3 (Arctic_Base): wide hexagonal hovering fortress with central cryo-reactor & icebreaker prow."""
    k = MeshKit()

    # 1. Шесть угловых нижних репульсоров + 1 центральный под реактором
    for i in range(6):
        ang = math.radians(30.0 + i * 60.0)
        rx, ry = math.cos(ang) * 2.28, math.sin(ang) * 2.28
        k.add_repulsor(rx, ry, 0.70, 0.42, PAL["glow_cyan"], segments=10)
    k.add_repulsor(0.0, 0.0, 0.70, 0.62, PAL["glow_ice_white"], segments=12)

    # 2. Тёмный гексагональный силовой каркас-подбрюшье
    k.add_prism(
        _hex_pts(2.72, rot_deg=30.0), 0.80, 1.24, PAL["enemy_frame"],
        bevel=0.030, bottom_scale=(0.86, 0.86), top_scale=(0.98, 0.98),
    )

    # 3. Основной широкий гексагональный бронекорпус крепости
    k.add_prism(
        _hex_pts(2.96, rot_deg=30.0), 1.18, 1.74, PAL["enemy_base"],
        bevel=0.034, top_scale=(0.88, 0.88), top_uv=PAL["enemy_slate"],
    )

    # Шесть скошенных ледокольных бронебамперов по граням периметра
    bumper_pts = [
        (-0.92, -2.92), (0.92, -2.92),
        (1.16, -2.38), (-1.16, -2.38),
    ]
    for ang_deg in (30.0, 90.0, 150.0, 210.0, 270.0, 330.0):
        k.add_prism(
            bumper_pts, 1.12, 1.66, PAL["enemy_shadow"],
            bevel=0.024, top_scale=(0.84, 0.84), top_uv=PAL["player_steel_light"],
            rot_z_deg=ang_deg,
        )

    # 4. Усиленный ледокольный таранный нос (вдоль -Y, под механику рывка с тараном)
    prow_base_pts = [
        (-0.46, -3.52), (0.46, -3.52),
        (1.36, -2.42), (0.94, -1.90),
        (-0.94, -1.90), (-1.36, -2.42),
    ]
    k.add_prism(
        prow_base_pts, 1.04, 1.70, PAL["enemy_base"],
        bevel=0.028, bottom_scale=(0.88, 0.92), top_scale=(0.84, 0.88),
        top_uv=PAL["player_steel_light"],
    )
    # Верхнее клиновидное ледокольное ребро + оранжевая арктическая маркировка
    prow_cap_pts = [
        (-0.24, -3.38), (0.24, -3.38),
        (0.76, -2.30), (-0.76, -2.30),
    ]
    k.add_prism(
        prow_cap_pts, 1.66, 1.94, PAL["enemy_slate"],
        bevel=0.020, top_scale=(0.74, 0.84), top_uv=PAL["enemy_highlight"],
    )
    k.add_box((0.0, -2.92, 1.95), (0.64, 0.24, 0.05), PAL["accent_orange_gold"], bevel=0.008)
    # Ледяные световые «клыки» вдоль скул тарана
    k.add_box((0.68, -2.92, 1.46), (0.12, 0.86, 0.14), PAL["glow_ice_white"], bevel=0.0, rot_deg=(0.0, 0.0, 38.0), mirror_x=True)

    # 5. Четыре встроенных боковых крио-бака в бронескобах (единый дизайн-язык с CryoInterceptor)
    cryo_specs = [
        (2.12, -1.08, 30.0),
        (2.12, 1.08, -30.0),
    ]
    for cx, cy, rz_deg in cryo_specs:
        # Светящаяся крио-колба
        k.add_cylinder((cx, cy, 1.72), 0.28, 1.18, 8, PAL["glow_cyan"], axis="Y", rot_deg=(0.0, 0.0, rz_deg), mirror_x=True)
        # Торцевые заглушки и 2 тёмных хомута
        rad = math.radians(rz_deg)
        dx, dy = -math.sin(rad), math.cos(rad)
        for t in (-0.60, 0.60):
            k.add_cylinder(
                (cx + dx * t, cy + dy * t, 1.72), 0.32, 0.18, 8, PAL["enemy_frame"],
                axis="Y", rot_deg=(0.0, 0.0, rz_deg), bevel=0.014, mirror_x=True,
            )
        for t in (-0.22, 0.22):
            k.add_cylinder(
                (cx + dx * t, cy + dy * t, 1.72), 0.305, 0.08, 8, PAL["black"],
                axis="Y", rot_deg=(0.0, 0.0, rz_deg), mirror_x=True,
            )
        # Внешний защитный щиток с оранжевым акцентом
        k.add_box(
            (cx + math.cos(rad) * 0.26, cy + math.sin(rad) * 0.26, 1.74),
            (0.16, 0.86, 0.36), PAL["enemy_shadow"],
            bevel=0.016, rot_deg=(0.0, 12.0, rz_deg), top_uv=PAL["accent_orange_gold"], mirror_x=True,
        )

    # 6. Верхняя гексагональная палуба и центральный утопленный крио-реактор
    k.add_prism(
        _hex_pts(2.12, rot_deg=30.0), 1.70, 2.02, PAL["enemy_base"],
        bevel=0.026, top_scale=(0.88, 0.88), top_uv=PAL["enemy_highlight"],
    )
    # Массивное 6-гранное бронированное кольцо-шахта вокруг реактора
    k.add_hollow_ring(
        (0.0, 0.0, 2.12), r_in=0.92, r_out=1.38, half_h=0.18, segments=6,
        uv=PAL["enemy_frame"], top_uv=PAL["player_steel_light"], bevel=0.024, rot_z_deg=30.0,
    )
    # Тёмное дно шахты + светящийся контур охлаждения
    k.add_cylinder((0.0, 0.0, 2.00), 0.94, 0.06, 6, PAL["black"], rot_z_offset=30.0)
    k.add_hollow_ring(
        (0.0, 0.0, 2.05), r_in=0.78, r_out=0.91, half_h=0.04, segments=6,
        uv=PAL["glow_cyan"], bevel=0.0, rot_z_deg=30.0,
    )
    # Центральный гранёный купол крио-реактора
    k.add_dome_core((0.0, 0.0, 2.02), radius=0.76, height=0.68, segments=8, uv_base=PAL["glow_cyan"], uv_top=PAL["glow_ice_white"], rot_z_deg=22.5)

    # Шесть радиальных силовых зажимов-радиаторов, сходящихся к реактору
    for i in range(6):
        ang_deg = 30.0 + i * 60.0
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        k.add_box(
            (ca * 1.18, sa * 1.18, 2.24), (0.68, 0.24, 0.26), PAL["enemy_shadow"],
            bevel=0.016, rot_deg=(0.0, -14.0, ang_deg), taper_top=(0.80, 0.82), top_uv=PAL["enemy_highlight"],
        )
        k.add_box(
            (ca * 1.38, sa * 1.38, 2.34), (0.24, 0.14, 0.05), PAL["accent_orange_gold"],
            bevel=0.0, rot_deg=(0.0, 0.0, ang_deg),
        )

    # 7. Кормовая арктическая радарная надстройка + 2 маршевых двигателя (+Y)
    stern_pts = [
        (-0.88, 1.55), (0.88, 1.55),
        (1.12, 2.15), (0.76, 2.75),
        (-0.76, 2.75), (-1.12, 2.15),
    ]
    k.add_prism(
        stern_pts, 1.72, 2.32, PAL["enemy_slate"],
        bevel=0.024, top_scale=(0.76, 0.80), top_uv=PAL["player_steel_light"],
    )
    # Характерный арктический наклонный радарный плавник (как у CryoInterceptor)
    fin_pts = [
        (-0.14, 1.82), (0.14, 1.82),
        (0.14, 2.66), (-0.14, 2.66),
    ]
    k.add_prism(
        fin_pts, 2.28, 2.98, PAL["enemy_shadow"],
        bevel=0.018, top_scale=(0.45, 0.62), top_offset=(0.0, 0.22), top_uv=PAL["enemy_highlight"],
    )
    k.add_box((0.0, 2.48, 3.00), (0.08, 0.42, 0.06), PAL["glow_ice_white"], bevel=0.0)

    # Два мощных кормовых двигателя
    k.add_box((0.88, 2.72, 1.46), (0.64, 0.68, 0.46), PAL["enemy_frame"], bevel=0.022, rot_deg=(0.0, 0.0, 18.0), taper_top=(0.86, 0.90), top_uv=PAL["enemy_base"], mirror_x=True)
    k.add_box((0.98, 3.04, 1.46), (0.46, 0.06, 0.30), PAL["black"], bevel=0.0, rot_deg=(0.0, 0.0, 18.0), mirror_x=True)
    k.add_box((1.00, 3.07, 1.46), (0.34, 0.04, 0.20), PAL["glow_ice_white"], bevel=0.0, rot_deg=(0.0, 0.0, 18.0), mirror_x=True)

    obj, shift = k.build_object("Boss_PolarLeviathan_Hull", collection, pivot_mode="hover", hover_height=0.70)
    orbit_z = 1.62 + shift.z
    return obj, orbit_z


def build_polar_leviathan_shield(collection):
    """Single curved-hexagonal arctic energy shield segment (outer face along -Y, pivot at center)."""
    k = MeshKit()

    # 1. Центральная светящаяся крио-панель щита + 2 скошенных боковых крыла (дугой к +Y)
    k.add_box((0.0, -0.06, 0.0), (1.06, 0.14, 1.18), PAL["glow_cyan"], bevel=0.014, taper_top=(0.88, 1.0))
    # Центральный гранёный ледяной сердечник-эмиттер на лицевой грани (-Y)
    k.add_box((0.0, -0.15, 0.02), (0.50, 0.08, 0.72), PAL["glow_ice_white"], bevel=0.012, taper_top=(0.76, 1.0))

    # Боковые изогнутые секции светящегося щита (поворот на +26° вокруг Z уводит внешние края к +Y)
    k.add_box(
        (0.76, 0.06, 0.0), (0.58, 0.13, 1.06), PAL["glow_cyan"],
        bevel=0.012, rot_deg=(0.0, 0.0, 26.0), taper_top=(0.84, 1.0), mirror_x=True,
    )

    # 2. Массивная бронированная периметральная рамка (верхняя, нижняя и боковые стойки)
    # Верхний козырёк рамки (отлично читается с 45° камеры)
    k.add_box((0.0, -0.07, 0.65), (1.16, 0.28, 0.20), PAL["enemy_base"], bevel=0.020, taper_top=(0.86, 0.88), top_uv=PAL["player_steel_light"])
    k.add_box(
        (0.78, 0.06, 0.59), (0.66, 0.26, 0.18), PAL["enemy_shadow"],
        bevel=0.018, rot_deg=(0.0, 0.0, 26.0), taper_top=(0.84, 0.88), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    # Оранжевая арктическая маркировка по верху щита
    k.add_box((0.0, -0.07, 0.76), (0.56, 0.12, 0.04), PAL["accent_orange_gold"], bevel=0.0)

    # Нижняя силовая балка рамки
    k.add_box((0.0, -0.07, -0.65), (1.18, 0.28, 0.20), PAL["enemy_frame"], bevel=0.018, top_uv=PAL["enemy_shadow"])
    k.add_box(
        (0.78, 0.06, -0.59), (0.66, 0.26, 0.18), PAL["enemy_frame"],
        bevel=0.016, rot_deg=(0.0, 0.0, 26.0), mirror_x=True,
    )

    # Боковые вертикальные бронестойки на стыках и по внешним краям крыльев
    k.add_box((0.52, -0.04, 0.0), (0.16, 0.26, 1.38), PAL["enemy_frame"], bevel=0.016, rot_deg=(0.0, 0.0, 13.0), top_uv=PAL["enemy_highlight"], mirror_x=True)
    k.add_box((1.05, 0.20, 0.0), (0.16, 0.24, 1.24), PAL["enemy_shadow"], bevel=0.016, rot_deg=(0.0, 0.0, 26.0), top_uv=PAL["accent_orange_gold"], mirror_x=True)

    # 3. Задний проектор энергополя (+Y, обращён к корпусу босса)
    k.add_box((0.0, 0.14, 0.0), (0.48, 0.22, 0.62), PAL["enemy_frame"], bevel=0.016)
    k.add_box((0.0, 0.25, 0.0), (0.24, 0.06, 0.34), PAL["glow_ice_white"], bevel=0.0)

    obj, _ = k.build_object("Boss_PolarLeviathan_ShieldSegment", collection, pivot_mode="center")
    return obj


def make_assembled_preview_copy(hull_obj, shield_obj, orbit_radius, orbit_z, count, collection):
    """Combine hull + 6 hexagonal dome shield segments for preview."""
    tmp_name = "_Preview_PolarLeviathan_Assembled"
    u.clear_objects(tmp_name)

    bm = bmesh.new()
    bm.from_mesh(hull_obj.data)
    uv_dst = bm.loops.layers.uv.verify()

    for i in range(count):
        # 30, 90, 150, 210, 270, 330 — параллельно 6 плоским граням гексагональной крепости
        ang_deg = 30.0 + i * (360.0 / count)
        ang_rad = math.radians(ang_deg)
        px = orbit_radius * math.sin(ang_rad)
        py = -orbit_radius * math.cos(ang_rad)

        bm_s = bmesh.new()
        bm_s.from_mesh(shield_obj.data)
        xform = (
            Matrix.Translation((px, py, orbit_z))
            @ Euler((math.radians(-14.0), 0.0, ang_rad), "XYZ").to_matrix().to_4x4()
        )
        bmesh.ops.transform(bm_s, matrix=xform, verts=bm_s.verts)

        uv_src = bm_s.loops.layers.uv.verify()
        bm_s.verts.index_update()
        vmap = {v.index: bm.verts.new(v.co) for v in bm_s.verts}
        for f in bm_s.faces:
            nf = bm.faces.new([vmap[v.index] for v in f.verts])
            nf.smooth = False
            for l_dst, l_src in zip(nf.loops, f.loops):
                l_dst[uv_dst].uv = l_src[uv_src].uv
        bm_s.free()

    mesh = bpy.data.meshes.new(tmp_name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(hull_obj.data.materials[0])
    mesh.update()

    obj = bpy.data.objects.new(tmp_name, mesh)
    collection.objects.link(obj)
    return obj


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    hull, orbit_z = build_polar_leviathan_hull(col)
    shield = build_polar_leviathan_shield(col)

    orbit_radius = 3.55
    shield_count = 6

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (hull, shield):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    total_tris = count_tris(hull) + count_tris(shield) * shield_count
    print(f"[TOTAL ASSEMBLED] 1 Hull + {shield_count} Shields = {total_tris} tris")
    print(
        f"[UNITY TIP] Spawn {shield_count}x Boss_PolarLeviathan_ShieldSegment under a ShieldOrbitPivot at "
        f"localPosition = (0.0, {orbit_z:.3f}, 0.0), radius = {orbit_radius:.2f} m, angles = 30..330 step 60, tilt X = -14 deg"
    )

    ref_name = "Enemy_Dreadnought" if bpy.data.objects.get("Enemy_Dreadnought") else "Enemy_HoverTank"
    assembled = make_assembled_preview_copy(hull, shield, orbit_radius, orbit_z, shield_count, col)
    try:
        u.render_comparison_preview([assembled], ref_name, PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects("_Preview_PolarLeviathan_Assembled")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()