"""Generate Batch 6B 3D skin (Raider: 5 attachments, scaled fit, 360-deg turret clearance)."""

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
COLLECTION_NAME = "Stage3_Skin_Raider"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "Raider")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_raider_preview.png")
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
PLOW_BASE_WIDTH = 1.50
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
    """Compact hard-surface builder for wasteland/heavy-metal tank attachments."""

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
            self._merge(sub, uv, top_uv=top_uv)

    def add_box(
        self,
        center,
        size,
        uv,
        bevel=0.010,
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


def build_raider_hull_side_armor(collection):
    """Full-length welded wasteland skirt with spikes & low horizontal side exhaust (2.90 m, Z<=0.60 m)."""
    k = MeshKit()

    # 1. Внутренняя несущая рама крепления к борту
    k.add_box((0.02, 0.0, 0.03), (0.16, 2.54, 0.22), PAL["dark_steel_deep"], bevel=0.008)

    # 2. Верхний скошенный бронекозырёк-отбойник (строго ниже Z_local = +0.24 -> мир <= 0.58 м)
    k.add_box(
        (0.11, 0.0, 0.175), (0.22, 2.74, 0.09), PAL["dark_steel"],
        bevel=0.010, rot_deg=(0.0, 12.0, 0.0), taper_top=(0.86, 0.94), top_uv=PAL["player_steel_shadow"],
    )
    # Оранжевые промышленные полосы предупреждения (симметрично по Y)
    for y_stripe in (-0.98, 0.0, 0.98):
        k.add_box((0.16, y_stripe, 0.225), (0.09, 0.36, 0.028), PAL["accent_orange_gold"], bevel=0.0, rot_deg=(0.0, 12.0, 0.0))

    # 3. Пять сваренных внахлёст тяжёлых стальных щитков (симметричны по Y для разворота на 180°)
    plate_specs = [
        (-1.12, 0.44, PAL["player_steel_shadow"]),
        (-0.58, 0.50, PAL["dark_steel"]),
        (0.00, 0.56, PAL["player_steel_shadow"]),
        (0.58, 0.50, PAL["dark_steel"]),
        (1.12, 0.44, PAL["player_steel_shadow"]),
    ]
    for py, plen, puv in plate_specs:
        k.add_box(
            (0.17, py, 0.00), (0.14, plen, 0.30), puv,
            bevel=0.010, rot_deg=(0.0, 14.0, 0.0), taper_top=(0.88, 0.94), top_uv=PAL["dark_steel"],
        )
        # Сварная накладка-ребро снизу
        k.add_box((0.23, py, -0.14), (0.07, plen * 0.88, 0.065), PAL["accent_bronze"], bevel=0.006, rot_deg=(0.0, 14.0, 0.0))

    # 4. Низкопрофильная бортовая выхлопная магистраль + раскалённые оранжевые жабры
    k.add_cylinder((0.26, 0.0, -0.02), 0.068, 2.26, 6, PAL["dark_steel_deep"], axis="Y")
    for y_clamp in (-0.84, -0.28, 0.28, 0.84):
        k.add_cylinder((0.26, y_clamp, -0.02), 0.086, 0.09, 6, PAL["accent_bronze"], axis="Y")
    for y_glow in (-0.56, 0.0, 0.56):
        k.add_box((0.30, y_glow, -0.02), (0.04, 0.26, 0.06), PAL["glow_orange"], bevel=0.0)

    # 5. Шесть массивных стальных шипов-отбойников, торчащих наружу (+X, симметрично по Y)
    for y_sp in (-1.12, -0.64, -0.18, 0.18, 0.64, 1.12):
        k.add_cylinder((0.25, y_sp, 0.11), 0.075, 0.06, 4, PAL["dark_steel_deep"], axis="X")
        k.add_cylinder((0.37, y_sp, 0.11), 0.062, 0.22, 4, PAL["player_steel_light"], axis="X", r_top=0.010)

    # 6. Торцевые скошенные бронебамперы спереди и сзади (длина 2.90 м, симметрия по Y)
    for y_end, sgn in [(-1.39, -1.0), (1.39, 1.0)]:
        k.add_box(
            (0.15, y_end, 0.02), (0.24, 0.16, 0.32), PAL["dark_steel"],
            bevel=0.010, rot_deg=(sgn * 16.0, 12.0, sgn * -12.0), top_uv=PAL["accent_orange_gold"],
        )

    return k.build_object("Skin_Raider_HullSideArmor", collection)


def build_raider_hull_plow(collection):
    """Heavy wasteland spiked front ramming plow (1.50 m base width, stays strictly below Z=0.54 m)."""
    k = MeshKit()

    # 1. Длинные силовые балки крепления (+Y до +0.44 м -> надёжно стыкуются даже с Hull_Fortress)
    k.add_box((0.42, 0.20, 0.02), (0.20, 0.46, 0.20), PAL["dark_steel_deep"], bevel=0.008, mirror_x=True)

    # 2. Массивный V-образный клиновидный отвал (2 скошенных крыла + центральный клин)
    blade_pts = [
        (-0.24, -0.34), (0.24, -0.34),
        (0.75, -0.14), (0.68, 0.10),
        (-0.68, 0.10), (-0.75, -0.14),
    ]
    k.add_prism(
        blade_pts, -0.17, 0.17, PAL["dark_steel"],
        bevel=0.014, bottom_scale=(0.94, 0.96), top_scale=(0.86, 0.88), top_uv=PAL["player_steel_shadow"],
    )

    # Верхний сварной козырёк с оранжевой промышленной маркировкой (читается сверху под 45°)
    cap_pts = [
        (-0.22, -0.26), (0.22, -0.26),
        (0.64, -0.08), (0.54, 0.08),
        (-0.54, 0.08), (-0.64, -0.08),
    ]
    k.add_prism(
        cap_pts, 0.15, 0.24, PAL["accent_bronze"],
        bevel=0.010, top_scale=(0.84, 0.84), top_uv=PAL["accent_orange_gold"],
    )

    # Центральное вертикальное ребро жёсткости и светящаяся оранжевая щель-радиатор
    k.add_box((0.0, -0.30, 0.00), (0.14, 0.18, 0.34), PAL["dark_steel_deep"], bevel=0.008, rot_deg=(-14.0, 0.0, 0.0))
    k.add_box((0.36, -0.25, 0.06), (0.24, 0.06, 0.06), PAL["glow_orange"], bevel=0.0, rot_deg=(-12.0, 0.0, -22.0), mirror_x=True)

    # 3. Четыре гигантских треугольных таранных шипа-зуба, направленных вперёд (-Y)
    spike_specs = [
        (0.22, -0.34, -0.04, 0.42, 0.11, -6.0),   # внутренние длинные клыки
        (0.56, -0.25, -0.04, 0.38, 0.10, -18.0),  # внешние клыки
    ]
    for sx, sy, sz, slen, srad, yaw in spike_specs:
        # Усиленная косынка-основание шипа
        k.add_box((sx, sy + 0.06, sz), (srad * 1.9, 0.16, 0.24), PAL["dark_steel_deep"], bevel=0.008, rot_deg=(0.0, 0.0, yaw), mirror_x=True)
        # Острый гранёный стальной шип вдоль -Y (axis="Y" -> r_top смотрит по -Y)
        k.add_cylinder(
            (sx, sy - slen * 0.42, sz), srad, slen, 4, PAL["player_steel_light"],
            axis="Y", r_top=0.012, rot_deg=(0.0, 0.0, yaw), mirror_x=True,
        )

    return k.build_object("Skin_Raider_HullPlow", collection)


def build_raider_turret_cage(collection):
    """Hollow heavy welded roll-cage frame + brow headlights + rear rack for turret roof. Pivot (0,0,0) = base."""
    k = MeshKit()
    bar = 0.075  # толщина силовых труб каркаса

    # 1. Нижние боковые монтажные полозья на крыше башни (полый центр!)
    k.add_box((0.46, 0.08, 0.01), (0.10, 0.92, 0.08), PAL["dark_steel_deep"], bevel=0.008, mirror_x=True)
    # Задний монтажный брус
    k.add_box((0.0, 0.52, 0.01), (0.98, 0.10, 0.08), PAL["dark_steel_deep"], bevel=0.008)

    # 2. Четыре мощные наклонные стойки каркаса безопасности (сходятся чуть внутрь кверху)
    # Передние стойки
    k.add_box((0.42, -0.32, 0.15), (bar, bar, 0.32), PAL["dark_steel"], bevel=0.008, rot_deg=(-12.0, -14.0, 0.0), mirror_x=True)
    # Задние стойки
    k.add_box((0.42, 0.46, 0.16), (bar, bar, 0.34), PAL["dark_steel"], bevel=0.008, rot_deg=(12.0, -14.0, 0.0), mirror_x=True)

    # 3. Верхняя полая рама каркаса (Z = +0.29) с диагональными рёбрами — идеально читается сверху!
    k.add_box((0.36, 0.07, 0.29), (bar, 0.80, bar), PAL["player_steel_shadow"], bevel=0.008, mirror_x=True)
    k.add_box((0.0, -0.30, 0.28), (0.80, bar, bar), PAL["accent_orange_gold"], bevel=0.008)
    k.add_box((0.0, 0.44, 0.30), (0.80, bar, bar), PAL["player_steel_shadow"], bevel=0.008)
    # Поперечная центральная перемычка
    k.add_box((0.0, 0.08, 0.295), (0.76, 0.065, 0.065), PAL["dark_steel"], bevel=0.007)

    # 4. Задняя сваренная решётка-багажник (3 продольных ребра над кормой башни + бронзовая канистра/ящик сбоку)
    for rx in (-0.20, 0.0, 0.20):
        k.add_box((rx, 0.26, 0.30), (0.045, 0.36, 0.045), PAL["accent_bronze"], bevel=0.0)
    k.add_box((0.0, 0.56, 0.16), (0.64, 0.22, 0.18), PAL["dark_steel"], bevel=0.010, top_uv=PAL["accent_bronze"])
    k.add_box((0.0, 0.67, 0.16), (0.42, 0.04, 0.06), PAL["glow_red"], bevel=0.0)

    # 5. Передний бронекозырёк с парой прожекторов Пустоши (-Y) и 3 короткими шипами сверху
    k.add_box((0.24, -0.37, 0.28), (0.16, 0.14, 0.12), PAL["dark_steel_deep"], bevel=0.008, mirror_x=True)
    k.add_box((0.24, -0.44, 0.28), (0.11, 0.04, 0.075), PAL["glow_orange"], bevel=0.0, mirror_x=True)

    # Боковые бронеотбойники-решётки по бокам каркаса
    k.add_box((0.46, 0.08, 0.16), (0.055, 0.64, 0.055), PAL["accent_bronze"], bevel=0.006, mirror_x=True)
    # 2 угловых коротких шипа на задних углах каркаса
    k.add_cylinder((0.36, 0.44, 0.41), 0.052, 0.18, 4, PAL["player_steel_light"], axis="Z", r_top=0.010, rot_deg=(-18.0, 14.0, 0.0), mirror_x=True)

    return k.build_object("Skin_Raider_TurretCage", collection)


def build_raider_turret_exhaust(collection):
    """Turret-mounted twin vertical wasteland exhaust stacks with heat shield (rotates with turret!)."""
    k = MeshKit()

    # 1. Массивный коллектор крепления, входящий в кормовое плечо башни (-Y)
    k.add_box((0.0, -0.05, 0.00), (0.34, 0.28, 0.18), PAL["dark_steel_deep"], bevel=0.010, top_uv=PAL["dark_steel"])

    # 2. Две толстые наклонные выхлопные трубы (наклон назад +Y на 24°; симметричны по X)
    tilt_x = -24.0
    for px, plen, z_mid in [(-0.095, 0.74, 0.34), (0.095, 0.66, 0.30)]:
        # Основная труба (6 граней)
        k.add_cylinder((px, 0.14, z_mid), 0.068, plen, 6, PAL["dark_steel"], axis="Z", rot_deg=(tilt_x, 0.0, 0.0))
        # Скошенный раструб на вершине + раскалённое оранжевое нутро
        rad = math.radians(-tilt_x)
        top_y = 0.14 + math.sin(rad) * (plen * 0.50)
        top_z = z_mid + math.cos(rad) * (plen * 0.50)
        k.add_cylinder((px, top_y, top_z), 0.084, 0.11, 6, PAL["player_steel_shadow"], axis="Z", r_top=0.096, rot_deg=(tilt_x, 0.0, 0.0))
        k.add_cylinder((px, top_y + math.sin(rad) * 0.04, top_z + math.cos(rad) * 0.04), 0.062, 0.05, 6, PAL["glow_orange"], axis="Z", rot_deg=(tilt_x, 0.0, 0.0))

    # 3. Общий перфорированный тепловой экран-решётка и стяжные хомуты поверх обеих труб
    k.add_box((0.0, 0.15, 0.30), (0.35, 0.19, 0.34), PAL["accent_bronze"], bevel=0.008, rot_deg=(tilt_x, 0.0, 0.0), top_uv=PAL["accent_orange_gold"])
    # Тёмные вентиляционные прорези на тепловом экране
    for off in (-0.09, 0.0, 0.09):
        rad = math.radians(-tilt_x)
        k.add_box((0.0, 0.25 + math.sin(rad) * off, 0.30 + math.cos(rad) * off), (0.26, 0.04, 0.045), PAL["black"], bevel=0.0, rot_deg=(tilt_x, 0.0, 0.0))
    # Верхний и нижний стяжные хомуты
    k.add_box((0.0, 0.23, 0.50), (0.34, 0.18, 0.065), PAL["dark_steel_deep"], bevel=0.006, rot_deg=(tilt_x, 0.0, 0.0))
    k.add_box((0.0, 0.07, 0.12), (0.34, 0.18, 0.065), PAL["dark_steel_deep"], bevel=0.006, rot_deg=(tilt_x, 0.0, 0.0))

    return k.build_object("Skin_Raider_TurretExhaust", collection)


def build_raider_barrel_guard(collection):
    """Snug-fitting wasteland spiked U-channel barrel shroud (inner 0.50 x 0.16 m base)."""
    k = MeshKit()

    # 1. Верхний сваренный бронемост (внутренний потолок ровно на Z = +0.16 м)
    bridge_pts = [
        (-0.25, -0.38), (0.25, -0.38),
        (0.32, -0.14), (0.32, 0.24),
        (0.24, 0.34), (-0.24, 0.34),
        (-0.32, 0.24), (-0.32, -0.14),
    ]
    k.add_prism(
        bridge_pts, 0.16, 0.24, PAL["dark_steel"],
        bevel=0.010, top_scale=(0.88, 0.90), top_uv=PAL["player_steel_shadow"],
    )

    # Поперечные болтовые стяжки-рёбра и раскалённые оранжевые прорези охлаждения
    for y_rib in (-0.20, 0.14):
        k.add_box((0.0, y_rib, 0.255), (0.54, 0.09, 0.045), PAL["accent_bronze"], bevel=0.006, top_uv=PAL["accent_orange_gold"])
    k.add_box((0.11, -0.03, 0.248), (0.09, 0.22, 0.03), PAL["glow_orange"], bevel=0.0, mirror_x=True)

    # 2. Боковые П-образные вертикальные щёки (внутренняя грань строго X = ±0.25 м)
    k.add_box(
        (0.295, -0.02, 0.06), (0.09, 0.58, 0.26), PAL["dark_steel_deep"],
        bevel=0.009, top_uv=PAL["dark_steel"], mirror_x=True,
    )

    # 3. Боковые шипастые планки-отбойники (по 2 шипа с каждой стороны)
    k.add_box((0.36, -0.02, 0.09), (0.08, 0.48, 0.14), PAL["accent_bronze"], bevel=0.007, mirror_x=True)
    for y_sp in (-0.14, 0.12):
        k.add_cylinder((0.46, y_sp, 0.09), 0.045, 0.15, 4, PAL["player_steel_light"], axis="X", r_top=0.008, mirror_x=True)

    # 4. Парные передние заострённые шипы-штыки вдоль ствола (до Y = -0.60)
    k.add_box(
        (0.295, -0.38, 0.11), (0.08, 0.30, 0.12), PAL["player_steel_shadow"],
        bevel=0.007, mirror_x=True,
    )
    k.add_cylinder(
        (0.295, -0.58, 0.11), 0.055, 0.22, 4, PAL["player_steel_light"],
        axis="Y", r_top=0.008, mirror_x=True,
    )

    return k.build_object("Skin_Raider_BarrelGuard", collection)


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


def _remap_uv_to_wasteland(uv):
    """Preview-only UV remap: converts sandy base armor into gritty dark rust-khaki/charcoal."""
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["ground_earth"]   # потёртый пыльный край
        if u_val < 0.25:
            return PAL["ground_mud"]     # тёмный ржаво-коричневый основной корпус
        return PAL["dark_steel"]         # тень / копоть
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.125:
        return PAL["player_steel_shadow"]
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
            l_dst[uv_dst].uv = _remap_uv_to_wasteland(src_uv) if recolor_base else src_uv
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
        "plow_y": h_bounds[0].y + 0.05,
        "plow_z": 0.28,
        "plow_scale_x": (hull_w * 0.66) / PLOW_BASE_WIDTH,
    }


