"""Generate custom 3D skin (Ruslan Martin v3: ultra-stealth obsidian black Aston Martin GT style, full-length rail shroud, elongated fastback turret, purple LED accents, 6 attachments, 360-deg clearance)."""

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
COLLECTION_NAME = "Stage3_Skin_RuslanMartin"
EXPORT_DIR = os.path.join(
    ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "RuslanMartin"
)
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_ruslan_martin_preview.png")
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
    """Compact hard-surface builder for Stealth/Obsidian grand-tourer tank attachments."""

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


def build_ruslan_hull_side_trim(collection):
    """Ultra-stealth obsidian side skirts with continuous purple LED side line and crisp corner LED blocks (2.90 m, symmetric in Y, Z<=0.56 m)."""
    k = MeshKit()

    # 1. Внутренняя силовая балка крепления (входит в борт корпуса)
    k.add_box((0.02, 0.0, 0.02), (0.16, 2.58, 0.20), PAL["black"], bevel=0.008)

    # 2. Низкопрофильная верхняя полка-крыло (обсидиан + тёмный графит, Z_local<=+0.22 -> мир <= 0.56 м)
    k.add_box(
        (0.115, 0.0, 0.155), (0.22, 2.74, 0.095), PAL["black"],
        bevel=0.011, rot_deg=(0.0, 12.0, 0.0), taper_top=(0.84, 0.95), top_uv=PAL["dark_steel_deep"],
    )
    # Тёмно-графитовый кант вдоль верхней кромки (без яркого хрома)
    k.add_box(
        (0.185, 0.0, 0.202), (0.048, 2.50, 0.022), PAL["dark_steel"],
        bevel=0.0, rot_deg=(0.0, 12.0, 0.0),
    )

    # 3. Основной монолитный бортовой бронеобвес
    skirt_pts = [
        (0.06, -1.45), (0.26, -1.28),
        (0.32, -0.78), (0.32, 0.78),
        (0.26, 1.28), (0.06, 1.45),
    ]
    k.add_prism(
        skirt_pts, -0.145, 0.130, PAL["black"],
        bevel=0.011, bottom_scale=(0.94, 0.97), top_scale=(0.86, 0.95),
        top_uv=PAL["dark_steel_deep"],
    )

    # 4. Нижний карбоновый порог-сплиттер
    k.add_box(
        (0.265, 0.0, -0.145), (0.14, 2.66, 0.046), PAL["black"],
        bevel=0.006, top_uv=PAL["dark_steel_deep"],
    )

    # 5. Длинная протяжная фиолетовая LED-полоса в утопленном канале вдоль всего борта (как на референсе)
    k.add_box(
        (0.322, 0.0, -0.015), (0.042, 1.82, 0.095), PAL["black"],
        bevel=0.004, rot_deg=(0.0, 10.0, 0.0),
    )
    k.add_box(
        (0.348, 0.0, -0.015), (0.026, 1.72, 0.024), PAL["glow_purple"],
        bevel=0.0, rot_deg=(0.0, 10.0, 0.0),
    )
    # Тонкие графитовые рёбра сверху и снизу светового канала
    k.add_box(
        (0.332, 0.0, 0.055), (0.036, 1.86, 0.026), PAL["dark_steel_deep"],
        bevel=0.004, rot_deg=(0.0, 10.0, 0.0), top_uv=PAL["dark_steel"],
    )
    k.add_box(
        (0.336, 0.0, -0.085), (0.036, 1.86, 0.026), PAL["dark_steel_deep"],
        bevel=0.004, rot_deg=(0.0, 10.0, 0.0),
    )

    # 6. Симметричные угловые блоки на переднем и заднем концах юбки с яркими фиолетовыми LED-маркерами (±Y)
    for sgn in (-1.0, 1.0):
        # Выразительный угловой защитный блок
        k.add_box(
            (0.205, sgn * 1.28, -0.01), (0.24, 0.28, 0.25), PAL["black"],
            bevel=0.009, rot_deg=(0.0, 8.0, sgn * -8.0), top_uv=PAL["dark_steel_deep"],
        )
        # Боковой прямоугольный фиолетовый LED-маркер (чётко читается с 3/4 сбоку)
        k.add_box(
            (0.312, sgn * 1.24, 0.005), (0.040, 0.20, 0.068), PAL["glow_purple"],
            bevel=0.0, rot_deg=(0.0, 10.0, sgn * -8.0),
        )
        # Верхняя тонкая фиолетовая полоска у края арки (чётко читается строго сверху 45°!)
        k.add_box(
            (0.225, sgn * 1.18, 0.142), (0.055, 0.24, 0.024), PAL["glow_purple"],
            bevel=0.0, rot_deg=(0.0, 10.0, 0.0),
        )

    return k.build_object("Skin_RuslanMartin_HullSideTrim", collection)


