"""Generate Boss 4E (Boss_ArchitectCore_Center + Ring + OrbitalCannon) for Alien_HiveCore."""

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
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "boss_architect_preview.png")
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
    """Alien-architect hard-surface low-poly mesh builder with baked bevels and palette UVs."""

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
        bevel=0.022,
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

    def add_arc_block(
        self,
        center_z,
        r_in,
        r_out,
        half_h,
        ang_start_deg,
        ang_end_deg,
        steps,
        uv,
        top_uv=None,
        bevel=0.018,
    ):
        """Solid curved polygonal armor arc segment between two angles."""
        sub = bmesh.new()
        bi, bo, to, ti = [], [], [], []
        for s in range(steps + 1):
            t = s / float(steps)
            ang = math.radians(ang_start_deg + (ang_end_deg - ang_start_deg) * t)
            ca, sa = math.cos(ang), math.sin(ang)
            bi.append(sub.verts.new((ca * r_in, sa * r_in, center_z - half_h)))
            bo.append(sub.verts.new((ca * r_out, sa * r_out, center_z - half_h)))
            to.append(sub.verts.new((ca * r_out, sa * r_out, center_z + half_h)))
            ti.append(sub.verts.new((ca * r_in, sa * r_in, center_z + half_h)))

        for s in range(steps):
            sub.faces.new([bo[s], bi[s], bi[s + 1], bo[s + 1]])
            sub.faces.new([ti[s], to[s], to[s + 1], ti[s + 1]])
            sub.faces.new([bo[s], bo[s + 1], to[s + 1], to[s]])
            sub.faces.new([bi[s + 1], bi[s], ti[s], ti[s + 1]])

        # End caps
        sub.faces.new([bi[0], bo[0], to[0], ti[0]])
        sub.faces.new([bo[-1], bi[-1], ti[-1], to[-1]])

        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
        self._bevel_all(sub, bevel)
        self._merge(sub, uv, top_uv=top_uv)

    def add_faceted_core(self, center, radius, half_h, segments, uv, top_uv=None, rot_z_deg=22.5):
        """Multi-tiered faceted alien sphere-octahedron core."""
        rings_spec = [
            (-1.00, 0.22),
            (-0.58, 0.78),
            (0.00, 1.00),
            (0.58, 0.78),
            (1.00, 0.22),
        ]
        sub = bmesh.new()
        rot_rad = math.radians(rot_z_deg)
        rings = []
        for z_f, r_f in rings_spec:
            ring = []
            for i in range(segments):
                ang = rot_rad + 2.0 * math.pi * i / segments
                ring.append(sub.verts.new((math.cos(ang) * radius * r_f, math.sin(ang) * radius * r_f, z_f * half_h)))
            rings.append(ring)

        sub.faces.new(list(reversed(rings[0])))
        sub.faces.new(rings[-1])
        for r_idx in range(len(rings) - 1):
            r0, r1 = rings[r_idx], rings[r_idx + 1]
            for i in range(segments):
                j = (i + 1) % segments
                sub.faces.new([r0[i], r0[j], r1[j], r1[i]])

        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)), verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def build_object(self, name, collection, pivot_mode="hover", hover_height=0.80):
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


