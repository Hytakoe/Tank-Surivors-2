"""Generate Batch 5 (Endless_Meadow biome: 10x10 grass tile + 3 obstacles + 3 destructible props)."""

import math
import os
import sys
import tempfile
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.dirname(SCRIPT_DIR)
ROOT_DIR = os.path.dirname(BLENDER_DIR)

if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u

ENV = u.PALETTE_UV["Mat_EnvPalette"]
# Дополнительные оттенки камня из ряда бетона/камня (v = 0.9375) согласно STYLE_GUIDE.md
STONE_LIGHT = (0.1875, 0.9375)
STONE_MID = (0.3125, 0.9375)
STONE_DARK = (0.4375, 0.9375)

MAT_NAME = "Mat_EnvPalette"
COLLECTION_NAME = "Endless_Meadow"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Environment", "Endless_Meadow")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "endless_meadow_preview.png")
SAVE_BLEND = False


def _signed_area_2d(pts):
    area = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area += x1 * y2 - x2 * y1
    return 0.5 * area


class EnvMeshKit:
    """Flat-shaded low-poly environment builder using Mat_EnvPalette UVs."""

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
            if top_uv is not None and nz > 0.50:
                uv = top_uv
            elif bottom_uv is not None and nz < -0.50:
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

    def add_box(
        self,
        center,
        size,
        uv,
        bevel=0.015,
        rot_deg=(0.0, 0.0, 0.0),
        taper_top=(1.0, 1.0),
        top_uv=None,
    ):
        sx, sy, sz = size
        hx, hy, hz = sx * 0.5, sy * 0.5, sz * 0.5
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
        rot_m = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def add_cylinder(
        self,
        center,
        radius,
        depth,
        segments,
        uv,
        r_top=None,
        rot_deg=(0.0, 0.0, 0.0),
        bevel=0.0,
        top_uv=None,
    ):
        r2 = radius if r_top is None else r_top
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
        rot_m = Euler((math.radians(rot_deg[0]), math.radians(rot_deg[1]), math.radians(rot_deg[2])), "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def add_prism(
        self,
        pts_2d,
        z0,
        z1,
        uv,
        bevel=0.015,
        top_scale=(1.0, 1.0),
        bottom_scale=(1.0, 1.0),
        top_offset=(0.0, 0.0),
        top_uv=None,
    ):
        pts = list(pts_2d)
        if _signed_area_2d(pts) < 0.0:
            pts.reverse()
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)

        sub = bmesh.new()
        bot_v = [
            sub.verts.new((cx + (x - cx) * bottom_scale[0], cy + (y - cy) * bottom_scale[1], z0))
            for x, y in pts
        ]
        top_v = [
            sub.verts.new((cx + (x - cx) * top_scale[0] + top_offset[0], cy + (y - cy) * top_scale[1] + top_offset[1], z1))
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
        self._merge(sub, uv, top_uv=top_uv)

    def add_faceted_blob(
        self,
        center,
        rx,
        ry,
        rz,
        uv,
        top_uv=None,
        segments=7,
        seed=1.0,
        jitter=0.14,
        flat_bottom=False,
        rot_deg=(0.0, 0.0, 0.0),
    ):
        """Sculpted low-poly angular canopy cluster or rock boulder (no smooth plastic look)."""
        if flat_bottom:
            rings_spec = [
                (-1.0, 0.88),
                (-0.45, 1.02),
                (0.28, 0.84),
                (0.84, 0.42),
            ]
        else:
            rings_spec = [
                (-0.88, 0.46),
                (-0.32, 0.96),
                (0.32, 0.92),
                (0.88, 0.42),
            ]

        sub = bmesh.new()
        rings = []
        for r_idx, (z_f, r_f) in enumerate(rings_spec):
            ring = []
            for i in range(segments):
                ang = 2.0 * math.pi * i / segments + r_idx * 0.35
                # Детерминированное смещение граней для живого гранёного силуэта
                h = math.sin(seed * 13.7 + r_idx * 5.3 + i * 2.9)
                h2 = math.cos(seed * 7.1 + r_idx * 3.1 + i * 4.7)
                r_mul = r_f * (1.0 + jitter * h)
                z_off = 0.0 if (flat_bottom and r_idx == 0) else (jitter * 0.45 * h2)
                ring.append(
                    sub.verts.new((
                        math.cos(ang) * rx * r_mul,
                        math.sin(ang) * ry * r_mul,
                        (z_f + z_off) * rz,
                    ))
                )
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
        self._merge(sub, uv, top_uv=top_uv)

    def add_pine_tier(self, center_z, r_bot, r_top, height, segments, uv, top_uv=None, rot_z_deg=0.0, seed=1.0):
        """Chunky faceted pine tier with jagged low-poly skirt silhouette."""
        sub = bmesh.new()
        rot_rad = math.radians(rot_z_deg)
        bot_ring = []
        top_ring = []
        for i in range(segments):
            ang = rot_rad + 2.0 * math.pi * i / segments
            r_var = 1.0 + 0.08 * math.sin(seed * 9.1 + i * 3.7)
            z_var = 0.04 * math.cos(seed * 5.3 + i * 2.3)
            bot_ring.append(sub.verts.new((math.cos(ang) * r_bot * r_var, math.sin(ang) * r_bot * r_var, center_z + z_var)))
            top_ring.append(sub.verts.new((math.cos(ang) * r_top, math.sin(ang) * r_top, center_z + height)))

        sub.faces.new(list(reversed(bot_ring)))
        if r_top > 0.03:
            sub.faces.new(top_ring)
            for i in range(segments):
                j = (i + 1) % segments
                sub.faces.new([bot_ring[i], bot_ring[j], top_ring[j], top_ring[i]])
        else:
            tip = sub.verts.new((0.0, 0.0, center_z + height))
            for i in range(segments):
                j = (i + 1) % segments
                sub.faces.new([bot_ring[i], bot_ring[j], tip])
            for v in top_ring:
                sub.verts.remove(v)

        self._merge(sub, uv, top_uv=top_uv)

    def build_object(self, name, collection, pivot_mode="ground", keep_origin=False):
        u.clear_objects(name)
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()

        mat = bpy.data.materials.get(MAT_NAME)
        if mat is None:
            raise ValueError(
                f"Material '{MAT_NAME}' not found. Run this script on Blender/TS2_Environments.blend!"
            )
        mesh.materials.append(mat)
        mesh.update()

        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)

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
            u.finalize_mesh(obj, pivot_mode=pivot_mode)
        return obj


