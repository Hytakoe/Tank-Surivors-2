"""Generate Batch 6A v3 3D skin (Shogun: turret-mounted banners for 360-deg barrel clearance)."""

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

SIDE_BASE_LENGTH = 2.90
FRONT_BASE_WIDTH = 1.40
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
        variants = [False, True] if mirror_x else [False]
        for flip in variants:
            sub = bmesh.new()
            rings = []
            for pos, wx, ty, hz, rot_deg in sections:
                hx, hy, hhz = wx * 0.5, ty * 0.5, hz * 0.5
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
    """Full-length segmented samurai side skirt (2.90 m base, stays strictly below Z=0.61 m)."""
    k = MeshKit()

    k.add_box((0.02, 0.0, 0.04), (0.16, 2.52, 0.22), PAL["dark_steel"], bevel=0.008)
    k.add_box(
        (0.11, 0.0, 0.19), (0.20, 2.74, 0.11), PAL["black"],
        bevel=0.012, rot_deg=(0.0, 14.0, 0.0), taper_top=(0.82, 0.94), top_uv=PAL["enemy_frame"],
    )
    k.add_box((0.17, 0.0, 0.25), (0.075, 2.56, 0.032), PAL["accent_orange_gold"], bevel=0.0, rot_deg=(0.0, 14.0, 0.0))

    seg_specs = [
        (-1.12, 0.44),
        (-0.58, 0.50),
        (0.00, 0.56),
        (0.58, 0.50),
        (1.12, 0.44),
    ]
    for sy, slen in seg_specs:
        k.add_box(
            (0.18, sy, 0.03), (0.15, slen, 0.17), PAL["enemy_frame"],
            bevel=0.010, rot_deg=(0.0, 18.0, 0.0), taper_top=(0.88, 0.92), top_uv=PAL["black"],
        )
        k.add_box(
            (0.24, sy, -0.12), (0.14, slen * 0.94, 0.15), PAL["black"],
            bevel=0.009, rot_deg=(0.0, 20.0, 0.0), taper_top=(0.90, 0.92), top_uv=PAL["enemy_frame"],
        )
        k.add_box((0.30, sy, -0.17), (0.055, slen * 0.84, 0.032), PAL["accent_bronze"], bevel=0.0, rot_deg=(0.0, 20.0, 0.0))

    k.add_box((0.28, 0.0, 0.04), (0.08, 0.44, 0.28), PAL["accent_orange_gold"], bevel=0.010, rot_deg=(0.0, 16.0, 0.0), taper_top=(0.76, 0.80))
    k.add_box((0.32, 0.0, 0.04), (0.04, 0.22, 0.14), PAL["glow_red"], bevel=0.0, rot_deg=(0.0, 16.0, 0.0))

    for y_cord in (-1.12, -0.58, 0.58, 1.12):
        k.add_box((0.24, y_cord, 0.07), (0.055, 0.20, 0.045), PAL["glow_red"], bevel=0.0, rot_deg=(0.0, 16.0, 0.0))
        k.add_box((0.29, y_cord, -0.07), (0.055, 0.18, 0.042), PAL["glow_red"], bevel=0.0, rot_deg=(0.0, 18.0, 0.0))

    for y_end, sgn in [(-1.40, -1.0), (1.40, 1.0)]:
        k.add_box(
            (0.15, y_end, 0.04), (0.22, 0.16, 0.34), PAL["black"],
            bevel=0.010, rot_deg=(sgn * 18.0, 14.0, sgn * -12.0), top_uv=PAL["accent_orange_gold"],
        )

    return k.build_object("Skin_Shogun_HullSidePlate", collection)


