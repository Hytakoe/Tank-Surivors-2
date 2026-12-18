"""Generate Batch 6A pilot 3D skin (Shogun: HullSidePlate, TurretKabuto, BarrelShroud) and fit-test on TS2 tank parts."""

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
COLLECTION_NAME = "Stage3_Skin_Shogun"
EXPORT_DIR = os.path.join(ROOT_DIR, "Tank Survivors 2", "Assets", "Models", "Tank", "Skins", "Shogun")
PREVIEW_PATH = os.path.join(BLENDER_DIR, "Previews", "skin_shogun_preview.png")
SAVE_BLEND = False

HULL_NAMES = ["Hull_Light", "Hull_Scout_H", "Hull_Standard", "Hull_Heavy", "Hull_Fortress"]
TURRET_NAMES = ["Turret_Fast", "Turret_Sniper", "Turret_Standard", "Turret_Storm", "Turret_Command"]
BARREL_NAMES = [
    "Barrel_Standard", "Barrel_AP", "Barrel_Rail",
    "Barrel_Duplex", "Barrel_Cannon", "Barrel_MG", "Barrel_Shotgun",
]

SOCKET_TURRET = Vector((0.0, 0.0, 0.60))
SOCKET_WEAPON = Vector((0.0, -0.55, 0.25))
SHROUD_FORWARD_OFFSET = -0.52  # локальный Y вдоль ствола (-Y вперёд)


def _signed_area_2d(pts):
    area = 0.0
    n = len(pts)
    for i in range(n):
        x1, y1 = pts[i]
        x2, y2 = pts[(i + 1) % n]
        area += x1 * y2 - x2 * y1
    return 0.5 * area


class MeshKit:
    """Compact hard-surface builder for tank skin attachments (Mat_MasterPalette, flat-shaded)."""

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

    def add_lofted_blade(self, sections, uv, top_uv=None, mirror_x=False):
        """Swept low-poly armored horn/blade lofted through a list of (center, width_x, thick_y, height_z, rot_deg)."""
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            rings = []
            for pos, wx, ty, hz, rot_deg in sections:
                hx, hy, hhz = wx * 0.5, ty * 0.5, hz * 0.5
                # 4-угольный ромбовидно-плоский профиль лезвия
                local_pts = [
                    Vector((0.0, -hy, 0.0)),
                    Vector((hx, 0.0, hhz)),
                    Vector((0.0, hy, 0.0)),
                    Vector((-hx, 0.0, -hhz)),
                ]
                rx, ry, rz = rot_deg
                if flip:
                    ry, rz = -ry, -rz
                rot_m = Euler((math.radians(rx), math.radians(ry), math.radians(rz)), "XYZ").to_matrix()
                c_vec = Vector((-pos[0] if flip else pos[0], pos[1], pos[2]))
                ring = []
                for p in local_pts:
                    p_use = Vector((-p.x if flip else p.x, p.y, p.z))
                    ring.append(sub.verts.new(c_vec + rot_m @ p_use))
                rings.append(ring)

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


