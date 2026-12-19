"""Generate custom 3D skin (Victoria: Cyber-Glam / Pop Idol style, white & black gloss with magenta & cyan neon, geometric cat ears, sleek rear wing spoiler, 6 attachments, 360-deg turret clearance)."""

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

PAL = u.PALETTE_UV["Mat_MasterPalette"]
COLLECTION_NAME = "Stage3_Skin_Victoria"
EXPORT_DIR = os.path.join(
    ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "Victoria"
)
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_victoria_preview.png")
SAVE_BLEND = False

HULL_NAMES = ["Hull_Light", "Hull_Scout_H", "Hull_Standard", "Hull_Heavy", "Hull_Fortress"]
TURRET_NAMES = ["Turret_Fast", "Turret_Sniper", "Turret_Standard", "Turret_Storm", "Turret_Command"]
BARREL_NAMES = [
    "Barrel_Standard", "Barrel_AP", "Barrel_Rail",
    "Barrel_Duplex", "Barrel_Cannon", "Barrel_MG", "Barrel_Shotgun",
]

SOCKET_TURRET = Vector((0.0, 0.0, 0.60))
SOCKET_WEAPON = Vector((0.0, -0.55, 0.25))

SIDE_BASE_LENGTH = 2.90
FRONT_BASE_WIDTH = 1.45
REAR_BASE_WIDTH = 1.68
TURRET_REAR_BASE_WIDTH = 1.16
SHROUD_INNER_WIDTH = 0.50
SHROUD_INNER_ROOF_Z = 0.16
SHROUD_FORWARD_OFFSET = -0.56


def _signed_area_2d(pts):
    area = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area += x1 * y2 - x2 * y1
    return 0.5 * area


