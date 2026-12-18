"""Generate developer 3D skin (Architect: white ceramic sci-fi modular armor, dark mechanical frame, cyan glow, asymmetric tactical turret, segmented rail barrel, 6 attachments, 360-deg clearance)."""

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
COLLECTION_NAME = "Stage3_Skin_Architect"
EXPORT_DIR = os.path.join(
    ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "Architect"
)
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_architect_preview.png")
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
    """Compact hard-surface builder for white ceramic sci-fi modular tank attachments."""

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


def build_architect_hull_side_trim(collection):
    """Sci-fi heavy modular white ceramic side pontoons over dark mechanical frame with glowing cyan drive-hub rings (2.90 m, symmetric in Y, Z<=0.56 m)."""
    k = MeshKit()

    # 1. Тёмная несущая силовая рама-экзоскелет вдоль всего борта (создаёт глубокие механические стыки)
    k.add_box((0.05, 0.0, 0.01), (0.22, 2.74, 0.24), PAL["dark_steel_deep"], bevel=0.008, top_uv=PAL["dark_steel"])
    k.add_box((0.18, 0.0, -0.02), (0.14, 2.50, 0.22), PAL["black"], bevel=0.006)

    # 2. Центральный технологический модуль радиатора (разделяет передний и задний белые понтоны, как на референсах)
    k.add_box((0.23, 0.0, 0.03), (0.16, 0.42, 0.25), PAL["dark_steel_deep"], bevel=0.007, top_uv=PAL["dark_steel"])
    # Вертикальные ребристые ламели центрального стыка
    for off_y in (-0.12, 0.0, 0.12):
        k.add_box((0.30, off_y, 0.03), (0.045, 0.042, 0.21), PAL["black"], bevel=0.003)
    # Яркий циановый энергоканал в центре борта (читается сбоку и сверху 45°)
    k.add_box((0.295, 0.0, 0.155), (0.065, 0.34, 0.028), PAL["glow_cyan"], bevel=0.0)
    k.add_box((0.320, 0.0, 0.03), (0.025, 0.30, 0.042), PAL["glow_cyan"], bevel=0.0)

    # 3. Симметричные массивные белые керамические бронепонтоны спереди и сзади (±Y, Z_local<=+0.22 -> мир<=0.56 м)
    for sgn in (-1.0, 1.0):
        # Основная верхняя и боковая белая бронекапсула понтона
        pod_pts = [
            (0.08, sgn * 0.26),
            (0.34, sgn * 0.34),
            (0.36, sgn * 1.10),
            (0.24, sgn * 1.38),
            (0.08, sgn * 1.45),
        ]
        k.add_prism(
            pod_pts, -0.08, 0.175, PAL["player_steel_base"],
            bevel=0.012, bottom_scale=(0.94, 0.96), top_scale=(0.86, 0.92),
            top_uv=PAL["player_steel_light"],
        )

        # Накладная верхняя белая щитовая плита с графитовым технологическим акцентом (читается сверху 45°!)
        k.add_box(
            (0.19, sgn * 0.78, 0.185), (0.20, 0.64, 0.055), PAL["player_steel_light"],
            bevel=0.008, rot_deg=(0.0, 10.0, 0.0), taper_top=(0.82, 0.88), top_uv=PAL["player_steel_light"],
        )
        # Тёмно-графитовый «замковый» хомут, охватывающий понтон поперёк (как на 5-м референсе)
        k.add_box(
            (0.24, sgn * 0.56, 0.08), (0.24, 0.11, 0.24), PAL["dark_steel_deep"],
            bevel=0.005, top_uv=PAL["dark_steel"],
        )

        # Внешняя скошенная боковая броненакладка-экран с тонкой голубой щелью
        k.add_box(
            (0.355, sgn * 0.74, 0.03), (0.065, 0.58, 0.16), PAL["player_steel_light"],
            bevel=0.008, rot_deg=(0.0, 8.0, 0.0), taper_top=(0.80, 0.88), top_uv=PAL["player_steel_light"],
        )
        k.add_box(
            (0.382, sgn * 0.74, 0.035), (0.024, 0.40, 0.026), PAL["glow_cyan"],
            bevel=0.0, rot_deg=(0.0, 8.0, 0.0),
        )

        # Нижний тёмный защитный экран гусеницы + светящаяся циановая круглая ступица-каток (фишка 1-го референса!)
        k.add_box(
            (0.24, sgn * 0.82, -0.125), (0.20, 1.04, 0.085), PAL["black"],
            bevel=0.006, top_uv=PAL["dark_steel_deep"],
        )
        # Корпус концевого привода-катка
        k.add_cylinder(
            (0.31, sgn * 1.18, -0.055), 0.115, 0.09, 10, PAL["black"],
            axis="X", bevel=0.004,
        )
        k.add_cylinder(
            (0.352, sgn * 1.18, -0.055), 0.075, 0.025, 10, PAL["glow_cyan"],
            axis="X",
        )
        k.add_cylinder(
            (0.362, sgn * 1.18, -0.055), 0.034, 0.020, 8, PAL["dark_steel_deep"],
            axis="X",
        )

        # Скошенный белый носок/кормовой бампер понтона (замыкает длину 2.90 м) с голубым габаритом сверху
        k.add_box(
            (0.19, sgn * 1.34, 0.04), (0.22, 0.22, 0.17), PAL["player_steel_light"],
            bevel=0.009, rot_deg=(sgn * 18.0, 6.0, sgn * -10.0), top_uv=PAL["player_steel_light"],
        )
        k.add_box(
            (0.21, sgn * 1.24, 0.145), (0.06, 0.16, 0.024), PAL["glow_cyan"],
            bevel=0.0,
        )

    return k.build_object("Skin_Architect_HullSideTrim", collection)