def build_tile_grassfield(collection):
    """Seamless 10x10 m grass tile (Z = -0.142..+0.008 m) matching TS2_Environments tiles."""
    k = EnvMeshKit()

    # 1. Водонепроницаемая 6x6 сетка основания ровно 10x10 м (Z = -0.142 .. 0.0)
    # Крайние ячейки строго одного цвета grass_olive -> идеальный стык соседних тайлов!
    n = 6
    size = 10.0
    half = size * 0.5
    step = size / n
    z_bot = -0.142
    z_top = 0.0

    # Схема цветовых ячеек (только внутри периметра, границы строго "g")
    # g = grass_olive, f = foliage_olive, d = swamp_mud_light (лёгкие следы тропы/земли)
    cell_map = [
        "gggggg",
        "ggfggg",
        "gfdggg",
        "ggdfgg",
        "gggfgg",
        "gggggg",
    ]
    uv_lookup = {
        "g": ENV["grass_olive"],
        "f": ENV["foliage_olive"],
        "d": ENV["swamp_mud_light"],
    }

    top_grid = []
    bot_grid = []
    for iy in range(n + 1):
        row_t = []
        row_b = []
        y = -half + iy * step
        for ix in range(n + 1):
            x = -half + ix * step
            # Наружный контур строго на ровной сетке; внутренние вершины слегка сдвинуты для живого low-poly рисунка
            if 0 < ix < n and 0 < iy < n:
                jx = 0.24 * math.sin(ix * 2.1 + iy * 3.7)
                jy = 0.24 * math.cos(ix * 3.3 + iy * 1.9)
            else:
                jx, jy = 0.0, 0.0
            row_t.append(k.bm.verts.new((x + jx, y + jy, z_top)))
            row_b.append(k.bm.verts.new((x, y, z_bot)))
        top_grid.append(row_t)
        bot_grid.append(row_b)

    def _make_face(verts, uv):
        f = k.bm.faces.new(verts)
        f.smooth = False
        for lp in f.loops:
            lp[k.uv_layer].uv = uv

    # Верхняя и нижняя плоскости
    for iy in range(n):
        for ix in range(n):
            uv_c = uv_lookup[cell_map[iy][ix]]
            _make_face([top_grid[iy][ix], top_grid[iy][ix + 1], top_grid[iy + 1][ix + 1], top_grid[iy + 1][ix]], uv_c)
            _make_face([bot_grid[iy][ix], bot_grid[iy + 1][ix], bot_grid[iy + 1][ix + 1], bot_grid[iy][ix + 1]], ENV["bark_3"])

    # Четыре боковые стенки тайла
    for ix in range(n):
        _make_face([bot_grid[0][ix], bot_grid[0][ix + 1], top_grid[0][ix + 1], top_grid[0][ix]], ENV["bark_3"])
        _make_face([bot_grid[n][ix + 1], bot_grid[n][ix], top_grid[n][ix], top_grid[n][ix + 1]], ENV["bark_3"])
    for iy in range(n):
        _make_face([bot_grid[iy + 1][0], bot_grid[iy][0], top_grid[iy][0], top_grid[iy + 1][0]], ENV["bark_3"])
        _make_face([bot_grid[iy][n], bot_grid[iy + 1][n], top_grid[iy + 1][n], top_grid[iy][n]], ENV["bark_3"])

    # 2. Несколько плоских декоративных микро-пятен травы и плоских камешков (строго внутри Z <= +0.008 м)
    grass_tuft_specs = [
        (-2.6, 2.3, 0.55, 0.42, 18.0, ENV["foliage_dark"]),
        (2.7, -2.1, 0.62, 0.45, -24.0, ENV["foliage_dark"]),
        (2.1, 2.8, 0.48, 0.36, 42.0, ENV["foliage_olive"]),
        (-2.8, -2.5, 0.58, 0.40, -12.0, ENV["foliage_olive"]),
    ]
    for gx, gy, sx, sy, yaw, uv in grass_tuft_specs:
        k.add_box((gx, gy, 0.004), (sx, sy, 0.008), uv, bevel=0.0, rot_deg=(0.0, 0.0, yaw), taper_top=(0.75, 0.75))

    pebble_specs = [
        (-0.8, 0.4, 0.24, 0.18, 25.0, STONE_MID),
        (0.5, -0.7, 0.20, 0.15, -35.0, STONE_LIGHT),
        (-0.3, -1.5, 0.18, 0.14, 12.0, STONE_DARK),
    ]
    for px, py, sx, sy, yaw, uv in pebble_specs:
        k.add_box((px, py, 0.004), (sx, sy, 0.008), uv, bevel=0.0, rot_deg=(0.0, 0.0, yaw), taper_top=(0.72, 0.72))

    return k.build_object("Tile_GrassField_10x10", collection, keep_origin=True)