def build_shogun_hull_front_plate(collection):
    """Armored samurai front menpo-glacis shield (1.40 m base width, stays strictly below Z=0.53 m)."""
    k = MeshKit()

    k.add_box((0.40, 0.20, 0.02), (0.18, 0.44, 0.20), PAL["dark_steel"], bevel=0.008, mirror_x=True)

    shield_pts = [
        (-0.42, -0.26), (0.42, -0.26),
        (0.70, -0.06), (0.64, 0.12),
        (-0.64, 0.12), (-0.70, -0.06),
    ]
    k.add_prism(
        shield_pts, -0.14, 0.16, PAL["black"],
        bevel=0.014, bottom_scale=(0.88, 0.90), top_scale=(0.84, 0.88), top_uv=PAL["enemy_frame"],
    )

    crest_pts = [
        (-0.34, -0.20), (0.34, -0.20),
        (0.56, -0.02), (0.46, 0.10),
        (-0.46, 0.10), (-0.56, -0.02),
    ]
    k.add_prism(
        crest_pts, 0.14, 0.23, PAL["accent_orange_gold"],
        bevel=0.010, top_scale=(0.80, 0.82), top_uv=PAL["accent_orange_gold"],
    )

    k.add_box((0.0, -0.25, 0.01), (0.58, 0.08, 0.18), PAL["enemy_frame"], bevel=0.008, rot_deg=(-14.0, 0.0, 0.0))
    k.add_box((0.0, -0.29, 0.04), (0.46, 0.04, 0.055), PAL["glow_red"], bevel=0.0, rot_deg=(-14.0, 0.0, 0.0))
    k.add_box((0.0, -0.27, -0.05), (0.34, 0.04, 0.045), PAL["accent_bronze"], bevel=0.0, rot_deg=(-14.0, 0.0, 0.0))

    k.add_box(
        (0.54, -0.22, -0.04), (0.14, 0.24, 0.18), PAL["accent_orange_gold"],
        bevel=0.008, rot_deg=(-16.0, 0.0, -24.0), taper_top=(0.65, 0.72), mirror_x=True,
    )

    return k.build_object("Skin_Shogun_HullFrontPlate", collection)


def build_shogun_turret_banner(collection):
    """Turret-mounted sashimono war-banner (rotates with turret -> zero barrel clipping!). Pivot at base."""
    k = MeshKit()

    # 1. Гнездо-держатель с передней лапой крепления, уходящей в корму башни (-Y)
    k.add_box((0.0, -0.06, 0.00), (0.20, 0.28, 0.14), PAL["dark_steel"], bevel=0.009, taper_top=(0.82, 0.85), top_uv=PAL["accent_bronze"])

    # 2. Компактное наклонённое назад (+Y, 26°) древко и золотая перекладина
    tilt_x = -26.0
    k.add_box((0.0, 0.16, 0.34), (0.068, 0.068, 0.72), PAL["enemy_frame"], bevel=0.007, rot_deg=(tilt_x, 0.0, 0.0))
    k.add_box((0.0, 0.32, 0.67), (0.38, 0.072, 0.072), PAL["accent_orange_gold"], bevel=0.007, rot_deg=(tilt_x, 0.0, 0.0))
    k.add_box((0.0, 0.36, 0.76), (0.08, 0.055, 0.14), PAL["accent_orange_gold"], bevel=0.005, rot_deg=(tilt_x, 0.0, 0.0), taper_top=(0.25, 0.45))

    # 3. Жёсткое полотнище знамени с золотой рамкой и красным клановым символом
    k.add_box((0.0, 0.22, 0.45), (0.32, 0.050, 0.42), PAL["black"], bevel=0.007, rot_deg=(tilt_x, 0.0, 0.0), top_uv=PAL["enemy_frame"])
    k.add_box((0.0, 0.13, 0.24), (0.34, 0.060, 0.058), PAL["accent_bronze"], bevel=0.005, rot_deg=(tilt_x, 0.0, 0.0))
    k.add_box((0.155, 0.22, 0.45), (0.036, 0.060, 0.40), PAL["accent_orange_gold"], bevel=0.0, rot_deg=(tilt_x, 0.0, 0.0), mirror_x=True)
    k.add_box((0.0, 0.22, 0.46), (0.12, 0.066, 0.26), PAL["glow_red"], bevel=0.0, rot_deg=(tilt_x, 0.0, 0.0))
    k.add_box((0.0, 0.22, 0.48), (0.095, 0.076, 0.095), PAL["accent_orange_gold"], bevel=0.0, rot_deg=(tilt_x, 45.0, 0.0))

    return k.build_object("Skin_Shogun_TurretBanner", collection)


