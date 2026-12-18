"""Generate Boss 4D (Boss_SwarmMother_Hull + Boss_SwarmMother_TentacleEmitter) for Toxic_Swamp."""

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
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "boss_swarmmother_preview.png")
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
    """Techno-organic / hard-surface low-poly mesh builder with baked bevels and palette UVs."""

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

    def add_spore_sac(self, center, rx, ry, rz, uv, segments=8, rot_deg=(0.0, 0.0, 0.0)):
        """Chunky faceted bio-ovoid spore sac (low-poly, crisp silhouette)."""
        rings_spec = [
            (-1.0, 0.34),
            (-0.55, 0.88),
            (0.0, 1.0),
            (0.55, 0.82),
            (1.0, 0.28),
        ]
        sub = bmesh.new()
        rings = []
        for z_f, r_f in rings_spec:
            ring = []
            for i in range(segments):
                ang = 2.0 * math.pi * i / segments
                ring.append(sub.verts.new((math.cos(ang) * rx * r_f, math.sin(ang) * ry * r_f, z_f * rz)))
            rings.append(ring)

        sub.faces.new(list(reversed(rings[0])))
        sub.faces.new(rings[-1])
        for r_idx in range(len(rings) - 1):
            r0, r1 = rings[r_idx], rings[r_idx + 1]
            for i in range(segments):
                j = (i + 1) % segments
                sub.faces.new([r0[i], r0[j], r1[j], r1[i]])

        rot_m = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=sub.verts)
        self._merge(sub, uv)

    def add_hover_bell(self, x, y, z_bottom, r_bot, r_top, height, glow_uv, tilt_deg=(0.0, 0.0, 0.0)):
        self.add_cylinder((x, y, z_bottom + height * 0.5), r_bot, height, 8, PAL["enemy_frame"], r_top=r_top, rot_deg=tilt_deg, bevel=0.018)
        self.add_cylinder((x, y, z_bottom + 0.04), r_bot * 0.68, 0.06, 8, glow_uv, rot_deg=tilt_deg)

    def build_object(self, name, collection, pivot_mode="hover", hover_height=0.72, keep_origin=False):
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