def build_obstacle_pine_tree(collection):
    """Impassable stylized low-poly pine tree (3 angular needle tiers + sturdy flared trunk)."""
    k = EnvMeshKit()

    # 1. Корневой узел и ствол (6 граней)
    k.add_cylinder((0.0, 0.0, 0.12), 0.44, 0.24, 6, ENV["bark_2"], r_top=0.30)
    k.add_cylinder((0.0, 0.0, 0.68), 0.30, 1.04, 6, ENV["bark_1"], r_top=0.18)

    # 3 выраженных корневых выроста у земли
    for ang_deg in (20.0, 145.0, 260.0):
        rad = math.radians(ang_deg)
        k.add_box(
            (math.cos(rad) * 0.36, math.sin(rad) * 0.36, 0.12),
            (0.42, 0.20, 0.22), ENV["bark_2"],
            bevel=0.0, rot_deg=(0.0, 22.0, ang_deg), taper_top=(0.65, 0.65),
        )

    # 2. Три яруса угловатой гранёной хвои (повёрнуты друг относительно друга для богатого силуэта сверху)
    k.add_pine_tier(0.76, r_bot=1.12, r_top=0.34, height=0.96, segments=7, uv=ENV["foliage_dark"], top_uv=ENV["foliage_olive"], rot_z_deg=0.0, seed=1.1)
    k.add_pine_tier(1.44, r_bot=0.88, r_top=0.26, height=0.90, segments=7, uv=ENV["foliage_olive"], top_uv=ENV["grass_olive"], rot_z_deg=26.0, seed=2.4)
    k.add_pine_tier(2.08, r_bot=0.60, r_top=0.00, height=0.98, segments=6, uv=ENV["foliage_dark"], top_uv=ENV["grass_olive"], rot_z_deg=52.0, seed=3.7)

    return k.build_object("Obstacle_PineTree", collection, pivot_mode="ground")


