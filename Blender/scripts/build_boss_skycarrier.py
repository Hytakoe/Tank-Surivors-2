"""Generate Boss 4A (Boss_SkyCarrier_Hull + Boss_SkyCarrier_Turret) for Industrial_Outpost."""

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
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "boss_skycarrier_preview.png")
SAVE_BLEND = False


def _signed_area_2d(pts):
    area = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area += x1 * y2 - x2 * y1
    return 0.5 * area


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
        bevel=0.025,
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
        bevel=0.02,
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
            rz = axis_rot[2] + (-rot_deg[2] if flip else rot_deg[2])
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
        bevel=0.018,
        rot_deg=(0.0, 0.0, 0.0),
        mirror_x=False,
    ):
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            bi, bo, to, ti = [], [], [], []
            for i in range(segments):
                ang = 2.0 * math.pi * i / segments + math.pi / segments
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

            rx, ry, rz = rot_deg
            if flip:
                ry, rz = -ry, -rz
            rot_m = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv, top_uv=top_uv)

    def add_repulsor(self, x, y, z_bottom, radius, glow_uv, segments=12, mirror_x=False):
        self.add_cylinder((x, y, z_bottom + 0.045), radius, 0.09, segments, PAL["enemy_frame"], mirror_x=mirror_x)
        self.add_cylinder((x, y, z_bottom + 0.020), radius * 0.68, 0.045, segments, glow_uv, mirror_x=mirror_x)

    def build_object(self, name, collection, pivot_mode="hover", hover_height=0.70, keep_origin=False):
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

        shift = Vector((0.0, 0.0, 0.0))
        if keep_origin:
            # Для турели сохраняем пивот ровно на оси вращения (0, 0, 0) без центрирования bbox
            bm = bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            for f in bm.faces:
                f.smooth = False
            bm.to_mesh(mesh)
            bm.free()
            mesh.update()
            obj.location = (0.0, 0.0, 0.0)
        else:
            xs = [v.co.x for v in mesh.vertices]
            ys = [v.co.y for v in mesh.vertices]
            zs = [v.co.z for v in mesh.vertices]
            cx = 0.5 * (min(xs) + max(xs))
            cy = 0.5 * (min(ys) + max(ys))
            cz = (min(zs) - hover_height) if pivot_mode == "hover" else (0.5 * (min(zs) + max(zs)))
            shift = Vector((-cx, -cy, -cz))
            u.finalize_mesh(obj, pivot_mode=pivot_mode, hover_height=hover_height)

        return obj, shift


