"""Generate Batch 3 enemies (Enemy_AcidSprayer, Enemy_PrismGuard_Core, Enemy_PrismGuard_Ring)."""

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
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "batch3_preview.png")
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
    """Hard-surface / alien low-poly mesh builder with baked bevels and Mat_MasterPalette UVs."""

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

    def add_capsule(
        self,
        center,
        radius,
        length,
        segments,
        uv,
        axis="Y",
        rot_deg=(0.0, 0.0, 0.0),
        mirror_x=False,
    ):
        """Chunky 4-ring faceted pressurized vat / bio-pod."""
        axis_rot = {"Z": (0.0, 0.0, 0.0), "Y": (90.0, 0.0, 0.0), "X": (0.0, 90.0, 0.0)}[axis]
        half_l = length * 0.5
        rings_spec = [
            (-half_l, radius * 0.52),
            (-half_l * 0.55, radius),
            (half_l * 0.55, radius),
            (half_l, radius * 0.52),
        ]
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            rings = []
            for z_val, r_val in rings_spec:
                ring = []
                for i in range(segments):
                    ang = 2.0 * math.pi * i / segments
                    ring.append(sub.verts.new((math.cos(ang) * r_val, math.sin(ang) * r_val, z_val)))
                rings.append(ring)

            sub.faces.new(list(reversed(rings[0])))
            sub.faces.new(rings[-1])
            for r_idx in range(len(rings) - 1):
                r0, r1 = rings[r_idx], rings[r_idx + 1]
                for i in range(segments):
                    j = (i + 1) % segments
                    sub.faces.new([r0[i], r0[j], r1[j], r1[i]])

            rx = axis_rot[0] + rot_deg[0]
            ry = axis_rot[1] + (-rot_deg[1] if flip else rot_deg[1])
            rz = axis_rot[2] + (-rot_deg[2] if flip else rot_deg[2])
            rot_m = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv)

    def add_bipyramid(
        self,
        center,
        radius,
        half_height,
        segments,
        uv,
        cap_ratio=0.18,
        bevel=0.014,
        rot_z_deg=0.0,
    ):
        """Truncated faceted octahedron/prism core that bevels cleanly."""
        sub = bmesh.new()
        r_cap = radius * cap_ratio
        rings_spec = [
            (-half_height, r_cap),
            (0.0, radius),
            (half_height, r_cap),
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
        bevel=0.014,
        rot_z_deg=0.0,
    ):
        """Clean manifold hollow faceted ring (gyroscope halo)."""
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
            sub.faces.new([bo[i], bi[i], bi[j], bo[j]])  # bottom
            sub.faces.new([ti[i], to[i], to[j], ti[j]])  # top
            sub.faces.new([bo[i], bo[j], to[j], to[i]])  # outer
            sub.faces.new([bi[j], bi[i], ti[i], ti[j]])  # inner

        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
        self._bevel_all(sub, bevel)
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)), verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def add_repulsor(self, x, y, z_bottom, radius, glow_uv, segments=10, mirror_x=False):
        self.add_cylinder((x, y, z_bottom + 0.028), radius, 0.056, segments, PAL["enemy_frame"], mirror_x=mirror_x)
        self.add_cylinder((x, y, z_bottom + 0.014), radius * 0.68, 0.030, segments, glow_uv, mirror_x=mirror_x)

    def build_object(self, name, collection, pivot_mode="hover", hover_height=0.50):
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
        u.finalize_mesh(obj, pivot_mode=pivot_mode, hover_height=hover_height)
        return obj