def build_obstacle_broadleaf_tree(collection):
    """Impassable stylized low-poly broadleaf tree (chunky bent trunk + 4 angular canopy clusters)."""
    k = EnvMeshKit()

    # 1. Основание, корни и слегка изогнутый толстый ствол
    k.add_cylinder((0.0, 0.0, 0.14), 0.48, 0.28, 6, ENV["bark_2"], r_top=0.33)
    k.add_cylinder((0.04, 0.0, 0.70), 0.32, 0.96, 6, ENV["bark_1"], r_top=0.24, rot_deg=(0.0, 6.0, 0.0))
    k.add_cylinder((0.08, -0.02, 1.38), 0.24, 0.62, 6, ENV["bark_1"], r_top=0.18, rot_deg=(4.0, -5.0, 0.0))

    # Две коротких толстых ветки-развилки
    k.add_cylinder((-0.26, 0.18, 1.48), 0.15, 0.68, 5, ENV["bark_2"], r_top=0.10, rot_deg=(-26.0, -34.0, 0.0))
    k.add_cylinder((0.32, -0.16, 1.54), 0.14, 0.64, 5, ENV["bark_2"], r_top=0.09, rot_deg=(24.0, 32.0, 0.0))

    # 4 корневых выступа
    for ang_deg in (15.0, 105.0, 200.0, 295.0):
        rad = math.radians(ang_deg)
        k.add_box(
            (math.cos(rad) * 0.40, math.sin(rad) * 0.40, 0.13),
            (0.46, 0.22, 0.24), ENV["bark_2"],
            bevel=0.0, rot_deg=(0.0, 24.0, ang_deg), taper_top=(0.62, 0.62),
        )

    # 2. Четыре крупных перекрывающихся гранёных кластера кроны
    k.add_faceted_blob((0.02, 0.00, 2.24), 0.92, 0.88, 0.72, ENV["foliage_olive"], top_uv=ENV["grass_olive"], segments=7, seed=1.3, jitter=0.13)
    k.add_faceted_blob((-0.62, 0.36, 1.88), 0.66, 0.64, 0.54, ENV["foliage_dark"], top_uv=ENV["foliage_olive"], segments=6, seed=2.7, jitter=0.15)
    k.add_faceted_blob((0.64, -0.30, 1.94), 0.64, 0.60, 0.52, ENV["foliage_olive"], top_uv=ENV["grass_olive"], segments=6, seed=4.2, jitter=0.14)
    k.add_faceted_blob((0.12, 0.48, 1.76), 0.56, 0.54, 0.46, ENV["foliage_dark"], top_uv=ENV["foliage_olive"], segments=6, seed=5.8, jitter=0.15)

    return k.build_object("Obstacle_BroadleafTree", collection, pivot_mode="ground")


