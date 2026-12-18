"""Generate Batch 6D 3D skin (Royal Champion: 5 attachments, scaled fit, 360-deg turret clearance)."""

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
COLLECTION_NAME = "Stage3_Skin_Royal"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "Royal")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_royal_preview.png")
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
    """Compact hard-surface ornamental builder for royal champion tank attachments."""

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

    def add_hollow_ring(
        self,
        center,
        r_in,
        r_out,
        half_h,
        segments,
        uv,
        top_uv=None,
        bevel=0.012,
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


def build_royal_hull_side_trim(collection):
    """Full-length ornamental royal champion side armor shield trim (2.90 m base, symmetric in Y, Z<=0.58 m)."""
    k = MeshKit()

    # 1. Внутренняя силовая балка крепления
    k.add_box((0.02, 0.0, 0.03), (0.16, 2.56, 0.20), PAL["enemy_shadow"], bevel=0.008)

    # 2. Верхняя церемониальная полка со сплошной золотой окантовкой (строго ниже Z_local = +0.24 -> мир <= 0.58 м)
    k.add_box(
        (0.11, 0.0, 0.175), (0.20, 2.74, 0.10), PAL["player_steel_light"],
        bevel=0.011, rot_deg=(0.0, 12.0, 0.0), taper_top=(0.84, 0.94), top_uv=PAL["player_steel_light"],
    )
    k.add_box((0.175, 0.0, 0.232), (0.075, 2.62, 0.034), PAL["accent_orange_gold"], bevel=0.0, rot_deg=(0.0, 12.0, 0.0))

    # 3. Основной многослойный бортовой щит (серебро + тёмно-синяя подложка + нижний золотой бордюр)
    skirt_pts = [
        (0.06, -1.44), (0.24, -1.26),
        (0.32, -0.52), (0.32, 0.52),
        (0.24, 1.26), (0.06, 1.44),
    ]
    k.add_prism(
        skirt_pts, -0.15, 0.14, PAL["player_steel_light"],
        bevel=0.012, bottom_scale=(0.90, 0.96), top_scale=(0.82, 0.94), top_uv=PAL["player_steel_base"],
    )
    # Нижний золотой парадный бордюр
    k.add_box((0.25, 0.0, -0.145), (0.09, 2.46, 0.055), PAL["accent_orange_gold"], bevel=0.006, rot_deg=(0.0, 14.0, 0.0))

    # 4. Центральный шестигранно-крылатый гербовой щиток с пурпурным самоцветом
    k.add_box((0.33, 0.0, 0.02), (0.10, 0.68, 0.30), PAL["accent_orange_gold"], bevel=0.012, rot_deg=(0.0, 14.0, 0.0), taper_top=(0.78, 0.80))
    k.add_box((0.37, 0.0, 0.02), (0.06, 0.44, 0.20), PAL["enemy_dreadnought"], bevel=0.008, rot_deg=(0.0, 14.0, 0.0))
    k.add_box((0.405, 0.0, 0.02), (0.04, 0.18, 0.16), PAL["glow_purple"], bevel=0.0, rot_deg=(45.0, 14.0, 0.0))

    # 5. Симметричные расходящиеся золотые крылья-накладки с обеих сторон герба (±Y)
    for sgn in (-1.0, 1.0):
        # Верхнее и нижнее крыльевые перья
        k.add_box((0.31, sgn * 0.66, 0.07), (0.08, 0.58, 0.085), PAL["accent_orange_gold"], bevel=0.008, rot_deg=(sgn * -7.0, 14.0, 0.0))
        k.add_box((0.32, sgn * 0.62, -0.04), (0.075, 0.48, 0.070), PAL["accent_bronze"], bevel=0.006, rot_deg=(sgn * -5.0, 15.0, 0.0))
        # Светящийся пурпурный акцент-камень на флангах
        k.add_box((0.28, sgn * 1.08, 0.02), (0.06, 0.24, 0.09), PAL["glow_purple"], bevel=0.0, rot_deg=(0.0, 14.0, 0.0))
        # Скошенная золотая законцовка спереди и сзади (длина 2.90 м)
        k.add_box(
            (0.16, sgn * 1.38, 0.02), (0.22, 0.16, 0.32), PAL["accent_bronze"],
            bevel=0.010, rot_deg=(sgn * 16.0, 12.0, sgn * -12.0), top_uv=PAL["accent_orange_gold"],
        )

    return k.build_object("Skin_Royal_HullSideTrim", collection)


def build_royal_hull_front_crest(collection):
    """Flush-mounted royal heraldic front glacis (widest at hull base 1.45 m, tapers forward, Z<=0.48 m)."""
    k = MeshKit()

    # 1. Широкое сплошное основание крепления (+Y до +0.34 м — надёжно врезается в лоб любого корпуса)
    k.add_box((0.0, 0.19, 0.00), (1.36, 0.30, 0.22), PAL["enemy_shadow"], bevel=0.008)

    # 2. Монолитный серебряно-белый клиновидный щит: широкий у корпуса (y=+0.18, ±0.725), сужается вперёд (y=-0.22, ±0.32)
    prow_pts = [
        (-0.32, -0.22), (0.32, -0.22),
        (0.64, -0.02), (0.725, 0.18),
        (-0.725, 0.18), (-0.64, -0.02),
    ]
    k.add_prism(
        prow_pts, -0.14, 0.13, PAL["player_steel_light"],
        bevel=0.012, bottom_scale=(0.94, 0.96), top_scale=(0.86, 0.88),
        top_offset=(0.0, 0.04), top_uv=PAL["player_steel_light"],
    )

    # 3. Верхний многослойный золотой шеврон-корона (эффектно читается сверху)
    trim_pts = [
        (-0.26, -0.14), (0.26, -0.14),
        (0.56, 0.04), (0.62, 0.18),
        (-0.62, 0.18), (-0.56, 0.04),
    ]
    k.add_prism(
        trim_pts, 0.11, 0.19, PAL["accent_bronze"],
        bevel=0.009, top_scale=(0.84, 0.86), top_offset=(0.0, 0.03), top_uv=PAL["accent_orange_gold"],
    )

    # 4. Центральный геральдический щиток с пурпурным кристаллом + плечевые золотые накладки
    k.add_box((0.0, -0.19, 0.01), (0.36, 0.10, 0.22), PAL["accent_orange_gold"], bevel=0.009, rot_deg=(-14.0, 0.0, 0.0), taper_top=(0.80, 0.82))
    k.add_box((0.0, -0.235, 0.02), (0.14, 0.04, 0.14), PAL["glow_purple"], bevel=0.0, rot_deg=(-14.0, 45.0, 0.0))

    # Золотые боковые полосы на скулах и усиленные плечи стыковки
    k.add_box((0.49, -0.115, 0.01), (0.26, 0.06, 0.10), PAL["accent_orange_gold"], bevel=0.006, rot_deg=(-14.0, 0.0, 33.7), mirror_x=True)
    k.add_box((0.49, -0.135, 0.01), (0.16, 0.03, 0.04), PAL["glow_cyan"], bevel=0.0, rot_deg=(-14.0, 0.0, 33.7), mirror_x=True)
    k.add_box(
        (0.66, 0.10, 0.02), (0.14, 0.22, 0.20), PAL["accent_bronze"],
        bevel=0.008, rot_deg=(0.0, 10.0, 14.0), top_uv=PAL["accent_orange_gold"], mirror_x=True,
    )

    return k.build_object("Skin_Royal_HullFrontCrest", collection)


def build_royal_turret_crown(collection):
    """Hollow 5-pointed geometric armored champion crown/diadem for turret roof. Pivot (0,0,0) = base center."""
    k = MeshKit()

    # 1. Нижнее полое серебряное основание диадемы (плотно садится на крышу башни, полый центр)
    k.add_hollow_ring(
        (0.0, 0.02, 0.03), r_in=0.33, r_out=0.47, half_h=0.075, segments=8,
        uv=PAL["player_steel_light"], top_uv=PAL["accent_orange_gold"], bevel=0.012, rot_z_deg=22.5,
    )
    # Золотой обод диадемы поверх основания
    k.add_hollow_ring(
        (0.0, 0.02, 0.13), r_in=0.36, r_out=0.48, half_h=0.055, segments=8,
        uv=PAL["accent_orange_gold"], top_uv=PAL["accent_orange_gold"], bevel=0.010, rot_z_deg=22.5,
    )
    # Внутренний пурпурный световой кант короны (заметный с 45° сверху!)
    k.add_hollow_ring(
        (0.0, 0.02, 0.155), r_in=0.33, r_out=0.37, half_h=0.025, segments=8,
        uv=PAL["glow_purple"], bevel=0.0, rot_z_deg=22.5,
    )

    # 2. Пять геометрических бронированных зубцов короны с развалом наружу (главный — спереди на -Y)
    # Углы в XY: -90° = фронт (-Y), симметрично относительно X=0
    peak_specs = [
        # (ang_deg, radius, height, width_tan, thick_rad, flare_deg, gem_uv)
        (-90.0, 0.48, 0.42, 0.30, 0.12, 18.0, PAL["glow_purple"]),   # центральный главный зубец-герб (-Y)
        (-24.0, 0.46, 0.34, 0.24, 0.10, 22.0, PAL["glow_cyan"]),     # правый передний зубец
        (-156.0, 0.46, 0.34, 0.24, 0.10, 22.0, PAL["glow_cyan"]),    # левый передний зубец
        (46.0, 0.46, 0.29, 0.22, 0.10, 20.0, PAL["glow_purple"]),    # правый задний зубец
        (134.0, 0.46, 0.29, 0.22, 0.10, 20.0, PAL["glow_purple"]),   # левый задний зубец
    ]
    for ang_deg, rad_r, ph, pw, pt, flare, gem_uv in peak_specs:
        ang = math.radians(ang_deg)
        ca, sa = math.cos(ang), math.sin(ang)
        cx, cy = ca * rad_r, 0.02 + sa * rad_r
        z_mid = 0.13 + ph * 0.46

        # Основной золотой гранёный зубец (ry > 0 наклоняет верх зубца радиально наружу)
        k.add_box(
            (cx, cy, z_mid), (pt, pw, ph), PAL["accent_orange_gold"],
            bevel=0.010, rot_deg=(0.0, flare, ang_deg), taper_top=(0.42, 0.22),
            top_uv=PAL["accent_orange_gold"],
        )
        # Серебряная оправа-ребро у основания зубца
        k.add_box(
            (ca * (rad_r + 0.03), 0.02 + sa * (rad_r + 0.03), 0.17), (pt * 0.85, pw * 0.72, ph * 0.44),
            PAL["player_steel_light"], bevel=0.008, rot_deg=(0.0, flare, ang_deg), taper_top=(0.60, 0.50),
        )
        # Светящийся королевский камень в центре зубца
        k.add_box(
            (ca * (rad_r + 0.065), 0.02 + sa * (rad_r + 0.065), 0.20), (0.04, pw * 0.34, ph * 0.26),
            gem_uv, bevel=0.0, rot_deg=(0.0, flare, ang_deg),
        )

    # 3. Ромбовидная эмблема-кристалл поверх переднего центрального зубца (-Y)
    k.add_box((0.0, -0.50, 0.34), (0.20, 0.10, 0.20), PAL["accent_orange_gold"], bevel=0.008, rot_deg=(-18.0, 45.0, 0.0))
    k.add_box((0.0, -0.54, 0.34), (0.11, 0.04, 0.11), PAL["glow_purple"], bevel=0.0, rot_deg=(-18.0, 45.0, 0.0))

    # 4. Задний декоративный гребень-перемычка между задними зубцами (завершает силуэт со спины)
    k.add_box((0.0, 0.48, 0.16), (0.56, 0.10, 0.12), PAL["accent_bronze"], bevel=0.008, top_uv=PAL["accent_orange_gold"])

    return k.build_object("Skin_Royal_TurretCrown", collection)


def build_royal_turret_thruster(collection):
    """Turret-mounted winged royal champion jet-thruster pod (symmetric in X, rotates with turret!)."""
    k = MeshKit()

    # 1. Гранёный пилон крепления, входящий в заднее плечо башни (-Y)
    k.add_box((0.0, -0.06, 0.00), (0.24, 0.36, 0.20), PAL["player_steel_base"], bevel=0.010, taper_top=(0.82, 0.86), top_uv=PAL["accent_bronze"])

    # 2. Обтекаемый шестигранный корпус реактивного ускорителя (направлен назад +Y и слегка вверх)
    pitch_x = 12.0  # задний срез (+Y) приподнят чуть вверх, создаёт динамичный силуэт
    k.add_cylinder((0.0, 0.24, 0.06), 0.175, 0.56, 6, PAL["player_steel_light"], axis="Y", r_top=0.145, rot_deg=(pitch_x, 0.0, 0.0), bevel=0.012)
    # Золотой воротник-обечайка на сопле
    k.add_cylinder((0.0, 0.44, 0.10), 0.195, 0.16, 6, PAL["accent_orange_gold"], axis="Y", r_top=0.178, rot_deg=(pitch_x, 0.0, 0.0), bevel=0.010)
    # Тёмное нутро сопла + яркий голубой/ледяной реактивный сердечник
    k.add_cylinder((0.0, 0.53, 0.12), 0.145, 0.05, 6, PAL["black"], axis="Y", rot_deg=(pitch_x, 0.0, 0.0))
    k.add_cylinder((0.0, 0.555, 0.125), 0.110, 0.04, 6, PAL["glow_cyan"], axis="Y", rot_deg=(pitch_x, 0.0, 0.0))
    k.add_cylinder((0.0, 0.57, 0.128), 0.060, 0.03, 6, PAL["glow_ice_white"], axis="Y", rot_deg=(pitch_x, 0.0, 0.0))

    # 3. Пурпурные боковые энергетические прорези на гондоле двигателя
    k.add_box((0.16, 0.20, 0.06), (0.045, 0.30, 0.075), PAL["glow_purple"], bevel=0.0, rot_deg=(pitch_x, 0.0, 0.0), mirror_x=True)

    # 4. Королевский золотой крылатый киль поверх ускорителя (2 ступенчатых пера, эффектный силуэт сверху)
    fin_main = [
        (-0.045, -0.02), (0.045, -0.02),
        (0.045, 0.48), (-0.045, 0.48),
    ]
    k.add_prism(
        fin_main, 0.18, 0.54, PAL["accent_orange_gold"],
        bevel=0.008, top_scale=(0.55, 0.62), top_offset=(0.0, 0.22), top_uv=PAL["accent_orange_gold"],
    )
    # Серебряное внутреннее ребро пера + пурпурная полоса вдоль кромки
    fin_inner = [
        (-0.058, 0.06), (0.058, 0.06),
        (0.058, 0.36), (-0.058, 0.36),
    ]
    k.add_prism(
        fin_inner, 0.18, 0.40, PAL["player_steel_light"],
        bevel=0.006, top_scale=(0.65, 0.68), top_offset=(0.0, 0.14), top_uv=PAL["player_steel_light"],
    )
    k.add_box((0.0, 0.38, 0.53), (0.04, 0.28, 0.04), PAL["glow_purple"], bevel=0.0, rot_deg=(14.0, 0.0, 0.0))

    return k.build_object("Skin_Royal_TurretThruster", collection)


def build_royal_barrel_crown(collection):
    """Snug-fitting winged royal muzzle-collar U-channel shroud (inner 0.50 x 0.16 m base)."""
    k = MeshKit()

    # 1. Верхний серебряный мост-кожух (внутренний потолок строго на Z = +0.16 м)
    bridge_pts = [
        (-0.23, -0.40), (0.23, -0.40),
        (0.32, -0.12), (0.32, 0.24),
        (0.22, 0.34), (-0.22, 0.34),
        (-0.32, 0.24), (-0.32, -0.12),
    ]
    k.add_prism(
        bridge_pts, 0.16, 0.24, PAL["player_steel_light"],
        bevel=0.010, top_scale=(0.86, 0.90), top_uv=PAL["player_steel_light"],
    )

    # 2. Золотой крылатый шеврон-гребень поверх моста + центральный пурпурный самоцвет
    chevron_pts = [
        (-0.14, -0.34), (0.14, -0.34),
        (0.24, 0.02), (0.16, 0.26),
        (-0.16, 0.26), (-0.24, 0.02),
    ]
    k.add_prism(
        chevron_pts, 0.235, 0.29, PAL["accent_orange_gold"],
        bevel=0.008, top_scale=(0.76, 0.84), top_uv=PAL["accent_orange_gold"],
    )
    k.add_box((0.0, -0.06, 0.295), (0.11, 0.18, 0.038), PAL["glow_purple"], bevel=0.0, rot_deg=(0.0, 0.0, 45.0))

    # 3. Боковые П-образные вертикальные щёки (внутренняя грань строго X = ±0.25 м)
    k.add_box(
        (0.295, -0.02, 0.06), (0.09, 0.58, 0.26), PAL["player_steel_base"],
        bevel=0.009, top_uv=PAL["player_steel_light"], mirror_x=True,
    )

    # 4. Золотые расходящиеся крылатые фланцы-шевроны по бокам кожуха
    wing_pts = [
        (0.32, -0.28), (0.46, -0.06),
        (0.44, 0.20), (0.32, 0.26),
    ]
    k.add_prism(
        wing_pts, 0.00, 0.16, PAL["accent_bronze"],
        bevel=0.008, top_scale=(0.84, 0.88), top_uv=PAL["accent_orange_gold"], mirror_x=True,
    )
    k.add_box((0.40, 0.04, 0.09), (0.05, 0.24, 0.065), PAL["glow_purple"], bevel=0.0, mirror_x=True)

    # 5. Парные золотые передние королевские зубцы вдоль ствола (до Y = -0.58 м)
    k.add_box(
        (0.295, -0.40, 0.12), (0.075, 0.36, 0.11), PAL["accent_orange_gold"],
        bevel=0.007, rot_deg=(0.0, 0.0, 4.0), taper_top=(0.68, 0.80), mirror_x=True,
    )

    return k.build_object("Skin_Royal_BarrelCrown", collection)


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


def _remap_uv_to_royal_silver(uv):
    """Preview-only UV remap: converts sandy base armor into polished pearl-silver steel."""
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["player_steel_light"]   # полированный светлый блик
        if u_val < 0.25:
            return PAL["player_steel_light"]   # жемчужно-серебряная база
        return PAL["player_steel_base"]        # чистая стальная тень
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.35:
        if u_val < 0.125:
            return PAL["player_steel_light"]
        return PAL["player_steel_base"]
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
            l_dst[uv_dst].uv = _remap_uv_to_royal_silver(src_uv) if recolor_base else src_uv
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
    }


