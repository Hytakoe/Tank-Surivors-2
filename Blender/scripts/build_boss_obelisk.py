"""Generate Boss 4B (Boss_ObeliskRavager_Core + Boss_ObeliskRavager_Petal) for Crimson_Wasteland."""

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
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "boss_obelisk_preview.png")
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
    """Hard-surface / alien-crystal low-poly mesh builder with baked bevels and palette UVs."""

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
        bevel=0.024,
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

    def add_bipyramid(
        self,
        center,
        radius,
        half_h_bot,
        half_h_top,
        segments,
        uv,
        cap_ratio=0.14,
        bevel=0.016,
        rot_z_deg=0.0,
        top_uv=None,
    ):
        """Asymmetric vertical rhomboid monolith with truncated poles for crisp bevels."""
        sub = bmesh.new()
        r_cap = radius * cap_ratio
        rings_spec = [
            (-half_h_bot, r_cap),
            (0.0, radius),
            (half_h_top, r_cap),
        ]
        rings = []
        rot_rad = math.radians(rot_z_deg)
        for z_val, r_val in rings_spec:
            ring = []
            for i in range(segments):
                ang = rot_rad + 2.0 * math.pi * i / segments
                ring.append(sub.verts.new((math.cos(ang) * r_val, math.sin(ang) * r_val, z_val)))
            rings.append(ring)

        sub.faces.new(list(reversed(rings[0])))
        sub.faces.new(rings[-1])
        for r_idx in range(2):
            r0, r1 = rings[r_idx], rings[r_idx + 1]
            for i in range(segments):
                j = (i + 1) % segments
                sub.faces.new([r0[i], r0[j], r1[j], r1[i]])

        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
        self._bevel_all(sub, bevel)
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)), verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def add_crystal_shard(self, base_pos, tip_pos, radius, segments=6, uv=None, rot_z_deg=0.0):
        p0 = Vector(base_pos)
        p1 = Vector(tip_pos)
        vec = p1 - p0
        length = vec.length
        if length < 1e-4:
            return

        sub = bmesh.new()
        rot_rad = math.radians(rot_z_deg)
        bot_ring, mid_ring = [], []
        for i in range(segments):
            ang = rot_rad + 2.0 * math.pi * i / segments
            ca, sa = math.cos(ang), math.sin(ang)
            bot_ring.append(sub.verts.new((ca * radius * 0.80, sa * radius * 0.80, 0.0)))
            mid_ring.append(sub.verts.new((ca * radius, sa * radius, length * 0.65)))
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

    def build_object(self, name, collection, pivot_mode="hover", hover_height=0.72):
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