def build_obstacle_boulder_ridge(collection):
    """Impassable compact ridge of 3 fused angular boulders + 2 base stones."""
    k = EnvMeshKit()

    # Главный высокий утёс
    k.add_faceted_blob(
        (-0.18, 0.08, 0.92), 1.02, 0.86, 0.94,
        STONE_MID, top_uv=STONE_LIGHT, segments=7, seed=2.2, jitter=0.18, flat_bottom=True, rot_deg=(0.0, 6.0, 18.0),
    )
    # Правый массивный валун
    k.add_faceted_blob(
        (0.76, -0.24, 0.64), 0.78, 0.72, 0.66,
        STONE_DARK, top_uv=STONE_MID, segments=6, seed=5.1, jitter=0.18, flat_bottom=True, rot_deg=(0.0, -8.0, -28.0),
    )
    # Передний левый скошенный валун
    k.add_faceted_blob(
        (-0.82, -0.42, 0.48), 0.62, 0.58, 0.50,
        STONE_MID, top_uv=STONE_LIGHT, segments=6, seed=8.4, jitter=0.17, flat_bottom=True, rot_deg=(4.0, 0.0, 40.0),
    )
    # Малый опорный камень сзади + компактный кустик мха на стыке
    k.add_faceted_blob(
        (0.32, 0.64, 0.36), 0.50, 0.44, 0.38,
        STONE_DARK, top_uv=STONE_MID, segments=6, seed=11.3, jitter=0.16, flat_bottom=True,
    )
    k.add_faceted_blob(
        (0.24, -0.14, 1.18), 0.34, 0.28, 0.14,
        ENV["foliage_olive"], top_uv=ENV["grass_olive"], segments=6, seed=3.5, jitter=0.12,
    )

    return k.build_object("Obstacle_BoulderRidge", collection, pivot_mode="ground")


def build_decor_tree_stump(collection):
    """Destructible low-poly cut tree stump with flared roots and light wood cut top."""
    k = EnvMeshKit()

    # Основной ствол пня (7 граней, сужается вверх)
    k.add_cylinder((0.0, 0.0, 0.34), 0.46, 0.68, 7, ENV["bark_1"], r_top=0.36, top_uv=ENV["swamp_mud_light"])
    # Слегка скошенная светлая сердцевина спила сверху
    k.add_cylinder((0.0, 0.0, 0.68), 0.30, 0.04, 7, ENV["ochre"], r_top=0.28, rot_deg=(6.0, -4.0, 0.0))
    k.add_cylinder((0.0, 0.0, 0.705), 0.15, 0.02, 7, ENV["swamp_mud_light"], rot_deg=(6.0, -4.0, 0.0))

    # Четыре расходящихся угловатых корня
    for ang_deg, length in [(10.0, 0.52), (105.0, 0.46), (195.0, 0.54), (285.0, 0.48)]:
        rad = math.radians(ang_deg)
        k.add_box(
            (math.cos(rad) * 0.42, math.sin(rad) * 0.42, 0.14),
            (length, 0.22, 0.26), ENV["bark_2"],
            bevel=0.014, rot_deg=(0.0, 26.0, ang_deg), taper_top=(0.58, 0.65), top_uv=ENV["bark_1"],
        )

    # Небольшой отросток-сучок сбоку для читаемости
    k.add_cylinder((0.36, 0.12, 0.42), 0.11, 0.26, 5, ENV["bark_2"], r_top=0.08, rot_deg=(12.0, 58.0, 18.0), top_uv=ENV["ochre"])

    return k.build_object("Decor_TreeStump", collection, pivot_mode="ground")