def build_shogun_hull_side_plate(collection):
    """Universal sode-style layered side armor plate. Pivot (0,0,0) = inner center; extends +X. Symmetric in Y."""
    k = MeshKit()

    # 1. Две внутренние силовые скобы крепления к борту корпуса (заходят чуть внутрь X=-0.05)
    for y_pos in (-0.54, 0.54):
        k.add_box((0.04, y_pos, 0.06), (0.18, 0.24, 0.24), PAL["dark_steel"], bevel=0.008)

    # 2. Три перекрывающихся ступенчатых яруса пластин «содэ» (с лёгким вылетом наружу книзу)
    # Верхний бронекозырёк (читается сверху под 45°)
    k.add_box(
        (0.11, 0.0, 0.17), (0.20, 1.66, 0.12), PAL["black"],
        bevel=0.012, rot_deg=(0.0, 14.0, 0.0), taper_top=(0.82, 0.90), top_uv=PAL["enemy_frame"],
    )
    # Золотая кромка по верхнему краю
    k.add_box((0.17, 0.0, 0.235), (0.08, 1.46, 0.035), PAL["accent_orange_gold"], bevel=0.0, rot_deg=(0.0, 14.0, 0.0))

    # Средний основной ярус пластины
    k.add_box(
        (0.18, 0.0, 0.02), (0.16, 1.88, 0.17), PAL["enemy_frame"],
        bevel=0.012, rot_deg=(0.0, 18.0, 0.0), taper_top=(0.88, 0.94), top_uv=PAL["black"],
    )
    # Нижний защитный ярус (чуть шире и сильнее отклонён наружу)
    k.add_box(
        (0.24, 0.0, -0.13), (0.15, 1.72, 0.15), PAL["black"],
        bevel=0.010, rot_deg=(0.0, 20.0, 0.0), taper_top=(0.90, 0.92), top_uv=PAL["enemy_frame"],
    )
    # Нижний золотой кант
    k.add_box((0.30, 0.0, -0.18), (0.06, 1.54, 0.035), PAL["accent_bronze"], bevel=0.0, rot_deg=(0.0, 20.0, 0.0))

    # 3. Центральный самурайский щиток-герб (мон) + светящиеся красные шнуры (одоси)
    k.add_box((0.28, 0.0, 0.04), (0.08, 0.42, 0.28), PAL["accent_orange_gold"], bevel=0.010, rot_deg=(0.0, 16.0, 0.0), taper_top=(0.76, 0.80))
    k.add_box((0.32, 0.0, 0.04), (0.04, 0.20, 0.14), PAL["glow_red"], bevel=0.0, rot_deg=(0.0, 16.0, 0.0))

    # Симметричные красные светящиеся полосы-стяжки на флангах
    for y_cord in (-0.56, 0.56):
        k.add_box((0.24, y_cord, 0.07), (0.06, 0.22, 0.05), PAL["glow_red"], bevel=0.0, rot_deg=(0.0, 16.0, 0.0))
        k.add_box((0.29, y_cord, -0.07), (0.06, 0.20, 0.045), PAL["glow_red"], bevel=0.0, rot_deg=(0.0, 18.0, 0.0))

    # Торцевые скошенные золотые отбойники спереди и сзади (симметрично)
    for y_end, sgn in [(-0.88, -1.0), (0.88, 1.0)]:
        k.add_box((0.18, y_end, 0.01), (0.16, 0.12, 0.28), PAL["accent_bronze"], bevel=0.008, rot_deg=(sgn * 14.0, 16.0, 0.0))

    return k.build_object("Skin_Shogun_HullSidePlate", collection)