def build_skycarrier_hull(collection):
    """Biome 1 (Industrial_Outpost): hovering armored barge carrier hull with 2 turret sockets."""
    k = MeshKit()

    # 1. Нижние репульсоры корпуса (4 основных под килем + 4 под угловыми турбинами)
    k.add_repulsor(0.95, -2.00, 0.70, 0.44, PAL["glow_cyan"], segments=10, mirror_x=True)
    k.add_repulsor(0.95, 1.95, 0.70, 0.48, PAL["glow_cyan"], segments=10, mirror_x=True)

    # 2. Тёмный силовой нижний корпус-киль
    keel_pts = [
        (-1.15, -3.25), (1.15, -3.25),
        (1.75, -2.25), (1.80, 2.35),
        (1.30, 3.15), (-1.30, 3.15),
        (-1.80, 2.35), (-1.75, -2.25),
    ]
    k.add_prism(
        keel_pts, 0.78, 1.18, PAL["enemy_frame"],
        bevel=0.030, bottom_scale=(0.86, 0.92), top_scale=(0.98, 0.98),
    )

    # 3. Основная бронированная палуба-баржа (многослойная со скосами)
    hull_pts = [
        (-1.28, -3.45), (1.28, -3.45),
        (1.94, -2.35), (1.98, 2.40),
        (1.42, 3.22), (-1.42, 3.22),
        (-1.98, 2.40), (-1.94, -2.35),
    ]
    k.add_prism(
        hull_pts, 1.14, 1.66, PAL["enemy_base"],
        bevel=0.032, top_scale=(0.90, 0.94), top_uv=PAL["enemy_slate"],
    )

    # 4. Лобовой индустриальный бронеотвал / носовой бампер
    prow_pts = [
        (-1.05, -3.72), (1.05, -3.72),
        (1.38, -3.20), (-1.38, -3.20),
    ]
    k.add_prism(
        prow_pts, 1.06, 1.54, PAL["enemy_shadow"],
        bevel=0.025, top_scale=(0.88, 0.88), top_uv=PAL["enemy_highlight"],
    )
    # Оранжевые индустриальные полосы предупреждения + носовые ходовые огни
    k.add_box((0.92, -3.32, 1.60), (0.48, 0.24, 0.06), PAL["accent_orange_gold"], bevel=0.01, mirror_x=True)
    k.add_box((1.38, -3.02, 1.38), (0.14, 0.36, 0.14), PAL["glow_orange"], bevel=0.0, rot_deg=(0.0, 0.0, -28.0), mirror_x=True)

    # 5. Центральная утопленная взлётная палуба для выпуска дронов
    # Тёмная посадочная полоса
    k.add_box((0.0, -1.15, 1.68), (1.24, 4.10, 0.05), PAL["black"], bevel=0.01)
    # Светящиеся направляющие катапульты + поперечные шевроны
    k.add_box((0.46, -1.20, 1.715), (0.09, 3.85, 0.03), PAL["glow_orange"], bevel=0.0, mirror_x=True)
    for y_mark in (-2.75, -1.95, -1.15, -0.35, 0.40):
        k.add_box((0.0, y_mark, 1.712), (0.64, 0.14, 0.025), PAL["accent_orange_gold"], bevel=0.0)

    # Приподнятые бортовые фальшборты вдоль палубы (защищают дорожку дронов)
    coaming_pts = [
        (0.68, -3.05), (1.68, -2.20),
        (1.72, 1.15), (0.68, 1.15),
    ]
    k.add_prism(
        coaming_pts, 1.62, 1.84, PAL["enemy_base"],
        bevel=0.024, top_scale=(0.90, 0.94), top_uv=PAL["enemy_highlight"], mirror_x=True,
    )
    # Декоративные люки и радиаторы в передней части бортов
    k.add_box((1.16, -1.85, 1.86), (0.44, 0.72, 0.05), PAL["enemy_frame"], bevel=0.012, mirror_x=True)
    k.add_box((1.16, -1.85, 1.89), (0.28, 0.48, 0.03), PAL["accent_orange_gold"], bevel=0.0, mirror_x=True)

    # Ангарный портал выпуска дронов в центре (переход палубы в кормовую надстройку)
    k.add_box((0.0, 1.15, 1.98), (1.42, 0.56, 0.56), PAL["enemy_frame"], bevel=0.024, taper_top=(0.90, 0.92), top_uv=PAL["enemy_shadow"])
    k.add_box((0.0, 0.86, 1.90), (0.96, 0.10, 0.36), PAL["black"], bevel=0.0)
    k.add_box((0.0, 0.84, 1.88), (0.76, 0.06, 0.24), PAL["glow_orange"], bevel=0.0)

    # 6. Два утопленных круглых посадочных гнезда под турели (левый/правый борт)
    raw_socket_x = 1.24
    raw_socket_y = -0.25
    raw_socket_z = 1.90  # плоскость посадки нижней грани кольца турели

    # Опорный спонсон-пьедестал под гнездо
    k.add_cylinder((raw_socket_x, raw_socket_y, 1.86), 0.60, 0.10, 10, PAL["enemy_frame"], bevel=0.015, mirror_x=True)
    # Внешний бортик гнезда
    k.add_hollow_ring(
        (raw_socket_x, raw_socket_y, 1.93), r_in=0.47, r_out=0.58, half_h=0.05, segments=10,
        uv=PAL["enemy_shadow"], top_uv=PAL["enemy_highlight"], bevel=0.012, mirror_x=True,
    )
    # Внутренняя тёмная шахта и светящийся контур стыковки
    k.add_cylinder((raw_socket_x, raw_socket_y, 1.895), 0.46, 0.03, 10, PAL["black"], mirror_x=True)
    k.add_hollow_ring(
        (raw_socket_x, raw_socket_y, 1.91), r_in=0.34, r_out=0.41, half_h=0.018, segments=10,
        uv=PAL["glow_cyan"], bevel=0.0, mirror_x=True,
    )

    # 7. Кормовая командная рубка-башня
    bridge_base_pts = [
        (-1.12, 1.28), (1.12, 1.28),
        (1.38, 1.95), (1.18, 2.98),
        (-1.18, 2.98), (-1.38, 1.95),
    ]
    k.add_prism(
        bridge_base_pts, 1.64, 2.26, PAL["enemy_base"],
        bevel=0.028, top_scale=(0.82, 0.84), top_uv=PAL["enemy_highlight"],
    )
    bridge_top_pts = [
        (-0.76, 1.52), (0.76, 1.52),
        (0.92, 2.02), (0.78, 2.74),
        (-0.78, 2.74), (-0.92, 2.02),
    ]
    k.add_prism(
        bridge_top_pts, 2.22, 2.62, PAL["enemy_slate"],
        bevel=0.022, top_scale=(0.80, 0.82), top_uv=PAL["enemy_highlight"],
    )
    # Светящийся панорамный визор мостика
    k.add_box((0.0, 1.52, 2.40), (1.14, 0.14, 0.14), PAL["glow_cyan"], bevel=0.0, rot_deg=(-18.0, 0.0, 0.0))
    # Оранжевый промышленный акцент и радарная мачта на крыше рубки
    k.add_box((0.0, 2.15, 2.64), (0.72, 0.56, 0.06), PAL["enemy_frame"], bevel=0.012)
    k.add_box((0.0, 2.45, 2.84), (0.14, 0.34, 0.42), PAL["enemy_shadow"], bevel=0.014, taper_top=(0.6, 0.65))
    k.add_box((0.0, 2.45, 3.06), (0.76, 0.12, 0.14), PAL["enemy_frame"], bevel=0.012, top_uv=PAL["accent_orange_gold"])
    k.add_box((0.36, 2.45, 3.14), (0.09, 0.09, 0.08), PAL["glow_red"], bevel=0.0, mirror_x=True)

    # 8. Четыре гигантские угловые наклонные турбинные гондолы (ключевой силуэт авианосца)
    nacelle_specs = [
        (2.42, -2.05, -14.0),  # передние углы
        (2.50, 2.05, 14.0),    # задние углы
    ]
    for nx, ny, yaw_deg in nacelle_specs:
        # Мощный силовой пилон от корпуса к гондоле
        k.add_box(
            (nx - 0.52, ny, 1.38), (0.95, 0.72, 0.34), PAL["enemy_frame"],
            bevel=0.022, rot_deg=(0.0, 0.0, yaw_deg), top_uv=PAL["enemy_shadow"], mirror_x=True,
        )
        # Оранжевая маркировка на пилоне
        k.add_box(
            (nx - 0.50, ny, 1.57), (0.46, 0.24, 0.04), PAL["accent_orange_gold"],
            bevel=0.0, rot_deg=(0.0, 0.0, yaw_deg), mirror_x=True,
        )
        # Внешнее 8-гранное бронированное кольцо-кожух турбины (наклонено слегка наружу)
        k.add_hollow_ring(
            (nx, ny, 1.36), r_in=0.46, r_out=0.72, half_h=0.26, segments=8,
            uv=PAL["enemy_base"], top_uv=PAL["enemy_highlight"], bevel=0.024,
            rot_deg=(0.0, 10.0, yaw_deg), mirror_x=True,
        )
        # Внутреннее светящееся ядро турбины (антиграв-поток)
        k.add_cylinder(
            (nx, ny, 1.32), 0.45, 0.16, 8, PAL["glow_cyan"],
            rot_deg=(0.0, 10.0, yaw_deg), mirror_x=True,
        )
        # Центральный ступичный обтекатель + 2 перекрёстных бронеребра (выглядит как турбина, не колесо)
        k.add_cylinder(
            (nx, ny, 1.38), 0.18, 0.24, 8, PAL["enemy_frame"],
            r_top=0.11, rot_deg=(0.0, 10.0, yaw_deg), bevel=0.012, mirror_x=True,
        )
        k.add_box(
            (nx, ny, 1.44), (0.94, 0.12, 0.08), PAL["enemy_frame"],
            bevel=0.01, rot_deg=(0.0, 10.0, yaw_deg), mirror_x=True,
        )
        k.add_box(
            (nx, ny, 1.44), (0.12, 0.94, 0.08), PAL["enemy_frame"],
            bevel=0.01, rot_deg=(0.0, 10.0, yaw_deg), mirror_x=True,
        )
        # Внешний бронеотбойник гондолы с оранжевым акцентом
        k.add_box(
            (nx + 0.68, ny, 1.38), (0.20, 0.62, 0.38), PAL["enemy_shadow"],
            bevel=0.018, rot_deg=(0.0, 10.0, yaw_deg), top_uv=PAL["accent_orange_gold"], mirror_x=True,
        )

    # 9. Кормовая батарея маршевых двигателей (3 сопла)
    for tx, tw in [(0.0, 0.84), (0.96, 0.64), (-0.96, 0.64)]:
        k.add_box((tx, 3.30, 1.36), (tw, 0.56, 0.46), PAL["enemy_frame"], bevel=0.022, taper_top=(0.88, 0.92), top_uv=PAL["enemy_shadow"])
        k.add_box((tx, 3.58, 1.36), (tw * 0.76, 0.06, 0.30), PAL["black"], bevel=0.0)
        k.add_box((tx, 3.60, 1.36), (tw * 0.60, 0.04, 0.20), PAL["glow_orange"], bevel=0.0)

    obj, shift = k.build_object("Boss_SkyCarrier_Hull", collection, pivot_mode="hover", hover_height=0.70)

    socket_l = Vector((-raw_socket_x, raw_socket_y, raw_socket_z)) + shift
    socket_r = Vector((raw_socket_x, raw_socket_y, raw_socket_z)) + shift
    return obj, (socket_l, socket_r)