def build_architect_hull_front_crest(collection):
    """Split catamaran-style twin-prow white ceramic sci-fi front armor with recessed dark core & cyan optical visor (1.45 m base, Z<=0.48 m)."""
    k = MeshKit()

    # 1. Глубокая тёмная несущая рама стыковки с лбом любого корпуса (+Y до +0.34 м)
    k.add_box((0.0, 0.18, 0.00), (1.36, 0.32, 0.22), PAL["dark_steel_deep"], bevel=0.008, top_uv=PAL["dark_steel"])

    # 2. Утопленный центральный механический отсек-клин (между двумя белыми спонсонами, как на 1-м и 4-м фото)
    center_pts = [
        (-0.34, -0.18), (0.34, -0.18),
        (0.46, 0.18), (-0.46, 0.18),
    ]
    k.add_prism(
        center_pts, -0.13, 0.095, PAL["black"],
        bevel=0.008, top_scale=(0.90, 0.92), top_uv=PAL["dark_steel_deep"],
    )
    # Белая накладная крышка центрального капота поверх тёмного шасси
    cap_pts = [
        (-0.24, -0.11), (0.24, -0.11),
        (0.32, 0.16), (-0.32, 0.16),
    ]
    k.add_prism(
        cap_pts, 0.090, 0.155, PAL["player_steel_base"],
        bevel=0.008, top_scale=(0.86, 0.90), top_uv=PAL["player_steel_light"],
    )

    # Фирменный передний голубой сканер-визор (читается и спереди, и под 45° сверху!)
    k.add_box((0.0, -0.155, 0.095), (0.48, 0.065, 0.055), PAL["black"], bevel=0.004, rot_deg=(-18.0, 0.0, 0.0))
    k.add_box((0.0, -0.175, 0.105), (0.42, 0.036, 0.032), PAL["glow_cyan"], bevel=0.0, rot_deg=(-24.0, 0.0, 0.0))
    k.add_box((0.0, -0.184, 0.108), (0.16, 0.022, 0.018), PAL["glow_ice_white"], bevel=0.0, rot_deg=(-24.0, 0.0, 0.0))

    # Нижняя тёмная ребристая бронегуба по центру
    k.add_box((0.0, -0.16, -0.095), (0.58, 0.14, 0.075), PAL["dark_steel_deep"], bevel=0.006, rot_deg=(-14.0, 0.0, 0.0))

    # 3. Парные выдвинутые вперёд белые катамаранные «клыки»-спонсоны (±X, до Y = -0.35 м!)
    prow_pts = [
        (0.36, -0.35), (0.64, -0.31),
        (0.73, -0.06), (0.725, 0.18),
        (0.34, 0.18), (0.30, -0.12),
    ]
    k.add_prism(
        prow_pts, -0.12, 0.145, PAL["player_steel_base"],
        bevel=0.011, bottom_scale=(0.94, 0.96), top_scale=(0.84, 0.90),
        top_offset=(0.0, 0.04), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    # Тёмная механическая подложка-бампер под каждым клыком
    k.add_box(
        (0.51, -0.22, -0.125), (0.30, 0.28, 0.065), PAL["black"],
        bevel=0.006, top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )
    # Внутренние скошенные графитовые полосы камуфляжа/стыков на спонсонах (отсылка ко 2-му и 4-му фото)
    k.add_box(
        (0.52, -0.04, 0.155), (0.20, 0.26, 0.032), PAL["dark_steel"],
        bevel=0.004, rot_deg=(12.0, 0.0, 14.0), mirror_x=True,
    )
    # Узкие передние голубые фары-щели на торцах катамаранных клыков
    k.add_box(
        (0.50, -0.345, 0.015), (0.20, 0.036, 0.048), PAL["black"],
        bevel=0.003, rot_deg=(-12.0, 0.0, -8.0), mirror_x=True,
    )
    k.add_box(
        (0.50, -0.362, 0.018), (0.16, 0.024, 0.028), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(-18.0, 0.0, -8.0), mirror_x=True,
    )
    # Маленькие буксирные петли / скобы на внешних углах
    k.add_box(
        (0.67, -0.22, -0.04), (0.06, 0.12, 0.06), PAL["dark_steel"],
        bevel=0.003, mirror_x=True,
    )

    return k.build_object("Skin_Architect_HullFrontCrest", collection)


def build_architect_hull_rear_tail(collection):
    """Heavy sci-fi rear heat-exchanger: twin white armored louvered exhaust pods (ref 5) flanking a glowing cyan central energy bar (1.68 m base, Z<=0.56 m)."""
    k = MeshKit()

    # 1. Глубокая силовая рама крепления в корму корпуса (-Y до -0.32 м)
    k.add_box((0.0, -0.15, 0.00), (1.52, 0.32, 0.22), PAL["dark_steel_deep"], bevel=0.008, top_uv=PAL["dark_steel"])

    # 2. Центральный тёмный технологический блок с яркой голубой энергополосой-радиатором
    k.add_box(
        (0.0, 0.12, 0.01), (0.76, 0.28, 0.24), PAL["black"],
        bevel=0.009, top_uv=PAL["dark_steel_deep"],
    )
    # Белая верхняя защитная крышка центрального отсека (Z_local <= +0.23 -> мир <= 0.54 м)
    k.add_box(
        (0.0, 0.10, 0.165), (0.68, 0.24, 0.09), PAL["player_steel_base"],
        bevel=0.009, taper_top=(0.90, 0.88), top_uv=PAL["player_steel_light"],
    )
    # Центральная циановая световая линия + яркий белый сердечник (читается сзади и с 45° сверху!)
    k.add_box(
        (0.0, 0.268, 0.065), (0.58, 0.046, 0.056), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(20.0, 0.0, 0.0),
    )
    k.add_box(
        (0.0, 0.282, 0.068), (0.34, 0.026, 0.024), PAL["glow_ice_white"],
        bevel=0.0, rot_deg=(20.0, 0.0, 0.0),
    )
    k.add_box((0.0, 0.255, 0.112), (0.56, 0.032, 0.020), PAL["glow_cyan"], bevel=0.0)

    # 3. Парные массивные белые sci-fi гондолы-радиаторы по бокам кормы (вдохновлено 5-м референсом!)
    pod_pts = [
        (0.36, -0.04), (0.84, -0.02),
        (0.84, 0.24), (0.76, 0.32),
        (0.42, 0.32), (0.36, 0.22),
    ]
    k.add_prism(
        pod_pts, -0.11, 0.20, PAL["player_steel_base"],
        bevel=0.011, bottom_scale=(0.95, 0.96), top_scale=(0.90, 0.92),
        top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    # Тёмно-графитовый поперечный хомут на каждой гондоле
    k.add_box(
        (0.60, 0.08, 0.212), (0.42, 0.095, 0.036), PAL["dark_steel"],
        bevel=0.004, mirror_x=True,
    )
    # Глубокий тёмный раструб-решётка охлаждения на заднем срезе каждой белой гондолы (+Y)
    k.add_box(
        (0.60, 0.295, 0.045), (0.36, 0.095, 0.21), PAL["black"],
        bevel=0.006, mirror_x=True,
    )
    # 4 вертикальные пластины-жалюзи внутри каждого кормового радиатора
    for lx in (0.48, 0.56, 0.64, 0.72):
        k.add_box(
            (lx, 0.335, 0.045), (0.024, 0.045, 0.17), PAL["dark_steel"],
            bevel=0.002, mirror_x=True,
        )
    # Голубая полоска индикации перегрева поверх решёток (видно и с 45° сверху)
    k.add_box(
        (0.60, 0.322, 0.168), (0.30, 0.034, 0.026), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(18.0, 0.0, 0.0), mirror_x=True,
    )

    # 4. Нижняя тёмная силовая бронеплита-диффузор
    k.add_box(
        (0.0, 0.15, -0.125), (1.38, 0.24, 0.085), PAL["dark_steel_deep"],
        bevel=0.006, rot_deg=(8.0, 0.0, 0.0),
    )

    return k.build_object("Skin_Architect_HullRearTail", collection)


def build_architect_turret_crown(collection):
    """Asymmetric tactical sci-fi white ceramic turret roof: cyan front panoramic visor, left remote weapon/sensor pod, right twin staggered whip antennas."""
    k = MeshKit()

    # 1. Низкий многогранный белый керамический панцирь крыши поверх тёмного основания
    base_pts = [
        (-0.36, -0.44), (0.36, -0.44),
        (0.49, -0.10), (0.46, 0.48),
        (0.34, 0.68), (-0.34, 0.68),
        (-0.46, 0.48), (-0.49, -0.10),
    ]
    k.add_prism(
        base_pts, 0.00, 0.075, PAL["dark_steel_deep"],
        bevel=0.009, bottom_scale=(1.02, 1.02), top_scale=(0.94, 0.96),
        top_uv=PAL["dark_steel"],
    )
    armor_pts = [
        (-0.32, -0.38), (0.32, -0.38),
        (0.44, -0.08), (0.42, 0.44),
        (0.30, 0.64), (-0.30, 0.64),
        (-0.42, 0.44), (-0.44, -0.08),
    ]
    k.add_prism(
        armor_pts, 0.065, 0.150, PAL["player_steel_base"],
        bevel=0.010, top_scale=(0.88, 0.92), top_uv=PAL["player_steel_light"],
    )

    # 2. Фирменный передний панорамный циановый визор-козырёк (отсылка к 1-му фото, -Y)
    k.add_box(
        (0.0, -0.34, 0.135), (0.46, 0.13, 0.068), PAL["black"],
        bevel=0.006, rot_deg=(16.0, 0.0, 0.0), top_uv=PAL["dark_steel_deep"],
    )
    k.add_box(
        (0.0, -0.395, 0.140), (0.38, 0.036, 0.034), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(18.0, 0.0, 0.0),
    )
    k.add_box(
        (0.0, -0.398, 0.145), (0.16, 0.022, 0.016), PAL["glow_ice_white"],
        bevel=0.0, rot_deg=(18.0, 0.0, 0.0),
    )
    # Белая верхняя бровь-щиток над визором
    k.add_box(
        (0.0, -0.31, 0.180), (0.40, 0.14, 0.032), PAL["player_steel_light"],
        bevel=0.005, rot_deg=(10.0, 0.0, 0.0),
    )

    # 3. АСИММЕТРИЯ СЛЕВА (-X): Компактный тактический модуль автопушки / оптики (как на 3-м и 4-м фото)
    # Поворотная тумба-основание на левой стороне крыши
    k.add_cylinder((-0.24, 0.06, 0.185), 0.125, 0.08, 8, PAL["dark_steel_deep"], axis="Z", bevel=0.005)
    # Белый угловатый корпус мини-турели/сенсора
    k.add_box(
        (-0.24, 0.08, 0.255), (0.20, 0.34, 0.105), PAL["player_steel_base"],
        bevel=0.008, taper_top=(0.82, 0.90), top_uv=PAL["player_steel_light"],
    )
    # Тёмная оптика с ярким голубым сенсорным глазком (-Y) + мини-ствол/лазерный дальномер вперёд
    k.add_box((-0.24, -0.095, 0.255), (0.14, 0.045, 0.065), PAL["black"], bevel=0.003)
    k.add_box((-0.20, -0.115, 0.260), (0.045, 0.024, 0.034), PAL["glow_cyan"], bevel=0.0)
    k.add_cylinder((-0.285, -0.22, 0.248), 0.024, 0.26, 8, PAL["dark_steel"], axis="Y", r_top=0.018)
    k.add_cylinder((-0.285, -0.34, 0.248), 0.028, 0.045, 8, PAL["black"], axis="Y")
    # Боковая циановая метка на сенсорном модуле
    k.add_box((-0.342, 0.10, 0.255), (0.020, 0.16, 0.024), PAL["glow_cyan"], bevel=0.0)

    # 4. АСИММЕТРИЯ СПРАВА (+X): Люк командира + блок связи с двумя тонкими разновеликими антеннами (как на 3-м фото)
    # Восьмиугольный белый командирский люк спереди-справа
    k.add_cylinder((0.20, -0.04, 0.165), 0.145, 0.045, 8, PAL["player_steel_light"], axis="Z", bevel=0.006)
    k.add_cylinder((0.20, -0.04, 0.188), 0.105, 0.018, 8, PAL["dark_steel"], axis="Z")
    # Задний правый радиомодуль-коммутатор
    k.add_box(
        (0.24, 0.34, 0.175), (0.20, 0.26, 0.075), PAL["dark_steel_deep"],
        bevel=0.006, top_uv=PAL["dark_steel"],
    )
    k.add_box((0.24, 0.34, 0.215), (0.14, 0.16, 0.022), PAL["player_steel_light"], bevel=0.003)
    # Две тонкие штыревые тактические антенны разной высоты (высокая + средняя, лёгкий наклон назад)
    k.add_cylinder((0.30, 0.42, 0.47), 0.013, 0.56, 6, PAL["dark_steel"], axis="Z", r_top=0.007, rot_deg=(5.0, 0.0, 0.0))
    k.add_cylinder((0.20, 0.38, 0.39), 0.012, 0.38, 6, PAL["dark_steel"], axis="Z", r_top=0.007, rot_deg=(7.0, 0.0, 0.0))
    # Голубой маячок на верхушке главной антенны (едва заметный sci-fi штрих)
    k.add_cylinder((0.30, 0.445, 0.75), 0.016, 0.032, 6, PAL["glow_cyan"], axis="Z")

    # 5. Центральные вентиляционные жалюзи сзади крыши + задний циановый габарит
    k.add_box((-0.02, 0.40, 0.155), (0.24, 0.34, 0.028), PAL["black"], bevel=0.003)
    for y_v in (0.28, 0.38, 0.48):
        k.add_box(
            (-0.02, y_v, 0.172), (0.21, 0.048, 0.022), PAL["player_steel_base"],
            bevel=0.002, rot_deg=(-16.0, 0.0, 0.0),
        )
    k.add_box((0.0, 0.655, 0.130), (0.36, 0.032, 0.026), PAL["glow_cyan"], bevel=0.0, rot_deg=(20.0, 0.0, 0.0))

    return k.build_object("Skin_Architect_TurretCrown", collection)


def build_architect_turret_rear(collection):
    """Elongated sci-fi white ceramic turret bustle counterweight with dark core, tucked side ammo/battery pods & cyan cooling core (rotates with turret, 360-deg clear)."""
    k = MeshKit()

    # 1. Глубокий силовой блок стыковки с кормой любой башни (-Y до -0.32 м)
    k.add_box(
        (0.0, -0.15, 0.00), (1.02, 0.36, 0.24), PAL["dark_steel_deep"],
        bevel=0.008, top_uv=PAL["dark_steel"],
    )

    # 2. Тёмное механическое несущее ядро кормы башни (вытянуто назад до Y = +0.76 м)
    core_pts = [
        (-0.54, -0.10), (0.54, -0.10),
        (0.50, 0.34), (0.38, 0.74),
        (-0.38, 0.74), (-0.50, 0.34),
    ]
    k.add_prism(
        core_pts, -0.125, 0.135, PAL["black"],
        bevel=0.010, bottom_scale=(0.94, 0.96), top_scale=(0.88, 0.94),
        top_uv=PAL["dark_steel_deep"],
    )

    # 3. Ступенчатый белый керамический бронепанцирь поверх ядра (как на 1-м и 3-м референсе)
    shell_pts = [
        (-0.46, -0.06), (0.46, -0.06),
        (0.42, 0.38), (0.32, 0.70),
        (-0.32, 0.70), (-0.42, 0.38),
    ]
    k.add_prism(
        shell_pts, 0.120, 0.205, PAL["player_steel_base"],
        bevel=0.010, top_scale=(0.86, 0.92), top_offset=(0.0, -0.02),
        top_uv=PAL["player_steel_light"],
    )
    # Тёмно-графитовые продольные стыки и решётка сброса тепла сверху
    k.add_box((0.0, 0.34, 0.205), (0.28, 0.50, 0.026), PAL["black"], bevel=0.003)
    for y_s in (0.16, 0.28, 0.40, 0.52):
        k.add_box(
            (0.0, y_s, 0.218), (0.25, 0.052, 0.020), PAL["dark_steel"],
            bevel=0.002, rot_deg=(-14.0, 0.0, 0.0),
        )
    # Белые продольные рёбра-направляющие по бокам решётки
    k.add_box(
        (0.24, 0.32, 0.208), (0.11, 0.66, 0.042), PAL["player_steel_light"],
        bevel=0.005, rot_deg=(-3.0, 0.0, -6.0), mirror_x=True,
    )

    # 4. Парные боковые белые модульные контейнеры (боеукладка / батареи, как на 1-м и 3-м фото)
    k.add_box(
        (0.515, 0.26, 0.03), (0.18, 0.68, 0.175), PAL["player_steel_base"],
        bevel=0.009, rot_deg=(0.0, 8.0, -8.0), taper_top=(0.84, 0.92),
        top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    # Тёмный технологический паз и циановая полоса индикатора заряда на каждом боковом модуле
    k.add_box(
        (0.598, 0.28, 0.03), (0.032, 0.48, 0.068), PAL["black"],
        bevel=0.003, rot_deg=(0.0, 8.0, -8.0), mirror_x=True,
    )
    k.add_box(
        (0.614, 0.28, 0.03), (0.020, 0.34, 0.026), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(0.0, 8.0, -8.0), mirror_x=True,
    )
    # Лёгкий асимметричный внешний датчик-короб с правой стороны (рифмуется с антеннами на крыше)
    k.add_box(
        (0.56, 0.56, 0.13), (0.09, 0.18, 0.08), PAL["dark_steel_deep"],
        bevel=0.005, top_uv=PAL["dark_steel"],
    )
    k.add_box((0.56, 0.655, 0.13), (0.05, 0.022, 0.032), PAL["glow_cyan"], bevel=0.0)

    # 5. Задний торец кормы башни: тёмный радиаторный блок с яркой голубой энергощелью
    k.add_box((0.0, 0.725, 0.04), (0.64, 0.08, 0.17), PAL["black"], bevel=0.005)
    k.add_box(
        (0.0, 0.768, 0.075), (0.52, 0.036, 0.042), PAL["glow_cyan"],
        bevel=0.0, rot_deg=(20.0, 0.0, 0.0),
    )
    k.add_box(
        (0.0, 0.778, 0.078), (0.26, 0.022, 0.018), PAL["glow_ice_white"],
        bevel=0.0, rot_deg=(20.0, 0.0, 0.0),
    )
    k.add_box((0.0, 0.752, 0.112), (0.50, 0.028, 0.018), PAL["glow_cyan"], bevel=0.0)

    # Нижние квадратные сопла сброса тепла башни
    for ox in (0.17, 0.29):
        k.add_box(
            (ox, 0.755, -0.065), (0.085, 0.07, 0.07), PAL["dark_steel"],
            bevel=0.004, mirror_x=True,
        )
        k.add_box(
            (ox, 0.790, -0.065), (0.055, 0.022, 0.042), PAL["black"],
            bevel=0.0, mirror_x=True,
        )

    return k.build_object("Skin_Architect_TurretRear", collection)


def build_architect_barrel_crown(collection):
    """Segmented sci-fi railgun barrel shroud: dark inner U-frame, 4 spaced white ceramic armored clamp-collars & glowing cyan rail core (inner 0.50 x 0.16 m base)."""
    k = MeshKit()

    # 1. Тёмная несущая П-образная рельсовая рама (строго выдерживает внутренний проём X=±0.25 м, Z=+0.16 м!)
    # Верхняя центральная шина каркаса (Z от +0.16 до +0.215, тянется от +0.30 до -1.16 м)
    k.add_box(
        (0.0, -0.43, 0.188), (0.52, 1.46, 0.056), PAL["dark_steel_deep"],
        bevel=0.006, top_uv=PAL["dark_steel"],
    )
    # Боковые продольные шины каркаса (внутренняя грань строго на X = +0.25 м)
    k.add_box(
        (0.285, -0.43, 0.065), (0.070, 1.46, 0.235), PAL["black"],
        bevel=0.006, top_uv=PAL["dark_steel_deep"], mirror_x=True,
    )

    # 2. Открытые светящиеся голубые рельсовые энергоканалы вдоль всей длины (видны в просветах между белыми сегментами!)
    # Верхний центральный циановый канал (читается сверху 45°!)
    k.add_box((0.0, -0.46, 0.220), (0.12, 1.32, 0.024), PAL["glow_cyan"], bevel=0.0)
    k.add_box((0.0, -0.46, 0.228), (0.048, 1.24, 0.014), PAL["glow_ice_white"], bevel=0.0)
    # Боковые циановые полосы вдоль тёмных рельс (читаются сбоку 3/4!)
    k.add_box((0.322, -0.46, 0.055), (0.024, 1.30, 0.036), PAL["glow_cyan"], bevel=0.0, mirror_x=True)

    # 3. 4 массивных СЕГМЕНТИРОВАННЫХ белых керамических бронехомута-секции (как на 3-м фото, с зазорами между ними!)
    # Зазоры оставляют видимым тёмный каркас и светящийся голубой сердечник рельсотрона
    collar_specs = [
        # (center_y, length_y, width_top, cheek_thick, height_top, cheek_h)
        (0.14, 0.30, 0.64, 0.110, 0.078, 0.275),   # сегмент 1: усиленный казённый кожух у маски
        (-0.26, 0.24, 0.58, 0.098, 0.068, 0.255),  # сегмент 2: средний хомут-ускоритель
        (-0.68, 0.22, 0.56, 0.094, 0.064, 0.245),  # сегмент 3: передний хомут-ускоритель
        (-1.08, 0.24, 0.60, 0.102, 0.072, 0.260),  # сегмент 4: массивный дульный стабилизатор
    ]
    for cy, ly, wt, ct, ht, ch in collar_specs:
        # Верхняя П-образная белая арка хомута (начинается выше Z = +0.195 м)
        k.add_box(
            (0.0, cy, 0.200 + ht * 0.5), (wt, ly, ht), PAL["player_steel_base"],
            bevel=0.008, taper_top=(0.86, 0.90), top_uv=PAL["player_steel_light"],
        )
        # Продольная тёмная канавка по центру арки, подчёркивающая модульность
        k.add_box(
            (0.0, cy, 0.200 + ht + 0.004), (0.16, ly * 0.86, 0.018), PAL["dark_steel"],
            bevel=0.002,
        )
        # Боковые белые бронещёки каждого хомута (внутренняя грань строго >= 0.255 м -> ничего не клипает!)
        cx_cheek = 0.255 + ct * 0.5
        k.add_box(
            (cx_cheek, cy, 0.070), (ct, ly, ch), PAL["player_steel_base"],
            bevel=0.008, top_uv=PAL["player_steel_light"], mirror_x=True,
        )
        # Маленькая тёмная крепёжная планка поверх каждой щеки
        k.add_box(
            (cx_cheek + ct * 0.48, cy, 0.125), (0.022, ly * 0.60, 0.045), PAL["dark_steel_deep"],
            bevel=0.003, mirror_x=True,
        )

    # 4. Задние белые аэро-фланцы стыковки с маской пушки
    flange_pts = [
        (0.32, -0.06), (0.43, 0.08),
        (0.41, 0.28), (0.32, 0.32),
    ]
    k.add_prism(
        flange_pts, 0.01, 0.165, PAL["player_steel_base"],
        bevel=0.007, top_scale=(0.84, 0.88), top_uv=PAL["player_steel_light"], mirror_x=True,
    )

    # 5. Финальные циановые дульные акценты на переднем сегменте-стабилизаторе (Y = -1.20 м)
    k.add_box((0.315, -1.205, 0.070), (0.075, 0.026, 0.048), PAL["glow_cyan"], bevel=0.0, mirror_x=True)
    k.add_box((0.0, -1.195, 0.275), (0.24, 0.032, 0.020), PAL["glow_cyan"], bevel=0.0)

    return k.build_object("Skin_Architect_BarrelCrown", collection)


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


def _remap_uv_to_architect_ceramic(uv):
    """Preview-only UV remap: converts sandy base armor into clean sci-fi ceramic white & dark gunmetal frame."""
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["player_steel_light"]   # белая керамика (свет)
        if u_val < 0.25:
            return PAL["player_steel_base"]    # светло-серая керамическая база
        return PAL["dark_steel_deep"]          # контрастная тёмная механическая тень
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.35:
        if u_val < 0.125:
            return PAL["player_steel_light"]
        return PAL["dark_steel"]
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
            l_dst[uv_dst].uv = _remap_uv_to_architect_ceramic(src_uv) if recolor_base else src_uv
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

    # 1. Корпус + белые модульные понтоны + катамаранный нос + парные радиаторы кормы (Z <= 0.56 м)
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

    # 2. Башня + асимметричная крыша (сенсор/мини-пушка + антенны) + удлинённый sci-fi противовес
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

    # 3. Ствол + сегментированный белый кожух-рельсотрон с циановым ядром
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

    tmp_dir = tempfile.mkdtemp(prefix="ts2_architect_")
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
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Architect - Sci-Fi White Ceramic + Cyan Glow, 6 Attachments) ===")
    print("Base Tank Tint Suggestion (Unity): Matte Ceramic White / Cool Steel (#E4EAF2 / #C5CFDC)")
    print("\n[HULLS] SideTrim (Z<=0.56 m), FrontCrest (Z<=0.48 m) & RearTail Radiators (Z<=0.56 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"frontY={hf['front_y']:.3f} scaleW={hf['front_scale_x']:.3f} | "
                f"rearY={hf['rear_y']:.3f} scaleW={hf['rear_scale_x']:.3f}"
            )

    print("\n[TURRETS] TurretCrown (Asymmetric Sensor + Antennas) + Monolithic TurretRear Bustle (rotates with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: crownZ={tf['crown_z']:.3f} | "
                f"turretRear=(0.000, {tf['rear_y']:.3f}, {tf['rear_z']:.3f}), scaleW={tf['rear_scale_x']:.3f}"
            )

    print("\n[BARRELS] BarrelCrown segmented railgun shroud fit (inner base 0.50 x 0.16 m):")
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
        "side": build_architect_hull_side_trim(col),
        "front": build_architect_hull_front_crest(col),
        "rear": build_architect_hull_rear_tail(col),
        "crown": build_architect_turret_crown(col),
        "turret_rear": build_architect_turret_rear(col),
        "barrel": build_architect_barrel_crown(col),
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

    print(f"[TOTAL ARCHITECT ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    # tank_a: передом к камере (виден катамаранный нос, сегментированный рельсотрон, асимметричная крыша и антенны)
    tank_a = build_fitted_tank_preview(
        "_Preview_Architect_Front", "Hull_Standard", "Turret_Command", "Barrel_Rail",
        parts, col, turret_yaw_deg=0.0, tank_yaw_deg=0.0,
    )
    # tank_b: кормой к камере (162°), чтобы сразу видеть парные белые радиаторы кормы, циановый центр и удлинённую башню
    tank_b = build_fitted_tank_preview(
        "_Preview_Architect_Rear", "Hull_Fortress", "Turret_Storm", "Barrel_Standard",
        parts, col, turret_yaw_deg=-25.0, tank_yaw_deg=162.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Architect_Front", "_Preview_Architect_Rear"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()