def build_shogun_turret_kabuto(collection):
    """Universal mecha-samurai kabuto helmet crest + V-shaped kuwagata horns. Pivot (0,0,0) = base center."""
    k = MeshKit()

    # 1. Гранёный купол кабуто на крыше башни (чёрный лак)
    dome_pts = [
        (-0.34, -0.34), (0.34, -0.34),
        (0.46, -0.06), (0.42, 0.32),
        (0.24, 0.44), (-0.24, 0.44),
        (-0.42, 0.32), (-0.46, -0.06),
    ]
    k.add_prism(
        dome_pts, -0.04, 0.18, PAL["black"],
        bevel=0.014, top_scale=(0.70, 0.74), top_uv=PAL["enemy_frame"],
    )

    # Центральный золотой гребень и два боковых ребра жёсткости на куполе
    k.add_box((0.0, 0.06, 0.19), (0.10, 0.66, 0.07), PAL["accent_orange_gold"], bevel=0.008, taper_top=(0.65, 0.85))
    k.add_box((0.20, 0.08, 0.17), (0.06, 0.56, 0.05), PAL["accent_bronze"], bevel=0.0, rot_deg=(0.0, 16.0, 0.0), mirror_x=True)

    # 2. Задний многослойный назатыльник-сикоро (ступенчатые пластины сзади +Y — отлично читаются сверху)
    shikoro1_pts = [
        (-0.48, 0.26), (0.48, 0.26),
        (0.60, 0.52), (0.36, 0.64),
        (-0.36, 0.64), (-0.60, 0.52),
    ]
    k.add_prism(
        shikoro1_pts, 0.02, 0.14, PAL["enemy_frame"],
        bevel=0.010, top_scale=(0.86, 0.88), top_uv=PAL["black"],
    )
    shikoro2_pts = [
        (-0.56, 0.44), (0.56, 0.44),
        (0.68, 0.72), (0.40, 0.84),
        (-0.40, 0.84), (-0.68, 0.72),
    ]
    k.add_prism(
        shikoro2_pts, -0.05, 0.05, PAL["black"],
        bevel=0.010, top_scale=(0.88, 0.90), top_uv=PAL["accent_bronze"],
    )
    # Светящаяся красная полоса шнуровки на сикоро
    k.add_box((0.0, 0.58, 0.095), (0.74, 0.06, 0.035), PAL["glow_red"], bevel=0.0)

    # 3. Боковые крылышки-отвороты шлема (фукигаэси) по бокам X = ±0.48
    k.add_box(
        (0.49, -0.08, 0.10), (0.12, 0.34, 0.20), PAL["black"],
        bevel=0.010, rot_deg=(0.0, 26.0, -14.0), top_uv=PAL["accent_orange_gold"], mirror_x=True,
    )
    k.add_box(
        (0.55, -0.09, 0.11), (0.04, 0.18, 0.09), PAL["glow_red"],
        bevel=0.0, rot_deg=(0.0, 26.0, -14.0), mirror_x=True,
    )

    # 4. Центральный золотой медальон (маэдатэ) с красным кристаллом на лбу (-Y)
    k.add_box((0.0, -0.35, 0.18), (0.28, 0.16, 0.24), PAL["accent_orange_gold"], bevel=0.012, rot_deg=(-12.0, 0.0, 0.0), taper_top=(0.80, 0.80))
    k.add_box((0.0, -0.43, 0.19), (0.14, 0.06, 0.14), PAL["glow_red"], bevel=0.0, rot_deg=(-12.0, 45.0, 0.0))

    # 5. Массивные V-образные самурайские рога-кувагата (главный силуэт скина сверху!)
    horn_sections = [
        # (center, width_x, thick_y, height_z, rot_deg)
        ((0.08, -0.38, 0.18), 0.12, 0.08, 0.12, (-12.0, -18.0, 14.0)),
        ((0.36, -0.52, 0.34), 0.14, 0.09, 0.16, (-16.0, -24.0, 24.0)),
        ((0.66, -0.50, 0.52), 0.12, 0.08, 0.15, (-8.0, -14.0, 6.0)),
        ((0.84, -0.30, 0.68), 0.05, 0.05, 0.06, (8.0, 10.0, -18.0)),
    ]
    k.add_lofted_blade(horn_sections, PAL["accent_orange_gold"], top_uv=PAL["accent_orange_gold"], mirror_x=True)

    # Нижние бронзовые усиления у основания рогов
    k.add_box(
        (0.24, -0.42, 0.24), (0.26, 0.09, 0.08), PAL["accent_bronze"],
        bevel=0.008, rot_deg=(-12.0, -28.0, 22.0), mirror_x=True,
    )

    return k.build_object("Skin_Shogun_TurretKabuto", collection)