def build_skycarrier_turret(collection):
    """Standalone heavy twin-cannon turret for Boss_SkyCarrier (pivot at rotation center Z=0)."""
    k = MeshKit()

    # 1. Нижнее посадочное кольцо (входит в гнездо корпуса, центр вращения X=0, Y=0)
    k.add_cylinder((0.0, 0.0, 0.05), 0.44, 0.12, 10, PAL["enemy_frame"], bevel=0.012)

    # 2. Массивный угловатый 6-гранный корпус башни
    turret_pts = [
        (-0.42, -0.52), (0.42, -0.52),
        (0.56, -0.05), (0.46, 0.64),
        (-0.46, 0.64), (-0.56, -0.05),
    ]
    k.add_prism(
        turret_pts, 0.10, 0.56, PAL["enemy_base"],
        bevel=0.024, top_scale=(0.76, 0.80), top_uv=PAL["enemy_highlight"],
    )

    # Верхний бронированный люк и оптический сенсор-целеуказатель
    k.add_box((0.0, 0.10, 0.58), (0.50, 0.54, 0.08), PAL["enemy_slate"], bevel=0.016, taper_top=(0.82, 0.84))
    k.add_box((0.0, -0.18, 0.64), (0.28, 0.14, 0.09), PAL["enemy_frame"], bevel=0.012)
    k.add_box((0.0, -0.25, 0.64), (0.20, 0.04, 0.05), PAL["glow_orange"], bevel=0.0)

    # Кормовой боеукладочный короб с оранжевой индустриальной полосой
    k.add_box((0.0, 0.68, 0.34), (0.68, 0.28, 0.32), PAL["enemy_shadow"], bevel=0.018, top_uv=PAL["accent_orange_gold"])

    # Боковые бронещёки башни
    k.add_box((0.52, 0.02, 0.32), (0.14, 0.68, 0.24), PAL["enemy_shadow"], bevel=0.016, rot_deg=(0.0, 14.0, 0.0), mirror_x=True)

    # 3. Орудийная маска и два мощных параллельных ствола (смотрят вдоль -Y)
    k.add_box((0.0, -0.56, 0.33), (0.72, 0.22, 0.26), PAL["enemy_frame"], bevel=0.018)

    barrel_x = 0.22
    # Кожухи отката у основания стволов
    k.add_box((barrel_x, -0.82, 0.33), (0.22, 0.44, 0.22), PAL["enemy_slate"], bevel=0.016, mirror_x=True)
    # Основные гранёные стволы (8-гранные)
    k.add_cylinder((barrel_x, -1.24, 0.33), 0.095, 0.68, 8, PAL["enemy_frame"], axis="Y", r_top=0.082, mirror_x=True)
    # Светящаяся энергетическая полоса поверх стволов
    k.add_box((barrel_x, -1.16, 0.43), (0.06, 0.48, 0.03), PAL["glow_orange"], bevel=0.0, mirror_x=True)
    # Дульные тормозы
    k.add_box((barrel_x, -1.60, 0.33), (0.21, 0.20, 0.20), PAL["enemy_shadow"], bevel=0.015, top_uv=PAL["accent_orange_gold"], mirror_x=True)
    k.add_cylinder((barrel_x, -1.70, 0.33), 0.065, 0.04, 8, PAL["black"], axis="Y", mirror_x=True)

    # keep_origin=True — не смещаем пивот от оси вращения (0, 0, 0)!
    obj, _ = k.build_object("Boss_SkyCarrier_Turret", collection, keep_origin=True)
    fire_l = Vector((-barrel_x, -1.72, 0.33))
    fire_r = Vector((barrel_x, -1.72, 0.33))
    return obj, (fire_l, fire_r)