def build_decor_stylized_bush(collection):
    """Destructible compact stylized bush made of 4 overlapping faceted foliage chunks."""
    k = EnvMeshKit()

    k.add_faceted_blob((0.00, 0.00, 0.42), 0.54, 0.50, 0.44, ENV["foliage_olive"], top_uv=ENV["grass_olive"], segments=7, seed=3.1, jitter=0.14, flat_bottom=True)
    k.add_faceted_blob((-0.42, -0.18, 0.30), 0.40, 0.38, 0.32, ENV["foliage_dark"], top_uv=ENV["foliage_olive"], segments=6, seed=6.4, jitter=0.15, flat_bottom=True)
    k.add_faceted_blob((0.40, 0.14, 0.32), 0.42, 0.36, 0.34, ENV["foliage_olive"], top_uv=ENV["grass_olive"], segments=6, seed=9.2, jitter=0.14, flat_bottom=True)
    k.add_faceted_blob((0.08, -0.38, 0.26), 0.36, 0.34, 0.28, ENV["foliage_dark"], top_uv=ENV["grass_olive"], segments=6, seed=12.7, jitter=0.15, flat_bottom=True)

    return k.build_object("Decor_StylizedBush", collection, pivot_mode="ground")


def build_decor_wood_crate(collection):
    """Destructible sturdy wooden military supply crate with cross-braces & metal corner brackets."""
    k = EnvMeshKit()
    w = 1.04
    h = 0.98
    cz = h * 0.5

    # 1. Внутренний утопленный деревянный короб
    k.add_box((0.0, 0.0, cz), (w - 0.10, w - 0.10, h - 0.08), ENV["bark_2"], bevel=0.012)

    # 2. Толстая внешняя деревянная рама (4 вертикальных стойки + 4 верхних и 4 нижних бруса)
    half_x = w * 0.5 - 0.06
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            k.add_box((sx * half_x, sy * half_x, cz), (0.13, 0.13, h), ENV["bark_1"], bevel=0.014)

    for z_rail in (0.065, h - 0.065):
        for s in (-1.0, 1.0):
            k.add_box((0.0, s * half_x, z_rail), (w, 0.13, 0.13), ENV["bark_1"], bevel=0.014)
            k.add_box((s * half_x, 0.0, z_rail), (0.13, w, 0.13), ENV["bark_1"], bevel=0.014)

    # 3. Диагональные распорки на всех 4 стенках + крышка с поперечной планкой сверху
    side_off = w * 0.5 - 0.045
    k.add_box((0.0, -side_off, cz), (0.13, 0.05, 1.04), ENV["bark_3"], bevel=0.008, rot_deg=(0.0, 44.0, 0.0))
    k.add_box((0.0, side_off, cz), (0.13, 0.05, 1.04), ENV["bark_3"], bevel=0.008, rot_deg=(0.0, -44.0, 0.0))
    k.add_box((-side_off, 0.0, cz), (0.05, 0.13, 1.04), ENV["bark_3"], bevel=0.008, rot_deg=(44.0, 0.0, 0.0))
    k.add_box((side_off, 0.0, cz), (0.05, 0.13, 1.04), ENV["bark_3"], bevel=0.008, rot_deg=(-44.0, 0.0, 0.0))

    # Верхняя диагональная планка + армейская маркировка охрой (отлично читается с 45° сверху)
    k.add_box((0.0, 0.0, h - 0.03), (0.16, 1.06, 0.06), ENV["bark_3"], bevel=0.008, rot_deg=(0.0, 0.0, 45.0))
    k.add_box((0.0, 0.0, h + 0.005), (0.28, 0.16, 0.025), ENV["ochre"], bevel=0.0)

    # 4. Усиленные металлические уголки по 8 вершинам ящика
    c_off = w * 0.5 - 0.05
    for sx in (-1.0, 1.0):
        for sy in (-1.0, 1.0):
            for sz_pos in (0.075, h - 0.075):
                k.add_box((sx * c_off, sy * c_off, sz_pos), (0.17, 0.17, 0.17), ENV["metal"], bevel=0.010, top_uv=ENV["metal_light"])

    return k.build_object("Decor_WoodCrate", collection, pivot_mode="ground")