def build_obelisk_core(collection):
    """Biome 2 (Crimson_Wasteland): floating vertical-rhomboid citadel with flared hover skirt."""
    k = MeshKit()

    # 1. Нижний антиграв-репульсорный узел (Z = 0.72..1.35)
    k.add_cylinder((0.0, 0.0, 0.78), 0.92, 0.14, 8, PAL["enemy_frame"], r_top=1.18, rot_z_offset=22.5)
    k.add_cylinder((0.0, 0.0, 0.74), 0.64, 0.06, 8, PAL["glow_cyan"], rot_z_offset=22.5)

    # Широкая гранёная антиграв-юбка цитадели (сильный силуэт сверху)
    k.add_hollow_ring(
        (0.0, 0.0, 1.24), r_in=1.12, r_out=1.96, half_h=0.28, segments=8,
        uv=PAL["enemy_dreadnought"], top_uv=PAL["enemy_base"], bevel=0.030, rot_z_deg=22.5,
    )
    # Светящийся бирюзовый пояс под юбкой
    k.add_hollow_ring(
        (0.0, 0.0, 0.94), r_in=1.34, r_out=1.74, half_h=0.06, segments=8,
        uv=PAL["glow_cyan"], bevel=0.0, rot_z_deg=22.5,
    )
    # Внутренняя тёмная платформа основания
    k.add_cylinder((0.0, 0.0, 1.38), 1.36, 0.34, 8, PAL["enemy_frame"], r_top=1.22, bevel=0.020, rot_z_offset=22.5)

    # 2. Четыре мощных радиальных бронеконтрфорса (крестообразная база + кристальные батареи)
    buttress_pts = [
        (-0.42, -2.35), (0.42, -2.35),
        (0.62, -1.35), (-0.62, -1.35),
    ]
    for ang_deg in (0.0, 90.0, 180.0, 270.0):
        ang = math.radians(ang_deg)
        sa, ca = math.sin(ang), math.cos(ang)
        # Нижний силовой выступ контрфорса
        k.add_prism(
            buttress_pts, 1.02, 1.72, PAL["enemy_dreadnought"],
            bevel=0.026, top_scale=(0.76, 0.84), top_offset=(0.0, 0.14),
            top_uv=PAL["enemy_highlight"], rot_z_deg=ang_deg,
        )
        # Малый боковой кристалл-конденсатор на каждом контрфорсе (отлично читается сверху)
        bx, by = sa * 1.98, -ca * 1.98
        tx, ty = sa * 1.76, -ca * 1.76
        k.add_crystal_shard((bx, by, 1.62), (tx, ty, 2.38), radius=0.17, segments=6, uv=PAL["glow_magenta"], rot_z_deg=ang_deg)

        # Нижний мини-репульсор под контрфорсом
        rx, ry = sa * 1.95, -ca * 1.95
        k.add_cylinder((rx, ry, 0.96), 0.30, 0.10, 8, PAL["enemy_frame"])
        k.add_cylinder((rx, ry, 0.92), 0.19, 0.04, 8, PAL["glow_cyan"])

    # Передний носовой ключ-ориентир вдоль -Y (подчёркивает направление «вперёд»)
    k.add_box((0.0, -2.42, 1.38), (0.56, 0.42, 0.36), PAL["enemy_frame"], bevel=0.020, taper_top=(0.75, 0.78))
    k.add_box((0.0, -2.56, 1.46), (0.34, 0.18, 0.14), PAL["glow_cyan"], bevel=0.0)

    # 3. Центральный вертикально-ромбовидный кристальный монолит-ядро (Z = 1.15..4.75)
    # Светящееся внутреннее ядро (видно сквозь щели между рёбрами брони)
    k.add_bipyramid(
        (0.0, 0.0, 2.55), radius=1.16, half_h_bot=1.35, half_h_top=2.10,
        segments=8, uv=PAL["glow_magenta"], top_uv=PAL["glow_purple"],
        cap_ratio=0.10, bevel=0.014, rot_z_deg=22.5,
    )
    # Экваториальный пояс из фиолетового кристалла
    k.add_cylinder((0.0, 0.0, 2.55), 1.21, 0.36, 8, PAL["glow_purple"], bevel=0.012, rot_z_offset=22.5)

    # 4. Четыре массивных диагональных броневых пилона-ребра, охватывающих обелиск (45°, 135°, 225°, 315°)
    for ang_deg in (45.0, 135.0, 225.0, 315.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)

        # Нижняя расходящаяся бронепластина пилона
        k.add_box(
            (ca * 1.16, sa * 1.16, 1.98), (0.52, 0.62, 1.18), PAL["enemy_dreadnought"],
            bevel=0.026, rot_deg=(0.0, -16.0, ang_deg), taper_top=(0.86, 0.86), top_uv=PAL["enemy_base"],
        )
        # Верхняя сходящаяся к вершине бронепластина пилона
        k.add_box(
            (ca * 0.90, sa * 0.90, 3.30), (0.44, 0.52, 1.46), PAL["enemy_shadow"],
            bevel=0.024, rot_deg=(0.0, 22.0, ang_deg), taper_top=(0.55, 0.64), top_uv=PAL["enemy_highlight"],
        )
        # Тёмное внешнее силовое ребро поверх стыка
        k.add_box(
            (ca * 1.32, sa * 1.32, 2.56), (0.28, 0.36, 0.64), PAL["enemy_frame"],
            bevel=0.018, rot_deg=(0.0, 0.0, ang_deg), top_uv=PAL["enemy_highlight"],
        )
        # Светящийся акцент-щель на плече пилона
        k.add_box(
            (ca * 1.42, sa * 1.42, 2.56), (0.10, 0.22, 0.34), PAL["glow_cyan"],
            bevel=0.0, rot_deg=(0.0, 0.0, ang_deg),
        )

    # 5. Верхнее бронированное кольцо-корона и кристальный шпиль вершины
    k.add_hollow_ring(
        (0.0, 0.0, 3.92), r_in=0.46, r_out=0.84, half_h=0.14, segments=8,
        uv=PAL["enemy_frame"], top_uv=PAL["enemy_highlight"], bevel=0.018, rot_z_deg=22.5,
    )
    k.add_crystal_shard((0.0, 0.0, 4.02), (0.0, 0.0, 5.15), radius=0.42, segments=6, uv=PAL["glow_magenta"])

    obj, shift = k.build_object("Boss_ObeliskRavager_Core", collection, pivot_mode="hover", hover_height=0.72)
    orbit_z = 2.45 + shift.z
    return obj, orbit_z