def build_swarm_mother_hull(collection):
    """Biome 5 (Toxic_Swamp): massive asymmetric biomechanical hover carapace with spore sacs & brood maw."""
    k = MeshKit()

    # 1. Нижние ховер-колокола (центральный + 4 асимметрично разнесённых бортовых)
    k.add_hover_bell(0.0, 0.15, 0.72, 0.72, 0.54, 0.34, PAL["glow_lime"])
    k.add_hover_bell(1.88, -1.25, 0.74, 0.44, 0.32, 0.36, PAL["glow_lime"], tilt_deg=(0.0, -14.0, 0.0))
    k.add_hover_bell(-1.76, -1.32, 0.74, 0.42, 0.30, 0.36, PAL["glow_lime"], tilt_deg=(0.0, 14.0, 0.0))
    k.add_hover_bell(1.96, 1.48, 0.74, 0.48, 0.34, 0.38, PAL["glow_lime"], tilt_deg=(0.0, -12.0, 0.0))
    k.add_hover_bell(-1.82, 1.38, 0.74, 0.46, 0.33, 0.38, PAL["glow_lime"], tilt_deg=(0.0, 12.0, 0.0))

    # 2. Тёмная несущая рама-подбрюшье (лёгкая органическая асимметрия)
    under_pts = [
        (-1.18, -2.55), (1.12, -2.62),
        (2.38, -0.95), (2.52, 0.92),
        (1.62, 2.68), (-1.42, 2.52),
        (-2.28, 0.96), (-2.18, -1.02),
    ]
    k.add_prism(
        under_pts, 0.88, 1.32, PAL["enemy_frame"],
        bevel=0.030, bottom_scale=(0.82, 0.86), top_scale=(0.98, 0.98),
    )

    # 3. Основной купольный асимметричный панцирь (3 ступенчатых яруса)
    shell_tier1 = [
        (-1.26, -2.68), (1.22, -2.74),
        (2.58, -1.04), (2.74, 0.98),
        (1.78, 2.86), (-1.52, 2.66),
        (-2.46, 1.04), (-2.34, -1.10),
    ]
    k.add_prism(
        shell_tier1, 1.26, 1.88, PAL["enemy_slate"],
        bevel=0.034, top_scale=(0.82, 0.86), top_offset=(0.12, 0.08),
        top_uv=PAL["ground_olive"],
    )

    shell_tier2 = [
        (-0.98, -2.02), (1.06, -2.08),
        (2.08, -0.58), (2.22, 0.96),
        (1.42, 2.26), (-1.18, 2.12),
        (-1.90, 0.82), (-1.82, -0.68),
    ]
    k.add_prism(
        shell_tier2, 1.82, 2.46, PAL["enemy_shadow"],
        bevel=0.030, top_scale=(0.76, 0.80), top_offset=(0.14, 0.14),
        top_uv=PAL["enemy_slate"],
    )

    # Асимметричный верхний горб-панцирь (смещён слегка в +X / +Y)
    hump_pts = [
        (-0.72, -1.24), (0.86, -1.16),
        (1.42, 0.14), (1.16, 1.48),
        (-0.56, 1.44), (-1.12, 0.24),
    ]
    k.add_prism(
        hump_pts, 2.38, 2.86, PAL["enemy_shadow"],
        bevel=0.026, top_scale=(0.70, 0.74), top_offset=(0.10, 0.08),
        top_uv=PAL["ground_olive"],
    )

    # 4. Мощные сегментированные броневые рёбра поверх купола + светящиеся дыхательные щели
    k.add_box((0.08, -0.10, 2.90), (0.42, 2.25, 0.20), PAL["enemy_frame"], bevel=0.020, taper_top=(0.68, 0.88), top_uv=PAL["enemy_base"])
    rib_specs = [
        (-0.02, -1.35, 2.22, 2.28, -5.0),
        (0.06, -0.45, 2.74, 2.52, -3.0),
        (0.14, 0.48, 2.82, 2.60, 4.0),
        (0.10, 1.32, 2.30, 2.36, 7.0),
    ]
    for rx, ry, rw, rz, yaw in rib_specs:
        k.add_box((rx, ry, rz), (rw, 0.28, 0.24), PAL["enemy_frame"], bevel=0.018, rot_deg=(0.0, 0.0, yaw), top_uv=PAL["black"])

    # Светящиеся жабры-вентиляторы между рёбрами по бокам купола
    for vy in (-0.90, 0.02, 0.90):
        k.add_box((1.28, vy, 2.16), (0.36, 0.34, 0.11), PAL["glow_lime"], bevel=0.0, rot_deg=(0.0, 28.0, 0.0))
        k.add_box((-1.16, vy - 0.06, 2.12), (0.34, 0.32, 0.11), PAL["glow_lime"], bevel=0.0, rot_deg=(0.0, -28.0, 0.0))

    # Асимметричная усиленная бронепластина-наплечник на левом (-X) переднем борту
    shoulder_pts = [
        (-2.52, -1.28), (-1.46, -1.86),
        (-1.32, -0.18), (-2.42, 0.14),
    ]
    k.add_prism(
        shoulder_pts, 1.62, 2.18, PAL["enemy_base"],
        bevel=0.024, top_scale=(0.80, 0.84), top_uv=PAL["ground_olive"],
    )

    # 5. Передняя выводковая «пасть» (спавн камикадзе) с хитиновыми жвалами вдоль -Y
    k.add_box((0.0, -2.68, 1.56), (1.76, 0.78, 0.74), PAL["enemy_frame"], bevel=0.026, taper_top=(0.86, 0.92), top_uv=PAL["enemy_shadow"])
    # Тёмная полость и светящаяся глотка выводка
    k.add_box((0.0, -3.05, 1.48), (1.18, 0.18, 0.44), PAL["black"], bevel=0.0)
    k.add_box((0.0, -3.09, 1.48), (0.94, 0.08, 0.30), PAL["glow_lime"], bevel=0.0)

    # Два выступающих броневых жвала по бокам пасти
    mandible_pts = [
        (0.76, -3.38), (1.28, -3.02),
        (1.48, -2.35), (0.86, -2.38),
    ]
    k.add_prism(
        mandible_pts, 1.18, 1.78, PAL["ground_olive"],
        bevel=0.022, top_scale=(0.76, 0.86), top_uv=PAL["enemy_highlight"], mirror_x=True,
    )
    # Верхний надпастный козырёк со светящимися сенсорными «глазами»
    k.add_box((0.0, -2.76, 1.98), (1.42, 0.56, 0.18), PAL["enemy_slate"], bevel=0.018, taper_top=(0.80, 0.82))
    for ex in (-0.42, 0.0, 0.42):
        k.add_box((ex, -3.02, 1.96), (0.22, 0.10, 0.09), PAL["glow_lime"], bevel=0.0)

    # 6. Асимметричная группа пульсирующих споровых мешков (ключевой визуальный акцент сверху!)
    # Крупный кормовой кластер + асимметричный правый (+X) нарост + одиночный левый мешок
    spore_specs = [
        # (center, rx, ry, rz, rot_deg, collar_scale)
        ((0.46, 2.38, 2.18), 0.76, 0.94, 0.72, (16.0, 6.0, -14.0)),    # главный гигантский кормовой мешок
        ((-0.78, 2.24, 1.96), 0.62, 0.78, 0.60, (18.0, -8.0, 18.0)),   # второй кормовой мешок
        ((1.62, 1.66, 2.02), 0.58, 0.72, 0.56, (10.0, 16.0, -34.0)),   # правый задний мешок
        ((1.96, 0.34, 2.08), 0.50, 0.62, 0.48, (4.0, 22.0, -12.0)),    # правый бортовой вырост (даёт асимметрию)
        ((0.92, 0.82, 2.66), 0.44, 0.54, 0.42, (8.0, 12.0, -10.0)),    # верхний спинной мешок
        ((-1.54, 1.34, 1.88), 0.46, 0.58, 0.44, (12.0, -18.0, 28.0)),  # левый задний мешок
    ]
    for pos, rx, ry, rz, rot in spore_specs:
        k.add_spore_sac(pos, rx, ry, rz, PAL["glow_lime"], segments=8, rot_deg=rot)
        # Тёмный биомеханический воротник-зажим у основания каждого мешка
        k.add_cylinder(
            (pos[0] * 0.88, pos[1] * 0.90, pos[2] - rz * 0.35),
            max(rx, ry) * 0.78, 0.24, 8, PAL["black"],
            rot_deg=rot,
        )

    # 7. Четыре утопленных бортовых гнезда для крепления парящих щупалец-эмиттеров
    # (x, y, z, yaw_deg) — внешняя ось щупальца (-Y) при повороте на yaw_deg смотрит наружу
    raw_sockets = [
        (-2.34, -0.95, 1.56, -54.0),   # левое переднее
        (2.48, -0.82, 1.58, 52.0),     # правое переднее (лёгкая асимметрия)
        (-2.32, 0.95, 1.58, -116.0),   # левое заднее
        (2.56, 1.12, 1.60, 114.0),     # правое заднее
    ]
    for sx, sy, sz, yaw in raw_sockets:
        # Ориентируем кольцо гнезда наружу по вектору (sin(yaw), -cos(yaw))
        k.add_hollow_ring(
            (sx, sy, sz), r_in=0.28, r_out=0.44, half_h=0.12, segments=8,
            uv=PAL["enemy_frame"], top_uv=PAL["ground_olive"], bevel=0.015,
            rot_deg=(90.0, 0.0, yaw),
        )
        k.add_cylinder((sx, sy, sz), 0.26, 0.14, 8, PAL["glow_lime"], axis="Y", rot_deg=(0.0, 0.0, yaw))

    obj, shift = k.build_object("Boss_SwarmMother_Hull", collection, pivot_mode="hover", hover_height=0.72)

    shifted_sockets = [
        (Vector((sx, sy, sz)) + shift, yaw)
        for sx, sy, sz, yaw in raw_sockets
    ]
    return obj, shifted_sockets


