"""Generate 3 Heavy Armored Walker Hulls (articulated legs) and 3 Hover Hulls for TS2."""

import math
import os
import sys
import tempfile

import bmesh
import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u  # noqa: E402

REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
EXPORT_DIR = os.path.join(REPO_ROOT, "Tank Survivors 2", "Assets", "Models", "Tank", "Hulls")
PREVIEW_PATH = os.path.join(REPO_ROOT, "Blender", "Previews", "new_hulls_preview.png")
WALKERS_PREVIEW_PATH = os.path.join(REPO_ROOT, "Blender", "Previews", "walkers_closeup_preview.png")
COLLECTION_NAME = "TS2_NewHulls"


def collect_hierarchy(root):
    result = [root]
    for child in root.children:
        result.extend(collect_hierarchy(child))
    return result


def clear_hierarchy(root_name: str) -> None:
    root = bpy.data.objects.get(root_name)
    if root is None:
        return
    for obj in reversed(collect_hierarchy(root)):
        data = obj.data
        bpy.data.objects.remove(obj, do_unlink=True)
        if data is not None and data.users == 0 and isinstance(data, bpy.types.Mesh):
            bpy.data.meshes.remove(data)


def add_socket(name: str, loc, parent, col):
    empty = bpy.data.objects.new(name, None)
    empty.empty_display_type = "ARROWS"
    empty.empty_display_size = 0.25
    col.objects.link(empty)
    empty.parent = parent
    empty.location = Vector(loc)
    return empty


def export_hierarchy_fbx(root_obj, filepath: str) -> int:
    os.makedirs(os.path.dirname(os.path.abspath(filepath)), exist_ok=True)
    objs = collect_hierarchy(root_obj)
    view_layer = bpy.context.view_layer

    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    view_layer.objects.active = root_obj

    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        object_types={"MESH", "EMPTY"},
        apply_scale_options="FBX_SCALE_ALL",
        embed_textures=False,
        path_mode="AUTO",
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        add_leaf_bones=False,
    )
    bpy.ops.object.select_all(action="DESELECT")
    return sum(
        sum(max(len(p.vertices) - 2, 1) for p in o.data.polygons)
        for o in objs
        if o.type == "MESH"
    )


def _subtree_bbox(root):
    meshes = [o for o in collect_hierarchy(root) if o.type == "MESH"]
    corners = [o.matrix_world @ Vector(c) for o in meshes for c in o.bound_box]
    min_v = Vector((min(c.x for c in corners), min(c.y for c in corners), min(c.z for c in corners)))
    max_v = Vector((max(c.x for c in corners), max(c.y for c in corners), max(c.z for c in corners)))
    return min_v, max_v


def render_hierarchy_preview(
    roots,
    ref_obj_name: str,
    out_png_path: str,
    res_x: int = 860,
    res_y: int = 560,
    cam_dist_mult: float = 0.95,
) -> None:
    ref_obj = bpy.data.objects.get(ref_obj_name)
    all_roots = ([ref_obj] if ref_obj else []) + [r for r in roots if r and r != ref_obj]
    visible = set()
    for r in all_roots:
        visible.update(collect_hierarchy(r))

    saved_locs = {r: r.location.copy() for r in all_roots}
    saved_hide = {o: o.hide_render for o in bpy.data.objects}

    scene = bpy.context.scene
    saved_cam = scene.camera
    saved_res = (scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage)
    saved_filepath = scene.render.filepath

    cam_data = bpy.data.cameras.new("_TS2_HPrevCam")
    cam_obj = bpy.data.objects.new("_TS2_HPrevCam", cam_data)
    scene.collection.objects.link(cam_obj)

    light_data = bpy.data.lights.new("_TS2_HPrevSun", type="SUN")
    light_data.energy = 3.0
    light_obj = bpy.data.objects.new("_TS2_HPrevSun", light_data)
    light_obj.rotation_euler = (math.radians(40), math.radians(15), math.radians(-35))
    scene.collection.objects.link(light_obj)

    tmp_dir = tempfile.mkdtemp(prefix="ts2_hprev_")
    left_png = os.path.join(tmp_dir, "top45.png")
    right_png = os.path.join(tmp_dir, "side34.png")

    try:
        for o in bpy.data.objects:
            o.hide_render = o not in visible and o != light_obj

        cursor_x = 0.0
        bpy.context.view_layer.update()
        for r in all_roots:
            mn, mx = _subtree_bbox(r)
            width = max(mx.x - mn.x, 1.0)
            r.location = (cursor_x + width * 0.5, 0.0, r.location.z)
            cursor_x += width + 1.1

        bpy.context.view_layer.update()
        bounds = [_subtree_bbox(r) for r in all_roots]
        g_min = Vector((min(b[0].x for b in bounds), min(b[0].y for b in bounds), min(b[0].z for b in bounds)))
        g_max = Vector((max(b[1].x for b in bounds), max(b[1].y for b in bounds), max(b[1].z for b in bounds)))
        center = 0.5 * (g_min + g_max)
        span = max((g_max - g_min).length, 3.0)

        scene.camera = cam_obj
        scene.render.resolution_x = res_x
        scene.render.resolution_y = res_y
        scene.render.resolution_percentage = 100

        cam_obj.location = center + Vector((0.0, -span * cam_dist_mult, span * cam_dist_mult))
        u._look_at(cam_obj, center)
        scene.render.filepath = left_png
        bpy.ops.render.render(write_still=True)

        cam_obj.location = center + Vector((span * 0.72 * cam_dist_mult, -span * cam_dist_mult, span * 0.36 * cam_dist_mult))
        u._look_at(cam_obj, center)
        scene.render.filepath = right_png
        bpy.ops.render.render(write_still=True)

        os.makedirs(os.path.dirname(os.path.abspath(out_png_path)), exist_ok=True)
        u._combine_horizontal_png(left_png, right_png, out_png_path)
    finally:
        for r, loc in saved_locs.items():
            r.location = loc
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