def render_diorama_preview(tile_obj, props_layout, out_png_path):
    """Temporarily arrange all props on Tile_GrassField_10x10 and render 45-deg top & 3/4 views."""
    all_objs = [tile_obj] + [item[0] for item in props_layout]
    saved_locs = {o: o.location.copy() for o in all_objs}
    saved_rots = {o: o.rotation_euler.copy() for o in all_objs}
    saved_hide = {o: o.hide_render for o in bpy.data.objects}

    scene = bpy.context.scene
    saved_cam = scene.camera
    saved_res = (scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage)
    saved_filepath = scene.render.filepath

    cam_data = bpy.data.cameras.new("_TS2_MeadowCam")
    cam_obj = bpy.data.objects.new("_TS2_MeadowCam", cam_data)
    scene.collection.objects.link(cam_obj)

    light_data = bpy.data.lights.new("_TS2_MeadowSun", type="SUN")
    light_data.energy = 3.2
    light_obj = bpy.data.objects.new("_TS2_MeadowSun", light_data)
    light_obj.rotation_euler = (math.radians(42), math.radians(18), math.radians(-35))
    scene.collection.objects.link(light_obj)

    tmp_dir = tempfile.mkdtemp(prefix="ts2_meadow_")
    left_png = os.path.join(tmp_dir, "top45.png")
    right_png = os.path.join(tmp_dir, "side34.png")

    try:
        for o in bpy.data.objects:
            if o not in all_objs and o != light_obj:
                o.hide_render = True
        for o in all_objs:
            o.hide_render = False

        tile_obj.location = (0.0, 0.0, 0.0)
        for obj, pos, yaw_deg in props_layout:
            obj.location = pos
            obj.rotation_euler = (0.0, 0.0, math.radians(yaw_deg))

        bpy.context.view_layer.update()
        center = Vector((0.0, 0.0, 0.9))
        span = 11.5

        scene.camera = cam_obj
        scene.render.resolution_x = 640
        scene.render.resolution_y = 480
        scene.render.resolution_percentage = 100

        # View 1: 45 deg top-down (игровая камера)
        cam_obj.location = center + Vector((0.0, -span * 1.05, span * 1.05))
        u._look_at(cam_obj, center)
        scene.render.filepath = left_png
        bpy.ops.render.render(write_still=True)

        # View 2: 3/4 side view
        cam_obj.location = center + Vector((span * 0.92, -span * 1.02, span * 0.48))
        u._look_at(cam_obj, center)
        scene.render.filepath = right_png
        bpy.ops.render.render(write_still=True)

        out_dir = os.path.dirname(os.path.abspath(out_png_path))
        if out_dir:
            os.makedirs(out_dir, exist_ok=True)
        u._combine_horizontal_png(left_png, right_png, out_png_path)
    finally:
        for o, loc in saved_locs.items():
            o.location = loc
        for o, rot in saved_rots.items():
            o.rotation_euler = rot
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


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)

    tile = build_tile_grassfield(col)
    pine = build_obstacle_pine_tree(col)
    broadleaf = build_obstacle_broadleaf_tree(col)
    boulder = build_obstacle_boulder_ridge(col)
    stump = build_decor_tree_stump(col)
    bush = build_decor_stylized_bush(col)
    crate = build_decor_wood_crate(col)

    all_assets = [tile, pine, broadleaf, boulder, stump, bush, crate]
    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in all_assets:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    # Расстановка мини-диорамы на одном тайле 10x10 м
    layout = [
        (pine, (-2.8, 2.4, 0.0), 15.0),
        (broadleaf, (2.6, 2.2, 0.0), -25.0),
        (boulder, (0.0, 1.8, 0.0), 10.0),
        (stump, (-2.5, -1.8, 0.0), 30.0),
        (bush, (0.1, -2.0, 0.0), -15.0),
        (crate, (2.6, -1.9, 0.0), 22.0),
    ]
    render_diorama_preview(tile, layout, PREVIEW_PATH)
    print(f"[PREVIEW] {PREVIEW_PATH}")

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Environments.blend updated.")


if __name__ == "__main__":
    main()