def build_ruslan_hull_front_crest(collection):
    """Stealth obsidian Aston Martin front nose with segmented purple LED grille dashes and angled purple DRL slits (1.45 m base, Z<=0.47 m)."""
    k = MeshKit()

    # 1. Широкое основание крепления в лоб корпуса (+Y до +0.34 м)
    k.add_box((0.0, 0.19, 0.00), (1.36, 0.30, 0.22), PAL["black"], bevel=0.008)

    # 2. Низкий широкий карбоновый передний сплиттер
    splitter_pts = [
        (-0.56, -0.32), (0.56, -0.32),
        (0.74, -0.08), (0.74, 0.16),
        (-0.74, 0.16), (-0.74, -0.08),
    ]
    k.add_prism(
        splitter_pts, -0.155, -0.105, PAL["black"],
        bevel=0.006, top_scale=(0.98, 0.98), top_uv=PAL["dark_steel_deep"],
    )

    # 3. Основной угловатый стелс-нос GT (матовый чёрный + графитовая верхняя грань)
    nose_pts = [
        (-0.42, -0.24), (0.42, -0.24),
        (0.69, -0.02), (0.725, 0.18),
        (-0.725, 0.18), (-0.69, -0.02),
    ]
    k.add_prism(
        nose_pts, -0.11, 0.125, PAL["black"],
        bevel=0.011, bottom_scale=(0.98, 0.98), top_scale=(0.88, 0.90),
        top_offset=(0.0, 0.04), top_uv=PAL["dark_steel_deep"],
    )

    # 4. Сдержанные силовые рёбра капота сверху
    k.add_box(
        (0.26, 0.04, 0.145), (0.14, 0.34, 0.042), PAL["dark_steel_deep"],
        bevel=0.006, rot_deg=(8.0, 0.0, -10.0), top_uv=PAL["dark_steel"], mirror_x=True,
    )
    k.add_box((0.0, 0.05, 0.135), (0.28, 0.24, 0.022), PAL["black"], bevel=0.004)

    # 5. Фирменная трапециевидная стелс-решётка с сегментированной фиолетовой LED-подсветкой (как на референсе)
    k.add_box(
        (0.0, -0.238, -0.012), (0.78, 0.068, 0.145), PAL["black"],
        bevel=0.005, rot_deg=(-12.0, 0.0, 0.0), taper_top=(0.88, 1.0),
    )
    # Тёмно-графитовая окантовка решётки (без блестящего хрома)
    k.add_box((0.0, -0.258, 0.060), (0.70, 0.028, 0.020), PAL["dark_steel"], bevel=0.003, rot_deg=(-12.0, 0.0, 0.0))
    k.add_box((0.0, -0.275, -0.082), (0.80, 0.030, 0.020), PAL["dark_steel"], bevel=0.003, rot_deg=(-12.0, 0.0, 0.0))

    # 4 чётких горизонтальных фиолетовых LED-сегмента в центре решётки (развёрнуты чуть вверх для 45° камеры)
    for sx in (-0.21, -0.07, 0.07, 0.21):
        k.add_box(
            (sx, -0.268, -0.008), (0.105, 0.036, 0.034), PAL["glow_purple"],
            bevel=0.0, rot_deg=(-20.0, 0.0, 0.0),
        )

    # 6. Узкие хищные фиолетовые LED-фары DRL по скулам (вместо белых)
    k.add_box(
        (0.545, -0.135, 0.015), (0.25, 0.070, 0.065), PAL["black"],
        bevel=0.005, rot_deg=(-14.0, 0.0, 36.0), mirror_x=True,
    )
    k.add_box(
        (0.558, -0.155, 0.022), (0.21, 0.038, 0.034), PAL["glow_purple"],
        bevel=0.0, rot_deg=(-20.0, 0.0, 36.0), mirror_x=True,
    )

    # Усиленные чёрные плечи стыковки с бортами
    k.add_box(
        (0.665, 0.09, 0.012), (0.14, 0.22, 0.185), PAL["black"],
        bevel=0.008, rot_deg=(0.0, 10.0, 12.0), top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )

    return k.build_object("Skin_RuslanMartin_HullFrontCrest", collection)