class MeshKit:
    """Compact hard-surface builder for Cyber-Glam / Pop Idol tank attachments."""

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
        bevel=0.012,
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
                sub.verts.new(
                    (cx + (x - cx) * bottom_scale[0], cy + (y - cy) * bottom_scale[1], z0)
                )
                for x, y in pts
            ]
            top_v = [
                sub.verts.new(
                    (cx + (x - cx) * top_scale[0] + ox, cy + (y - cy) * top_scale[1] + oy, z1)
                )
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
        bevel=0.010,
        rot_deg=(0.0, 0.0, 0.0),
        taper_top=(1.0, 1.0),
        top_uv=None,
        bottom_uv=None,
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
            rot_m = Euler(
                (math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ"
            ).to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv, top_uv=top_uv, bottom_uv=bottom_uv)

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
            rot_m = Euler(
                (math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ"
            ).to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv)

    def add_wedge_ear(
        self,
        center,
        width_x,
        thick_y,
        height_z,
        uv,
        rot_deg=(0.0, 0.0, 0.0),
        bevel=0.008,
        tip_shift_x=0.0,
        mirror_x=False,
    ):
        """Build a sharp geometric cat-ear prism (trapezoidal-triangular profile in XZ, extruded in Y)."""
        hx = width_x * 0.5
        hy = thick_y * 0.5
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            sx = -tip_shift_x if flip else tip_shift_x
            # 5-point sleek ear silhouette in local XZ (base wide, slightly curved cheeks, sharp tip)
            xz_pts = [
                (-hx, 0.0),
                (hx, 0.0),
                (hx * 0.62 + sx * 0.5, height_z * 0.58),
                (sx, height_z),
                (-hx * 0.62 + sx * 0.5, height_z * 0.58),
            ]
            front_v = [sub.verts.new((x, -hy, z)) for x, z in xz_pts]
            back_v = [sub.verts.new((x, hy, z)) for x, z in xz_pts]
            n = len(xz_pts)
            sub.faces.new(front_v)
            sub.faces.new(list(reversed(back_v)))
            for i in range(n):
                j = (i + 1) % n
                sub.faces.new([front_v[i], back_v[i], back_v[j], front_v[j]])

            bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
            self._bevel_all(sub, bevel)

            rx, ry, rz = rot_deg
            if flip:
                ry, rz = -ry, -rz
            rot_m = Euler(
                (math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ"
            ).to_matrix().to_4x4()
            loc = Vector((-center[0] if flip else center[0], center[1], center[2]))
            bmesh.ops.transform(sub, matrix=Matrix.Translation(loc) @ rot_m, verts=sub.verts)
            self._merge(sub, uv)

    def build_object(self, name, collection):
        """Build mesh keeping pivot strictly at (0, 0, 0) attachment point."""
        u.clear_objects(name)
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()

        mat = bpy.data.materials.get("Mat_MasterPalette")
        if mat is None:
            raise ValueError("Material 'Mat_MasterPalette' not found in blend file.")
        mesh.materials.append(mat)

        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:
            f.smooth = False
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()

        obj = bpy.data.objects.new(name, mesh)
        collection.objects.link(obj)
        obj.location = (0.0, 0.0, 0.0)
        return obj


def build_victoria_hull_side_trim(collection):
    """Sleek Cyber-Glam white & glossy-black aero side skirts with dual magenta/cyan neon lines and faceted diamond crystal emblem (2.90 m, symmetric in Y, Z<=0.56 m)."""
    k = MeshKit()

    # 1. Внутренняя чёрная силовая балка крепления
    k.add_box((0.02, 0.0, 0.02), (0.16, 2.58, 0.20), PAL["black"], bevel=0.008)

    # 2. Верхняя глянцевая белая аэро-полка с тонким неоновым кантом (Z_local <= +0.22 -> мир <= 0.56 м)
    k.add_box(
        (0.115, 0.0, 0.160), (0.21, 2.74, 0.092), PAL["player_steel_base"],
        bevel=0.011, rot_deg=(0.0, 12.0, 0.0), taper_top=(0.84, 0.95), top_uv=PAL["player_steel_light"],
    )
    # Тонкая бирюзовая полоска по верхнему ребру (ярко читается под игровой камерой 45°)
    k.add_box(
        (0.188, 0.0, 0.205), (0.044, 2.40, 0.022), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(0.0, 12.0, 0.0),
    )

    # 3. Основной скульптурный жемчужно-белый бортовой обвес
    skirt_pts = [
        (0.06, -1.45), (0.26, -1.27),
        (0.32, -0.64), (0.32, 0.64),
        (0.26, 1.27), (0.06, 1.45),
    ]
    k.add_prism(
        skirt_pts, -0.140, 0.130, PAL["player_steel_base"],
        bevel=0.012, bottom_scale=(0.94, 0.97), top_scale=(0.85, 0.94),
        top_uv=PAL["player_steel_light"],
    )

    # 4. Контрастный глянцево-чёрный нижний порог-сплиттер
    k.add_box(
        (0.270, 0.0, -0.145), (0.14, 2.64, 0.048), PAL["black"],
        bevel=0.006, top_uv=PAL["dark_steel_deep"],
    )

    # 5. Утопленный чёрный канал вдоль борта с двойной неоновой линией (фуксия + бирюза)
    k.add_box(
        (0.322, 0.0, 0.015), (0.044, 1.92, 0.125), PAL["black"],
        bevel=0.004, rot_deg=(0.0, 11.0, 0.0),
    )
    # Длинная ярко-розовая (фуксия) неоновая полоса вдоль всего борта
    k.add_box(
        (0.348, 0.0, -0.012), (0.026, 1.82, 0.032), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(0.0, 11.0, 0.0),
    )
    # Параллельная тонкая бирюзовая линия чуть выше
    k.add_box(
        (0.342, 0.0, 0.044), (0.022, 1.66, 0.018), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(0.0, 11.0, 0.0),
    )

    # 6. Центральный гранёный «кристалл» в чёрной оправе (гламурный акцент по центру борта)
    k.add_box(
        (0.345, 0.0, 0.015), (0.065, 0.34, 0.22), PAL["black"],
        bevel=0.008, rot_deg=(0.0, 12.0, 0.0), taper_top=(0.82, 0.84),
    )
    k.add_box(
        (0.382, 0.0, 0.015), (0.036, 0.16, 0.16), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(45.0, 12.0, 0.0),
    )
    k.add_box(
        (0.398, 0.0, 0.015), (0.020, 0.075, 0.075), PAL["glow_ice_white"],
        bevel=0.0, rot_deg=(45.0, 12.0, 0.0),
    )

    # 7. Симметричные угловые чёрные накладки-крылья с неоновыми габаритами (±Y, замыкают 2.90 м)
    for sgn in (-1.0, 1.0):
        k.add_box(
            (0.205, sgn * 1.29, -0.005), (0.24, 0.26, 0.25), PAL["black"],
            bevel=0.009, rot_deg=(sgn * 10.0, 8.0, sgn * -10.0), top_uv=PAL["dark_steel_deep"],
        )
        # Боковой розовый LED-маркер
        k.add_box(
            (0.312, sgn * 1.24, 0.010), (0.038, 0.18, 0.058), PAL["glow_magenta"],
            bevel=0.0, rot_deg=(0.0, 10.0, sgn * -10.0),
        )
        # Верхняя неоновая розовая полоска на углу арки (читается сверху 45°)
        k.add_box(
            (0.225, sgn * 1.18, 0.145), (0.055, 0.22, 0.024), PAL["glow_magenta"],
            bevel=0.0, rot_deg=(0.0, 10.0, 0.0),
        )

    return k.build_object("Skin_Victoria_HullSideTrim", collection)


def build_victoria_hull_front_crest(collection):
    """Cyber-Glam front aero bumper: pearl-white nose, glossy black splitter, magenta LED light bar, faceted cyan hood jewel & cat-eye DRL flicks (1.45 m base, Z<=0.48 m)."""
    k = MeshKit()

    # 1. Широкое основание крепления в лоб любого корпуса (+Y до +0.34 м)
    k.add_box((0.0, 0.19, 0.00), (1.36, 0.30, 0.22), PAL["black"], bevel=0.008)

    # 2. Низкий глянцево-чёрный передний сплиттер с бирюзовой кромкой по краям
    splitter_pts = [
        (-0.56, -0.32), (0.56, -0.32),
        (0.74, -0.08), (0.74, 0.16),
        (-0.74, 0.16), (-0.74, -0.08),
    ]
    k.add_prism(
        splitter_pts, -0.155, -0.102, PAL["black"],
        bevel=0.007, top_scale=(0.97, 0.97), top_uv=PAL["dark_steel_deep"],
    )
    k.add_box(
        (0.62, -0.22, -0.125), (0.22, 0.035, 0.022), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(0.0, 0.0, 38.0), mirror_x=True,
    )

    # 3. Скульптурный жемчужно-белый V-образный передний капот
    nose_pts = [
        (-0.38, -0.25), (0.38, -0.25),
        (0.68, -0.02), (0.725, 0.18),
        (-0.725, 0.18), (-0.68, -0.02),
    ]
    k.add_prism(
        nose_pts, -0.11, 0.130, PAL["player_steel_base"],
        bevel=0.012, bottom_scale=(0.98, 0.98), top_scale=(0.88, 0.90),
        top_offset=(0.0, 0.04), top_uv=PAL["player_steel_light"],
    )

    # 4. Чёрная глянцевая V-образная вставка сверху капота + гранёный бирюзовый кристалл-эмблема
    v_pts = [
        (-0.18, -0.16), (0.18, -0.16),
        (0.36, 0.14), (-0.36, 0.14),
    ]
    k.add_prism(
        v_pts, 0.125, 0.160, PAL["black"],
        bevel=0.006, top_scale=(0.88, 0.90), top_uv=PAL["dark_steel_deep"],
    )
    # Гранёный кристалл на носу капота (читается сверху 45° и спереди)
    k.add_box((0.0, -0.08, 0.168), (0.15, 0.15, 0.042), PAL["glow_cyan"], bevel=0.004, rot_deg=(10.0, 0.0, 45.0))
    k.add_box((0.0, -0.08, 0.186), (0.075, 0.075, 0.024), PAL["glow_ice_white"], bevel=0.0, rot_deg=(10.0, 0.0, 45.0))

    # 5. Центральная чёрная решётка с яркой розовой (фуксия) неоновой полосой (-Y)
    k.add_box(
        (0.0, -0.242, -0.015), (0.74, 0.068, 0.145), PAL["black"],
        bevel=0.006, rot_deg=(-12.0, 0.0, 0.0), taper_top=(0.88, 1.0),
    )
    k.add_box(
        (0.0, -0.272, -0.010), (0.64, 0.036, 0.038), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(-18.0, 0.0, 0.0),
    )
    k.add_box(
        (0.0, -0.282, -0.010), (0.28, 0.020, 0.016), PAL["glow_ice_white"],
        bevel=0.0, rot_deg=(-18.0, 0.0, 0.0),
    )

    # 6. Острые фары-«стрелки» (cat-eye DRL) по скулам: бирюзовая основа + розовый внешний росчерк
    k.add_box(
        (0.545, -0.135, 0.035), (0.26, 0.075, 0.072), PAL["black"],
        bevel=0.005, rot_deg=(-16.0, 0.0, 36.0), mirror_x=True,
    )
    k.add_box(
        (0.525, -0.158, 0.038), (0.17, 0.036, 0.032), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(-22.0, 0.0, 36.0), mirror_x=True,
    )
    k.add_box(
        (0.625, -0.088, 0.056), (0.11, 0.032, 0.026), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(-22.0, 0.0, 44.0), mirror_x=True,
    )

    # Белые плечи стыковки с бортами
    k.add_box(
        (0.665, 0.09, 0.015), (0.14, 0.22, 0.19), PAL["player_steel_base"],
        bevel=0.008, rot_deg=(0.0, 10.0, 12.0), top_uv=PAL["player_steel_light"], mirror_x=True,
    )

    return k.build_object("Skin_Victoria_HullFrontCrest", collection)


def build_victoria_hull_rear_tail(collection):
    """Cyber-Glam rear fascia: full-width magenta LED tail-blade, central cyan diamond crystal, glossy black diffuser & cyan-lit twin exhausts (1.68 m base, Z<=0.56 m)."""
    k = MeshKit()

    # 1. Глубокая силовая база крепления в корму корпуса (-Y до -0.32 м)
    k.add_box((0.0, -0.15, 0.00), (1.52, 0.32, 0.22), PAL["black"], bevel=0.008)

    # 2. Широкая жемчужно-белая кормовая фасция во всю ширину корпуса
    rear_pts = [
        (-0.84, -0.02), (0.84, -0.02),
        (0.81, 0.16), (0.64, 0.26),
        (-0.64, 0.26), (-0.81, 0.16),
    ]
    k.add_prism(
        rear_pts, -0.13, 0.135, PAL["player_steel_base"],
        bevel=0.011, bottom_scale=(0.96, 0.96), top_scale=(0.94, 0.94),
        top_uv=PAL["player_steel_light"],
    )

    # 3. Аккуратный приподнятый белый козырёк кормы (Z_local <= +0.24 -> мир <= 0.55 м)
    lip_pts = [
        (-0.82, 0.00), (0.82, 0.00),
        (0.79, 0.20), (0.62, 0.29),
        (-0.62, 0.29), (-0.79, 0.20),
    ]
    k.add_prism(
        lip_pts, 0.125, 0.205, PAL["player_steel_base"],
        bevel=0.009, top_scale=(0.96, 0.96), top_offset=(0.0, 0.04),
        top_uv=PAL["player_steel_light"],
    )
    k.add_box(
        (0.0, 0.265, 0.222), (1.36, 0.075, 0.032), PAL["black"],
        bevel=0.005, rot_deg=(14.0, 0.0, 0.0), top_uv=PAL["dark_steel_deep"],
    )

    # 4. Длинная неоновая LED-линия (фуксия) с центральным бирюзовым кристаллом и загнутыми краями
    k.add_box((0.0, 0.254, 0.138), (1.32, 0.065, 0.092), PAL["black"], bevel=0.004)
    k.add_box(
        (0.735, 0.198, 0.138), (0.28, 0.065, 0.088), PAL["black"],
        bevel=0.004, rot_deg=(0.0, 0.0, -32.0), mirror_x=True,
    )

    # Сплошная ярко-розовая LED-линия по центру + верхняя фаска для 45° камеры
    k.add_box(
        (0.0, 0.292, 0.148), (1.16, 0.046, 0.046), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(24.0, 0.0, 0.0),
    )
    k.add_box((0.0, 0.278, 0.176), (1.18, 0.034, 0.018), PAL["glow_magenta"], bevel=0.0)

    # Внешние загнутые бирюзовые крылышки-концы оптики (дуэт фуксия + бирюза!)
    k.add_box(
        (0.732, 0.206, 0.142), (0.25, 0.044, 0.044), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(24.0, 0.0, -32.0), mirror_x=True,
    )
    k.add_box(
        (0.732, 0.202, 0.172), (0.23, 0.032, 0.016), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(0.0, 0.0, -32.0), mirror_x=True,
    )

    # Центральный ромб-кристалл поверх линии (как застёжка-украшение)
    k.add_box((0.0, 0.305, 0.148), (0.14, 0.042, 0.14), PAL["black"], bevel=0.004, rot_deg=(18.0, 45.0, 0.0))
    k.add_box((0.0, 0.320, 0.150), (0.095, 0.028, 0.095), PAL["glow_cyan"], bevel=0.0, rot_deg=(18.0, 45.0, 0.0))
    k.add_box((0.0, 0.330, 0.152), (0.045, 0.018, 0.045), PAL["glow_ice_white"], bevel=0.0, rot_deg=(18.0, 45.0, 0.0))

    # 5. Глянцево-чёрный диффузор с 4 килями и парными неоновыми патрубками
    k.add_box(
        (0.0, 0.13, -0.115), (1.42, 0.26, 0.100), PAL["black"],
        bevel=0.007, rot_deg=(8.0, 0.0, 0.0), top_uv=PAL["dark_steel_deep"],
    )
    for fin_x in (0.14, 0.38):
        k.add_box(
            (fin_x, 0.205, -0.115), (0.034, 0.18, 0.120), PAL["player_steel_light"],
            bevel=0.004, rot_deg=(12.0, 0.0, 0.0), mirror_x=True,
        )
    for ex_x in (0.56, 0.69):
        k.add_cylinder(
            (ex_x, 0.245, -0.095), 0.052, 0.13, 8, PAL["player_steel_light"],
            axis="Y", r_top=0.048, bevel=0.004, mirror_x=True,
        )
        k.add_cylinder(
            (ex_x, 0.300, -0.095), 0.036, 0.03, 8, PAL["black"],
            axis="Y", mirror_x=True,
        )
        k.add_cylinder(
            (ex_x, 0.312, -0.095), 0.022, 0.02, 8, PAL["glow_cyan"],
            axis="Y", mirror_x=True,
        )

    return k.build_object("Skin_Victoria_HullRearTail", collection)


def build_victoria_turret_crown(collection):
    """Cyber-Glam Pop Idol turret crown: sleek pearl-white & black headset roof, playful front neon visor & signature geometric glowing cat ears."""
    k = MeshKit()

    # 1. Гладкий низкий жемчужно-белый панцирь крыши башни с чёрной центральной вставкой
    roof_pts = [
        (-0.34, -0.44), (0.34, -0.44),
        (0.47, -0.10), (0.45, 0.42),
        (0.32, 0.54), (-0.32, 0.54),
        (-0.45, 0.42), (-0.47, -0.10),
    ]
    k.add_prism(
        roof_pts, 0.00, 0.120, PAL["player_steel_base"],
        bevel=0.011, bottom_scale=(1.02, 1.02), top_scale=(0.88, 0.92),
        top_uv=PAL["player_steel_light"],
    )
    # Контрастная глянцево-чёрная центральная «дорожка» крыши
    k.add_box(
        (0.0, 0.04, 0.128), (0.34, 0.72, 0.032), PAL["black"],
        bevel=0.005, top_uv=PAL["dark_steel_deep"],
    )

    # 2. Ободок-дуга «кибер-наушников» поперёк крыши, соединяющий основания кошачьих ушек
    k.add_box(
        (0.0, -0.02, 0.148), (0.78, 0.14, 0.056), PAL["black"],
        bevel=0.008, taper_top=(0.94, 0.86), top_uv=PAL["dark_steel_deep"],
    )
    k.add_box(
        (0.0, -0.02, 0.178), (0.56, 0.042, 0.022), PAL["glow_cyan"],
        bevel=0.0,
    )

    # 3. ГЛАВНАЯ ФИШКА: Геометричные кибер-кошачьи ушки с неоновым свечением (чётко читаются с 45° и 3/4!)
    # Внешний жемчужно-белый корпус уха (развёрнуты чуть наружу и наклонены вперёд-вверх)
    k.add_wedge_ear(
        center=(0.31, -0.02, 0.155),
        width_x=0.25,
        thick_y=0.115,
        height_z=0.33,
        uv=PAL["player_steel_light"],
        rot_deg=(-10.0, 14.0, -14.0),
        bevel=0.009,
        tip_shift_x=0.035,
        mirror_x=True,
    )
    # Чёрная контрастная окантовка внутренней полости уха (спереди)
    k.add_wedge_ear(
        center=(0.31, -0.058, 0.170),
        width_x=0.185,
        thick_y=0.055,
        height_z=0.255,
        uv=PAL["black"],
        rot_deg=(-10.0, 14.0, -14.0),
        bevel=0.004,
        tip_shift_x=0.028,
        mirror_x=True,
    )
    # Яркий неоновый внутренний треугольник уха (фуксия — спереди и слегка выступает вверх/назад)
    k.add_wedge_ear(
        center=(0.31, -0.075, 0.182),
        width_x=0.135,
        thick_y=0.036,
        height_z=0.205,
        uv=PAL["glow_magenta"],
        rot_deg=(-10.0, 14.0, -14.0),
        bevel=0.0,
        tip_shift_x=0.022,
        mirror_x=True,
    )
    # Яркий световой сердечник внутри уха + бирюзовая полоска с тыльной стороны уха (чтобы ушки светились и со спины!)
    k.add_wedge_ear(
        center=(0.31, -0.086, 0.200),
        width_x=0.065,
        thick_y=0.020,
        height_z=0.105,
        uv=PAL["glow_ice_white"],
        rot_deg=(-10.0, 14.0, -14.0),
        bevel=0.0,
        tip_shift_x=0.012,
        mirror_x=True,
    )
    k.add_wedge_ear(
        center=(0.31, 0.032, 0.188),
        width_x=0.120,
        thick_y=0.030,
        height_z=0.195,
        uv=PAL["glow_cyan"],
        rot_deg=(-10.0, 14.0, -14.0),
        bevel=0.0,
        tip_shift_x=0.020,
        mirror_x=True,
    )

    # 4. Игривый передний кибер-визор на лбу крыши (-Y)
    k.add_box(
        (0.0, -0.35, 0.125), (0.46, 0.12, 0.065), PAL["black"],
        bevel=0.006, rot_deg=(16.0, 0.0, 0.0), top_uv=PAL["dark_steel_deep"],
    )
    k.add_box(
        (0.0, -0.402, 0.132), (0.36, 0.034, 0.030), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(18.0, 0.0, 0.0),
    )
    # Маленький розовый акцент-кристалл по центру лба визора
    k.add_box(
        (0.0, -0.412, 0.135), (0.075, 0.024, 0.040), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(18.0, 0.0, 0.0),
    )

    # 5. Задний декоративный неоновый акцент на крыше башни (+Y)
    k.add_box((0.0, 0.48, 0.120), (0.42, 0.06, 0.042), PAL["black"], bevel=0.004)
    k.add_box((0.0, 0.51, 0.125), (0.34, 0.026, 0.024), PAL["glow_magenta"], bevel=0.0, rot_deg=(20.0, 0.0, 0.0))

    return k.build_object("Skin_Victoria_TurretCrown", collection)


def build_victoria_turret_rear(collection):
    """Sleek Cyber-Glam turret rear bustle with elevated swept neon spoiler wing (rotates with turret, 360-deg clear)."""
    k = MeshKit()

    # 1. Плотный блок крепления в корму любой башни (-Y до -0.30 м)
    k.add_box(
        (0.0, -0.14, 0.00), (0.98, 0.34, 0.22), PAL["black"],
        bevel=0.008, top_uv=PAL["dark_steel_deep"],
    )

    # 2. Компактный обтекаемый жемчужно-белый кормовой модуль башни (Y до +0.52 м)
    bustle_pts = [
        (-0.54, -0.10), (0.54, -0.10),
        (0.50, 0.24), (0.38, 0.50),
        (-0.38, 0.50), (-0.50, 0.24),
    ]
    k.add_prism(
        bustle_pts, -0.115, 0.125, PAL["player_steel_base"],
        bevel=0.011, bottom_scale=(0.94, 0.96), top_scale=(0.88, 0.94),
        top_uv=PAL["player_steel_light"],
    )
    # Чёрная верхняя вставка с тонкой бирюзовой полосой по центру
    k.add_box((0.0, 0.20, 0.132), (0.40, 0.44, 0.026), PAL["black"], bevel=0.004)
    k.add_box((0.0, 0.22, 0.148), (0.08, 0.36, 0.018), PAL["glow_cyan"], bevel=0.0)

    # Парные аккуратные сопла-ускорители с бирюзовым свечением под спойлером
    for ox in (0.19, 0.32):
        k.add_cylinder(
            (ox, 0.51, -0.035), 0.045, 0.11, 8, PAL["black"],
            axis="Y", r_top=0.040, bevel=0.003, mirror_x=True,
        )
        k.add_cylinder(
            (ox, 0.562, -0.035), 0.028, 0.022, 8, PAL["glow_cyan"],
            axis="Y", mirror_x=True,
        )

    # 3. ГЛАВНАЯ ФИШКА: Изящный приподнятый кибер-спойлер / антикрыло на корме башни!
    # Два скошенных назад чёрных пилона-стойки (swan-neck style)
    k.add_box(
        (0.32, 0.36, 0.265), (0.068, 0.24, 0.28), PAL["black"],
        bevel=0.006, rot_deg=(24.0, 0.0, -5.0), taper_top=(0.82, 0.72),
        top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )
    # Голубая неоновая полоска на внешней стороне каждой стойки
    k.add_box(
        (0.356, 0.37, 0.270), (0.018, 0.12, 0.18), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(24.0, 0.0, -5.0), mirror_x=True,
    )

    # Широкое стреловидное жемчужно-белое крыло спойлера (Z = +0.40 м, чистое и эффектное с 45° и 3/4!)
    wing_pts = [
        (-0.52, 0.32), (0.52, 0.32),
        (0.62, 0.44), (0.58, 0.62),
        (0.28, 0.58), (-0.28, 0.58),
        (-0.58, 0.62), (-0.62, 0.44),
    ]
    k.add_prism(
        wing_pts, 0.375, 0.425, PAL["player_steel_base"],
        bevel=0.008, top_scale=(0.96, 0.94), top_uv=PAL["player_steel_light"],
    )
    # Чёрная глянцевая центральная секция крыла (создаёт контрастный двухцветный рисунок сверху)
    k.add_box(
        (0.0, 0.45, 0.428), (0.52, 0.22, 0.022), PAL["black"],
        bevel=0.003, rot_deg=(4.0, 0.0, 0.0), top_uv=PAL["dark_steel_deep"],
    )

    # Яркий розовый (фуксия) неоновый LED-кант по всей задней кромке крыла (горит сверху и сзади!)
    k.add_box(
        (0.0, 0.592, 0.408), (0.64, 0.036, 0.034), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(18.0, 0.0, 0.0),
    )
    k.add_box(
        (0.455, 0.610, 0.408), (0.28, 0.036, 0.034), PAL["glow_magenta"],
        bevel=0.0, rot_deg=(18.0, 0.0, 8.0), mirror_x=True,
    )
    k.add_box((0.0, 0.582, 0.432), (1.06, 0.028, 0.016), PAL["glow_magenta"], bevel=0.0)

    # Стильные угловатые концевые шайбы-винглеты по краям спойлера (чёрные + бирюзовый неон)
    k.add_box(
        (0.615, 0.49, 0.405), (0.044, 0.30, 0.175), PAL["black"],
        bevel=0.006, rot_deg=(12.0, 8.0, -6.0), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    k.add_box(
        (0.640, 0.50, 0.410), (0.020, 0.22, 0.036), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(12.0, 8.0, -6.0), mirror_x=True,
    )

    return k.build_object("Skin_Victoria_TurretRear", collection)


def build_victoria_barrel_crown(collection):
    """Sleek Cyber-Glam white & black U-channel barrel shroud with cyan core rail, magenta diamond breech jewel & glowing muzzle accents (inner 0.50 x 0.16 m base)."""
    k = MeshKit()

    # 1. Гладкий жемчужно-белый верхний мост-кожух (внутренний потолок строго Z = +0.16 м, тянется до Y = -1.04 м)
    bridge_pts = [
        (-0.22, -1.04), (0.22, -1.04),
        (0.28, -0.32), (0.31, 0.24),
        (0.22, 0.34), (-0.22, 0.34),
        (-0.31, 0.24), (-0.28, -0.32),
    ]
    k.add_prism(
        bridge_pts, 0.16, 0.232, PAL["player_steel_base"],
        bevel=0.009, top_scale=(0.88, 0.95), top_uv=PAL["player_steel_light"],
    )

    # 2. Утопленный чёрный верхний энергоканал с яркой бирюзовой полосой и розовым кристаллом у основания
    k.add_box(
        (0.0, -0.36, 0.236), (0.18, 1.24, 0.024), PAL["black"],
        bevel=0.003,
    )
    k.add_box(
        (0.0, -0.44, 0.248), (0.075, 1.04, 0.020), PAL["glow_cyan"],
        bevel=0.0,
    )
    k.add_box(
        (0.0, -0.44, 0.256), (0.030, 0.92, 0.012), PAL["glow_ice_white"],
        bevel=0.0,
    )
    # Гранёный розовый кристалл у казённой части кожуха
    k.add_box((0.0, 0.14, 0.254), (0.13, 0.13, 0.036), PAL["black"], bevel=0.003, rot_deg=(0.0, 0.0, 45.0))
    k.add_box((0.0, 0.14, 0.268), (0.085, 0.085, 0.026), PAL["glow_magenta"], bevel=0.0, rot_deg=(0.0, 0.0, 45.0))

    # 3. Изящные П-образные боковые бронещёки (внутренняя грань строго X = ±0.25 м)
    k.add_box(
        (0.292, -0.35, 0.065), (0.084, 1.34, 0.240), PAL["black"],
        bevel=0.008, top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )
    # Белые накладные крыльевые пластины на боках кожуха
    k.add_box(
        (0.326, -0.22, 0.085), (0.042, 0.96, 0.145), PAL["player_steel_base"],
        bevel=0.006, taper_top=(0.82, 0.92), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    # Розовая неоновая полоса вдоль каждой щеки (ярко читается сбоку 3/4!)
    k.add_box(
        (0.348, -0.24, 0.075), (0.022, 0.84, 0.028), PAL["glow_magenta"],
        bevel=0.0, mirror_x=True,
    )

    # 4. Задние элегантные белые фланцы у стыка с башней
    flange_pts = [
        (0.31, -0.22), (0.42, 0.00),
        (0.40, 0.24), (0.31, 0.28),
    ]
    k.add_prism(
        flange_pts, 0.01, 0.155, PAL["player_steel_base"],
        bevel=0.007, top_scale=(0.84, 0.88), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    k.add_box((0.395, 0.06, 0.095), (0.024, 0.20, 0.030), PAL["glow_cyan"], bevel=0.0, mirror_x=True)

    # 5. Передний дульный воротник с розово-бирюзовой подсветкой (Y = -1.04 м)
    k.add_box(
        (0.295, -0.98, 0.068), (0.095, 0.14, 0.255), PAL["player_steel_light"],
        bevel=0.007, mirror_x=True,
    )
    k.add_box((0.344, -0.98, 0.068), (0.022, 0.10, 0.048), PAL["glow_magenta"], bevel=0.0, mirror_x=True)
    k.add_box((0.295, -1.052, 0.068), (0.068, 0.024, 0.044), PAL["glow_magenta"], bevel=0.0, mirror_x=True)
    k.add_box((0.0, -1.015, 0.246), (0.28, 0.032, 0.020), PAL["glow_magenta"], bevel=0.0)

    return k.build_object("Skin_Victoria_BarrelCrown", collection)


def get_part_meshes_and_bounds(root_name):
    root = bpy.data.objects.get(root_name)
    if root is None:
        return None, None, None

    inv_root = root.matrix_world.inverted()
    items = []
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))

    for o in [root] + list(root.children_recursive):
        if o.type != "MESH" or not o.data.vertices:
            continue
        rel_m = inv_root @ o.matrix_world
        items.append((o, rel_m))
        for c in o.bound_box:
            p = rel_m @ Vector(c)
            min_v.x = min(min_v.x, p.x)
            min_v.y = min(min_v.y, p.y)
            min_v.z = min(min_v.z, p.z)
            max_v.x = max(max_v.x, p.x)
            max_v.y = max(max_v.y, p.y)
            max_v.z = max(max_v.z, p.z)

    if not items:
        return root, None, None
    return root, items, (min_v, max_v)


def _remap_uv_to_victoria_pearl(uv):
    """Preview-only UV remap: converts sandy base armor into crisp pearl-white & glossy dark shadow."""
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["player_steel_light"]
        if u_val < 0.25:
            return PAL["player_steel_base"]
        return PAL["dark_steel_deep"]
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.35:
        if u_val < 0.125:
            return PAL["player_steel_light"]
        return PAL["black"]
    return uv


def _append_mesh(dst_bm, src_mesh, xform, recolor_base=False):
    uv_dst = dst_bm.loops.layers.uv.verify()
    tmp = bmesh.new()
    tmp.from_mesh(src_mesh)
    bmesh.ops.transform(tmp, matrix=xform, verts=tmp.verts)
    uv_src = tmp.loops.layers.uv.verify()
    tmp.verts.index_update()
    vmap = {v.index: dst_bm.verts.new(v.co) for v in tmp.verts}
    for f in tmp.faces:
        try:
            nf = dst_bm.faces.new([vmap[v.index] for v in f.verts])
        except ValueError:
            continue
        nf.smooth = False
        for l_dst, l_src in zip(nf.loops, f.loops):
            src_uv = l_src[uv_src].uv
            l_dst[uv_dst].uv = _remap_uv_to_victoria_pearl(src_uv) if recolor_base else src_uv
    tmp.free()


def compute_hull_fit(h_bounds):
    hull_w = h_bounds[1].x - h_bounds[0].x
    hull_len = h_bounds[1].y - h_bounds[0].y
    hull_half_x = max(abs(h_bounds[0].x), abs(h_bounds[1].x))
    hull_mid_y = 0.5 * (h_bounds[0].y + h_bounds[1].y)

    return {
        "side_x": hull_half_x - 0.03,
        "side_y": hull_mid_y,
        "side_z": 0.34,
        "side_scale_y": (hull_len * 0.92) / SIDE_BASE_LENGTH,
        "front_y": h_bounds[0].y + 0.12,
        "front_z": 0.29,
        "front_scale_x": (hull_w * 0.66) / FRONT_BASE_WIDTH,
        "rear_y": h_bounds[1].y - 0.10,
        "rear_z": 0.31,
        "rear_scale_x": (hull_w * 0.88) / REAR_BASE_WIDTH,
    }


def compute_turret_fit(t_bounds):
    turret_w = t_bounds[1].x - t_bounds[0].x
    return {
        "crown_z": t_bounds[1].z - 0.05,
        "rear_y": t_bounds[1].y - 0.10,
        "rear_z": max(t_bounds[1].z - 0.21, 0.16),
        "rear_scale_x": max(0.75, (turret_w * 0.82) / TURRET_REAR_BASE_WIDTH),
    }


def compute_barrel_fit(b_bounds):
    barrel_w = max(abs(b_bounds[0].x), abs(b_bounds[1].x)) * 2.0
    barrel_max_z = b_bounds[1].z
    scale_x = (barrel_w + 0.04) / SHROUD_INNER_WIDTH
    scale_z = max(1.0, (barrel_max_z + 0.025) / SHROUD_INNER_ROOF_Z)
    return scale_x, scale_z


def build_fitted_tank_preview(
    name,
    hull_name,
    turret_name,
    barrel_name,
    parts_dict,
    collection,
    turret_yaw_deg=0.0,
    tank_yaw_deg=0.0,
):
    u.clear_objects(name)
    _, h_items, h_bounds = get_part_meshes_and_bounds(hull_name)
    _, t_items, t_bounds = get_part_meshes_and_bounds(turret_name)
    _, b_items, b_bounds = get_part_meshes_and_bounds(barrel_name)

    if not (h_items and t_items and b_items):
        return None

    bm = bmesh.new()
    root_rot = Euler((0.0, 0.0, math.radians(tank_yaw_deg)), "XYZ").to_matrix().to_4x4()

    # 1. Корпус + глянцевые бортовые юбки + передний бампер с кристаллом + кормовая LED-линия (Z <= 0.56 м)
    for o, rel_m in h_items:
        _append_mesh(bm, o.data, root_rot @ rel_m, recolor_base=True)

    hf = compute_hull_fit(h_bounds)
    side_scale_m = Matrix.Diagonal((1.0, hf["side_scale_y"], 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["side"].data,
        root_rot @ Matrix.Translation((hf["side_x"], hf["side_y"], hf["side_z"])) @ side_scale_m,
    )
    _append_mesh(
        bm, parts_dict["side"].data,
        root_rot
        @ Matrix.Translation((-hf["side_x"], hf["side_y"], hf["side_z"]))
        @ Euler((0.0, 0.0, math.pi), "XYZ").to_matrix().to_4x4()
        @ side_scale_m,
    )

    front_scale_m = Matrix.Diagonal((hf["front_scale_x"], 1.0, 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["front"].data,
        root_rot @ Matrix.Translation((0.0, hf["front_y"], hf["front_z"])) @ front_scale_m,
    )

    rear_scale_m = Matrix.Diagonal((hf["rear_scale_x"], 1.0, 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["rear"].data,
        root_rot @ Matrix.Translation((0.0, hf["rear_y"], hf["rear_z"])) @ rear_scale_m,
    )

    # 2. Башня + Кибер-ушки с неоновым визором + Неоновый спойлер-антикрыло (вращается с башней!)
    turret_xform = (
        root_rot
        @ Matrix.Translation(SOCKET_TURRET)
        @ Euler((0.0, 0.0, math.radians(turret_yaw_deg)), "XYZ").to_matrix().to_4x4()
    )
    for o, rel_m in t_items:
        _append_mesh(bm, o.data, turret_xform @ rel_m, recolor_base=True)

    tf = compute_turret_fit(t_bounds)
    _append_mesh(bm, parts_dict["crown"].data, turret_xform @ Matrix.Translation((0.0, 0.0, tf["crown_z"])))

    turret_rear_local = (
        Matrix.Translation((0.0, tf["rear_y"], tf["rear_z"]))
        @ Matrix.Diagonal((tf["rear_scale_x"], 1.0, 1.0, 1.0))
    )
    _append_mesh(bm, parts_dict["turret_rear"].data, turret_xform @ turret_rear_local)

    # 3. Ствол + изящный кибер-кожух с фуксией и бирюзовым энергоканалом
    barrel_xform = turret_xform @ Matrix.Translation(SOCKET_WEAPON)
    for o, rel_m in b_items:
        _append_mesh(bm, o.data, barrel_xform @ rel_m, recolor_base=True)

    shroud_sx, shroud_sz = compute_barrel_fit(b_bounds)
    shroud_local = (
        Matrix.Translation((0.0, SHROUD_FORWARD_OFFSET, 0.0))
        @ Matrix.Diagonal((shroud_sx, 1.0, shroud_sz, 1.0))
    )
    _append_mesh(bm, parts_dict["barrel"].data, barrel_xform @ shroud_local)

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    mat = bpy.data.materials.get("Mat_MasterPalette")
    if mat:
        mesh.materials.append(mat)
    mesh.update()

    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    return obj


def render_pair_preview(objs, out_png_path):
    valid = [o for o in objs if o is not None]
    if not valid:
        return
    saved_locs = {o: o.location.copy() for o in valid}
    saved_hide = {o: o.hide_render for o in bpy.data.objects}

    scene = bpy.context.scene
    saved_cam = scene.camera
    saved_res = (scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage)
    saved_filepath = scene.render.filepath

    cam_data = bpy.data.cameras.new("_TS2_SkinCam")
    cam_obj = bpy.data.objects.new("_TS2_SkinCam", cam_data)
    scene.collection.objects.link(cam_obj)

    light_data = bpy.data.lights.new("_TS2_SkinSun", type="SUN")
    light_data.energy = 3.2
    light_obj = bpy.data.objects.new("_TS2_SkinSun", light_data)
    light_obj.rotation_euler = (math.radians(40), math.radians(15), math.radians(-35))
    scene.collection.objects.link(light_obj)

    tmp_dir = tempfile.mkdtemp(prefix="ts2_victoria_")
    left_png = os.path.join(tmp_dir, "top45.png")
    right_png = os.path.join(tmp_dir, "side34.png")

    try:
        for o in bpy.data.objects:
            if o not in valid and o != light_obj:
                o.hide_render = True
        for o in valid:
            o.hide_render = False

        cursor_x = 0.0
        for o in valid:
            mn, mx = u._world_bbox(o)
            width = max(mx.x - mn.x, 1.0)
            o.location = (cursor_x + width * 0.5, 0.0, 0.0)
            cursor_x += width + 1.5

        bpy.context.view_layer.update()
        bounds = [u._world_bbox(o) for o in valid]
        g_min = Vector((min(b[0].x for b in bounds), min(b[0].y for b in bounds), min(b[0].z for b in bounds)))
        g_max = Vector((max(b[1].x for b in bounds), max(b[1].y for b in bounds), max(b[1].z for b in bounds)))
        center = 0.5 * (g_min + g_max)
        span = max((g_max - g_min).length, 3.0)

        scene.camera = cam_obj
        scene.render.resolution_x = 640
        scene.render.resolution_y = 480
        scene.render.resolution_percentage = 100

        # Левый кадр: игровой 45° сверху
        cam_obj.location = center + Vector((0.0, -span * 1.08, span * 1.05))
        u._look_at(cam_obj, center)
        scene.render.filepath = left_png
        bpy.ops.render.render(write_still=True)

        # Правый кадр: 3/4 сбоку
        cam_obj.location = center + Vector((span * 0.88, -span * 1.02, span * 0.45))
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


def print_fit_audit():
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Victoria - Cyber-Glam Pop Idol, 6 Attachments, 360-deg Clear) ===")
    print("Base Tank Tint Suggestion (Unity): Pearl White / Gloss Contrast (#EEF2F8 / #D2DAE6)")
    print("\n[HULLS] SideTrim (Z<=0.56 m), FrontCrest (Z<=0.48 m) & RearTail Neon Bar (Z<=0.56 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"frontY={hf['front_y']:.3f} scaleW={hf['front_scale_x']:.3f} | "
                f"rearY={hf['rear_y']:.3f} scaleW={hf['rear_scale_x']:.3f}"
            )

    print("\n[TURRETS] TurretCrown (Cyber Cat Ears + Visor) + TurretRear Neon Spoiler Wing (rotates with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: crownZ={tf['crown_z']:.3f} | "
                f"turretRear=(0.000, {tf['rear_y']:.3f}, {tf['rear_z']:.3f}), scaleW={tf['rear_scale_x']:.3f}"
            )

    print("\n[BARRELS] BarrelCrown dynamic snug fit (inner base 0.50 x 0.16 m):")
    for br in BARREL_NAMES:
        _, _, b = get_part_meshes_and_bounds(br)
        if b:
            sx, sz = compute_barrel_fit(b)
            bw = max(abs(b[0].x), abs(b[1].x)) * 2.0
            print(f"  {br:15s}: width={bw:.3f} maxZ={b[1].z:.3f} -> scaleX={sx:.3f}, scaleZ={sz:.3f}")


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)

    parts = {
        "side": build_victoria_hull_side_trim(col),
        "front": build_victoria_hull_front_crest(col),
        "rear": build_victoria_hull_rear_tail(col),
        "crown": build_victoria_turret_crown(col),
        "turret_rear": build_victoria_turret_rear(col),
        "barrel": build_victoria_barrel_crown(col),
    }

    os.makedirs(EXPORT_DIR, exist_ok=True)
    total_tris = 0
    for key, obj in parts.items():
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        t = count_tris(obj)
        mult = 2 if key == "side" else 1
        total_tris += t * mult
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {t} tris (x{mult}) | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print(f"[TOTAL VICTORIA ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    # tank_a: передом к камере (видны кошачьи ушки, визор, фары-стрелки, розовый/бирюзовый кожух ствола и спойлер)
    tank_a = build_fitted_tank_preview(
        "_Preview_Victoria_Front", "Hull_Standard", "Turret_Command", "Barrel_Rail",
        parts, col, turret_yaw_deg=0.0, tank_yaw_deg=0.0,
    )
    # tank_b: кормой к камере (162°), чтобы сразу видеть неоновый спойлер, заднюю LED-линию с кристаллом и ушки со спины
    tank_b = build_fitted_tank_preview(
        "_Preview_Victoria_Rear", "Hull_Fortress", "Turret_Storm", "Barrel_Standard",
        parts, col, turret_yaw_deg=-25.0, tank_yaw_deg=162.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Victoria_Front", "_Preview_Victoria_Rear"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()