def build_obelisk_petal(collection):
    """Single floating crystal blade petal shield (outer face along -Y, pivot strictly at center)."""
    k = MeshKit()

    # 1. Центральный острый гранёный кристальный клинок (вертикальный, ромбовидный профиль)
    # Основное тело клинка (вытянуто по Z, сплющено по Y)
    blade_pts = [
        (-0.36, -0.14), (0.36, -0.14),
        (0.46, 0.02), (0.30, 0.16),
        (-0.30, 0.16), (-0.46, 0.02),
    ]
    k.add_prism(
        blade_pts, -0.62, 0.72, PAL["glow_magenta"],
        bevel=0.018, bottom_scale=(0.55, 0.75), top_scale=(0.68, 0.78), top_uv=PAL["glow_purple"],
    )
    # Верхнее и нижнее заострения кристалла
    k.add_crystal_shard((0.0, 0.0, 0.68), (0.0, 0.0, 1.38), radius=0.28, segments=6, uv=PAL["glow_magenta"])
    k.add_crystal_shard((0.0, 0.0, -0.58), (0.0, 0.0, -1.16), radius=0.22, segments=6, uv=PAL["glow_purple"])

    # 2. Массивная угловатая металлическая оправа-щит у основания и по нижним флангам
    bracket_base_pts = [
        (-0.48, -0.22), (0.48, -0.22),
        (0.58, 0.04), (0.42, 0.24),
        (-0.42, 0.24), (-0.58, 0.04),
    ]
    k.add_prism(
        bracket_base_pts, -0.78, -0.22, PAL["enemy_dreadnought"],
        bevel=0.022, bottom_scale=(0.74, 0.80), top_scale=(0.94, 0.94), top_uv=PAL["enemy_highlight"],
    )

    # Боковые броневые «когти»-оправы, обхватывающие кристалл по сторонам
    k.add_box(
        (0.48, 0.0, 0.14), (0.18, 0.34, 0.88), PAL["enemy_frame"],
        bevel=0.016, rot_deg=(0.0, -8.0, 0.0), taper_top=(0.68, 0.78), top_uv=PAL["enemy_highlight"], mirror_x=True,
    )

    # 3. Внешнее центральное ребро-эмиттер на лицевой стороне (-Y) для веерных выстрелов
    k.add_box((0.0, -0.22, -0.18), (0.28, 0.16, 0.78), PAL["enemy_shadow"], bevel=0.016, taper_top=(0.65, 0.75), top_uv=PAL["enemy_highlight"])
    k.add_box((0.0, -0.30, -0.14), (0.11, 0.06, 0.56), PAL["glow_cyan"], bevel=0.0)

    # Задний силовой якорь лепестка (+Y, обращён к ядру обелиска)
    k.add_box((0.0, 0.24, -0.18), (0.34, 0.14, 0.52), PAL["enemy_frame"], bevel=0.014)
    k.add_box((0.0, 0.31, -0.18), (0.18, 0.05, 0.26), PAL["glow_cyan"], bevel=0.0)

    obj, _ = k.build_object("Boss_ObeliskRavager_Petal", collection, pivot_mode="center")
    return obj


def make_assembled_preview_copy(core_obj, petal_obj, orbit_radius, orbit_z, petal_count, collection):
    """Combine core + 6 orbiting petal copies into one temp mesh for preview."""
    tmp_name = "_Preview_ObeliskRavager_Assembled"
    u.clear_objects(tmp_name)

    bm = bmesh.new()
    bm.from_mesh(core_obj.data)
    uv_dst = bm.loops.layers.uv.verify()

    for i in range(petal_count):
        ang_deg = i * (360.0 / petal_count) + 30.0
        ang_rad = math.radians(ang_deg)
        # Внешняя грань лепестка смотрит вдоль -Y; при повороте на ang_rad вокруг Z она смотрит наружу по (sin, -cos)
        px = orbit_radius * math.sin(ang_rad)
        py = -orbit_radius * math.cos(ang_rad)

        bm_p = bmesh.new()
        bm_p.from_mesh(petal_obj.data)
        # Лёгкий наклон верхушкой внутрь (-10° по X) открывает внешнюю грань камере 45° сверху
        xform = (
            Matrix.Translation((px, py, orbit_z))
            @ Euler((math.radians(-10.0), 0.0, ang_rad), "XYZ").to_matrix().to_4x4()
        )
        bmesh.ops.transform(bm_p, matrix=xform, verts=bm_p.verts)

        uv_src = bm_p.loops.layers.uv.verify()
        bm_p.verts.index_update()
        vmap = {v.index: bm.verts.new(v.co) for v in bm_p.verts}
        for f in bm_p.faces:
            nf = bm.faces.new([vmap[v.index] for v in f.verts])
            nf.smooth = False
            for l_dst, l_src in zip(nf.loops, f.loops):
                l_dst[uv_dst].uv = l_src[uv_src].uv
        bm_p.free()

    mesh = bpy.data.meshes.new(tmp_name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(core_obj.data.materials[0])
    mesh.update()

    obj = bpy.data.objects.new(tmp_name, mesh)
    collection.objects.link(obj)
    return obj


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    core, orbit_z = build_obelisk_core(col)
    petal = build_obelisk_petal(col)

    orbit_radius = 3.05
    petal_count = 6

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (core, petal):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    total_tris = count_tris(core) + count_tris(petal) * petal_count
    print(f"[TOTAL ASSEMBLED] 1 Core + {petal_count} Petals = {total_tris} tris")
    print(
        f"[UNITY TIP] Spawn {petal_count}x Boss_ObeliskRavager_Petal under an OrbitPivot at "
        f"localPosition = (0.0, {orbit_z:.3f}, 0.0), radius = {orbit_radius:.2f} m, tilt X = -10 deg"
    )

    ref_name = "Enemy_Dreadnought" if bpy.data.objects.get("Enemy_Dreadnought") else "Enemy_HoverTank"
    assembled = make_assembled_preview_copy(core, petal, orbit_radius, orbit_z, petal_count, col)
    try:
        u.render_comparison_preview([assembled], ref_name, PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects("_Preview_ObeliskRavager_Assembled")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()