def build_ruslan_hull_rear_tail(collection):
    """Signature Aston Martin stealth rear fascia: sleek ducktail, razor-sharp full-width purple LED light blade + angled corner wing slits & dark diffuser (1.68 m base, Z<=0.55 m)."""
    k = MeshKit()

    # 1. Глубокая силовая база крепления в корму корпуса (-Y до -0.32 м)
    k.add_box((0.0, -0.15, 0.00), (1.52, 0.32, 0.22), PAL["black"], bevel=0.008)

    # 2. Широкая матово-чёрная кормовая фасция во всю ширину корпуса (X = ±0.84 м)
    rear_pts = [
        (-0.84, -0.02), (0.84, -0.02),
        (0.81, 0.16), (0.64, 0.26),
        (-0.64, 0.26), (-0.81, 0.16),
    ]
    k.add_prism(
        rear_pts, -0.13, 0.130, PAL["black"],
        bevel=0.011, bottom_scale=(0.96, 0.96), top_scale=(0.94, 0.94),
        top_uv=PAL["dark_steel_deep"],
    )

    # 3. Низкий интегрированный «утиный хвост» (ducktail) — Z_local <= +0.24 -> мир <= 0.55 м
    ducktail_pts = [
        (-0.82, 0.00), (0.82, 0.00),
        (0.79, 0.20), (0.62, 0.29),
        (-0.62, 0.29), (-0.79, 0.20),
    ]
    k.add_prism(
        ducktail_pts, 0.120, 0.205, PAL["black"],
        bevel=0.009, top_scale=(0.96, 0.96), top_offset=(0.0, 0.04),
        top_uv=PAL["dark_steel_deep"],
    )
    k.add_box(
        (0.0, 0.265, 0.220), (1.36, 0.080, 0.032), PAL["dark_steel_deep"],
        bevel=0.005, rot_deg=(14.0, 0.0, 0.0), top_uv=PAL["dark_steel"],
    )

    # 4. ГЛАВНАЯ ФИШКА: Длинный протяжный сплошной фиолетовый LED-стопарь во всю ширину кормы!
    k.add_box((0.0, 0.254, 0.138), (1.32, 0.065, 0.088), PAL["black"], bevel=0.004)
    k.add_box(
        (0.735, 0.198, 0.138), (0.28, 0.065, 0.084), PAL["black"],
        bevel=0.004, rot_deg=(0.0, 0.0, -32.0), mirror_x=True,
    )

    # Сплошная центральная LED-линия (чистая, ровная, яркая — как на референсе)
    k.add_box(
        (0.0, 0.292, 0.148), (1.16, 0.046, 0.044), PAL["glow_purple"],
        bevel=0.0, rot_deg=(24.0, 0.0, 0.0),
    )
    # Внешние загнутые на углы кормы секции стопаря
    k.add_box(
        (0.732, 0.206, 0.142), (0.25, 0.044, 0.042), PAL["glow_purple"],
        bevel=0.0, rot_deg=(24.0, 0.0, -32.0), mirror_x=True,
    )
    # Верхняя тонкая фиолетовая фаска вдоль всей линии — гарантирует бритвенно-чёткую читаемость сверху 45°!
    k.add_box((0.0, 0.278, 0.175), (1.18, 0.034, 0.018), PAL["glow_purple"], bevel=0.0)
    k.add_box(
        (0.732, 0.202, 0.170), (0.23, 0.032, 0.016), PAL["glow_purple"],
        bevel=0.0, rot_deg=(0.0, 0.0, -32.0), mirror_x=True,
    )

    # 5. Матовый чёрный диффузор с 4 килями и тёмными спортивными патрубками выхлопа
    k.add_box(
        (0.0, 0.13, -0.115), (1.42, 0.26, 0.100), PAL["black"],
        bevel=0.007, rot_deg=(8.0, 0.0, 0.0), top_uv=PAL["dark_steel_deep"],
    )
    for fin_x in (0.14, 0.38):
        k.add_box(
            (fin_x, 0.205, -0.115), (0.034, 0.18, 0.120), PAL["dark_steel_deep"],
            bevel=0.004, rot_deg=(12.0, 0.0, 0.0), mirror_x=True,
        )
    for ex_x in (0.56, 0.69):
        k.add_cylinder(
            (ex_x, 0.245, -0.095), 0.052, 0.13, 8, PAL["dark_steel"],
            axis="Y", r_top=0.048, bevel=0.004, mirror_x=True,
        )
        k.add_cylinder(
            (ex_x, 0.300, -0.095), 0.036, 0.03, 8, PAL["black"],
            axis="Y", mirror_x=True,
        )

    return k.build_object("Skin_RuslanMartin_HullRearTail", collection)