def build_shogun_turret_kabuto(collection):
    """Universal mecha-samurai kabuto helmet crest + brow visor + V-shaped kuwagata horns."""
    k = MeshKit()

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

    visor_pts = [
        (-0.36, -0.46), (0.36, -0.46),
        (0.46, -0.24), (-0.46, -0.24),
    ]
    k.add_prism(
        visor_pts, 0.00, 0.075, PAL["accent_bronze"],
        bevel=0.008, top_scale=(0.90, 0.90), top_uv=PAL["accent_orange_gold"],
    )

    k.add_box((0.0, 0.06, 0.19), (0.10, 0.66, 0.07), PAL["accent_orange_gold"], bevel=0.008, taper_top=(0.65, 0.85))
    k.add_box((0.20, 0.08, 0.17), (0.06, 0.56, 0.05), PAL["accent_bronze"], bevel=0.0, rot_deg=(0.0, 16.0, 0.0), mirror_x=True)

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
    k.add_box((0.0, 0.58, 0.095), (0.74, 0.06, 0.035), PAL["glow_red"], bevel=0.0)

    k.add_box(
        (0.49, -0.08, 0.10), (0.12, 0.34, 0.20), PAL["black"],
        bevel=0.010, rot_deg=(0.0, 26.0, -14.0), top_uv=PAL["accent_orange_gold"], mirror_x=True,
    )
    k.add_box(
        (0.55, -0.09, 0.11), (0.04, 0.18, 0.09), PAL["glow_red"],
        bevel=0.0, rot_deg=(0.0, 26.0, -14.0), mirror_x=True,
    )

    k.add_box((0.0, -0.35, 0.18), (0.28, 0.16, 0.24), PAL["accent_orange_gold"], bevel=0.012, rot_deg=(-12.0, 0.0, 0.0), taper_top=(0.80, 0.80))
    k.add_box((0.0, -0.43, 0.19), (0.14, 0.06, 0.14), PAL["glow_red"], bevel=0.0, rot_deg=(-12.0, 45.0, 0.0))

    horn_sections = [
        ((0.08, -0.38, 0.18), 0.12, 0.08, 0.12, (-12.0, -18.0, 14.0)),
        ((0.36, -0.52, 0.34), 0.14, 0.09, 0.16, (-16.0, -24.0, 24.0)),
        ((0.66, -0.50, 0.52), 0.12, 0.08, 0.15, (-8.0, -14.0, 6.0)),
        ((0.84, -0.30, 0.68), 0.05, 0.05, 0.06, (8.0, 10.0, -18.0)),
    ]
    k.add_lofted_blade(horn_sections, PAL["accent_orange_gold"], top_uv=PAL["accent_orange_gold"], mirror_x=True)
    k.add_box(
        (0.24, -0.42, 0.24), (0.26, 0.09, 0.08), PAL["accent_bronze"],
        bevel=0.008, rot_deg=(-12.0, -28.0, 22.0), mirror_x=True,
    )

    return k.build_object("Skin_Shogun_TurretKabuto", collection)


def build_shogun_barrel_shroud(collection):
    """Snug-fitting U-channel tsuba shroud normalized to inner width 0.50 m and inner roof Z=+0.16 m."""
    k = MeshKit()

    bridge_pts = [
        (-0.24, -0.38), (0.24, -0.38),
        (0.32, -0.14), (0.32, 0.24),
        (0.22, 0.34), (-0.22, 0.34),
        (-0.32, 0.24), (-0.32, -0.14),
    ]
    k.add_prism(
        bridge_pts, 0.16, 0.24, PAL["black"],
        bevel=0.010, top_scale=(0.86, 0.90), top_uv=PAL["enemy_frame"],
    )

    k.add_box((0.0, -0.02, 0.265), (0.11, 0.62, 0.055), PAL["accent_orange_gold"], bevel=0.007, taper_top=(0.68, 0.85))
    k.add_box((0.15, -0.04, 0.25), (0.06, 0.42, 0.028), PAL["glow_red"], bevel=0.0, mirror_x=True)

    k.add_box(
        (0.295, -0.02, 0.06), (0.09, 0.56, 0.26), PAL["enemy_frame"],
        bevel=0.009, top_uv=PAL["black"], mirror_x=True,
    )

    tsuba_pts = [
        (0.33, -0.22), (0.45, -0.11),
        (0.45, 0.14), (0.33, 0.22),
    ]
    k.add_prism(
        tsuba_pts, -0.02, 0.17, PAL["black"],
        bevel=0.009, top_scale=(0.86, 0.86), top_uv=PAL["accent_orange_gold"], mirror_x=True,
    )
    k.add_box((0.41, 0.0, 0.08), (0.05, 0.18, 0.075), PAL["glow_red"], bevel=0.0, mirror_x=True)

    k.add_box(
        (0.295, -0.40, 0.11), (0.07, 0.36, 0.11), PAL["accent_orange_gold"],
        bevel=0.007, rot_deg=(0.0, 0.0, 5.0), taper_top=(0.70, 0.82), mirror_x=True,
    )

    return k.build_object("Skin_Shogun_BarrelShroud", collection)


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