def build_acid_sprayer(collection):
    """Biome 5 (Toxic_Swamp): bulky techno-organic hover carapace with 3 glowing toxin vats."""
    k = MeshKit()

    # 1. Нижние репульсоры
    k.add_repulsor(0.0, -0.52, 0.50, 0.24, PAL["glow_lime"], segments=10)
    k.add_repulsor(0.0, 0.42, 0.50, 0.28, PAL["glow_lime"], segments=10)

    # 2. Тёмная нижняя несущая рама
    frame_pts = [
        (-0.34, -0.92), (0.34, -0.92),
        (0.76, -0.25), (0.72, 0.55),
        (0.42, 0.96), (-0.42, 0.96),
        (-0.72, 0.55), (-0.76, -0.25),
    ]
    k.add_prism(
        frame_pts, 0.54, 0.72, PAL["enemy_frame"],
        bevel=0.018, bottom_scale=(0.86, 0.90),
    )

    # 3. Округлённо-гранёный бронепанцирь (2 яруса со скосами)
    shell_low_pts = [
        (-0.42, -0.94), (0.42, -0.94),
        (0.82, -0.32), (0.78, 0.56),
        (0.46, 0.92), (-0.46, 0.92),
        (-0.78, 0.56), (-0.82, -0.32),
    ]
    k.add_prism(
        shell_low_pts, 0.70, 0.96, PAL["enemy_slate"],
        bevel=0.022, top_scale=(0.82, 0.86), top_uv=PAL["ground_olive"],
    )

    shell_top_pts = [
        (-0.32, -0.68), (0.32, -0.68),
        (0.58, -0.14), (0.52, 0.52),
        (0.28, 0.76), (-0.28, 0.76),
        (-0.52, 0.52), (-0.58, -0.14),
    ]
    k.add_prism(
        shell_top_pts, 0.94, 1.15, PAL["enemy_shadow"],
        bevel=0.020, top_scale=(0.74, 0.78), top_uv=PAL["enemy_slate"],
    )

    # Центральный бронехребет + 3 поперечных ребра жёсткости + светящиеся жабры-вентиляторы
    k.add_box((0.0, 0.04, 1.17), (0.18, 1.02, 0.08), PAL["enemy_frame"], bevel=0.014, taper_top=(0.7, 0.9))
    for y_rib, w_rib in [(-0.34, 0.86), (0.04, 0.98), (0.40, 0.82)]:
        k.add_box((0.0, y_rib, 1.07), (w_rib, 0.11, 0.10), PAL["enemy_frame"], bevel=0.012, top_uv=PAL["black"])
    for y_vent in (-0.15, 0.22):
        k.add_box((0.36, y_vent, 1.03), (0.16, 0.14, 0.05), PAL["glow_lime"], bevel=0.0, rot_deg=(0.0, 22.0, 0.0), mirror_x=True)

    # 4. Переднее сопло-распылитель + боковые бронещитки «жвал»
    k.add_cylinder((0.0, -1.08, 0.82), 0.24, 0.42, 8, PAL["enemy_frame"], axis="Y", r_top=0.18, bevel=0.015)
    k.add_cylinder((0.0, -1.27, 0.82), 0.16, 0.08, 8, PAL["black"], axis="Y")
    k.add_cylinder((0.0, -1.29, 0.82), 0.11, 0.05, 8, PAL["glow_lime"], axis="Y")

    # Защитные скулы вокруг распылителя
    snout_guard = [
        (0.24, -1.24), (0.44, -1.04),
        (0.54, -0.72), (0.28, -0.78),
    ]
    k.add_prism(
        snout_guard, 0.68, 0.92, PAL["ground_olive"],
        bevel=0.016, top_scale=(0.82, 0.88), top_uv=PAL["enemy_highlight"], mirror_x=True,
    )

    # 5. Три крупных светящихся токсичных резервуара-капсулы (сзади по центру и по задним бортам)
    # Задний центральный резервуар
    k.add_capsule((0.0, 0.98, 0.84), 0.24, 0.72, 8, PAL["glow_lime"], axis="Y", rot_deg=(12.0, 0.0, 0.0))
    for y_clamp, z_clamp in [(0.82, 0.87), (1.10, 0.81)]:
        k.add_cylinder((0.0, y_clamp, z_clamp), 0.26, 0.07, 8, PAL["black"], axis="Y", rot_deg=(12.0, 0.0, 0.0))
    k.add_box((0.0, 1.32, 0.77), (0.22, 0.10, 0.22), PAL["enemy_frame"], bevel=0.014)

    # Два боковых задних резервуара под углом (отлично читаются сверху)
    k.add_capsule((0.76, 0.62, 0.80), 0.22, 0.76, 8, PAL["glow_lime"], axis="Y", rot_deg=(8.0, 0.0, -24.0), mirror_x=True)
    for off_y, off_x in [(-0.14, -0.06), (0.14, 0.06)]:
        k.add_cylinder(
            (0.76 + off_x, 0.62 + off_y, 0.80), 0.242, 0.07, 8, PAL["black"],
            axis="Y", rot_deg=(8.0, 0.0, -24.0), mirror_x=True,
        )
    # Бронескоба крепления боковых капсул к корпусу
    k.add_box((0.56, 0.56, 0.82), (0.30, 0.36, 0.18), PAL["enemy_frame"], bevel=0.014, rot_deg=(0.0, 0.0, -22.0), mirror_x=True)

    # 6. Два направленных вниз боковых ховер-колокола с бронекожухами
    k.add_cylinder((0.92, -0.22, 0.66), 0.25, 0.24, 8, PAL["enemy_frame"], axis="Z", r_top=0.17, rot_deg=(0.0, -14.0, 0.0), bevel=0.014, mirror_x=True)
    k.add_cylinder((0.94, -0.22, 0.55), 0.17, 0.05, 8, PAL["glow_lime"], axis="Z", rot_deg=(0.0, -14.0, 0.0), mirror_x=True)
    # Верхний бронекожух над ховер-колоколом
    hood_pts = [
        (0.68, -0.52), (1.06, -0.38),
        (1.06, 0.04), (0.68, 0.08),
    ]
    k.add_prism(
        hood_pts, 0.76, 0.94, PAL["enemy_base"],
        bevel=0.018, top_scale=(0.82, 0.84), top_uv=PAL["ground_olive"], mirror_x=True,
    )

    return k.build_object("Enemy_AcidSprayer", collection, pivot_mode="hover", hover_height=0.50)