def build_ruslan_turret_crown(collection):
    """Sleek, low-slung continuous stealth fastback turret spine with long louver bay, graphite rails & crisp purple accent slits."""
    k = MeshKit()

    # 1. Вытянутый низкий обтекаемый хребет крыши (тянется далеко назад до +0.86 м, сливаясь с кормой башни)
    roof_pts = [
        (-0.30, -0.44), (0.30, -0.44),
        (0.42, -0.14), (0.40, 0.46),
        (0.30, 0.86), (-0.30, 0.86),
        (-0.40, 0.46), (-0.42, -0.14),
    ]
    k.add_prism(
        roof_pts, 0.00, 0.120, PAL["black"],
        bevel=0.011, bottom_scale=(1.03, 1.02), top_scale=(0.84, 0.94),
        top_uv=PAL["dark_steel_deep"],
    )

    # 2. Парные продольные силовые рельсы крыши (чётко читаются на референсе)
    k.add_box(
        (0.22, 0.18, 0.140), (0.11, 1.12, 0.048), PAL["black"],
        bevel=0.006, taper_top=(0.76, 0.90), top_uv=PAL["dark_steel"], mirror_x=True,
    )

    # 3. Длинный утопленный моторный отсек с 7 горизонтальными жалюзи охлаждения
    k.add_box((0.0, 0.24, 0.125), (0.30, 0.92, 0.028), PAL["black"], bevel=0.004)
    for y_louver in (-0.12, 0.00, 0.12, 0.24, 0.36, 0.48, 0.60):
        k.add_box(
            (0.0, y_louver, 0.148), (0.27, 0.064, 0.026), PAL["dark_steel_deep"],
            bevel=0.003, rot_deg=(-16.0, 0.0, 0.0), top_uv=PAL["dark_steel"],
        )

    # 4. Передний бронекозырёк (лоб крыши, -Y) с тонкой графитовой фаской
    k.add_box(
        (0.0, -0.32, 0.135), (0.42, 0.16, 0.046), PAL["black"],
        bevel=0.006, rot_deg=(14.0, 0.0, 0.0), top_uv=PAL["dark_steel"],
    )
    k.add_box(
        (0.0, -0.39, 0.145), (0.22, 0.028, 0.020), PAL["player_steel_shadow"],
        bevel=0.0, rot_deg=(14.0, 0.0, 0.0),
    )

    # 5. Тонкий фиолетовый верхний стоп-сигнал на задней кромке хребта (+Y)
    k.add_box((0.0, 0.835, 0.112), (0.44, 0.055, 0.038), PAL["black"], bevel=0.004)
    k.add_box((0.0, 0.862, 0.118), (0.36, 0.026, 0.022), PAL["glow_purple"], bevel=0.0, rot_deg=(20.0, 0.0, 0.0))

    return k.build_object("Skin_RuslanMartin_TurretCrown", collection)


