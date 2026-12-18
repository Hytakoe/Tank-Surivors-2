"""Generate Batch 6C 3D skin (Valkyrie: 5 stealth aero attachments, scaled fit, 360-deg clearance)."""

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
COLLECTION_NAME = "Stage3_Skin_Valkyrie"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "Valkyrie")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_valkyrie_preview.png")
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
NOSE_BASE_WIDTH = 1.45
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
    """Compact hard-surface stealth aero builder (Mat_MasterPalette, flat-shaded)."""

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

    def add_lofted_wing(self, sections, uv, top_uv=None):
        """Swept razor-faceted stealth airfoil lofted along YZ (symmetric in X)."""
        sub = bmesh.new()
        rings = []
        for pos, thick_x, chord_y, rot_x_deg in sections:
            hx = thick_x * 0.5
            hy = chord_y * 0.5
            # 4-угольный острый стелс-профиль крыла (острые передняя -Y и задняя +Y кромки)
            local_pts = [
                Vector((0.0, -hy, 0.0)),
                Vector((hx, 0.0, 0.0)),
                Vector((0.0, hy, 0.0)),
                Vector((-hx, 0.0, 0.0)),
            ]
            rot_m = Euler((math.radians(rot_x_deg), 0.0, 0.0), "XYZ").to_matrix()
            c_vec = Vector(pos)
            rings.append([sub.verts.new(c_vec + rot_m @ p) for p in local_pts])

        sub.faces.new(list(reversed(rings[0])))
        sub.faces.new(rings[-1])
        for r_idx in range(len(rings) - 1):
            r0, r1 = rings[r_idx], rings[r_idx + 1]
            for i in range(4):
                j = (i + 1) % 4
                sub.faces.new([r0[i], r0[j], r1[j], r1[i]])

        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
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


def build_valkyrie_hull_side_wings(collection):
    """Full-length faceted stealth side aero-winglet skirt (2.90 m base, symmetric in Y, Z<=0.58 m)."""
    k = MeshKit()

    # 1. Внутренняя несущая рама крепления к борту корпуса
    k.add_box((0.02, 0.0, 0.03), (0.16, 2.56, 0.20), PAL["black"], bevel=0.008)

    # 2. Основной гранёный стелс-обтекатель с резким аэродинамическим изломом (chine) наружу
    chine_pts = [
        (0.06, -1.44), (0.20, -1.24),
        (0.42, -0.58), (0.42, 0.58),
        (0.20, 1.24), (0.06, 1.44),
    ]
    k.add_prism(
        chine_pts, -0.13, 0.14, PAL["enemy_frame"],
        bevel=0.012, bottom_scale=(0.86, 0.96), top_scale=(0.76, 0.93), top_uv=PAL["dark_steel"],
    )

    # Верхняя скошенная стелс-панель вдоль всего борта (строго ниже Z_local = +0.23 -> мир <= 0.57 м)
    upper_pts = [
        (0.05, -1.32), (0.24, -0.96),
        (0.32, -0.48), (0.32, 0.48),
        (0.24, 0.96), (0.05, 1.32),
    ]
    k.add_prism(
        upper_pts, 0.12, 0.22, PAL["dark_steel"],
        bevel=0.010, top_scale=(0.78, 0.92), top_uv=PAL["player_steel_shadow"],
    )

    # 3. Утопленные тёмные решётки охлаждения и светящиеся циановые неоновые рёбра (симметрично по Y)
    for y_louver in (-0.86, -0.58, 0.58, 0.86):
        k.add_box((0.18, y_louver, 0.225), (0.12, 0.14, 0.024), PAL["black"], bevel=0.0, rot_deg=(0.0, 12.0, 0.0))
        k.add_box((0.23, y_louver, 0.225), (0.04, 0.11, 0.026), PAL["glow_cyan"], bevel=0.0, rot_deg=(0.0, 12.0, 0.0))

    # Центральный неоновый контур и светлый стальной гребень вдоль внешнего скоса
    k.add_box((0.36, 0.0, 0.05), (0.06, 1.06, 0.05), PAL["glow_cyan"], bevel=0.0, rot_deg=(0.0, 22.0, 0.0))
    k.add_box((0.29, 0.0, 0.14), (0.08, 0.94, 0.05), PAL["player_steel_light"], bevel=0.006, rot_deg=(0.0, 18.0, 0.0))

    # 4. Пара выступающих наружу острых аэродинамических крылышек-стабилизаторов (симметрично ±Y)
    winglet_f = [
        (0.26, -0.96), (0.56, -0.44),
        (0.56, -0.14), (0.30, -0.18),
    ]
    k.add_prism(winglet_f, -0.06, 0.06, PAL["dark_steel"], bevel=0.008, top_scale=(0.88, 0.90), top_uv=PAL["player_steel_light"])
    winglet_r = [
        (0.30, 0.18), (0.56, 0.14),
        (0.56, 0.44), (0.26, 0.96),
    ]
    k.add_prism(winglet_r, -0.06, 0.06, PAL["dark_steel"], bevel=0.008, top_scale=(0.88, 0.90), top_uv=PAL["player_steel_light"])

    # Циановые законцовки крылышек (чётко читаются сверху под 45°)
    for y_tip in (-0.30, 0.30):
        k.add_box((0.55, y_tip, 0.02), (0.04, 0.26, 0.05), PAL["glow_ice_white"], bevel=0.0)

    return k.build_object("Skin_Valkyrie_HullSideWings", collection)