def compute_turret_fit(t_bounds):
    t_half_x = max(abs(t_bounds[0].x), abs(t_bounds[1].x))
    return {
        "cage_z": t_bounds[1].z - 0.05,
        "exhaust_x": max(t_half_x * 0.78, 0.60),
        "exhaust_y": t_bounds[1].y - 0.16,
        "exhaust_z": t_bounds[1].z - 0.18,
    }


def compute_barrel_fit(b_bounds):
    barrel_w = max(abs(b_bounds[0].x), abs(b_bounds[1].x)) * 2.0
    barrel_max_z = b_bounds[1].z
    scale_x = (barrel_w + 0.04) / SHROUD_INNER_WIDTH
    scale_z = max(1.0, (barrel_max_z + 0.025) / SHROUD_INNER_ROOF_Z)
    return scale_x, scale_z


def build_fitted_tank_preview(
    name, hull_name, turret_name, barrel_name, parts_dict, collection, turret_yaw_deg=0.0
):
    u.clear_objects(name)
    _, h_items, h_bounds = get_part_meshes_and_bounds(hull_name)
    _, t_items, t_bounds = get_part_meshes_and_bounds(turret_name)
    _, b_items, b_bounds = get_part_meshes_and_bounds(barrel_name)

    if not (h_items and t_items and b_items):
        return None

    bm = bmesh.new()

    # 1. Корпус и низкопрофильные обвесы корпуса (строго Z <= 0.60 м)
    for o, rel_m in h_items:
        _append_mesh(bm, o.data, rel_m, recolor_base=True)

    hf = compute_hull_fit(h_bounds)
    side_scale_m = Matrix.Diagonal((1.0, hf["side_scale_y"], 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["side"].data,
        Matrix.Translation((hf["side_x"], hf["side_y"], hf["side_z"])) @ side_scale_m,
    )
    _append_mesh(
        bm, parts_dict["side"].data,
        Matrix.Translation((-hf["side_x"], hf["side_y"], hf["side_z"]))
        @ Euler((0.0, 0.0, math.pi), "XYZ").to_matrix().to_4x4()
        @ side_scale_m,
    )

    plow_scale_m = Matrix.Diagonal((hf["plow_scale_x"], 1.0, 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["plow"].data,
        Matrix.Translation((0.0, hf["plow_y"], hf["plow_z"])) @ plow_scale_m,
    )

    # 2. Башня + Силовой каркас + Сдвоенные выхлопы на задних плечах башни
    turret_xform = (
        Matrix.Translation(SOCKET_TURRET)
        @ Euler((0.0, 0.0, math.radians(turret_yaw_deg)), "XYZ").to_matrix().to_4x4()
    )
    for o, rel_m in t_items:
        _append_mesh(bm, o.data, turret_xform @ rel_m, recolor_base=True)

    tf = compute_turret_fit(t_bounds)
    _append_mesh(bm, parts_dict["cage"].data, turret_xform @ Matrix.Translation((0.0, 0.0, tf["cage_z"])))

    for sgn in (1.0, -1.0):
        ex_local = (
            Matrix.Translation((sgn * tf["exhaust_x"], tf["exhaust_y"], tf["exhaust_z"]))
            @ Euler((0.0, math.radians(sgn * 14.0), math.radians(-sgn * 16.0)), "XYZ").to_matrix().to_4x4()
        )
        _append_mesh(bm, parts_dict["exhaust"].data, turret_xform @ ex_local)

    # 3. Ствол + плотный шипастый кожух
    barrel_xform = turret_xform @ Matrix.Translation(SOCKET_WEAPON)
    for o, rel_m in b_items:
        _append_mesh(bm, o.data, barrel_xform @ rel_m, recolor_base=True)

    shroud_sx, shroud_sz = compute_barrel_fit(b_bounds)
    shroud_local = (
        Matrix.Translation((0.0, SHROUD_FORWARD_OFFSET, 0.0))
        @ Matrix.Diagonal((shroud_sx, 1.0, shroud_sz, 1.0))
    )
    _append_mesh(bm, parts_dict["guard"].data, barrel_xform @ shroud_local)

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

    tmp_dir = tempfile.mkdtemp(prefix="ts2_raider_")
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

        cam_obj.location = center + Vector((0.0, -span * 1.08, span * 1.05))
        u._look_at(cam_obj, center)
        scene.render.filepath = left_png
        bpy.ops.render.render(write_still=True)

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
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Raider - 360-deg Clear) ===")
    print("Base Tank Tint Suggestion (Unity): Weathered Rust-Khaki / Dark Iron (#4B453C / #3F372C)")
    print("\n[HULLS] SideArmor (Z<=0.58 m) & FrontPlow (Z<=0.54 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"plowY={hf['plow_y']:.3f} scaleW={hf['plow_scale_x']:.3f}"
            )

    print("\n[TURRETS] TurretCage + Twin TurretExhaust (parented to Turret -> rotate with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: cageZ={tf['cage_z']:.3f} | "
                f"exhaust=(±{tf['exhaust_x']:.3f}, {tf['exhaust_y']:.3f}, {tf['exhaust_z']:.3f}), leanOut=±14 deg, yaw=∓16 deg"
            )

    print("\n[BARRELS] BarrelGuard dynamic snug fit (inner base 0.50 x 0.16 m):")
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
        "side": build_raider_hull_side_armor(col),
        "plow": build_raider_hull_plow(col),
        "cage": build_raider_turret_cage(col),
        "exhaust": build_raider_turret_exhaust(col),
        "guard": build_raider_barrel_guard(col),
    }

    os.makedirs(EXPORT_DIR, exist_ok=True)
    total_tris = 0
    for key, obj in parts.items():
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        t = count_tris(obj)
        mult = 2 if key in ("side", "exhaust") else 1
        total_tris += t * mult
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {t} tris (x{mult}) | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print(f"[TOTAL RAIDER ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    tank_a = build_fitted_tank_preview(
        "_Preview_Raider_StdMG", "Hull_Standard", "Turret_Standard", "Barrel_MG",
        parts, col, turret_yaw_deg=0.0,
    )
    tank_b = build_fitted_tank_preview(
        "_Preview_Raider_HeavyCannon_Turned", "Hull_Heavy", "Turret_Storm", "Barrel_Cannon",
        parts, col, turret_yaw_deg=145.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Raider_StdMG", "_Preview_Raider_HeavyCannon_Turned"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()