def build_ruslan_turret_rear(collection):
    """Elongated monolithic stealth fastback turret bustle with flush-tucked twin side intakes & purple rear/side LED slits (no sticking-up wings, 360-deg clear)."""
    k = MeshKit()

    # 1. Глубокий силовой блок стыковки с кормой любой башни (-Y до -0.32 м)
    k.add_box(
        (0.0, -0.15, 0.00), (1.02, 0.36, 0.24), PAL["black"],
        bevel=0.008, top_uv=PAL["dark_steel_deep"],
    )

    # 2. Основной длинный монолитный стелс-хвост башни (вытянут назад до Y = +0.86 м, сужается к корме)
    bustle_pts = [
        (-0.56, -0.12), (0.56, -0.12),
        (0.52, 0.36), (0.38, 0.84),
        (-0.38, 0.84), (-0.52, 0.36),
    ]
    k.add_prism(
        bustle_pts, -0.130, 0.145, PAL["black"],
        bevel=0.012, bottom_scale=(0.94, 0.96), top_scale=(0.84, 0.94),
        top_offset=(0.0, -0.02), top_uv=PAL["dark_steel_deep"],
    )

    # 3. Верхняя покатая fastback-палуба (плавно переходит от крыши башни к заднему срезу)
    deck_pts = [
        (-0.44, -0.08), (0.44, -0.08),
        (0.38, 0.42), (0.28, 0.80),
        (-0.28, 0.80), (-0.38, 0.42),
    ]
    k.add_prism(
        deck_pts, 0.135, 0.195, PAL["black"],
        bevel=0.009, top_scale=(0.86, 0.92), top_offset=(0.0, -0.02),
        top_uv=PAL["dark_steel_deep"],
    )
    # Продольные графитовые рёбра и 4 жалюзи в корме башни
    k.add_box(
        (0.24, 0.34, 0.196), (0.095, 0.78, 0.038), PAL["dark_steel_deep"],
        bevel=0.005, rot_deg=(-4.0, 0.0, -8.0), top_uv=PAL["dark_steel"], mirror_x=True,
    )
    k.add_box((0.0, 0.36, 0.192), (0.28, 0.56, 0.022), PAL["black"], bevel=0.003)
    for y_slat in (0.16, 0.30, 0.44, 0.58):
        k.add_box(
            (0.0, y_slat, 0.205), (0.25, 0.055, 0.020), PAL["dark_steel"],
            bevel=0.002, rot_deg=(-14.0, 0.0, 0.0),
        )

    # 4. Плотно прижатые к бокам кормы горизонтальные стелс-воздухозаборники (как на референсе — без торчащих вверх крыльев!)
    k.add_box(
        (0.515, 0.30, 0.02), (0.16, 0.72, 0.155), PAL["black"],
        bevel=0.009, rot_deg=(0.0, 8.0, -9.0), taper_top=(0.82, 0.90),
        top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )
    # Тонкая фиолетовая LED-полоска сбоку и сзади каждого бокового модуля
    k.add_box(
        (0.592, 0.34, 0.02), (0.024, 0.36, 0.024), PAL["glow_purple"],
        bevel=0.0, rot_deg=(0.0, 8.0, -9.0), mirror_x=True,
    )
    k.add_box(
        (0.465, 0.665, 0.02), (0.11, 0.032, 0.036), PAL["glow_purple"],
        bevel=0.0, rot_deg=(12.0, 0.0, -9.0), mirror_x=True,
    )

    # 5. Задний торец удлинённой башни: сплошная фиолетовая LED-линия + тёмные встроенные сопла
    k.add_box((0.0, 0.820, 0.075), (0.64, 0.060, 0.074), PAL["black"], bevel=0.004)
    k.add_box(
        (0.0, 0.850, 0.082), (0.58, 0.034, 0.034), PAL["glow_purple"],
        bevel=0.0, rot_deg=(22.0, 0.0, 0.0),
    )
    k.add_box((0.0, 0.836, 0.106), (0.56, 0.028, 0.016), PAL["glow_purple"], bevel=0.0)

    k.add_box((0.0, 0.775, -0.080), (0.62, 0.14, 0.080), PAL["black"], bevel=0.005, top_uv=PAL["dark_steel_deep"])
    for ex_x in (0.15, 0.26):
        k.add_cylinder(
            (ex_x, 0.835, -0.075), 0.038, 0.09, 8, PAL["dark_steel"],
            axis="Y", r_top=0.035, bevel=0.003, mirror_x=True,
        )
        k.add_cylinder(
            (ex_x, 0.875, -0.075), 0.026, 0.022, 8, PAL["black"],
            axis="Y", mirror_x=True,
        )

    return k.build_object("Skin_RuslanMartin_TurretRear", collection)