def build_valkyrie_hull_stealth_nose(collection):
    """Compact flush-mounted stealth glacis armor (widest at hull base, tapers smoothly forward, Z<=0.48 m)."""
    k = MeshKit()

    # 1. Широкое сплошное основание крепления (+Y до +0.34 м — плотно врезается в лоб любого из 5 корпусов)
    k.add_box((0.0, 0.19, 0.00), (1.36, 0.30, 0.22), PAL["black"], bevel=0.008)

    # 2. Монолитный клиновидный бронещит: самый широкий у стыка с корпусом (y=+0.18, ±0.725), сужается к переду (y=-0.22, ±0.34)
    prow_pts = [
        (-0.34, -0.22), (0.34, -0.22),
        (0.64, -0.02), (0.725, 0.18),
        (-0.725, 0.18), (-0.64, -0.02),
    ]
    k.add_prism(
        prow_pts, -0.14, 0.13, PAL["enemy_frame"],
        bevel=0.012, bottom_scale=(0.94, 0.96), top_scale=(0.86, 0.88),
        top_offset=(0.0, 0.04), top_uv=PAL["dark_steel"],
    )

    # 3. Верхняя наклонная стелс-накладка (плавно переходит в верхний бронелист корпуса)
    cap_pts = [
        (-0.28, -0.14), (0.28, -0.14),
        (0.54, 0.04), (0.60, 0.18),
        (-0.60, 0.18), (-0.54, 0.04),
    ]
    k.add_prism(
        cap_pts, 0.11, 0.19, PAL["dark_steel"],
        bevel=0.009, top_scale=(0.84, 0.86), top_offset=(0.0, 0.03), top_uv=PAL["player_steel_light"],
    )

    # 4. Усиленные плечевые накладки у стыка с корпусом (добавляют визуальной надёжности крепления)
    k.add_box(
        (0.66, 0.10, 0.02), (0.14, 0.22, 0.20), PAL["enemy_frame"],
        bevel=0.008, rot_deg=(0.0, 10.0, 14.0), top_uv=PAL["player_steel_shadow"], mirror_x=True,
    )

    # 5. Центральный утопленный блок датчиков и заподлицо утопленные циановые щели на скосах
    k.add_box((0.0, -0.19, 0.00), (0.44, 0.08, 0.16), PAL["black"], bevel=0.006, rot_deg=(-14.0, 0.0, 0.0))
    k.add_box((0.0, -0.225, 0.01), (0.32, 0.03, 0.045), PAL["glow_ice_white"], bevel=0.0, rot_deg=(-14.0, 0.0, 0.0))

    k.add_box((0.49, -0.115, 0.01), (0.26, 0.06, 0.11), PAL["black"], bevel=0.005, rot_deg=(-14.0, 0.0, 33.7), mirror_x=True)
    k.add_box((0.50, -0.135, 0.01), (0.20, 0.03, 0.045), PAL["glow_cyan"], bevel=0.0, rot_deg=(-14.0, 0.0, 33.7), mirror_x=True)

    return k.build_object("Skin_Valkyrie_HullStealthNose", collection)