def _remap_uv_to_gunmetal(uv):
    u_val, v_val = uv[0], uv[1]
    if abs(v_val - 0.9375) < 0.06 and u_val < 0.50:
        if u_val < 0.125:
            return PAL["player_steel_base"]
        if u_val < 0.25:
            return PAL["player_steel_shadow"]
        return PAL["dark_steel"]
    if abs(v_val - 0.8125) < 0.06 and u_val < 0.125:
        return PAL["player_steel_base"]
    return uv


def _append_mesh(dst_bm, src_mesh, xform, recolor_gunmetal=False):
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
            l_dst[uv_dst].uv = _remap_uv_to_gunmetal(src_uv) if recolor_gunmetal else src_uv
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
        "front_y": h_bounds[0].y + 0.06,
        "front_z": 0.30,
        "front_scale_x": (hull_w * 0.62) / FRONT_BASE_WIDTH,
    }


def compute_turret_fit(t_bounds):
    t_half_x = max(abs(t_bounds[0].x), abs(t_bounds[1].x))
    return {
        "kabuto_z": t_bounds[1].z - 0.05,
        # Задние плечи башни: вынесены чуть наружу от shikoro кабуто, вращаются вместе с башней
        "banner_x": max(t_half_x * 0.78, 0.62),
        "banner_y": t_bounds[1].y - 0.16,
        "banner_z": t_bounds[1].z - 0.16,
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
    """Assemble gunmetal tank + Shogun attachments (supports rotating turret to prove 360-deg clearance)."""
    u.clear_objects(name)
    _, h_items, h_bounds = get_part_meshes_and_bounds(hull_name)
    _, t_items, t_bounds = get_part_meshes_and_bounds(turret_name)
    _, b_items, b_bounds = get_part_meshes_and_bounds(barrel_name)

    if not (h_items and t_items and b_items):
        return None

    bm = bmesh.new()

    # 1. Корпус и низкопрофильные обвесы корпуса (строго Z <= 0.61 м)
    for o, rel_m in h_items:
        _append_mesh(bm, o.data, rel_m, recolor_gunmetal=True)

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

    # 2. Башня (с заданным углом поворота turret_yaw_deg) + Кабуто + Парные знамёна на башне
    turret_xform = (
        Matrix.Translation(SOCKET_TURRET)
        @ Euler((0.0, 0.0, math.radians(turret_yaw_deg)), "XYZ").to_matrix().to_4x4()
    )
    for o, rel_m in t_items:
        _append_mesh(bm, o.data, turret_xform @ rel_m, recolor_gunmetal=True)

    tf = compute_turret_fit(t_bounds)
    _append_mesh(bm, parts_dict["kabuto"].data, turret_xform @ Matrix.Translation((0.0, 0.02, tf["kabuto_z"])))

    for sgn in (1.0, -1.0):
        banner_local = (
            Matrix.Translation((sgn * tf["banner_x"], tf["banner_y"], tf["banner_z"]))
            @ Euler((0.0, math.radians(sgn * 14.0), math.radians(-sgn * 18.0)), "XYZ").to_matrix().to_4x4()
        )
        _append_mesh(bm, parts_dict["banner"].data, turret_xform @ banner_local)

    # 3. Ствол + плотно облегающий кожух (вращаются вместе с башней)
    barrel_xform = turret_xform @ Matrix.Translation(SOCKET_WEAPON)
    for o, rel_m in b_items:
        _append_mesh(bm, o.data, barrel_xform @ rel_m, recolor_gunmetal=True)

    shroud_sx, shroud_sz = compute_barrel_fit(b_bounds)
    shroud_local = (
        Matrix.Translation((0.0, SHROUD_FORWARD_OFFSET, 0.0))
        @ Matrix.Diagonal((shroud_sx, 1.0, shroud_sz, 1.0))
    )
    _append_mesh(bm, parts_dict["shroud"].data, barrel_xform @ shroud_local)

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
    print("\n=== FIT AUDIT & DYNAMIC SCALES (Shogun v3 - 360-deg Clear) ===")
    print("Base Tank Tint Suggestion (Unity): Gunmetal Dark Steel (#4A5360 / #3C4450)")
    print("\n[HULLS] Strictly below Z=0.61 m (barrel sweep >= 0.65 m):")
    for h in HULL_NAMES:
        _, _, b = get_part_meshes_and_bounds(h)
        if b:
            hf = compute_hull_fit(b)
            print(
                f"  {h:14s}: sideX=±{hf['side_x']:.3f} scaleLen={hf['side_scale_y']:.3f} | "
                f"frontY={hf['front_y']:.3f} scaleW={hf['front_scale_x']:.3f}"
            )

    print("\n[TURRETS] Kabuto + Twin TurretBanners (parented to Turret -> rotate with barrel!):")
    for t in TURRET_NAMES:
        _, _, b = get_part_meshes_and_bounds(t)
        if b:
            tf = compute_turret_fit(b)
            print(
                f"  {t:15s}: kabutoZ={tf['kabuto_z']:.3f} | "
                f"banner=(±{tf['banner_x']:.3f}, {tf['banner_y']:.3f}, {tf['banner_z']:.3f}), leanOut=±14 deg, yaw=∓18 deg"
            )

    print("\n[BARRELS] BarrelShroud dynamic snug fit (inner base 0.50 x 0.16 m):")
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
        "side": build_shogun_hull_side_plate(col),
        "front": build_shogun_hull_front_plate(col),
        "banner": build_shogun_turret_banner(col),
        "kabuto": build_shogun_turret_kabuto(col),
        "shroud": build_shogun_barrel_shroud(col),
    }

    os.makedirs(EXPORT_DIR, exist_ok=True)
    total_tris = 0
    for key, obj in parts.items():
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        t = count_tris(obj)
        mult = 2 if key in ("side", "banner") else 1
        total_tris += t * mult
        dims = obj.dimensions
        print(
            f"[OK] {obj.name}: {t} tris (x{mult}) | "
            f"{dims.x:.2f} x {dims.y:.2f} x {dims.z:.2f} m | {fbx_path}"
        )

    print(f"[TOTAL SHOGUN ATTACHMENTS ON TANK] {total_tris} tris")
    print_fit_audit()

    # Левый танк: башня вперёд (0°); правый танк: башня повёрнута назад на 145° (проверка 360° зазора)
    tank_a = build_fitted_tank_preview(
        "_Preview_Shogun_StdDuplex", "Hull_Standard", "Turret_Standard", "Barrel_Duplex",
        parts, col, turret_yaw_deg=0.0,
    )
    tank_b = build_fitted_tank_preview(
        "_Preview_Shogun_FortressRail_Turned", "Hull_Fortress", "Turret_Command", "Barrel_Rail",
        parts, col, turret_yaw_deg=145.0,
    )
    try:
        render_pair_preview([tank_a, tank_b], PREVIEW_PATH)
        print(f"[PREVIEW] {PREVIEW_PATH}")
    finally:
        u.clear_objects(["_Preview_Shogun_StdDuplex", "_Preview_Shogun_FortressRail_Turned"])

    if SAVE_BLEND:
        bpy.ops.wm.save_mainfile()
        print("[SAVED] TS2_Assets.blend updated.")


if __name__ == "__main__":
    main()