def build_ruslan_barrel_crown(collection):
    """Long monolithic angular stealth rail-shroud U-channel wrapping the barrel with twin purple muzzle-tip LEDs (inner 0.50 x 0.16 m base)."""
    k = MeshKit()

    # 1. Длинный монолитный верхний стелс-кожух ствола (вытянут вперёд до Y = -1.28 м, как на референсе; внутренний потолок Z = +0.16 м)
    bridge_pts = [
        (-0.22, -1.28), (0.22, -1.28),
        (0.28, -0.32), (0.31, 0.24),
        (0.22, 0.34), (-0.22, 0.34),
        (-0.31, 0.24), (-0.28, -0.32),
    ]
    k.add_prism(
        bridge_pts, 0.16, 0.232, PAL["black"],
        bevel=0.009, top_scale=(0.88, 0.96), top_uv=PAL["dark_steel_deep"],
    )

    # 2. Чистая плоская верхняя бронепанель вдоль всей длины кожуха + сдержанные жабры у основания
    k.add_box(
        (0.0, -0.50, 0.242), (0.30, 1.38, 0.028), PAL["dark_steel_deep"],
        bevel=0.006, taper_top=(0.86, 0.96), top_uv=PAL["dark_steel"],
    )
    # Утопленный вент-блок у казённой части ствола
    k.add_box((0.0, 0.06, 0.248), (0.24, 0.30, 0.022), PAL["black"], bevel=0.003)
    for y_vent in (-0.04, 0.06, 0.16):
        k.add_box(
            (0.0, y_vent, 0.260), (0.21, 0.036, 0.018), PAL["dark_steel"],
            bevel=0.002, rot_deg=(-12.0, 0.0, 0.0),
        )

    # 3. Длинные вертикальные П-образные бронещёки (внутренняя грань строго X = ±0.25 м, тянутся до Y = -1.26 м)
    k.add_box(
        (0.292, -0.46, 0.065), (0.084, 1.56, 0.245), PAL["black"],
        bevel=0.008, top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )
    # Нижние продольные рёбра-направляющие под щёками (оставляют центр канала открытым)
    k.add_box(
        (0.285, -0.50, -0.055), (0.075, 1.48, 0.035), PAL["dark_steel_deep"],
        bevel=0.004, mirror_x=True,
    )

    # 4. Усиленные задние стелс-фланцы у стыка с маской пушки
    flange_pts = [
        (0.31, -0.26), (0.41, -0.04),
        (0.39, 0.22), (0.31, 0.28),
    ]
    k.add_prism(
        flange_pts, 0.00, 0.150, PAL["black"],
        bevel=0.007, top_scale=(0.85, 0.90), top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )

    # 5. Фирменный акцент референса: парные фиолетовые LED-прорези у дульного среза кожуха (сбоку и спереди)
    k.add_box(
        (0.334, -1.16, 0.045), (0.022, 0.16, 0.034), PAL["glow_purple"],
        bevel=0.0, mirror_x=True,
    )
    k.add_box(
        (0.288, -1.252, 0.045), (0.068, 0.024, 0.034), PAL["glow_purple"],
        bevel=0.0, mirror_x=True,
    )
    # Тонкая верхняя фиолетовая метка у кончика кожуха (читается с 45° сверху)
    k.add_box(
        (0.0, -1.235, 0.246), (0.26, 0.030, 0.018), PAL["glow_purple"],
        bevel=0.0,
    )

    return k.build_object("Skin_RuslanMartin_BarrelCrown", collection)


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