def build_shogun_barrel_shroud(collection):
    """Universal open U-channel tsuba barrel shroud. Inner clearance: X=±0.38 m (0.76 m), Z>=+0.21 m, open bottom."""
    k = MeshKit()

    # 1. Верхний бронированный мост-кожух (над осью ствола Z = +0.21..+0.30 — свободно пропускает все 7 стволов!)
    bridge_pts = [
        (-0.36, -0.36), (0.36, -0.36),
        (0.44, -0.14), (0.44, 0.24),
        (0.32, 0.34), (-0.32, 0.34),
        (-0.44, 0.24), (-0.44, -0.14),
    ]
    k.add_prism(
        bridge_pts, 0.21, 0.30, PAL["black"],
        bevel=0.012, top_scale=(0.86, 0.90), top_uv=PAL["enemy_frame"],
    )

    # Центральный золотой самурайский гребень поверх моста + светящиеся красные прорези охлаждения
    k.add_box((0.0, -0.02, 0.325), (0.14, 0.62, 0.06), PAL["accent_orange_gold"], bevel=0.008, taper_top=(0.68, 0.85))
    k.add_box((0.20, -0.04, 0.31), (0.08, 0.42, 0.03), PAL["glow_red"], bevel=0.0, mirror_x=True)

    # 2. Боковые П-образные вертикальные щёки (внутренняя грань строго на X >= 0.38 м -> чистый зазор даже для Barrel_Rail!)
    k.add_box(
        (0.43, -0.02, 0.10), (0.10, 0.56, 0.30), PAL["enemy_frame"],
        bevel=0.010, top_uv=PAL["black"], mirror_x=True,
    )

    # 3. Характерные боковые «гарды-цуба» с золотой окантовкой (читаемый силуэт сверху)
    tsuba_pts = [
        (0.46, -0.22), (0.62, -0.12),
        (0.62, 0.14), (0.46, 0.22),
    ]
    k.add_prism(
        tsuba_pts, 0.02, 0.22, PAL["black"],
        bevel=0.010, top_scale=(0.86, 0.86), top_uv=PAL["accent_orange_gold"], mirror_x=True,
    )
    k.add_box((0.57, 0.0, 0.12), (0.06, 0.20, 0.08), PAL["glow_red"], bevel=0.0, mirror_x=True)

    # 4. Два выступающих вперёд золотых клинка-направляющих вдоль ствола (до Y = -0.58)
    k.add_box(
        (0.43, -0.40, 0.16), (0.08, 0.36, 0.13), PAL["accent_orange_gold"],
        bevel=0.008, rot_deg=(0.0, 0.0, 6.0), taper_top=(0.70, 0.82), mirror_x=True,
    )

    return k.build_object("Skin_Shogun_BarrelShroud", collection)


def get_part_meshes_and_bounds(root_name):
    """Collect root object + child meshes and compute local bounding box relative to root."""
    root = bpy.data.objects.get(root_name)
    if root is None:
        return None, None, None

    inv_root = root.matrix_world.inverted()
    items = []
    min_v = Vector((1e9, 1e9, 1e9))
    max_v = Vector((-1e9, -1e9, -1e9))

    candidates = [root] + list(root.children_recursive)
    for o in candidates:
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


def _append_mesh(dst_bm, src_mesh, xform):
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
            l_dst[uv_dst].uv = l_src[uv_src].uv
    tmp.free()