def build_prism_guard_core(collection):
    """Biome 4 (Alien_HiveCore): floating faceted octahedron core in layered alien armor ribs."""
    k = MeshKit()
    cz = 0.0  # строим симметрично вокруг 0, затем finalize_mesh(hover) поднимет на hover_height

    # 1. Центральный светящийся октаэдр-ядро + экваториальный энергетический пояс
    k.add_bipyramid((0.0, 0.0, cz), radius=0.44, half_height=0.54, segments=8, uv=PAL["glow_cyan"], cap_ratio=0.16, bevel=0.012, rot_z_deg=22.5)
    k.add_cylinder((0.0, 0.0, cz), 0.47, 0.12, 8, PAL["glow_purple"], axis="Z", bevel=0.008)

    # 2. Четыре диагональных многослойных броневых ребра, охватывающих ядро (с прорезями для свечения)
    for ang_deg in (45.0, 135.0, 225.0, 315.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        # Основная внешняя бронеплита ребра
        k.add_box(
            (ca * 0.42, sa * 0.42, cz),
            (0.24, 0.24, 0.76),
            PAL["enemy_dreadnought"],
            bevel=0.018,
            rot_deg=(0.0, 0.0, ang_deg),
            taper_top=(0.76, 0.76),
            top_uv=PAL["enemy_highlight"],
        )
        # Наклонный верхний и нижний «коготь» брони, сходящийся к полюсам
        k.add_box(
            (ca * 0.26, sa * 0.26, cz + 0.34),
            (0.22, 0.18, 0.26),
            PAL["enemy_frame"],
            bevel=0.014,
            rot_deg=(0.0, 34.0, ang_deg),
            top_uv=PAL["enemy_base"],
        )
        k.add_box(
            (ca * 0.26, sa * 0.26, cz - 0.34),
            (0.22, 0.18, 0.26),
            PAL["enemy_frame"],
            bevel=0.014,
            rot_deg=(0.0, -34.0, ang_deg),
        )

    # 3. Верхняя бронированная корона и нижний репульсорный якорь
    k.add_cylinder((0.0, 0.0, cz + 0.50), 0.24, 0.11, 8, PAL["enemy_frame"], axis="Z", r_top=0.14, bevel=0.014)
    k.add_cylinder((0.0, 0.0, cz + 0.57), 0.11, 0.06, 8, PAL["glow_cyan"], axis="Z")

    k.add_cylinder((0.0, 0.0, cz - 0.50), 0.26, 0.10, 8, PAL["enemy_frame"], axis="Z", r_top=0.20, bevel=0.012)
    k.add_cylinder((0.0, 0.0, cz - 0.55), 0.14, 0.04, 8, PAL["glow_cyan"], axis="Z")

    # 4. Выраженный носовой сенсор-клюв вдоль -Y (чтобы в бою чётко читалось направление взгляда)
    beak_pts = [
        (-0.14, -0.74), (0.14, -0.74),
        (0.24, -0.38), (-0.24, -0.38),
    ]
    k.add_prism(
        beak_pts, cz - 0.14, cz + 0.18, PAL["enemy_dreadnought"],
        bevel=0.016, top_scale=(0.78, 0.85), top_uv=PAL["enemy_highlight"],
    )
    k.add_box((0.0, -0.66, cz + 0.14), (0.14, 0.20, 0.05), PAL["glow_purple"], bevel=0.0)

    obj = k.build_object("Enemy_PrismGuard_Core", collection, pivot_mode="hover", hover_height=0.52)

    # Вычисляем точную высоту геометрического центра ядра для стыковки кольца в Unity
    zs = [v.co.z for v in obj.data.vertices]
    core_center_z = 0.5 * (min(zs) + max(zs))
    return obj, core_center_z


def build_prism_guard_ring(collection):
    """Biome 4 (Alien_HiveCore): separate hollow gyroscope ring with 4 cardinal node fins."""
    k = MeshKit()

    # 1. Основное полое 8-гранное бронекольцо (внутренний радиус 0.78 м — запас вокруг ядра)
    k.add_hollow_ring(
        (0.0, 0.0, 0.0), r_in=0.78, r_out=0.98, half_h=0.11, segments=8,
        uv=PAL["enemy_dreadnought"], top_uv=PAL["enemy_highlight"], bevel=0.018, rot_z_deg=22.5,
    )

    # Внутренний светящийся энергетический обод
    k.add_hollow_ring(
        (0.0, 0.0, 0.0), r_in=0.73, r_out=0.80, half_h=0.055, segments=8,
        uv=PAL["glow_cyan"], bevel=0.0, rot_z_deg=22.5,
    )

    # 2. Четыре массивных кардинальных силовых узла-плавника (0°, 90°, 180°, 270°)
    for ang_deg in (0.0, 90.0, 180.0, 270.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)

        # Тёмный корпус узла, охватывающий кольцо
        k.add_box(
            (ca * 0.95, sa * 0.95, 0.0),
            (0.32, 0.28, 0.28),
            PAL["enemy_frame"],
            bevel=0.018,
            rot_deg=(0.0, 0.0, ang_deg),
            taper_top=(0.82, 0.82),
            top_uv=PAL["enemy_base"],
        )
        # Выступающий наружу острый силовой плавник
        k.add_box(
            (ca * 1.14, sa * 1.14, 0.0),
            (0.24, 0.14, 0.16),
            PAL["enemy_dreadnought"],
            bevel=0.014,
            rot_deg=(0.0, 0.0, ang_deg),
            taper_top=(0.75, 0.75),
            top_uv=PAL["enemy_highlight"],
        )
        # Светящийся эмиттер на вершине узла
        k.add_box(
            (ca * 1.04, sa * 1.04, 0.145),
            (0.18, 0.10, 0.04),
            PAL["glow_purple"],
            bevel=0.0,
            rot_deg=(0.0, 0.0, ang_deg),
        )

    # 3. Промежуточные броневые накладки между узлами
    for ang_deg in (45.0, 135.0, 225.0, 315.0):
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        k.add_box(
            (ca * 0.89, sa * 0.89, 0.115),
            (0.14, 0.30, 0.05),
            PAL["enemy_frame"],
            bevel=0.010,
            rot_deg=(0.0, 0.0, ang_deg),
        )

    # Пивот строго в центре кольца (0, 0, 0) для вращения/наклона в Unity
    return k.build_object("Enemy_PrismGuard_Ring", collection, pivot_mode="center")


def make_assembled_preview_copy(core_obj, ring_obj, core_center_z, collection):
    """Create temporary combined copy of Core + Ring so preview shows the assembled enemy."""
    u.clear_objects("_Preview_PrismGuard_Assembled")

    bm = bmesh.new()
    bm.from_mesh(core_obj.data)

    bm_ring = bmesh.new()
    bm_ring.from_mesh(ring_obj.data)
    bmesh.ops.transform(bm_ring, matrix=Matrix.Translation((0.0, 0.0, core_center_z)), verts=bm_ring.verts)

    # Переносим кольцо в общий bmesh с сохранением UV
    uv_dst = bm.loops.layers.uv.verify()
    uv_src = bm_ring.loops.layers.uv.verify()
    bm_ring.verts.index_update()
    vmap = {v.index: bm.verts.new(v.co) for v in bm_ring.verts}
    for f in bm_ring.faces:
        nf = bm.faces.new([vmap[v.index] for v in f.verts])
        nf.smooth = False
        for l_dst, l_src in zip(nf.loops, f.loops):
            l_dst[uv_dst].uv = l_src[uv_src].uv
    bm_ring.free()

    mesh = bpy.data.meshes.new("_Preview_PrismGuard_Assembled")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(core_obj.data.materials[0])
    mesh.update()

    obj = bpy.data.objects.new("_Preview_PrismGuard_Assembled", mesh)
    collection.objects.link(obj)
    return obj


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    sprayer = build_acid_sprayer(col)
    prism_core, core_center_z = build_prism_guard_core(col)
    prism_ring = build_prism_guard_ring(col)

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (sprayer, prism_core, prism_ring):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print(
        f"[UNITY TIP] Parent Enemy_PrismGuard_Ring under Enemy_PrismGuard_Core "
        f"at localPosition = (0.0, {core_center_z:.3f}, 0.0)"
    )

    if bpy.data.objects.get("Enemy_HoverTank") is not None:
        assembled = make_assembled_preview_copy(prism_core, prism_ring, core_center_z, col)
        try:
            u.render_comparison_preview([sprayer, assembled], "Enemy_HoverTank", PREVIEW_PATH)
            print(f"[PREVIEW] {PREVIEW_PATH}")
        finally:
            u.clear_objects("_Preview_PrismGuard_Assembled")
    else:
        print("[WARN] Reference 'Enemy_HoverTank' not found — preview skipped.")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()