def build_valkyrie_turret_canopy(collection):
    """Low-profile stealth dorsal sensor pod & faceted cooling ridge for turret roof."""
    k = MeshKit()

    # 1. Главный гранёный стелс-обтекатель на крыше башни (вытянут по Y, сужается к носу -Y)
    canopy_pts = [
        (-0.24, -0.44), (0.24, -0.44),
        (0.46, -0.06), (0.42, 0.44),
        (0.26, 0.62), (-0.26, 0.62),
        (-0.42, 0.44), (-0.46, -0.06),
    ]
    k.add_prism(
        canopy_pts, -0.04, 0.19, PAL["enemy_frame"],
        bevel=0.012, top_scale=(0.68, 0.78), top_uv=PAL["dark_steel"],
    )

    # 2. Верхний центральный сенсорный гребень со светящимся циановым визором (-Y)
    pod_pts = [
        (-0.14, -0.34), (0.14, -0.34),
        (0.24, 0.04), (0.18, 0.48),
        (-0.18, 0.48), (-0.24, 0.04),
    ]
    k.add_prism(
        pod_pts, 0.17, 0.29, PAL["dark_steel"],
        bevel=0.010, top_scale=(0.64, 0.78), top_uv=PAL["player_steel_light"],
    )
    # Оптический визор целеуказателя спереди
    k.add_box((0.0, -0.34, 0.22), (0.24, 0.08, 0.065), PAL["glow_ice_white"], bevel=0.0, rot_deg=(-20.0, 0.0, 0.0))

    # 3. Боковые неоновые полосы и наклонные жалюзи охлаждения (отлично читаются сверху)
    k.add_box((0.30, 0.14, 0.15), (0.055, 0.56, 0.04), PAL["glow_cyan"], bevel=0.0, rot_deg=(0.0, 26.0, 5.0), mirror_x=True)
    for y_slat in (-0.02, 0.14, 0.30):
        k.add_box((0.0, y_slat, 0.295), (0.22, 0.06, 0.028), PAL["black"], bevel=0.0)

    # 4. Компактный центральный стелс-плавник-антенна сзади (+Y)
    fin_pts = [
        (-0.045, 0.24), (0.045, 0.24),
        (0.045, 0.62), (-0.045, 0.62),
    ]
    k.add_prism(
        fin_pts, 0.22, 0.44, PAL["dark_steel"],
        bevel=0.008, top_scale=(0.45, 0.58), top_offset=(0.0, 0.16), top_uv=PAL["player_steel_light"],
    )
    k.add_box((0.0, 0.54, 0.445), (0.036, 0.24, 0.032), PAL["glow_cyan"], bevel=0.0)

    # Задний кормовой диффузор сенсора
    k.add_box((0.0, 0.64, 0.08), (0.44, 0.10, 0.14), PAL["black"], bevel=0.008)
    k.add_box((0.0, 0.69, 0.08), (0.30, 0.04, 0.055), PAL["glow_blue"], bevel=0.0)

    return k.build_object("Skin_Valkyrie_TurretCanopy", collection)


def build_valkyrie_turret_wing_fin(collection):
    """Turret-mounted swept stealth aero-wing stabilizer (symmetric in X, rotates with turret -> 360-deg clear!)."""
    k = MeshKit()

    # 1. Гранёный корневой обтекатель-пилон крепления в плечо башни (с заходом в -Y)
    k.add_box((0.0, -0.04, 0.00), (0.18, 0.36, 0.18), PAL["enemy_frame"], bevel=0.010, taper_top=(0.76, 0.86), top_uv=PAL["dark_steel"])
    # Мини-сопло ускорителя в основании крыла
    k.add_box((0.0, 0.15, 0.00), (0.12, 0.08, 0.11), PAL["black"], bevel=0.0)
    k.add_box((0.0, 0.19, 0.00), (0.08, 0.04, 0.07), PAL["glow_cyan"], bevel=0.0)

    # 2. Главное стреловидное стелс-крыло Валькирии (уходит назад +Y и вверх +Z; в сборке разваливается на ±34°!)
    wing_sections = [
        # (pos, thick_x, chord_y, rot_x_deg)
        ((0.0, 0.04, 0.04), 0.12, 0.38, -28.0),
        ((0.0, 0.28, 0.36), 0.10, 0.34, -32.0),
        ((0.0, 0.56, 0.68), 0.075, 0.26, -36.0),
        ((0.0, 0.80, 0.90), 0.036, 0.12, -38.0),
    ]
    k.add_lofted_wing(wing_sections, PAL["dark_steel"], top_uv=PAL["player_steel_light"])

    # Вторичное внутреннее бронеребро жёсткости на крыле
    rib_sections = [
        ((0.0, 0.08, 0.08), 0.145, 0.18, -28.0),
        ((0.0, 0.34, 0.42), 0.120, 0.15, -32.0),
        ((0.0, 0.56, 0.66), 0.085, 0.11, -36.0),
    ]
    k.add_lofted_wing(rib_sections, PAL["enemy_frame"], top_uv=PAL["player_steel_shadow"])

    # 3. Светящаяся циановая передняя кромка крыла (эффектный контур сверху и в 3/4!)
    edge_sections = [
        ((0.0, -0.10, 0.14), 0.046, 0.08, -32.0),
        ((0.0, 0.18, 0.48), 0.042, 0.075, -34.0),
        ((0.0, 0.46, 0.78), 0.034, 0.065, -36.0),
        ((0.0, 0.68, 0.94), 0.022, 0.040, -38.0),
    ]
    k.add_lofted_wing(edge_sections, PAL["glow_cyan"], top_uv=PAL["glow_ice_white"])

    # Задний короткий стабилизатор-закрылок у корня крыла
    k.add_box((0.0, 0.36, 0.20), (0.06, 0.32, 0.12), PAL["player_steel_shadow"], bevel=0.006, rot_deg=(-26.0, 0.0, 0.0), taper_top=(0.75, 0.82))

    return k.build_object("Skin_Valkyrie_TurretWingFin", collection)