def build_swarm_mother_tentacle(collection):
    """Standalone segmented biomechanical emitter tentacle (pivot at root gland (0,0,0), points along -Y)."""
    k = MeshKit()

    # 1. Корневая энергетическая железа-шарнир в (0, 0, 0)
    k.add_spore_sac((0.0, 0.0, 0.0), 0.30, 0.32, 0.28, PAL["glow_lime"], segments=8)
    k.add_cylinder((0.0, -0.14, 0.02), 0.33, 0.16, 8, PAL["enemy_frame"], axis="Y", bevel=0.014)

    # 2. Четыре ступенчатых хитиновых бронесегмента по дуге вдоль -Y с гибкими светящимися суставами
    # (y_center, z_center, pitch_x_deg, width_x, length_y, height_z, armor_uv)
    segments_spec = [
        (-0.46, 0.18, 22.0, 0.56, 0.56, 0.44, PAL["enemy_slate"]),
        (-0.98, 0.34, 12.0, 0.50, 0.56, 0.40, PAL["ground_olive"]),
        (-1.50, 0.38, -4.0, 0.44, 0.54, 0.36, PAL["enemy_slate"]),
        (-2.00, 0.26, -18.0, 0.38, 0.50, 0.32, PAL["ground_olive"]),
    ]

    for idx, (cy, cz, pitch, wx, ly, hz, armor_uv) in enumerate(segments_spec):
        # Внутренний светящийся био-сустав перед сегментом
        k.add_cylinder((0.0, cy + ly * 0.44, cz - 0.03), wx * 0.38, 0.22, 8, PAL["glow_lime"], axis="Y", rot_deg=(pitch, 0.0, 0.0))
        # Основной хитиновый бронещиток сегмента
        k.add_box(
            (0.0, cy, cz), (wx, ly, hz), armor_uv,
            bevel=0.018, rot_deg=(pitch, 0.0, 0.0), taper_top=(0.76, 0.88), top_uv=PAL["enemy_highlight"],
        )
        # Спинной гребень-шип на сегменте (чёткий контур с 45° сверху)
        k.add_box(
            (0.0, cy + 0.04, cz + hz * 0.52), (wx * 0.34, ly * 0.58, 0.14), PAL["enemy_frame"],
            bevel=0.012, rot_deg=(pitch + 8.0, 0.0, 0.0), taper_top=(0.55, 0.70),
        )
        # Боковой светящийся пузырёк-канал на 2-м и 3-м сегментах
        if idx in (1, 2):
            k.add_box((wx * 0.48, cy, cz - 0.02), (0.08, ly * 0.42, 0.12), PAL["glow_lime"], bevel=0.0, rot_deg=(pitch, 0.0, 0.0), mirror_x=True)

    # 3. Расширенное светящееся сопло-распылитель на конце щупальца (направлено вперёд-вниз вдоль -Y)
    tip_y, tip_z, tip_pitch = -2.44, 0.10, -14.0
    k.add_cylinder((0.0, tip_y, tip_z), 0.30, 0.42, 8, PAL["enemy_frame"], axis="Y", r_top=0.22, rot_deg=(tip_pitch, 0.0, 0.0), bevel=0.016)
    k.add_cylinder((0.0, tip_y - 0.20, tip_z - 0.05), 0.24, 0.08, 8, PAL["black"], axis="Y", rot_deg=(tip_pitch, 0.0, 0.0))
    k.add_cylinder((0.0, tip_y - 0.23, tip_z - 0.06), 0.18, 0.07, 8, PAL["glow_lime"], axis="Y", rot_deg=(tip_pitch, 0.0, 0.0))

    # Три защитных хитиновых лепестка-жвала вокруг сопла
    k.add_box((0.0, tip_y - 0.18, tip_z + 0.24), (0.24, 0.36, 0.11), PAL["ground_olive"], bevel=0.012, rot_deg=(tip_pitch - 12.0, 0.0, 0.0), taper_top=(0.65, 0.78))
    k.add_box((0.25, tip_y - 0.16, tip_z - 0.08), (0.12, 0.34, 0.20), PAL["enemy_shadow"], bevel=0.012, rot_deg=(tip_pitch, 0.0, -14.0), mirror_x=True)

    # keep_origin=True — пивот строго в корневой точке (0, 0, 0) для покачивания/наведения в Unity!
    obj, _ = k.build_object("Boss_SwarmMother_TentacleEmitter", collection, keep_origin=True)
    fire_pt = Vector((0.0, tip_y - 0.28, tip_z - 0.07))
    return obj, fire_pt