def compute_turret_fit(t_bounds):
    t_half_x = max(abs(t_bounds[0].x), abs(t_bounds[1].x))
    return {
        "crown_z": t_bounds[1].z - 0.05,
        "thruster_x": max(t_half_x * 0.76, 0.58),
        "thruster_y": t_bounds[1].y - 0.16,
        "thruster_z": t_bounds[1].z - 0.18,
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

    # 1. Корпус и низкопрофильные парадные обвесы корпуса (Z <= 0.58 м)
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

    front_scale_m = Matrix.Diagonal((hf["front_scale_x"], 1.0, 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["front"].data,
        Matrix.Translation((0.0, hf["front_y"], hf["front_z"])) @ front_scale_m,
    )

    # 2. Башня + Корона + Парные крылатые реактивные сопла (вращаются с башней!)
    turret_xform = (
        Matrix.Translation(SOCKET_TURRET)
        @ Euler((0.0, 0.0, math.radians(turret_yaw_deg)), "XYZ").to_matrix().to_4x4()
    )
    for o, rel_m in t_items:
        _append_mesh(bm, o.data, turret_xform @ rel_m, recolor_base=True)

    tf = compute_turret_fit(t_bounds)
    _append_mesh(bm, parts_dict["crown"].data, turret_xform @ Matrix.Translation((0.0, 0.0, tf["crown_z"])))

    for sgn in (1.0, -1.0):
        thruster_local = (
            Matrix.Translation((sgn * tf["thruster_x"], tf["thruster_y"], tf["thruster_z"]))
            @ Euler((0.0, math.radians(sgn * 18.0), math.radians(-sgn * 14.0)), "XYZ").to_matrix().to_4x4()
        )
        _append_mesh(bm, parts_dict["thruster"].data, turret_xform @ thruster_local)

    # 3. Ствол + плотный королевский воротник-кожух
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

    tmp_dir = tempfile.mkdtemp(prefix="ts2_royal_")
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
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Royal - 360-deg Clear) ===")
    print("Base Tank Tint Suggestion (Unity): Polished Pearl-White / Silver (#D8E0EB / #BCC7D6)")
    print("\n[HULLS] SideTrim (Z<=0.58 m) & FrontCrest (Z<=0.48 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"frontY={hf['front_y']:.3f} scaleW={hf['front_scale_x']:.3f}"
            )

    print("\n[TURRETS] TurretCrown + Twin TurretThrusters (parented to Turret -> rotate with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: crownZ={tf['crown_z']:.3f} | "
                f"thruster=(±{tf['thruster_x']:.3f}, {tf['thruster_y']:.3f}, {tf['thruster_z']:.3f}), leanOut=±18 deg, yaw=∓14 deg"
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
        "side": build_royal_hull_side_trim(col),
        "front": build_royal_hull_front_crest(col),
        "crown": build_royal_turret_crown(col),
        "thruster": build_royal_turret_thruster(col),
        "barrel": build_royal_barrel_crown(col),
    }

    os.makedirs(EXPORT_DIR, exist_ok=True)
    total_tris = 0
    for key, obj in parts.items():
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        t = count_tris(obj)
        mult = 2 if key in ("side", "thruster") else 1
        total_tris += t * mult
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {t} tris (x{mult}) | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print(f"[TOTAL ROYAL ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    tank_a = build_fitted_tank_preview(
        "_Preview_Royal_StdShotgun", "Hull_Standard", "Turret_Command", "Barrel_Shotgun",
        parts, col, turret_yaw_deg=0.0,
    )
    tank_b = build_fitted_tank_preview(
        "_Preview_Royal_FortressStd_Turned", "Hull_Fortress", "Turret_Storm", "Barrel_Standard",
        parts, col, turret_yaw_deg=145.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Royal_StdShotgun", "_Preview_Royal_FortressStd_Turned"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()