class PartMeshBuilder:
    """Flat-shaded BMesh builder preserving exact local pivot (0,0,0)."""

    def __init__(self, name: str):
        self.name = name
        self.bm = bmesh.new()
        self.uv_layer = self.bm.loops.layers.uv.verify()

    def _paint(self, faces, uv_key: str) -> None:
        uv = u.PALETTE_UV["Mat_MasterPalette"][uv_key]
        for f in faces:
            f.smooth = False
            for loop in f.loops:
                loop[self.uv_layer].uv = uv

    def _xform(self, verts, loc=(0, 0, 0), rot_deg=(0, 0, 0)) -> None:
        mat = (
            Matrix.Translation(Vector(loc))
            @ Matrix.Rotation(math.radians(rot_deg[2]), 4, "Z")
            @ Matrix.Rotation(math.radians(rot_deg[1]), 4, "Y")
            @ Matrix.Rotation(math.radians(rot_deg[0]), 4, "X")
        )
        bmesh.ops.transform(self.bm, matrix=mat, verts=verts)

    def add_box(
        self,
        size=(1, 1, 1),
        loc=(0, 0, 0),
        rot_deg=(0, 0, 0),
        uv_key="player_sand_base",
        bevel: float = 0.02,
        taper_y: float = 1.0,
        taper_top: float = 1.0,
    ) -> None:
        prev = set(self.bm.faces)
        verts = bmesh.ops.create_cube(self.bm, size=1.0)["verts"]
        for v in verts:
            v.co.x *= size[0]
            v.co.y *= size[1]
            v.co.z *= size[2]
            if taper_y != 1.0 and v.co.y < 0.0:
                v.co.x *= taper_y
                v.co.z *= taper_y
            if taper_top != 1.0 and v.co.z > 0.0:
                v.co.x *= taper_top
                v.co.y *= taper_top

        faces = [f for f in self.bm.faces if f not in prev]
        if bevel > 0.0:
            edges = list({e for f in faces for e in f.edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            faces = [f for f in self.bm.faces if f not in prev]
            verts = list({v for f in faces for v in f.verts})

        self._xform(verts, loc=loc, rot_deg=rot_deg)
        self._paint(faces, uv_key)

    def add_cyl(
        self,
        r1: float,
        r2: float,
        depth: float,
        segments: int = 8,
        loc=(0, 0, 0),
        rot_deg=(0, 0, 0),
        uv_key="dark_steel",
    ) -> None:
        prev = set(self.bm.faces)
        verts = bmesh.ops.create_cone(
            self.bm, cap_ends=True, cap_tris=False, segments=segments, radius1=r1, radius2=r2, depth=depth
        )["verts"]
        self._xform(verts, loc=loc, rot_deg=rot_deg)
        faces = [f for f in self.bm.faces if f not in prev]
        self._paint(faces, uv_key)

    def add_drum_joint(
        self,
        loc,
        radius: float,
        width: float,
        outer_uv: str = "dark_steel",
        cap_uv: str = "player_steel_base",
        hub_uv: str = "accent_bronze",
    ) -> None:
        """Chunky mechanical drum joint with recessed caps and central hub bolts."""
        self.add_cyl(radius, radius, width, segments=10, loc=loc, rot_deg=(0, 90, 0), uv_key=outer_uv)
        self.add_cyl(radius * 0.76, radius * 0.76, width + 0.05, segments=10, loc=loc, rot_deg=(0, 90, 0), uv_key=cap_uv)
        self.add_cyl(radius * 0.36, radius * 0.36, width + 0.09, segments=8, loc=loc, rot_deg=(0, 90, 0), uv_key=hub_uv)

    def add_strut(
        self,
        p0,
        p1,
        width: float,
        thickness: float,
        uv_key="player_steel_base",
        bevel: float = 0.015,
    ) -> None:
        v0, v1 = Vector(p0), Vector(p1)
        delta = v1 - v0
        length = delta.length
        if length < 1e-4:
            return
        mid = 0.5 * (v0 + v1)
        d_norm = delta.normalized()
        up_axis = "X" if abs(d_norm.z) > 0.98 else "Z"
        rot_mat = d_norm.to_track_quat("Y", up_axis).to_matrix().to_4x4()

        prev = set(self.bm.faces)
        verts = bmesh.ops.create_cube(self.bm, size=1.0)["verts"]
        for v in verts:
            v.co.x *= width
            v.co.y *= length
            v.co.z *= thickness

        faces = [f for f in self.bm.faces if f not in prev]
        if bevel > 0.0:
            edges = list({e for f in faces for e in f.edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=bevel, segments=1, affect="EDGES", clamp_overlap=True)
            faces = [f for f in self.bm.faces if f not in prev]
            verts = list({v for f in faces for v in f.verts})

        bmesh.ops.transform(self.bm, matrix=Matrix.Translation(mid) @ rot_mat, verts=verts)
        self._paint(faces, uv_key)

    def add_piston(
        self,
        p0,
        p1,
        r_outer: float = 0.065,
        r_rod: float = 0.04,
        uv_outer="dark_steel",
        uv_rod="accent_bronze",
    ) -> None:
        """Two-stage hydraulic piston cylinder + metallic rod between two points."""
        v0, v1 = Vector(p0), Vector(p1)
        delta = v1 - v0
        length = delta.length
        if length < 1e-4:
            return
        d_norm = delta.normalized()
        up_axis = "X" if abs(d_norm.y) > 0.98 else "Y"
        rot_mat = d_norm.to_track_quat("Z", up_axis).to_matrix().to_4x4()

        def _cyl_segment(a: Vector, b: Vector, r: float, uv_k: str):
            mid = 0.5 * (a + b)
            seg_len = (b - a).length
            prev = set(self.bm.faces)
            verts = bmesh.ops.create_cone(
                self.bm, cap_ends=True, cap_tris=False, segments=8, radius1=r, radius2=r, depth=seg_len
            )["verts"]
            bmesh.ops.transform(self.bm, matrix=Matrix.Translation(mid) @ rot_mat, verts=verts)
            faces = [f for f in self.bm.faces if f not in prev]
            self._paint(faces, uv_k)

        split = v0.lerp(v1, 0.58)
        _cyl_segment(v0, split, r_outer, uv_outer)
        _cyl_segment(v0.lerp(v1, 0.45), v1, r_rod, uv_rod)

    def build(self, col, parent=None, loc=(0, 0, 0), rot_deg=(0, 0, 0)):
        mesh = bpy.data.meshes.new(self.name)
        mat = bpy.data.materials.get("Mat_MasterPalette")
        if mat is None:
            raise RuntimeError("Mat_MasterPalette not found in TS2_Assets.blend")
        mesh.materials.append(mat)

        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        for f in self.bm.faces:
            f.smooth = False
        self.bm.to_mesh(mesh)
        self.bm.free()

        obj = bpy.data.objects.new(self.name, mesh)
        col.objects.link(obj)
        if parent is not None:
            obj.parent = parent
        obj.location = Vector(loc)
        obj.rotation_euler = tuple(math.radians(a) for a in rot_deg)
        return obj


# ============================================================================
# WALKER HULLS (3) — HEAVY ARMORED MECH LEGS
# ============================================================================

def build_walker_strider(col):
    """Heavy armored 2-legged reverse-joint walker. Feet at Z=0.0, Socket_Turret Z=1.09."""
    name = "Hull_Walker_Strider"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Armored pelvis chassis (Z=0.64..1.06) matching Hull_Standard footprint
    b.add_box((1.50, 2.05, 0.38), loc=(0, 0.0, 0.86), uv_key="player_sand_base", bevel=0.025, taper_y=0.76, taper_top=0.90)
    b.add_box((1.24, 1.50, 0.14), loc=(0, -0.04, 1.02), uv_key="player_sand_light", bevel=0.02, taper_top=0.88)
    for s in (-1, 1):
        b.add_box((0.22, 1.12, 0.28), loc=(s * 0.78, 0.04, 0.88), rot_deg=(0, s * -14, 0), uv_key="player_sand_shadow", bevel=0.016)
    # Armored prow (-Y) & rear powerpack (+Y)
    b.add_box((0.92, 0.64, 0.28), loc=(0, -1.16, 0.82), rot_deg=(14, 0, 0), uv_key="player_steel_base", bevel=0.02, taper_y=0.64)
    b.add_box((0.56, 0.08, 0.09), loc=(0, -1.46, 0.86), uv_key="glow_cyan", bevel=0.005)
    b.add_box((1.10, 0.56, 0.36), loc=(0, 1.14, 0.88), uv_key="dark_steel", bevel=0.02)
    for s in (-1, 1):
        b.add_box((0.28, 0.10, 0.18), loc=(s * 0.30, 1.44, 0.90), uv_key="glow_cyan", bevel=0.006)
    b.add_cyl(0.66, 0.64, 0.08, segments=12, loc=(0, 0.0, 1.06), uv_key="dark_steel")
    b.add_cyl(0.22, 0.22, 1.72, segments=10, loc=(0, 0.06, 0.82), rot_deg=(0, 90, 0), uv_key="dark_steel_deep")
    root = b.build(col)

    add_socket("Socket_Turret", (0.0, 0.0, 1.09), root, col)

    for suffix, s in (("L", 1.0), ("R", -1.0)):
        hip_loc = (s * 0.86, 0.06, 0.82)
        knee_rel = (s * 0.16, 0.44, -0.30)  # World Z = 0.52

        leg = PartMeshBuilder(f"Leg_{suffix}")
        leg.add_drum_joint((0, 0, 0), radius=0.25, width=0.28)
        leg.add_box((0.36, 0.48, 0.18), loc=(s * 0.08, 0.04, 0.22), rot_deg=(12, s * -10, 0), uv_key="player_sand_light", bevel=0.016)
        leg.add_strut((0, 0, 0), knee_rel, width=0.34, thickness=0.30, uv_key="dark_steel", bevel=0.018)
        leg.add_box((0.36, 0.62, 0.28), loc=(s * 0.12, 0.20, -0.10), rot_deg=(34, s * -8, 0), uv_key="player_sand_base", bevel=0.018, taper_y=0.84)
        leg.add_box((0.18, 0.52, 0.20), loc=(s * 0.26, 0.22, -0.12), rot_deg=(34, 0, 0), uv_key="player_sand_light", bevel=0.014)
        leg.add_piston((0, 0.14, 0.10), (s * 0.14, 0.52, -0.18), r_outer=0.065, r_rod=0.04)
        leg.add_drum_joint(knee_rel, radius=0.22, width=0.34, outer_uv="dark_steel_deep", cap_uv="player_steel_base")
        leg_obj = leg.build(col, parent=root, loc=hip_loc)

        # Shin parented at knee_rel (world Z = 0.52 -> ground at local Z = -0.52)
        shin = PartMeshBuilder(f"Shin_{suffix}")
        ankle_rel = (0.0, -0.44, -0.38)  # World Z = 0.14
        shin.add_strut((0, 0, 0), ankle_rel, width=0.28, thickness=0.26, uv_key="dark_steel", bevel=0.016)
        shin.add_box((0.40, 0.28, 0.58), loc=(0, -0.26, -0.18), rot_deg=(-44, 0, 0), uv_key="player_sand_base", bevel=0.018, taper_top=0.82)
        shin.add_box((0.30, 0.12, 0.44), loc=(0, -0.34, -0.20), rot_deg=(-44, 0, 0), uv_key="player_sand_light", bevel=0.012)
        shin.add_box((0.42, 0.32, 0.24), loc=(0, 0.08, 0.08), rot_deg=(-25, 0, 0), uv_key="player_steel_base", bevel=0.016)
        for px in (-0.11, 0.11):
            shin.add_piston((px, 0.10, -0.06), (px, -0.32, -0.36), r_outer=0.055, r_rod=0.035)
        shin.add_drum_joint(ankle_rel, radius=0.16, width=0.34, outer_uv="dark_steel_deep", cap_uv="player_steel_shadow")
        # Wide 3-toe foot (bottom strictly at local Z = -0.52 -> world Z = 0.00)
        shin.add_box((0.44, 0.44, 0.14), loc=(0, -0.44, -0.45), uv_key="dark_steel", bevel=0.016, taper_top=0.84)
        for ts in (-1, 1):
            shin.add_box((0.20, 0.46, 0.12), loc=(ts * 0.20, -0.78, -0.46), rot_deg=(0, 0, ts * 12), uv_key="player_sand_shadow", bevel=0.014, taper_y=0.68)
            shin.add_box((0.14, 0.24, 0.07), loc=(ts * 0.20, -0.74, -0.38), rot_deg=(12, 0, ts * 12), uv_key="player_steel_light", bevel=0.008)
        shin.add_box((0.28, 0.36, 0.12), loc=(0, -0.10, -0.46), uv_key="player_steel_base", bevel=0.014, taper_top=0.80)
        shin.build(col, parent=leg_obj, loc=knee_rel)

    return root


def build_walker_arachnid(col):
    """Medium 4-legged spider walker with grounded armor, anchored pistons & clean joints. Feet Z=0.0, Socket Z=0.93."""
    name = "Hull_Walker_Arachnid"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    b.add_cyl(0.80, 0.74, 0.26, segments=8, loc=(0, 0, 0.56), uv_key="dark_steel")
    b.add_cyl(0.94, 0.84, 0.26, segments=8, loc=(0, 0, 0.76), uv_key="player_sand_base")
    b.add_cyl(0.78, 0.68, 0.10, segments=8, loc=(0, 0, 0.88), uv_key="player_sand_light")
    for s in (-1, 1):
        b.add_box((0.24, 1.02, 0.24), loc=(s * 0.86, 0.02, 0.82), uv_key="player_sand_light", bevel=0.018, taper_y=0.85)
        b.add_box((0.10, 0.68, 0.12), loc=(s * 0.98, 0.02, 0.82), uv_key="dark_steel", bevel=0.008)
    b.add_box((0.72, 0.52, 0.24), loc=(0, -0.96, 0.72), rot_deg=(12, 0, 0), uv_key="player_sand_shadow", bevel=0.018, taper_y=0.62)
    b.add_box((0.44, 0.22, 0.16), loc=(0, -1.16, 0.74), uv_key="dark_steel", bevel=0.01)
    b.add_box((0.34, 0.06, 0.08), loc=(0, -1.28, 0.74), uv_key="glow_cyan", bevel=0.005)
    b.add_box((0.82, 0.42, 0.26), loc=(0, 0.94, 0.74), uv_key="dark_steel", bevel=0.018)
    b.add_cyl(0.66, 0.64, 0.06, segments=12, loc=(0, 0, 0.91), uv_key="dark_steel_deep")

    mounts = (
        ("FL", (0.84, -0.84, 0.64), 45.0),
        ("FR", (-0.84, -0.84, 0.64), -45.0),
        ("RL", (0.84, 0.84, 0.64), 135.0),
        ("RR", (-0.84, 0.84, 0.64), -135.0),
    )
    # Hip pylons run straight from inside the core into the center of each external hip drum
    for _, loc, _ in mounts:
        b.add_strut((loc[0] * 0.55, loc[1] * 0.55, 0.64), (loc[0], loc[1], 0.64), width=0.20, thickness=0.20, uv_key="dark_steel_deep", bevel=0.01)
    root = b.build(col)

    add_socket("Socket_Turret", (0.0, 0.0, 0.93), root, col)

    for suffix, loc, rot_z in mounts:
        elbow_rel = (0.0, -0.34, -0.06)
        knee_rel = (0.0, -0.74, 0.22)  # World Z = 0.86

        leg = PartMeshBuilder(f"Leg_{suffix}")
        leg.add_drum_joint((0, 0, 0), radius=0.19, width=0.34, outer_uv="dark_steel_deep", cap_uv="player_steel_base")
        leg.add_strut((0, 0, 0), elbow_rel, width=0.20, thickness=0.20, uv_key="player_sand_shadow", bevel=0.014)
        leg.add_strut(elbow_rel, knee_rel, width=0.24, thickness=0.22, uv_key="player_sand_base", bevel=0.015)
        # Upper femur armor plate embedded cleanly into femur top (width 0.30 < drums 0.34/0.38)
        leg.add_box((0.30, 0.26, 0.09), loc=(0, -0.51, 0.20), rot_deg=(-35, 0, 0), uv_key="player_sand_light", bevel=0.012)
        leg.add_drum_joint(elbow_rel, radius=0.16, width=0.34, outer_uv="dark_steel", cap_uv="player_steel_shadow")
        leg.add_box((0.24, 0.24, 0.11), loc=(0, -0.34, -0.21), uv_key="dark_steel_deep", bevel=0.010, taper_top=0.80)
        # Upper actuator piston anchored firmly inside both hip & knee drums
        leg.add_piston((0, -0.11, 0.13), (0, -0.59, 0.29), r_outer=0.048, r_rod=0.030)
        leg.add_drum_joint(knee_rel, radius=0.20, width=0.38, outer_uv="dark_steel", cap_uv="player_sand_base", hub_uv="accent_bronze")
        leg_obj = leg.build(col, parent=root, loc=loc, rot_deg=(0, 0, rot_z))

        # Shin parented at knee_rel (world Z = 0.86 -> ground at local Z = -0.86)
        shin = PartMeshBuilder(f"Shin_{suffix}")
        ankle_rel = (0.0, -0.44, -0.72)  # World Z = 0.14
        shin_len = math.hypot(0.44, 0.72)
        ny, nz = -0.72 / shin_len, 0.44 / shin_len
        shin_angle = -math.degrees(math.atan2(0.44, 0.72))

        shin.add_strut((0, 0, 0), ankle_rel, width=0.22, thickness=0.20, uv_key="dark_steel", bevel=0.014)
        # Inner piston brace anchored firmly inside knee drum & lower shin pillar
        shin.add_piston((0, 0.04, -0.16), (0, -0.28, -0.60), r_outer=0.050, r_rod=0.032)

        # Knee armor cowl hugging the front rim of knee drum (width 0.32 < drum 0.38 -> zero side clip, zero air gap)
        shin.add_box((0.32, 0.12, 0.22), loc=(0, -0.21, 0.10), rot_deg=(shin_angle + 12, 0, 0), uv_key="player_steel_light", bevel=0.014, taper_top=0.80)
        # Mounting bracket uniting knee cowl to shin pillar
        shin.add_box((0.24, 0.14, 0.12), loc=(0, -0.14, 0.02), rot_deg=(shin_angle, 0, 0), uv_key="dark_steel_deep", bevel=0.008)

        # 4 firmly embedded, crisply spaced reactive shin plates
        for idx, t in enumerate((0.25, 0.42, 0.59, 0.76)):
            cy, cz = -0.44 * t, -0.72 * t
            py, pz = cy + ny * 0.125, cz + nz * 0.125
            uv_plate = "player_steel_base" if idx % 2 == 0 else "player_steel_shadow"
            w_plate = 0.32 - idx * 0.02
            shin.add_box((w_plate, 0.09, 0.102), loc=(0, py, pz), rot_deg=(shin_angle, 0, 0), uv_key=uv_plate, bevel=0.010)
            by, bz = cy + ny * 0.178, cz + nz * 0.178
            for bx in (-0.075, 0.075):
                shin.add_box((0.095, 0.045, 0.072), loc=(bx, by, bz), rot_deg=(shin_angle, 0, 0), uv_key="player_steel_light", bevel=0.005)

        shin.add_drum_joint(ankle_rel, radius=0.14, width=0.32, outer_uv="dark_steel_deep", cap_uv="player_steel_base")
        shin.add_box((0.38, 0.42, 0.14), loc=(0, -0.46, -0.79), uv_key="dark_steel", bevel=0.015, taper_top=0.80)
        for ts in (-1, 1):
            shin.add_box((0.16, 0.28, 0.11), loc=(ts * 0.15, -0.70, -0.805), rot_deg=(0, 0, ts * 14), uv_key="player_steel_base", bevel=0.01, taper_y=0.65)
        shin.add_box((0.24, 0.24, 0.11), loc=(0, -0.22, -0.805), uv_key="dark_steel_deep", bevel=0.01)
        shin.build(col, parent=leg_obj, loc=knee_rel)

    return root


def build_walker_colossus(col):
    """Heavy 4-legged siege walker with clear external hips, grounded shields & anchored pistons. Feet Z=0.0, Socket Z=1.11."""
    name = "Hull_Walker_Colossus"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Chassis width 1.40 (X=±0.70) gives 4.4 cm pure clearance to rotated hip drums at X=±1.06
    b.add_box((1.40, 2.04, 0.40), loc=(0, 0.0, 0.82), uv_key="player_sand_base", bevel=0.024, taper_top=0.90)
    b.add_box((1.22, 1.62, 0.16), loc=(0, -0.04, 1.02), uv_key="player_sand_light", bevel=0.02)
    # Side shrouds strictly between front & rear legs
    for s in (-1, 1):
        b.add_box((0.22, 0.88, 0.30), loc=(s * 0.74, 0.0, 0.84), rot_deg=(0, s * -16, 0), uv_key="player_sand_shadow", bevel=0.016)
    b.add_box((1.26, 0.48, 0.36), loc=(0, -1.18, 0.78), rot_deg=(18, 0, 0), uv_key="player_steel_base", bevel=0.020, taper_y=0.76)
    b.add_box((0.82, 0.14, 0.14), loc=(0, -1.42, 0.82), uv_key="accent_orange_gold", bevel=0.008)
    b.add_box((1.28, 0.52, 0.38), loc=(0, 1.20, 0.84), uv_key="dark_steel", bevel=0.02)
    for s in (-1, 1):
        b.add_box((0.26, 0.12, 0.18), loc=(s * 0.36, 1.48, 0.86), uv_key="glow_orange", bevel=0.006)
    b.add_cyl(0.70, 0.68, 0.08, segments=12, loc=(0, 0, 1.08), uv_key="dark_steel")

    mounts = (
        ("FL", (1.06, -0.92, 0.74), 40.0),
        ("FR", (-1.06, -0.92, 0.74), -40.0),
        ("RL", (1.06, 0.92, 0.74), 140.0),
        ("RR", (-1.06, 0.92, 0.74), -140.0),
    )
    # Solid dark-steel hip axles running from inside the chassis straight into the center of each hip drum
    for _, loc, _ in mounts:
        sx = 1.0 if loc[0] > 0 else -1.0
        b.add_strut((sx * 0.58, loc[1] * 0.88, 0.74), (loc[0], loc[1], 0.74), width=0.22, thickness=0.22, uv_key="dark_steel_deep", bevel=0.012)
    root = b.build(col)

    add_socket("Socket_Turret", (0.0, 0.0, 1.11), root, col)

    for suffix, loc, rot_z in mounts:
        knee_rel = (0.0, -0.64, 0.10)  # World Z = 0.84

        leg = PartMeshBuilder(f"Leg_{suffix}")
        leg.add_drum_joint((0, 0, 0), radius=0.23, width=0.44, outer_uv="dark_steel_deep", cap_uv="player_steel_base")
        leg.add_strut((0, 0, 0), knee_rel, width=0.30, thickness=0.28, uv_key="player_sand_shadow", bevel=0.016)
        leg.add_box((0.36, 0.28, 0.12), loc=(0, -0.31, 0.21), rot_deg=(-10, 0, 0), uv_key="player_sand_light", bevel=0.014)
        # Under-femur twin pistons tucked cleanly under femur & anchored directly inside hip and knee drums
        for sx in (-0.11, 0.11):
            leg.add_piston((sx, -0.14, -0.14), (sx, -0.50, -0.07), r_outer=0.048, r_rod=0.030)
        leg.add_drum_joint(knee_rel, radius=0.24, width=0.48, outer_uv="dark_steel", cap_uv="player_steel_shadow", hub_uv="accent_bronze")
        leg_obj = leg.build(col, parent=root, loc=loc, rot_deg=(0, 0, rot_z))

        # Shin parented at knee_rel (world Z = 0.84 -> ground at local Z = -0.84)
        shin = PartMeshBuilder(f"Shin_{suffix}")
        ankle_rel = (0.0, -0.26, -0.68)  # World Z = 0.16
        shin_len = math.hypot(0.26, 0.68)
        ny, nz = -0.68 / shin_len, 0.26 / shin_len
        shin_angle = -math.degrees(math.atan2(0.26, 0.68))

        shin.add_strut((0, 0, 0), ankle_rel, width=0.28, thickness=0.28, uv_key="dark_steel", bevel=0.016)

        # Towering knee shield hugging front rim of knee drum (width 0.40 < drum 0.48 -> zero side clip, zero air gap)
        shin.add_box((0.40, 0.14, 0.34), loc=(0, -0.25, 0.11), rot_deg=(shin_angle + 14, 0, 0), uv_key="player_sand_light", bevel=0.016, taper_top=0.78)
        shin.add_box((0.28, 0.06, 0.22), loc=(0, -0.335, 0.12), rot_deg=(shin_angle + 14, 0, 0), uv_key="player_steel_base", bevel=0.008)

        # Front armored greave firmly embedded into shin pillar (t=0.54)
        cy, cz = -0.26 * 0.54, -0.68 * 0.54
        gy, gz = cy + ny * 0.175, cz + nz * 0.175
        shin.add_box((0.40, 0.14, 0.34), loc=(0, gy, gz), rot_deg=(shin_angle, 0, 0), uv_key="player_sand_base", bevel=0.014)
        ay, az = cy + ny * 0.255, cz + nz * 0.255
        shin.add_box((0.28, 0.06, 0.22), loc=(0, ay, az), rot_deg=(shin_angle, 0, 0), uv_key="player_sand_light", bevel=0.008)

        # Side shin guards embedded into sides of shin pillar strictly behind the front greave
        for sx in (-1, 1):
            shin.add_box((0.07, 0.18, 0.30), loc=(sx * 0.16, cy, cz), rot_deg=(shin_angle, 0, 0), uv_key="player_sand_shadow", bevel=0.008)

        # Twin rear hydraulic pistons anchored solidly inside knee and ankle drums
        for sx in (-0.10, 0.10):
            shin.add_piston((sx, 0.08, -0.18), (sx, -0.14, -0.58), r_outer=0.052, r_rod=0.034)

        shin.add_drum_joint(ankle_rel, radius=0.16, width=0.44, outer_uv="dark_steel_deep", cap_uv="player_steel_base")
        shin.add_box((0.48, 0.48, 0.14), loc=(0, -0.26, -0.77), uv_key="dark_steel", bevel=0.018, taper_top=0.82)
        shin.add_box((0.20, 0.38, 0.12), loc=(0, -0.58, -0.78), uv_key="player_sand_base", bevel=0.014, taper_y=0.70)
        shin.add_box((0.15, 0.22, 0.08), loc=(0, -0.54, -0.69), rot_deg=(15, 0, 0), uv_key="player_sand_light", bevel=0.01)
        for ts in (-1, 1):
            shin.add_box((0.19, 0.36, 0.12), loc=(ts * 0.25, -0.52, -0.78), rot_deg=(0, 0, ts * 24), uv_key="player_sand_shadow", bevel=0.014, taper_y=0.68)
            shin.add_box((0.14, 0.20, 0.07), loc=(ts * 0.24, -0.49, -0.69), rot_deg=(15, 0, ts * 24), uv_key="player_steel_base", bevel=0.008)
        shin.add_box((0.32, 0.32, 0.12), loc=(0, 0.04, -0.78), uv_key="player_steel_shadow", bevel=0.014, taper_top=0.80)
        shin.build(col, parent=leg_obj, loc=knee_rel)

    return root

# ============================================================================
# HOVER HULLS (3) — INDUSTRIAL / ASSAULT SCI-FI REDESIGN
# ============================================================================

def build_hover_dart(col):
    """Light split-nose assault hover with recessed louver prongs & heavy skirts. Min Z=0.32, Socket Z=0.82."""
    name = "Hull_Hover_Dart"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Central sloped armored core deck (Z=0.44..0.78)
    b.add_box((1.34, 2.32, 0.30), loc=(0, 0.16, 0.58), uv_key="player_sand_base", bevel=0.022, taper_top=0.88)
    b.add_box((1.06, 1.48, 0.10), loc=(0, 0.24, 0.75), uv_key="player_sand_light", bevel=0.016)
    # Sloped central front glacis ramp (-Y) with inspection vents
    b.add_box((0.92, 0.96, 0.20), loc=(0, -0.78, 0.54), rot_deg=(14, 0, 0), uv_key="player_sand_shadow", bevel=0.016, taper_y=0.84)
    b.add_box((0.62, 0.24, 0.08), loc=(0, -0.62, 0.68), rot_deg=(14, 0, 0), uv_key="dark_steel", bevel=0.006)
    # Structural steel crossbar bridging the split nose prongs
    b.add_cyl(0.055, 0.055, 1.04, segments=8, loc=(0, -1.24, 0.54), rot_deg=(0, 90, 0), uv_key="player_steel_light")

    # Twin forward armored split-nose sponsons + angled cooling louvers + side hover skirts
    for s in (-1, 1):
        # Main side sponson & forward prong protruding to Y = -1.56
        b.add_box((0.52, 2.94, 0.34), loc=(s * 0.80, -0.02, 0.56), uv_key="player_sand_base", bevel=0.022, taper_y=0.82)
        # Sloped outer armored hover skirt
        b.add_box((0.26, 2.52, 0.30), loc=(s * 1.12, 0.12, 0.52), rot_deg=(0, s * -18, 0), uv_key="player_sand_shadow", bevel=0.018, taper_y=0.86)
        # Recessed dark intake trough inside the front prong + 5 angled louver blades
        b.add_box((0.34, 0.82, 0.08), loc=(s * 0.78, -0.98, 0.72), uv_key="dark_steel_deep", bevel=0.006)
        for y_fin in (-1.30, -1.14, -0.98, -0.82, -0.66):
            b.add_box((0.30, 0.05, 0.14), loc=(s * 0.78, y_fin, 0.75), rot_deg=(38, 0, 0), uv_key="player_steel_light", bevel=0.004)
        # Front armored nose bevel + dark intake grille
        b.add_box((0.40, 0.14, 0.24), loc=(s * 0.78, -1.52, 0.54), rot_deg=(18, 0, 0), uv_key="dark_steel", bevel=0.01)
        b.add_box((0.26, 0.06, 0.10), loc=(s * 0.78, -1.58, 0.52), uv_key="glow_cyan", bevel=0.004)
        # Rear top engine louver pack
        b.add_box((0.38, 0.74, 0.10), loc=(s * 0.78, 0.92, 0.76), uv_key="dark_steel", bevel=0.01)
        # Rear angled jet thruster housings (+Y)
        b.add_box((0.46, 0.32, 0.28), loc=(s * 0.64, 1.54, 0.58), uv_key="dark_steel_deep", bevel=0.014)
        b.add_box((0.32, 0.10, 0.18), loc=(s * 0.64, 1.71, 0.58), uv_key="glow_cyan", bevel=0.005)
        # Underside downward hover thruster banks (front + mid + rear, min Z = 0.32)
        for y_thr in (-1.10, -0.05, 0.95):
            b.add_box((0.34, 0.42, 0.09), loc=(s * 0.80, y_thr, 0.37), uv_key="dark_steel_deep", bevel=0.008)
            b.add_box((0.22, 0.28, 0.05), loc=(s * 0.80, y_thr, 0.34), uv_key="glow_ice_white", bevel=0.004)

    # Rear central armor bulkhead + turret ring
    b.add_box((1.10, 0.24, 0.26), loc=(0, 1.42, 0.58), uv_key="player_steel_shadow", bevel=0.014)
    b.add_cyl(0.62, 0.60, 0.06, segments=12, loc=(0, 0.14, 0.80), uv_key="dark_steel")
    root = b.build(col)

    add_socket("Socket_Turret", (0.0, 0.14, 0.82), root, col)
    return root


def build_hover_manta(col):
    """Medium wide-wing assault skimmer with faceted prow & 4 stepped thruster pods per wing. Min Z=0.33, Socket Z=0.86."""
    name = "Hull_Hover_Manta"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Central faceted hull fuselage (Z=0.44..0.82)
    b.add_box((1.38, 2.36, 0.34), loc=(0, 0.08, 0.62), uv_key="player_sand_base", bevel=0.024, taper_y=0.72, taper_top=0.86)
    b.add_box((1.12, 1.50, 0.12), loc=(0, 0.16, 0.80), uv_key="player_sand_light", bevel=0.016)
    # Sleek protruding central nose dome / armored cockpit fairing (-Y)
    b.add_box((0.62, 0.92, 0.26), loc=(0, -1.04, 0.58), rot_deg=(10, 0, 0), uv_key="player_sand_light", bevel=0.022, taper_y=0.45, taper_top=0.76)
    b.add_box((0.38, 0.52, 0.14), loc=(0, -1.16, 0.68), rot_deg=(16, 0, 0), uv_key="player_steel_base", bevel=0.015, taper_y=0.50)

    # Swept delta wings, ribbed forward prongs, 4 stepped flank pods & tiered rear nacelles
    for s in (-1, 1):
        # Flanking dorsal intake cowls beside nose
        b.add_box((0.30, 0.90, 0.22), loc=(s * 0.52, -0.58, 0.68), rot_deg=(8, s * -10, s * -8), uv_key="player_steel_base", bevel=0.016, taper_y=0.72)
        for y_rib in (-0.82, -0.68, -0.54, -0.40):
            b.add_box((0.20, 0.05, 0.08), loc=(s * 0.52, y_rib, 0.78), uv_key="dark_steel_deep", bevel=0.004)

        # Forward twin armored stabilizer prongs with glowing ribbed energy coils
        b.add_box((0.36, 1.08, 0.22), loc=(s * 0.68, -1.14, 0.54), rot_deg=(0, 0, s * -6), uv_key="player_sand_shadow", bevel=0.018, taper_y=0.74)
        for y_coil in (-1.52, -1.36, -1.20, -1.04, -0.88):
            b.add_box((0.18, 0.06, 0.14), loc=(s * 0.52, y_coil, 0.54), uv_key="dark_steel", bevel=0.004)
            b.add_box((0.12, 0.04, 0.08), loc=(s * 0.44, y_coil, 0.54), uv_key="glow_cyan", bevel=0.003)

        # Main wide swept delta wing plate
        b.add_box((0.96, 1.72, 0.22), loc=(s * 1.00, 0.02, 0.56), rot_deg=(0, s * -10, s * -20), uv_key="player_sand_base", bevel=0.02, taper_y=0.64)
        b.add_box((0.64, 1.18, 0.10), loc=(s * 0.96, 0.06, 0.68), rot_deg=(0, s * -10, s * -20), uv_key="player_sand_light", bevel=0.012)

        # 4 stepped external armored thruster pods lining each swept wing flank (Ref 1 signature!)
        for idx in range(4):
            px = s * (1.06 + idx * 0.16)
            py = -0.78 + idx * 0.42
            b.add_box((0.28, 0.34, 0.22), loc=(px, py, 0.50), rot_deg=(0, s * -8, s * -18), uv_key="player_steel_base", bevel=0.014)
            b.add_box((0.18, 0.22, 0.08), loc=(px + s * 0.04, py, 0.62), rot_deg=(0, s * -8, s * -18), uv_key="dark_steel", bevel=0.006)
            # Downward & outward repulsor nozzle under each stepped pod (min Z = 0.34)
            b.add_box((0.20, 0.24, 0.08), loc=(px, py, 0.37), rot_deg=(0, 0, s * -18), uv_key="dark_steel_deep", bevel=0.006)
            b.add_box((0.12, 0.16, 0.04), loc=(px, py, 0.34), rot_deg=(0, 0, s * -18), uv_key="glow_blue", bevel=0.003)

        # Dual tiered rear engine nacelles stepping back behind the wing (+Y)
        for t_idx, (nx, ny) in enumerate(((0.52, 1.24), (1.04, 1.06))):
            b.add_box((0.44, 0.72, 0.28), loc=(s * nx, ny, 0.58), rot_deg=(-8, s * -6, 0), uv_key="player_sand_shadow" if t_idx == 0 else "player_steel_shadow", bevel=0.018)
            b.add_box((0.32, 0.10, 0.16), loc=(s * nx, ny + 0.38, 0.54), uv_key="dark_steel_deep", bevel=0.006)
            b.add_box((0.22, 0.06, 0.10), loc=(s * nx, ny + 0.43, 0.54), uv_key="glow_blue", bevel=0.004)

    # Central underside stabilizer disc + turret ring
    b.add_cyl(0.40, 0.34, 0.08, segments=10, loc=(0, -0.05, 0.40), uv_key="dark_steel_deep")
    b.add_cyl(0.26, 0.22, 0.04, segments=10, loc=(0, -0.05, 0.37), uv_key="glow_blue")
    b.add_cyl(0.64, 0.62, 0.06, segments=12, loc=(0, 0.12, 0.84), uv_key="dark_steel")
    root = b.build(col)

    add_socket("Socket_Turret", (0.0, 0.12, 0.86), root, col)
    return root


def build_hover_aegis(col):
    """Heavy industrial GDI-style twin-pontoon hover barge with front intake grilles. Min Z=0.32, Socket Z=0.88."""
    name = "Hull_Hover_Aegis"
    clear_hierarchy(name)

    b = PartMeshBuilder(name)
    # Recessed central bridge deck uniting the twin pontoons (Z=0.46..0.70)
    b.add_box((1.58, 2.38, 0.24), loc=(0, 0.10, 0.58), uv_key="player_sand_shadow", bevel=0.02)
    b.add_box((1.38, 1.80, 0.12), loc=(0, 0.22, 0.74), uv_key="player_sand_base", bevel=0.016)
    # Forward low structural crossbeam & twin under-bridge braces
    b.add_cyl(0.08, 0.08, 1.66, segments=8, loc=(0, -1.16, 0.52), rot_deg=(0, 90, 0), uv_key="dark_steel")
    b.add_box((1.42, 0.28, 0.10), loc=(0, -0.96, 0.62), uv_key="player_steel_base", bevel=0.01)

    # Low armored forward cockpit cab & twin rectangular LED headlights (Ref 2 signature!)
    b.add_box((0.86, 0.76, 0.20), loc=(0, -0.62, 0.74), uv_key="player_sand_light", bevel=0.016, taper_top=0.82)
    b.add_box((0.64, 0.10, 0.09), loc=(0, -0.98, 0.75), rot_deg=(24, 0, 0), uv_key="glow_cyan", bevel=0.004)
    for s in (-1, 1):
        b.add_box((0.20, 0.12, 0.11), loc=(s * 0.56, -0.98, 0.70), uv_key="dark_steel", bevel=0.006)
        b.add_box((0.15, 0.04, 0.07), loc=(s * 0.56, -1.04, 0.70), uv_key="glow_ice_white", bevel=0.003)

    # Massive parallel twin armored pontoons (X = ±1.06, Y = -1.72..+1.78, top at Z = 0.84)
    for s in (-1, 1):
        px = s * 1.06
        # Main heavy box pontoon hull
        b.add_box((0.76, 3.38, 0.42), loc=(px, 0.02, 0.60), uv_key="player_sand_base", bevel=0.026)
        # Layered upper armor deck plates + dark access vents
        b.add_box((0.62, 2.74, 0.08), loc=(px, 0.04, 0.81), uv_key="player_sand_light", bevel=0.014)
        for y_vent in (-0.75, 0.35, 1.05):
            b.add_box((0.36, 0.32, 0.06), loc=(px, y_vent, 0.83), uv_key="dark_steel", bevel=0.006)

        # Heavy front radiator bezel + 5 vertical dark intake grille slats (Ref 2 signature!)
        b.add_box((0.70, 0.16, 0.38), loc=(px, -1.68, 0.58), uv_key="player_sand_shadow", bevel=0.016)
        b.add_box((0.56, 0.08, 0.28), loc=(px, -1.73, 0.58), uv_key="dark_steel_deep", bevel=0.005)
        for gx in (-0.20, -0.10, 0.0, 0.10, 0.20):
            b.add_box((0.04, 0.08, 0.26), loc=(px + gx, -1.76, 0.58), uv_key="player_steel_base", bevel=0.003)

        # Outer flank armored side ribs & intake slots
        b.add_box((0.10, 2.68, 0.28), loc=(px + s * 0.39, 0.06, 0.60), uv_key="player_sand_shadow", bevel=0.012)
        for y_slot in (-0.85, -0.15, 0.55, 1.15):
            b.add_box((0.08, 0.38, 0.16), loc=(px + s * 0.42, y_slot, 0.60), uv_key="dark_steel", bevel=0.006)

        # Sloped armored rear engine ramp (+Y) with recessed glowing thruster array
        b.add_box((0.72, 0.46, 0.38), loc=(px, 1.70, 0.60), rot_deg=(-18, 0, 0), uv_key="player_steel_base", bevel=0.018)
        b.add_box((0.52, 0.10, 0.22), loc=(px, 1.90, 0.56), uv_key="dark_steel_deep", bevel=0.006)
        b.add_box((0.38, 0.06, 0.14), loc=(px, 1.94, 0.56), uv_key="glow_blue", bevel=0.004)

        # Dark segmented underside hover skirt baffles & glowing lift thrusters (min Z = 0.32)
        b.add_box((0.58, 2.94, 0.08), loc=(px, 0.02, 0.37), uv_key="dark_steel_deep", bevel=0.01)
        for y_lift in (-1.18, -0.40, 0.40, 1.18):
            b.add_box((0.46, 0.44, 0.06), loc=(px, y_lift, 0.34), uv_key="dark_steel", bevel=0.006)
            b.add_box((0.30, 0.28, 0.04), loc=(px, y_lift, 0.32), uv_key="glow_cyan", bevel=0.003)

    # Raised armored turret pedestal centered slightly aft on the bridge deck
    b.add_cyl(0.72, 0.68, 0.12, segments=12, loc=(0, 0.16, 0.80), uv_key="dark_steel")
    b.add_cyl(0.66, 0.64, 0.06, segments=12, loc=(0, 0.16, 0.86), uv_key="dark_steel_deep")
    root = b.build(col)

    add_socket("Socket_Turret", (0.0, 0.16, 0.88), root, col)
    return root


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    walkers = [
        build_walker_strider(col),
        build_walker_arachnid(col),
        build_walker_colossus(col),
    ]
    hovers = [
        build_hover_dart(col),
        build_hover_manta(col),
        build_hover_aegis(col),
    ]
    hulls = walkers + hovers

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in hulls:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        tris = export_hierarchy_fbx(obj, fbx_path)
        print(f"[TS2] Exported {obj.name}.fbx ({tris} tris)")

    render_hierarchy_preview(hulls, "Hull_Standard", PREVIEW_PATH)
    print(f"[TS2] Preview saved: {PREVIEW_PATH}")

    render_hierarchy_preview(
        walkers,
        "Hull_Standard",
        WALKERS_PREVIEW_PATH,
        res_x=960,
        res_y=640,
        cam_dist_mult=0.80,
    )
    print(f"[TS2] Walkers close-up saved: {WALKERS_PREVIEW_PATH}")


if __name__ == "__main__":
    main()