def make_assembled_preview_copy(hull_obj, tentacle_obj, sockets, collection):
    """Combine SwarmMother hull + 4 orbiting/mounted tentacles for preview."""
    tmp_name = "_Preview_SwarmMother_Assembled"
    u.clear_objects(tmp_name)

    bm = bmesh.new()
    bm.from_mesh(hull_obj.data)
    uv_dst = bm.loops.layers.uv.verify()

    for pos, yaw_deg in sockets:
        yaw_rad = math.radians(yaw_deg)
        # Небольшой зазор от гнезда (0.18 м наружу), чтобы читалась парящая природа щупальца
        out_dir = Vector((math.sin(yaw_rad), -math.cos(yaw_rad), 0.0))
        mount_pos = pos + out_dir * 0.18

        bm_t = bmesh.new()
        bm_t.from_mesh(tentacle_obj.data)
        xform = Matrix.Translation(mount_pos) @ Euler((0.0, 0.0, yaw_rad), "XYZ").to_matrix().to_4x4()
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
    hull, sockets = build_swarm_mother_hull(col)
    tentacle, fire_pt = build_swarm_mother_tentacle(col)

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (hull, tentacle):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    total_tris = count_tris(hull) + count_tris(tentacle) * len(sockets)
    print(f"[TOTAL ASSEMBLED] 1 Hull + {len(sockets)} Tentacles = {total_tris} tris")
    for idx, (pos, yaw) in enumerate(sockets):
        print(f"[SOCKET {idx}] Blender=({pos.x:.3f}, {pos.y:.3f}, {pos.z:.3f}), yaw={yaw:.1f} deg")
    print(f"[UNITY TIP] Tentacle FirePoint local ~= (0.0, {fire_pt.z:.3f}, {abs(fire_pt.y):.3f} along tentacle forward)")

    ref_name = "Enemy_Dreadnought" if bpy.data.objects.get("Enemy_Dreadnought") else "Enemy_HoverTank"
    assembled = make_assembled_preview_copy(hull, tentacle, sockets, col)
    try:
        u.render_comparison_preview([assembled], ref_name, PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects("_Preview_SwarmMother_Assembled")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()