def build_fitted_tank_preview(name, hull_name, turret_name, barrel_name, side_obj, kabuto_obj, shroud_obj, collection):
    """Assemble full tank (Hull + Turret + Barrel) + Shogun 3D attachments into one temp mesh for preview."""
    u.clear_objects(name)
    _, h_items, h_bounds = get_part_meshes_and_bounds(hull_name)
    _, t_items, t_bounds = get_part_meshes_and_bounds(turret_name)
    _, b_items, _ = get_part_meshes_and_bounds(barrel_name)

    if not (h_items and t_items and b_items):
        return None

    bm = bmesh.new()

    # 1. Hull at origin
    for o, rel_m in h_items:
        _append_mesh(bm, o.data, rel_m)

    # 2. Turret at SOCKET_TURRET
    turret_xform = Matrix.Translation(SOCKET_TURRET)
    for o, rel_m in t_items:
        _append_mesh(bm, o.data, turret_xform @ rel_m)

    # 3. Barrel at SOCKET_TURRET + SOCKET_WEAPON
    weapon_pos = SOCKET_TURRET + SOCKET_WEAPON
    barrel_xform = Matrix.Translation(weapon_pos)
    for o, rel_m in b_items:
        _append_mesh(bm, o.data, barrel_xform @ rel_m)

    # 4. Attach Skin_Shogun_HullSidePlate on both flanks (+X normal, -X rotated 180 deg around Z)
    hull_half_x = max(abs(h_bounds[0].x), abs(h_bounds[1].x))
    side_x = hull_half_x - 0.03
    side_z = 0.34
    _append_mesh(bm, side_obj.data, Matrix.Translation((side_x, 0.0, side_z)))
    _append_mesh(
        bm,
        side_obj.data,
        Matrix.Translation((-side_x, 0.0, side_z)) @ Euler((0.0, 0.0, math.pi), "XYZ").to_matrix().to_4x4(),
    )

    # 5. Attach Skin_Shogun_TurretKabuto on top of turret roof
    kabuto_z = SOCKET_TURRET.z + t_bounds[1].z - 0.05
    _append_mesh(bm, kabuto_obj.data, Matrix.Translation((0.0, 0.02, kabuto_z)))

    # 6. Attach Skin_Shogun_BarrelShroud around barrel
    shroud_pos = weapon_pos + Vector((0.0, SHROUD_FORWARD_OFFSET, 0.0))
    _append_mesh(bm, shroud_obj.data, Matrix.Translation(shroud_pos))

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
    """Render two fitted tank variants side by side from 45-deg top and 3/4 views."""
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

    tmp_dir = tempfile.mkdtemp(prefix="ts2_skin_")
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
            cursor_x += width + 1.4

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

        # View 1: 45-deg top-down (facing front -Y)
        cam_obj.location = center + Vector((0.0, -span * 1.10, span * 1.05))
        u._look_at(cam_obj, center)
        scene.render.filepath = left_png
        bpy.ops.render.render(write_still=True)

        # View 2: 3/4 hero angle
        cam_obj.location = center + Vector((span * 0.90, -span * 1.05, span * 0.45))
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
    """Verify clearance across all 5 hulls, 5 turrets, and 7 barrels and print Unity offsets."""
    print("\n=== FIT AUDIT & UNITY OFFSETS (Shogun) ===")
    print("HullSidePlate (mount L at +X rotY=0, R at -X rotY=180; Unity localPosition = (±X, 0.340, 0.0)):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            half_x = max(abs(b[0].x), abs(b[1].x))
            print(f"  {h:14s}: halfX={half_x:.3f} -> mountX=±{half_x - 0.03:.3f}")

    print("TurretKabuto (child of Turret root; Unity localPosition = (0.0, roofY, -0.020)):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            print(f"  {t:15s}: maxZ={b[1].z:.3f} -> mountY={b[1].z - 0.05:.3f}")

    print("BarrelShroud (inner X=±0.380 m, inner roof Z=+0.210 m; child of Weapon root at forward=+0.520 m):")
    for br in BARREL_NAMES:
        _, _, b = get_part_meshes_and_bounds(br)
        if b:
            half_x = max(abs(b[0].x), abs(b[1].x))
            max_z = b[1].z
            status = "CLEAR" if (half_x <= 0.38 and max_z <= 0.21) else "TIGHT/CLIP!"
            print(f"  {br:15s}: halfX={half_x:.3f}, maxZ={max_z:.3f} -> {status}")


def count_tris(obj):
    return sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)

    side_plate = build_shogun_hull_side_plate(col)
    kabuto = build_shogun_turret_kabuto(col)
    shroud = build_shogun_barrel_shroud(col)

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in (side_plate, kabuto, shroud):
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {count_tris(obj)} tris | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print_fit_audit()

    # Превью на двух контрастных сборках: базовый + Duplex и тяжёлый Fortress + Command + Rail
    tank_a = build_fitted_tank_preview(
        "_Preview_Shogun_StdDuplex", "Hull_Standard", "Turret_Standard", "Barrel_Duplex",
        side_plate, kabuto, shroud, col,
    )
    tank_b = build_fitted_tank_preview(
        "_Preview_Shogun_FortressRail", "Hull_Fortress", "Turret_Command", "Barrel_Rail",
        side_plate, kabuto, shroud, col,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Shogun_StdDuplex", "_Preview_Shogun_FortressRail"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()