def build_architect_center(collection):
    """Biome 4 (Alien_HiveCore): colossal multi-tiered floating sphere-octahedron core with armor ribs & crown."""
    k = MeshKit()
    cz = 2.35  # экватор центрального ядра

    # 1. Центральная многоуровневая светящаяся сфера-октаэдр + экваториальный пурпурный пояс
    k.add_faceted_core((0.0, 0.0, cz), radius=1.22, half_h=1.26, segments=8, uv=PAL["glow_cyan"], top_uv=PAL["glow_ice_white"], rot_z_deg=22.5)
    k.add_cylinder((0.0, 0.0, cz), 1.28, 0.28, 8, PAL["glow_purple"], bevel=0.012, rot_z_offset=22.5)

    # 2. Экваториальное сегментированное бронекольцо ядра
    k.add_hollow_ring(
        (0.0, 0.0, cz), r_in=1.20, r_out=1.58, half_h=0.22, segments=8,
        uv=PAL["enemy_frame"], top_uv=PAL["enemy_highlight"], bevel=0.022, rot_z_deg=22.5,
    )

    # 3. Четыре главных диагональных броневых дуги (меридианы на 45°, 135°, 225°, 315°)
    for ang_deg in (45.0, 135.0, 225.0, 315.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)

        # Центральный массивный бронеблок на экваторе дуги
        k.add_box(
            (ca * 1.46, sa * 1.46, cz), (0.56, 0.58, 0.86), PAL["enemy_dreadnought"],
            bevel=0.024, rot_deg=(0.0, 0.0, ang_deg), taper_top=(0.86, 0.86), top_uv=PAL["enemy_highlight"],
        )
        # Верхняя наклонённая внутрь бронедуга (сходится к короне)
        k.add_box(
            (ca * 1.12, sa * 1.12, cz + 0.82), (0.44, 0.48, 0.96), PAL["enemy_shadow"],
            bevel=0.022, rot_deg=(0.0, -34.0, ang_deg), taper_top=(0.72, 0.78), top_uv=PAL["enemy_highlight"],
        )
        # Нижняя наклонённая внутрь бронедуга (сходится к нижнему репульсору)
        k.add_box(
            (ca * 1.12, sa * 1.12, cz - 0.82), (0.44, 0.48, 0.96), PAL["enemy_frame"],
            bevel=0.022, rot_deg=(0.0, 34.0, ang_deg), taper_top=(0.78, 0.82),
        )
        # Внешнее тёмное ребро-стабилизатор + золотой/янтарный акцент Архитектора
        k.add_box(
            (ca * 1.72, sa * 1.72, cz), (0.28, 0.24, 0.68), PAL["enemy_frame"],
            bevel=0.016, rot_deg=(0.0, 0.0, ang_deg), top_uv=PAL["accent_orange_gold"],
        )
        k.add_box(
            (ca * 1.84, sa * 1.84, cz), (0.09, 0.14, 0.44), PAL["glow_purple"],
            bevel=0.0, rot_deg=(0.0, 0.0, ang_deg),
        )

    # 4. Четыре кардинальных проектора-излучателя (0°, 90°, 180°, 270° — под фазу вращающихся лучей!)
    for ang_deg in (0.0, 90.0, 180.0, 270.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)

        k.add_box(
            (ca * 1.48, sa * 1.48, cz), (0.48, 0.44, 0.48), PAL["enemy_frame"],
            bevel=0.018, rot_deg=(0.0, 0.0, ang_deg), taper_top=(0.82, 0.82), top_uv=PAL["enemy_base"],
        )
        # Яркая линза-эмиттер луча
        k.add_box(
            (ca * 1.72, sa * 1.72, cz), (0.14, 0.26, 0.26), PAL["glow_cyan"],
            bevel=0.0, rot_deg=(0.0, 0.0, ang_deg),
        )
        # Верхний гребень-усиление между главными дугами
        k.add_box(
            (ca * 0.96, sa * 0.96, cz + 0.94), (0.26, 0.22, 0.54), PAL["enemy_dreadnought"],
            bevel=0.014, rot_deg=(0.0, -38.0, ang_deg), top_uv=PAL["accent_orange_gold"],
        )

    # 5. Верхняя светящаяся корона Архитектора (ярко читается с 45° камеры сверху)
    k.add_hollow_ring(
        (0.0, 0.0, cz + 1.28), r_in=0.56, r_out=0.98, half_h=0.14, segments=8,
        uv=PAL["enemy_dreadnought"], top_uv=PAL["enemy_highlight"], bevel=0.018, rot_z_deg=22.5,
    )
    k.add_hollow_ring(
        (0.0, 0.0, cz + 1.45), r_in=0.46, r_out=0.72, half_h=0.07, segments=8,
        uv=PAL["glow_cyan"], bevel=0.0, rot_z_deg=22.5,
    )
    # 4 зубца-пилона короны
    for ang_deg in (45.0, 135.0, 225.0, 315.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        k.add_box(
            (ca * 0.78, sa * 0.78, cz + 1.56), (0.22, 0.24, 0.36), PAL["enemy_frame"],
            bevel=0.014, rot_deg=(0.0, 12.0, ang_deg), taper_top=(0.55, 0.65), top_uv=PAL["accent_orange_gold"],
        )
    # Центральный парящий кристалл-вершина внутри короны
    k.add_faceted_core((0.0, 0.0, cz + 1.62), radius=0.34, half_h=0.42, segments=8, uv=PAL["glow_purple"], top_uv=PAL["glow_cyan"], rot_z_deg=22.5)

    # 6. Нижний гравитационный якорь-репульсор (Z = 0.80..1.20)
    k.add_cylinder((0.0, 0.0, cz - 1.32), 0.74, 0.26, 8, PAL["enemy_frame"], r_top=0.92, bevel=0.018, rot_z_offset=22.5)
    k.add_cylinder((0.0, 0.0, cz - 1.48), 0.44, 0.14, 8, PAL["enemy_dreadnought"], r_top=0.62, bevel=0.014, rot_z_offset=22.5)
    k.add_cylinder((0.0, 0.0, cz - 1.56), 0.34, 0.06, 8, PAL["glow_cyan"], rot_z_offset=22.5)

    obj, shift = k.build_object("Boss_ArchitectCore_Center", collection, pivot_mode="hover", hover_height=0.80)
    equator_z = cz + shift.z
    return obj, equator_z


def build_architect_ring(collection):
    """Biome 4 (Alien_HiveCore): large hollow outer structural halo ring (pivot strictly at (0,0,0))."""
    k = MeshKit()

    # 1. Непрерывный внутренний светящийся энергетический канал (12 граней)
    k.add_hollow_ring(
        (0.0, 0.0, 0.0), r_in=2.14, r_out=2.34, half_h=0.09, segments=12,
        uv=PAL["glow_cyan"], bevel=0.0, rot_z_deg=15.0,
    )

    # 2. Непрерывная тёмная силовая несущая рама кольца
    k.add_hollow_ring(
        (0.0, 0.0, 0.0), r_in=2.30, r_out=2.66, half_h=0.16, segments=12,
        uv=PAL["enemy_frame"], top_uv=PAL["enemy_shadow"], bevel=0.018, rot_z_deg=15.0,
    )

    # 3. Шесть массивных геометрических бронедуг (чередуются со светящимися зазорами через каждые 60°)
    for i in range(6):
        base_ang = i * 60.0
        # Внешняя броневая дуга длиной 40° (между дугами остаются 20° светящиеся перемычки)
        k.add_arc_block(
            center_z=0.0, r_in=2.36, r_out=2.86, half_h=0.22,
            ang_start_deg=base_ang - 20.0, ang_end_deg=base_ang + 20.0, steps=2,
            uv=PAL["enemy_dreadnought"], top_uv=PAL["enemy_highlight"], bevel=0.020,
        )
        # Утопленная светящаяся полоса сверху дуги
        k.add_arc_block(
            center_z=0.23, r_in=2.50, r_out=2.68, half_h=0.03,
            ang_start_deg=base_ang - 14.0, ang_end_deg=base_ang + 14.0, steps=2,
            uv=PAL["glow_purple"], bevel=0.0,
        )

        # Выступающий наружу геометрический силовой узел в центре каждой дуги
        rad = math.radians(base_ang)
        ca, sa = math.cos(rad), math.sin(rad)
        k.add_box(
            (ca * 2.94, sa * 2.94, 0.0), (0.36, 0.42, 0.34), PAL["enemy_frame"],
            bevel=0.018, rot_deg=(0.0, 0.0, base_ang), taper_top=(0.76, 0.80), top_uv=PAL["accent_orange_gold"],
        )
        k.add_box(
            (ca * 3.12, sa * 3.12, 0.0), (0.14, 0.22, 0.18), PAL["glow_cyan"],
            bevel=0.0, rot_deg=(0.0, 0.0, base_ang),
        )

        # Светящийся энергетический мост в зазоре между дугами (base_ang + 30°)
        gap_ang = base_ang + 30.0
        g_rad = math.radians(gap_ang)
        gca, gsa = math.cos(g_rad), math.sin(g_rad)
        k.add_box(
            (gca * 2.54, gsa * 2.54, 0.0), (0.28, 0.46, 0.14), PAL["glow_cyan"],
            bevel=0.0, rot_deg=(0.0, 0.0, gap_ang),
        )

    obj, _ = k.build_object("Boss_ArchitectCore_Ring", collection, pivot_mode="center")
    return obj


def build_architect_orbital_cannon(collection):
    """Biome 4 (Alien_HiveCore): standalone floating orbital cannon pod with twin prongs (-Y forward)."""
    k = MeshKit()

    # 1. Тёмная несущая база корпуса пушки
    base_pts = [
        (-0.46, -0.35), (0.46, -0.35),
        (0.56, 0.20), (0.36, 0.72),
        (-0.36, 0.72), (-0.56, 0.20),
    ]
    k.add_prism(
        base_pts, -0.24, 0.06, PAL["enemy_frame"],
        bevel=0.018, bottom_scale=(0.82, 0.88),
    )

    # 2. Верхняя угловатая броня корпуса пушки
    hull_pts = [
        (-0.52, -0.32), (0.52, -0.32),
        (0.62, 0.24), (0.40, 0.74),
        (-0.40, 0.74), (-0.62, 0.24),
    ]
    k.add_prism(
        hull_pts, 0.02, 0.30, PAL["enemy_dreadnought"],
        bevel=0.022, top_scale=(0.78, 0.84), top_uv=PAL["enemy_highlight"],
    )

    # Утопленное светящееся ядро-реактор сверху (точка прицела и читаемости сверху)
    k.add_cylinder((0.0, 0.20, 0.31), 0.22, 0.06, 6, PAL["enemy_frame"], bevel=0.010)
    k.add_cylinder((0.0, 0.20, 0.34), 0.14, 0.05, 6, PAL["glow_cyan"])

    # Кормовой стабилизатор-киль и ховер-сопло (+Y)
    k.add_box((0.0, 0.76, 0.04), (0.44, 0.24, 0.32), PAL["enemy_frame"], bevel=0.016, taper_top=(0.76, 0.82), top_uv=PAL["accent_orange_gold"])
    k.add_box((0.0, 0.89, 0.04), (0.28, 0.05, 0.16), PAL["glow_purple"], bevel=0.0)

    # 3. Две мощных передних раздвоенных «клешни»-излучателя (вдоль -Y)
    prong_pts = [
        (0.20, -1.24), (0.38, -1.16),
        (0.52, -0.24), (0.22, -0.24),
    ]
    k.add_prism(
        prong_pts, -0.18, 0.22, PAL["enemy_dreadnought"],
        bevel=0.018, bottom_scale=(0.86, 0.94), top_scale=(0.82, 0.94),
        top_uv=PAL["enemy_highlight"], mirror_x=True,
    )
    # Внутренние светящиеся рельсы-ускорители на гранях клешней
    k.add_box((0.20, -0.76, 0.02), (0.07, 0.88, 0.18), PAL["glow_cyan"], bevel=0.0, mirror_x=True)
    # Внешние тёмные бронещитки и золотые акценты на клешнях
    k.add_box((0.46, -0.66, 0.04), (0.14, 0.62, 0.24), PAL["enemy_frame"], bevel=0.014, rot_deg=(0.0, 0.0, 7.0), top_uv=PAL["accent_orange_gold"], mirror_x=True)

    # 4. Парящая фокусирующая сфера-эмиттер между излучателями
    k.add_faceted_core((0.0, -0.68, 0.02), radius=0.16, half_h=0.16, segments=6, uv=PAL["glow_purple"], top_uv=PAL["glow_cyan"])

    obj, _ = k.build_object("Boss_ArchitectCore_OrbitalCannon", collection, pivot_mode="center")
    fire_pt = Vector((0.0, -1.28, 0.02))
    return obj, fire_pt


def _append_mesh_transformed(dst_bm, src_mesh, xform):
    uv_dst = dst_bm.loops.layers.uv.verify()
    tmp = bmesh.new()
    tmp.from_mesh(src_mesh)
    bmesh.ops.transform(tmp, matrix=xform, verts=tmp.verts)
    uv_src = tmp.loops.layers.uv.verify()
    tmp.verts.index_update()
    vmap = {v.index: dst_bm.verts.new(v.co) for v in tmp.verts}
    for f in tmp.faces:
        nf = dst_bm.faces.new([vmap[v.index] for v in f.verts])
        nf.smooth = False
        for l_dst, l_src in zip(nf.loops, f.loops):
            l_dst[uv_dst].uv = l_src[uv_src].uv
    tmp.free()


def make_assembled_preview_copy(center_obj, ring_obj, cannon_obj, equator_z, orbit_radius, cannon_count, collection):
    """Combine Center + tilted Ring + 4 OrbitalCannons into one temp mesh for preview."""
    tmp_name = "_Preview_ArchitectCore_Assembled"
    u.clear_objects(tmp_name)

    bm = bmesh.new()
    bm.from_mesh(center_obj.data)

    # Кольцо с лёгким гироскопическим наклоном вокруг центра ядра
    ring_xform = (
        Matrix.Translation((0.0, 0.0, equator_z))
        @ Euler((math.radians(9.0), math.radians(-6.0), math.radians(15.0)), "XYZ").to_matrix().to_4x4()
    )
    _append_mesh_transformed(bm, ring_obj.data, ring_xform)

    # 4 орбитальных пушки по диагоналям (45°, 135°, 225°, 315°)
    for i in range(cannon_count):
        ang_deg = 45.0 + i * (360.0 / cannon_count)
        ang_rad = math.radians(ang_deg)
        px = orbit_radius * math.sin(ang_rad)
        py = -orbit_radius * math.cos(ang_rad)
        cannon_xform = (
            Matrix.Translation((px, py, equator_z))
            @ Euler((0.0, 0.0, ang_rad), "XYZ").to_matrix().to_4x4()
        )
        _append_mesh_transformed(bm, cannon_obj.data, cannon_xform)

    mesh = bpy.data.meshes.new(tmp_name)
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(center_obj.data.materials[0])
    mesh.update()

    obj = bpy.data.objects.new(tmp_name, mesh)
    collection.objects.link(obj)
    return obj


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    center, equator_z = build_architect_center(col)
    ring = build_architect_ring(col)
    cannon, fire_pt = build_architect_orbital_cannon(col)

    orbit_radius = 3.90
    cannon_count = 4

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (center, ring, cannon):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    total_tris = count_tris(center) + count_tris(ring) + count_tris(cannon) * cannon_count
    print(f"[TOTAL ASSEMBLED] 1 Center + 1 Ring + {cannon_count} Cannons = {total_tris} tris")
    print(
        f"[UNITY TIP] Parent Boss_ArchitectCore_Ring under Center at localPosition = (0.0, {equator_z:.3f}, 0.0)"
    )
    print(
        f"[UNITY TIP] Spawn {cannon_count}x Boss_ArchitectCore_OrbitalCannon under CannonOrbitPivot at "
        f"localPosition = (0.0, {equator_z:.3f}, 0.0), radius = {orbit_radius:.2f} m, angles = 45..315 step 90"
    )
    print(
        f"[UNITY TIP] Cannon FirePoint local ~= (0.0, {fire_pt.z:.3f}, {abs(fire_pt.y):.3f} along cannon forward)"
    )

    ref_name = "Enemy_Dreadnought" if bpy.data.objects.get("Enemy_Dreadnought") else "Enemy_HoverTank"
    assembled = make_assembled_preview_copy(center, ring, cannon, equator_z, orbit_radius, cannon_count, col)
    try:
        u.render_comparison_preview([assembled], ref_name, PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects("_Preview_ArchitectCore_Assembled")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()