def make_assembled_preview_copy(hull_obj, turret_obj, sockets, collection):
    """Combine hull + 2 rotated turret copies into one temp mesh for preview."""
    tmp_name = "_Preview_SkyCarrier_Assembled"
    u.clear_objects(tmp_name)

    bm = bmesh.new()
    bm.from_mesh(hull_obj.data)
    uv_dst = bm.loops.layers.uv.verify()

    for idx, (sock_pos, yaw_deg) in enumerate([(sockets[0], 14.0), (sockets[1], -14.0)]):
        bm_t = bmesh.new()
        bm_t.from_mesh(turret_obj.data)
        xform = Matrix.Translation(sock_pos) @ Euler((0.0, 0.0, math.radians(yaw_deg)), "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(bm_t, matrix=xform, verts=bm_t.verts)

        uv_src = bm_t.loops.layers.uv.verify()
        bm_t.verts.index_update()
        vmap = {v.index: bm.verts.new(v.co) for v in bm_t.verts}
        for f in bm_t.faces:
            nf = bm.faces.new([vmap[v.index] for v in f.verts])
            nf.smooth = False
            for l_dst, l_src in zip(nf.loops, f.loops):
                l_dst[uv_dst].uv = l_src[uv_src].uv
        bm_t.free()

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
    hull, sockets = build_skycarrier_hull(col)
    turret, fire_pts = build_skycarrier_turret(col)

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (hull, turret):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    s_l, s_r = sockets
    f_l, f_r = fire_pts
    print(f"[SOCKETS BLENDER] Turret_L=({s_l.x:.3f}, {s_l.y:.3f}, {s_l.z:.3f}) | Turret_R=({s_r.x:.3f}, {s_r.y:.3f}, {s_r.z:.3f})")
    print(f"[UNITY TIP] Turret localPosition ~= (±{abs(s_r.x):.3f}, {s_r.z:.3f}, {s_r.y:.3f}) (sign of Z matches hull forward)")
    print(f"[UNITY TIP] Turret FirePoints local ~= (±{abs(f_r.x):.3f}, {f_r.z:.3f}, {abs(f_r.y):.3f} along turret forward)")

    ref_name = "Enemy_Dreadnought" if bpy.data.objects.get("Enemy_Dreadnought") else "Enemy_HoverTank"
    assembled = make_assembled_preview_copy(hull, turret, sockets, col)
    try:
        u.render_comparison_preview([assembled], ref_name, PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects("_Preview_SkyCarrier_Assembled")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()