def _remap_uv_to_stealth_obsidian(uv):
    """Preview-only UV remap: converts sandy/steel base armor into ultra-stealth matte obsidian black & deep graphite."""
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["dark_steel_deep"]
        return PAL["black"]
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.35:
        if u_val < 0.125:
            return PAL["dark_steel"]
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
            l_dst[uv_dst].uv = _remap_uv_to_stealth_obsidian(src_uv) if recolor_base else src_uv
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

    # 1. Корпус + стелс-юбки + решётка с фиолетовыми LED + корма со сплошной фиолетовой линией (Z <= 0.56 м)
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

    # 2. Башня + длинный хребет крыши + монолитное продление кормы башни с прижатыми боковыми воздухозаборниками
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

    # 3. Ствол + длинный монолитный стелс-кожух с фиолетовой дульной подсветкой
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
    light_data.energy = 3.4
    light_obj = bpy.data.objects.new("_TS2_SkinSun", light_data)
    light_obj.rotation_euler = (math.radians(40), math.radians(15), math.radians(-35))
    scene.collection.objects.link(light_obj)

    tmp_dir = tempfile.mkdtemp(prefix="ts2_ruslan_martin_")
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
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Ruslan Martin v3 - Stealth Obsidian + Rail Shroud + Purple LEDs) ===")
    print("Base Tank Tint Suggestion (Unity): Ultra-Stealth Matte Obsidian (#111318 / #1D2028)")
    print("\n[HULLS] SideTrim (Z<=0.56 m), FrontCrest (Z<=0.47 m) & RearTail Purple Lightbar (Z<=0.55 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"frontY={hf['front_y']:.3f} scaleW={hf['front_scale_x']:.3f} | "
                f"rearY={hf['rear_y']:.3f} scaleW={hf['rear_scale_x']:.3f}"
            )

    print("\n[TURRETS] TurretCrown (Long Fastback Spine) + Monolithic TurretRear Bustle (rotates with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: crownZ={tf['crown_z']:.3f} | "
                f"turretRear=(0.000, {tf['rear_y']:.3f}, {tf['rear_z']:.3f}), scaleW={tf['rear_scale_x']:.3f}"
            )

    print("\n[BARRELS] BarrelCrown long stealth rail-shroud fit (inner base 0.50 x 0.16 m):")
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

    # Очищаем устаревший объект с крылышками, если он остался в .blend
    u.clear_objects("Skin_RuslanMartin_TurretThruster")

    parts = {
        "side": build_ruslan_hull_side_trim(col),
        "front": build_ruslan_hull_front_crest(col),
        "rear": build_ruslan_hull_rear_tail(col),
        "crown": build_ruslan_turret_crown(col),
        "turret_rear": build_ruslan_turret_rear(col),
        "barrel": build_ruslan_barrel_crown(col),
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

    print(f"[TOTAL RUSLAN MARTIN ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    # tank_a: передом к камере (видны фиолетовые LED в решётке, длинный кожух ствола, вытянутая башня)
    tank_a = build_fitted_tank_preview(
        "_Preview_RuslanMartin_Front", "Hull_Standard", "Turret_Command", "Barrel_Rail",
        parts, col, turret_yaw_deg=0.0, tank_yaw_deg=0.0,
    )
    # tank_b: кормой к камере (168°), чтобы сразу видеть сплошной фиолетовый стопарь, боковые линии и удлинённую корму башни
    tank_b = build_fitted_tank_preview(
        "_Preview_RuslanMartin_Rear", "Hull_Fortress", "Turret_Storm", "Barrel_Standard",
        parts, col, turret_yaw_deg=-15.0, tank_yaw_deg=168.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_RuslanMartin_Front", "_Preview_RuslanMartin_Rear"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()