def build_valkyrie_barrel_rail(collection):
    """Snug-fitting open U-channel stealth railgun shroud (inner 0.50 x 0.16 m base)."""
    k = MeshKit()

    # 1. Верхний гранёный стелс-мост (внутренний потолок ровно на Z = +0.16 м)
    bridge_pts = [
        (-0.22, -0.44), (0.22, -0.44),
        (0.32, -0.10), (0.32, 0.26),
        (0.20, 0.36), (-0.20, 0.36),
        (-0.32, 0.26), (-0.32, -0.10),
    ]
    k.add_prism(
        bridge_pts, 0.16, 0.24, PAL["enemy_frame"],
        bevel=0.010, top_scale=(0.82, 0.90), top_uv=PAL["dark_steel"],
    )

    # Центральный светящийся рельсовый канал охлаждения + светло-стальные скосы по краям
    k.add_box((0.0, -0.06, 0.245), (0.10, 0.66, 0.036), PAL["glow_cyan"], bevel=0.0)
    k.add_box((0.14, -0.04, 0.252), (0.09, 0.56, 0.042), PAL["player_steel_light"], bevel=0.006, rot_deg=(0.0, 14.0, 0.0), mirror_x=True)

    # 2. Боковые П-образные вертикальные щёки (внутренняя грань строго X = ±0.25 м)
    k.add_box(
        (0.295, -0.04, 0.06), (0.09, 0.62, 0.25), PAL["dark_steel"],
        bevel=0.009, top_uv=PAL["enemy_frame"], mirror_x=True,
    )

    # 3. Скошенные боковые крылышки-радиаторы (читаются с 45° сверху как крылья стелс-рельсотрона)
    cheek_pts = [
        (0.32, -0.34), (0.45, -0.10),
        (0.45, 0.22), (0.32, 0.28),
    ]
    k.add_prism(
        cheek_pts, 0.00, 0.15, PAL["enemy_frame"],
        bevel=0.008, top_scale=(0.80, 0.88), top_uv=PAL["player_steel_light"], mirror_x=True,
    )
    k.add_box((0.40, 0.04, 0.08), (0.045, 0.34, 0.05), PAL["glow_cyan"], bevel=0.0, mirror_x=True)

    # 4. Передние острые ускорительные рельсы-клинки вдоль ствола (до Y = -0.64 м)
    k.add_box(
        (0.295, -0.44, 0.11), (0.075, 0.40, 0.11), PAL["player_steel_light"],
        bevel=0.007, rot_deg=(0.0, 0.0, 3.0), taper_top=(0.68, 0.80), mirror_x=True,
    )
    k.add_box((0.262, -0.44, 0.11), (0.025, 0.36, 0.055), PAL["glow_ice_white"], bevel=0.0, mirror_x=True)

    return k.build_object("Skin_Valkyrie_BarrelRail", collection)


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


def _remap_uv_to_stealth(uv):
    """Preview-only UV remap: converts sandy base armor into sleek cold stealth anthracite."""
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["player_steel_shadow"]  # холодный блик
        if u_val < 0.25:
            return PAL["dark_steel"]           # основной стелс-антрацит
        return PAL["enemy_frame"]              # глубокий сине-чёрный
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.125:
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
            l_dst[uv_dst].uv = _remap_uv_to_stealth(src_uv) if recolor_base else src_uv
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
        "nose_y": h_bounds[0].y + 0.12,
        "nose_z": 0.29,
        "nose_scale_x": (hull_w * 0.66) / NOSE_BASE_WIDTH,
    }


def compute_turret_fit(t_bounds):
    t_half_x = max(abs(t_bounds[0].x), abs(t_bounds[1].x))
    return {
        "canopy_z": t_bounds[1].z - 0.05,
        "wing_x": max(t_half_x * 0.76, 0.58),
        "wing_y": t_bounds[1].y - 0.16,
        "wing_z": t_bounds[1].z - 0.16,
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

    # 1. Корпус и низкопрофильные стелс-обвесы корпуса (Z <= 0.58 м)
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

    nose_scale_m = Matrix.Diagonal((hf["nose_scale_x"], 1.0, 1.0, 1.0))
    _append_mesh(
        bm, parts_dict["nose"].data,
        Matrix.Translation((0.0, hf["nose_y"], hf["nose_z"])) @ nose_scale_m,
    )

    # 2. Башня + Стелс-гребень + Парные крылья Валькирии (вращаются вместе с башней!)
    turret_xform = (
        Matrix.Translation(SOCKET_TURRET)
        @ Euler((0.0, 0.0, math.radians(turret_yaw_deg)), "XYZ").to_matrix().to_4x4()
    )
    for o, rel_m in t_items:
        _append_mesh(bm, o.data, turret_xform @ rel_m, recolor_base=True)

    tf = compute_turret_fit(t_bounds)
    _append_mesh(bm, parts_dict["canopy"].data, turret_xform @ Matrix.Translation((0.0, 0.0, tf["canopy_z"])))

    for sgn in (1.0, -1.0):
        # Развал крыльев наружу на ±34° (V-образный силуэт Валькирии сверху!)
        wing_local = (
            Matrix.Translation((sgn * tf["wing_x"], tf["wing_y"], tf["wing_z"]))
            @ Euler((0.0, math.radians(sgn * 34.0), math.radians(-sgn * 16.0)), "XYZ").to_matrix().to_4x4()
        )
        _append_mesh(bm, parts_dict["wing"].data, turret_xform @ wing_local)

    # 3. Ствол + плотный стелс-рельсовый кожух
    barrel_xform = turret_xform @ Matrix.Translation(SOCKET_WEAPON)
    for o, rel_m in b_items:
        _append_mesh(bm, o.data, barrel_xform @ rel_m, recolor_base=True)

    shroud_sx, shroud_sz = compute_barrel_fit(b_bounds)
    shroud_local = (
        Matrix.Translation((0.0, SHROUD_FORWARD_OFFSET, 0.0))
        @ Matrix.Diagonal((shroud_sx, 1.0, shroud_sz, 1.0))
    )
    _append_mesh(bm, parts_dict["rail"].data, barrel_xform @ shroud_local)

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

    tmp_dir = tempfile.mkdtemp(prefix="ts2_valkyrie_")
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
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Valkyrie - 360-deg Clear) ===")
    print("Base Tank Tint Suggestion (Unity): Stealth Anthracite Slate (#2F3640 / #242A33)")
    print("\n[HULLS] SideWings (Z<=0.57 m) & StealthNose (Z<=0.50 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"noseY={hf['nose_y']:.3f} scaleW={hf['nose_scale_x']:.3f}"
            )

    print("\n[TURRETS] TurretCanopy + Twin TurretWingFins (parented to Turret -> rotate with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: canopyZ={tf['canopy_z']:.3f} | "
                f"wingFin=(±{tf['wing_x']:.3f}, {tf['wing_y']:.3f}, {tf['wing_z']:.3f}), leanOut=±34 deg, yaw=∓16 deg"
            )

    print("\n[BARRELS] BarrelRail dynamic snug fit (inner base 0.50 x 0.16 m):")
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
        "side": build_valkyrie_hull_side_wings(col),
        "nose": build_valkyrie_hull_stealth_nose(col),
        "canopy": build_valkyrie_turret_canopy(col),
        "wing": build_valkyrie_turret_wing_fin(col),
        "rail": build_valkyrie_barrel_rail(col),
    }

    os.makedirs(EXPORT_DIR, exist_ok=True)
    total_tris = 0
    for key, obj in parts.items():
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        t = count_tris(obj)
        mult = 2 if key in ("side", "wing") else 1
        total_tris += t * mult
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {t} tris (x{mult}) | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print(f"[TOTAL VALKYRIE ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    tank_a = build_fitted_tank_preview(
        "_Preview_Valkyrie_LightAP", "Hull_Light", "Turret_Fast", "Barrel_AP",
        parts, col, turret_yaw_deg=0.0,
    )
    tank_b = build_fitted_tank_preview(
        "_Preview_Valkyrie_ScoutRail_Turned", "Hull_Scout_H", "Turret_Sniper", "Barrel_Rail",
        parts, col, turret_yaw_deg=145.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Valkyrie_LightAP", "_Preview_Valkyrie_ScoutRail_Turned"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()