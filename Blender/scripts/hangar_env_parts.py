"""Props, animated parts, and preview renderer for Tank Survivors 2 sci-fi hangar."""

import math
import os
import tempfile
import bpy
import bmesh
from mathutils import Euler, Matrix, Vector

import ts2_utils as u


class HangarKit:
    """Flat-shaded low-poly builder targeting Mat_EnvPalette."""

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
            for lp in nf.loops:
                lp[self.uv_layer].uv = uv
        sub_bm.free()

    def _bevel(self, sub_bm, amount):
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

    def box(self, center, size, uv, bevel=0.02, rot_deg=(0.0, 0.0, 0.0), taper=(1.0, 1.0), top_uv=None):
        hx, hy, hz = size[0] * 0.5, size[1] * 0.5, size[2] * 0.5
        sub = bmesh.new()
        b_pts = [(-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)]
        t_pts = [(-hx * taper[0], -hy * taper[1]), (hx * taper[0], -hy * taper[1]),
                 (hx * taper[0], hy * taper[1]), (-hx * taper[0], hy * taper[1])]
        bv = [sub.verts.new((x, y, -hz)) for x, y in b_pts]
        tv = [sub.verts.new((x, y, hz)) for x, y in t_pts]
        sub.faces.new(list(reversed(bv)))
        sub.faces.new(tv)
        for i in range(4):
            j = (i + 1) % 4
            sub.faces.new([bv[i], bv[j], tv[j], tv[i]])
        bmesh.ops.recalc_face_normals(sub, faces=sub.faces)
        self._bevel(sub, bevel)
        rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def cyl(self, center, r1, depth, segs, uv, r2=None, rot_deg=(0.0, 0.0, 0.0), bevel=0.0, top_uv=None):
        r2 = r1 if r2 is None else r2
        sub = bmesh.new()
        bmesh.ops.create_cone(sub, cap_ends=True, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth)
        self._bevel(sub, bevel)
        rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=sub.verts)
        self._merge(sub, uv, top_uv=top_uv)

    def ring(self, center, r_outer, r_inner, height, segs, uv, rot_deg=(0.0, 0.0, 0.0)):
        hz = height * 0.5
        sub = bmesh.new()
        bo, bi, to, ti = [], [], [], []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ca, sa = math.cos(a), math.sin(a)
            bo.append(sub.verts.new((ca * r_outer, sa * r_outer, -hz)))
            bi.append(sub.verts.new((ca * r_inner, sa * r_inner, -hz)))
            to.append(sub.verts.new((ca * r_outer, sa * r_outer, hz)))
            ti.append(sub.verts.new((ca * r_inner, sa * r_inner, hz)))
        for i in range(segs):
            j = (i + 1) % segs
            sub.faces.new([bo[i], bo[j], to[j], to[i]])
            sub.faces.new([bi[j], bi[i], ti[i], ti[j]])
            sub.faces.new([to[i], to[j], ti[j], ti[i]])
            sub.faces.new([bo[j], bo[i], bi[i], bi[j]])
        rot_m = Euler([math.radians(a) for a in rot_deg], "XYZ").to_matrix().to_4x4()
        bmesh.ops.transform(sub, matrix=Matrix.Translation(Vector(center)) @ rot_m, verts=sub.verts)
        self._merge(sub, uv)

    def to_object(self, name, collection, mat_name="Mat_EnvPalette", location=(0.0, 0.0, 0.0)):
        u.clear_objects(name)
        mesh = bpy.data.meshes.new(name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        for f in bm.faces:
            f.smooth = False
        bm.to_mesh(mesh)
        bm.free()
        mat = bpy.data.materials.get(mat_name)
        if mat is None:
            raise ValueError(f"Material '{mat_name}' not found.")
        mesh.materials.append(mat)
        mesh.update()
        obj = bpy.data.objects.new(name, mesh)
        obj.location = location
        collection.objects.link(obj)
        return obj


def build_props(collection, P):
    """Perimeter sci-fi hangar props kept strictly outside tank & camera corridor."""
    k = HangarKit()

    # 1. Floor power cables along both sides toward the blast door
    for sx in (-1.0, 1.0):
        for off, col in ((0.0, P["dark_blue_4"]), (0.34, P["cable_teal"]), (0.62, P["orange_ind"])):
            k.box((sx * (7.2 + off), 3.0, 0.07), (0.20, 19.0, 0.14), col, bevel=0.025)
        # Cable bridge clamps
        for y in (-4.0, 1.0, 6.0, 11.0):
            k.box((sx * 7.52, y, 0.10), (1.05, 0.42, 0.20), P["steel_mid"], bevel=0.02, top_uv=P["ochre"])

    # 2. Stacked tech crates (left and right rear zones, well outside central bay)
    def crate(cx, cy, cz, sx, sy, sz, yaw, body_uv, accent_uv):
        k.box((cx, cy, cz + sz * 0.5), (sx, sy, sz), body_uv, bevel=0.04, rot_deg=(0, 0, yaw), top_uv=P["steel_light"])
        k.box((cx, cy, cz + sz * 0.5), (sx + 0.06, sy * 0.28, sz * 0.72), P["dark_blue_3"], bevel=0.02, rot_deg=(0, 0, yaw))
        k.box((cx, cy, cz + sz - 0.04), (sx * 0.65, sy * 0.18, 0.10), accent_uv, bevel=0.01, rot_deg=(0, 0, yaw))

    # Left rear cluster
    crate(-10.8, 9.8, 0.0, 2.2, 1.5, 1.35, 12.0, P["steel_slate"], P["ochre"])
    crate(-12.2, 11.8, 0.0, 2.0, 1.4, 1.35, -4.0, P["steel_mid"], P["glow_amber"])
    crate(-11.1, 10.2, 1.35, 1.55, 1.2, 1.05, -18.0, P["steel_slate_dk"], P["orange_ind"])
    # Left front-side cluster
    crate(-12.0, -2.5, 0.0, 2.1, 1.5, 1.25, 6.0, P["steel_mid"], P["ochre"])
    crate(-12.0, -2.5, 1.25, 1.35, 1.15, 0.95, 22.0, P["steel_slate"], P["red_mark"])
    # Right rear cluster
    crate(11.0, 10.2, 0.0, 2.3, 1.5, 1.40, -10.0, P["steel_slate"], P["ochre"])
    crate(12.2, 12.2, 0.0, 1.9, 1.4, 1.30, 8.0, P["steel_mid"], P["glow_cyan"])
    crate(11.3, 10.4, 1.40, 1.5, 1.1, 1.00, 16.0, P["steel_slate_dk"], P["orange_ind"])

    # 3. Fuel / energy tanks along the left and right mid-walls
    for sx in (-1.0, 1.0):
        tx = sx * 13.8
        k.box((tx, 3.6, 0.22), (2.2, 5.4, 0.44), P["dark_blue_3"], bevel=0.04, top_uv=P["steel_mid"])
        for ty, glow_uv in ((1.9, P["glow_cyan"]), (3.6, P["glow_cyan"]), (5.3, P["glow_amber"])):
            k.cyl((tx, ty, 2.25), 0.72, 3.6, 10, P["steel_slate_dk"], bevel=0.04, top_uv=P["steel_light"])
            k.ring((tx, ty, 1.35), 0.78, 0.68, 0.18, 10, P["steel_mid"])
            k.ring((tx, ty, 3.15), 0.78, 0.68, 0.18, 10, P["steel_mid"])
            k.box((tx - sx * 0.70, ty, 2.30), (0.08, 0.20, 1.65), glow_uv, bevel=0.0)
            k.cyl((tx, ty, 4.15), 0.56, 0.28, 10, P["dark_blue_2"], r2=0.34)
        # Overhead connecting pipe
        k.cyl((tx, 3.6, 4.38), 0.18, 4.0, 8, P["pipe_navy"], rot_deg=(90.0, 0.0, 0.0))

    # 4. Diagnostic consoles & tool racks (angled toward center)
    for sx in (-1.0, 1.0):
        cx, cy = sx * 9.8, 3.8
        yaw = -sx * 68.0
        k.box((cx, cy, 0.52), (1.85, 0.85, 1.04), P["dark_blue_2"], bevel=0.04, rot_deg=(0, 0, yaw), top_uv=P["steel_mid"])
        k.box((cx, cy, 1.25), (1.72, 0.28, 0.68), P["dark_blue_3"], bevel=0.03, rot_deg=(18.0, 0, yaw))
        # Glowing screen strip (offset slightly toward center)
        k.box((cx - sx * 0.16, cy, 1.28), (1.42, 0.12, 0.44), P["glow_cyan"] if sx < 0 else P["glow_teal"], bevel=0.0, rot_deg=(18.0, 0, yaw))
        # Side tool rack
        rx, ry = sx * 13.4, -5.2
        k.box((rx, ry, 1.25), (0.65, 2.6, 2.5), P["dark_blue_3"], bevel=0.03, top_uv=P["steel_mid"])
        for rz in (0.65, 1.25, 1.85):
            k.box((rx - sx * 0.30, ry, rz), (0.16, 2.25, 0.14), P["steel_light"], bevel=0.01)
        k.box((rx - sx * 0.30, ry, 2.28), (0.10, 2.15, 0.18), P["ochre"], bevel=0.0)

    # 5. Safety bollards & guardrails framing the central loading lane (leaving wide center clear)
    for sx in (-1.0, 1.0):
        for y in (-5.8, -2.2, 1.4, 5.0, 8.6):
            bx = sx * 6.5
            k.box((bx, y, 0.08), (0.46, 0.46, 0.16), P["dark_blue_3"], bevel=0.02)
            k.cyl((bx, y, 0.56), 0.14, 0.88, 6, P["ochre"], r2=0.12, bevel=0.01)
            k.cyl((bx, y, 0.94), 0.125, 0.16, 6, P["charcoal"])
            k.cyl((bx, y, 1.05), 0.09, 0.08, 6, P["glow_amber"])
        # Low rails connecting rear bollards
        for y_mid in (3.2, 6.8):
            k.box((sx * 6.5, y_mid, 0.62), (0.10, 3.25, 0.10), P["ochre"], bevel=0.01)
            k.box((sx * 6.5, y_mid, 0.36), (0.08, 3.25, 0.08), P["steel_mid"], bevel=0.01)

    return k.to_object("Hangar_Props", collection)


def build_vent_fan(name, collection, P, location):
    """Industrial wall fan with local pivot at exact center of rotation (axis: local Y)."""
    k = HangarKit()
    # Center hub (axis along Y, facing -Y toward bay center)
    k.cyl((0.0, 0.0, 0.0), 0.42, 0.34, 8, P["dark_blue_3"], rot_deg=(90.0, 0.0, 0.0), bevel=0.02)
    k.cyl((0.0, -0.18, 0.0), 0.22, 0.08, 8, P["ochre"], rot_deg=(90.0, 0.0, 0.0))
    # 6 radially pitched industrial fan blades in the X-Z plane (rotating around local Y)
    for i in range(6):
        ang = i * 60.0
        sub = bmesh.new()
        bmesh.ops.create_cube(sub, size=1.0)
        for v in sub.verts:
            v.co.x = (v.co.x + 0.5) * 1.48 + 0.32
            v.co.y *= 0.07
            v.co.z *= 0.54
        k._bevel(sub, 0.012)
        pitch_m = Matrix.Rotation(math.radians(26.0), 4, "X")
        spoke_m = Matrix.Rotation(math.radians(ang), 4, "Y")
        bmesh.ops.transform(sub, matrix=spoke_m @ pitch_m, verts=sub.verts)
        k._merge(sub, P["steel_light"])
    # Outer rotating rim trim (subtle)
    k.ring((0.0, -0.02, 0.0), 1.98, 1.88, 0.16, 12, P["steel_mid"], rot_deg=(90.0, 0.0, 0.0))
    return k.to_object(name, collection, location=location)


def build_beacon(name, collection, P, location):
    """Rotating warning beacon lamp head with local pivot at rotation center (axis: local Z)."""
    k = HangarKit()
    k.cyl((0.0, 0.0, -0.18), 0.32, 0.20, 8, P["dark_blue_3"], bevel=0.02)
    k.cyl((0.0, 0.0, 0.08), 0.24, 0.38, 8, P["glow_amber"], bevel=0.02)
    # Asymmetric reflector hood so rotation reads clearly
    k.box((0.0, 0.10, 0.10), (0.50, 0.28, 0.42), P["dark_blue_2"], bevel=0.02)
    k.cyl((0.0, 0.0, 0.31), 0.27, 0.10, 8, P["ochre"], bevel=0.01)
    return k.to_object(name, collection, location=location)


def build_scanner_ring(name, collection, P, location):
    """Lightweight overhead diagnostic ring with local pivot at center (axis: local Z)."""
    k = HangarKit()
    k.ring((0.0, 0.0, 0.0), 4.65, 4.25, 0.24, 16, P["dark_blue_2"])
    k.ring((0.0, 0.0, -0.14), 4.48, 4.30, 0.08, 16, P["steel_light"])
    for i in range(4):
        ang = i * 90.0
        rad = math.radians(ang)
        cx, cy = math.cos(rad) * 4.45, math.sin(rad) * 4.45
        k.box((cx, cy, -0.18), (0.72, 0.34, 0.36), P["steel_mid"], bevel=0.02, rot_deg=(0, 0, ang + 90.0))
        k.box((math.cos(rad) * 4.24, math.sin(rad) * 4.24, -0.18), (0.14, 0.56, 0.14), P["glow_cyan"], bevel=0.0, rot_deg=(0, 0, ang))
    return k.to_object(name, collection, location=location)


def _add_scale_dummy(scene):
    """Temporary cube dummy (~2.4 x 3.2 x 1.2 m tank silhouette) for preview scale."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x *= 2.4
        v.co.y *= 3.2
        v.co.z = (v.co.z + 0.5) * 1.2
    mesh = bpy.data.meshes.new("_TempTankDummy")
    bm.to_mesh(mesh)
    bm.free()
    mat = bpy.data.materials.new("_TempTankDummyMat")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.85, 0.55, 0.18, 1.0)
        bsdf.inputs["Roughness"].default_value = 0.45
    mesh.materials.append(mat)
    obj = bpy.data.objects.new("_TempTankDummy", mesh)
    scene.collection.objects.link(obj)
    return obj, mat


def _combine_three_panel_png(left_top, right_top, bottom_wide, out_path):
    img_lt = bpy.data.images.load(left_top)
    img_rt = bpy.data.images.load(right_top)
    img_b = bpy.data.images.load(bottom_wide)

    w_half, h_top = img_lt.size[0], img_lt.size[1]
    w_full, h_bot = img_b.size[0], img_b.size[1]
    total_h = h_top + h_bot

    px_lt = list(img_lt.pixels)
    px_rt = list(img_rt.pixels)
    px_b = list(img_b.pixels)

    combined = bpy.data.images.new("_TS2_HangarPreview", width=w_full, height=total_h, alpha=True)
    out_px = [0.0] * (w_full * total_h * 4)
    row_full = w_full * 4
    row_half = w_half * 4

    # Bottom panel (Blender image pixels are bottom-to-top)
    for y in range(h_bot):
        src = y * row_full
        dst = y * row_full
        out_px[dst : dst + row_full] = px_b[src : src + row_full]

    # Top row: left + right
    for y in range(h_top):
        src = y * row_half
        dst = (h_bot + y) * row_full
        out_px[dst : dst + row_half] = px_lt[src : src + row_half]
        out_px[dst + row_half : dst + row_full] = px_rt[src : src + row_half]

    combined.pixels.foreach_set(out_px)
    combined.filepath_raw = out_path
    combined.file_format = "PNG"
    combined.save()

    for img in (img_lt, img_rt, img_b, combined):
        bpy.data.images.remove(img)


def render_hangar_preview(out_png_path, visible_objects):
    """Render 3-view hangar preview: 16:9 hangar cam, 2:1 hangar cam, and wide elevated cutaway."""
    scene = bpy.context.scene
    saved_cam = scene.camera
    saved_res = (scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage)
    saved_fp = scene.render.filepath
    saved_hide = {o: o.hide_render for o in bpy.data.objects}

    visible_set = set(visible_objects)
    for o in bpy.data.objects:
        o.hide_render = o not in visible_set

    # Setup soft sci-fi interior lighting strictly for preview
    lights = []
    light_specs = [
        ("POINT", (0.0, -2.5, 8.8), 6500.0, (0.95, 0.96, 1.0), 0.0),
        ("POINT", (-8.5, 7.5, 8.0), 4200.0, (0.45, 0.85, 1.0), 0.0),
        ("POINT", (8.5, 7.5, 8.0), 4200.0, (1.0, 0.78, 0.45), 0.0),
        ("POINT", (0.0, 11.5, 5.8), 3500.0, (0.55, 0.9, 1.0), 0.0),
        ("SUN", (0.0, 0.0, 20.0), 1.4, (0.85, 0.9, 1.0), 40.0),
    ]
    for idx, (ltype, loc, energy, color, rot_x) in enumerate(light_specs):
        ld = bpy.data.lights.new(f"_PreviewLight_{idx}", type=ltype)
        ld.energy = energy
        ld.color = color
        lo = bpy.data.objects.new(f"_PreviewLight_{idx}", ld)
        lo.location = loc
        lo.rotation_euler = (math.radians(rot_x), math.radians(15.0), math.radians(-20.0))
        scene.collection.objects.link(lo)
        lights.append((lo, ld))

    dummy, dummy_mat = _add_scale_dummy(scene)
    cam_data = bpy.data.cameras.new("_HangarPreviewCam")
    cam_data.lens = 24.0
    cam_obj = bpy.data.objects.new("_HangarPreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj

    tmp = tempfile.mkdtemp(prefix="ts2_hangar_")
    p_169 = os.path.join(tmp, "cam_169.png")
    p_iso = os.path.join(tmp, "cam_iso.png")
    p_21 = os.path.join(tmp, "cam_21.png")

    try:
        # 1. Hangar camera 16:9 (top-left)
        scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 640, 360, 100
        cam_data.lens = 26.0
        cam_obj.location = Vector((-4.2, -9.8, 3.1))
        u._look_at(cam_obj, Vector((0.4, 2.5, 2.2)))
        scene.render.filepath = p_169
        bpy.ops.render.render(write_still=True)

        # 2. High corner interior overview (top-right)
        cam_data.lens = 20.0
        cam_obj.location = Vector((12.8, -12.6, 8.6))
        u._look_at(cam_obj, Vector((-1.0, 4.0, 1.8)))
        scene.render.filepath = p_iso
        bpy.ops.render.render(write_still=True)

        # 3. Wide 2:1 hangar camera check (bottom full-width: 1280 x 640)
        scene.render.resolution_x, scene.render.resolution_y = 1280, 640
        cam_data.lens = 22.0
        cam_obj.location = Vector((0.0, -10.8, 2.8))
        u._look_at(cam_obj, Vector((0.0, 4.0, 2.8)))
        scene.render.filepath = p_21
        bpy.ops.render.render(write_still=True)

        os.makedirs(os.path.dirname(os.path.abspath(out_png_path)), exist_ok=True)
        _combine_three_panel_png(p_169, p_iso, p_21, out_png_path)
    finally:
        scene.camera = saved_cam
        scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = saved_res
        scene.render.filepath = saved_fp
        bpy.data.objects.remove(cam_obj, do_unlink=True)
        bpy.data.cameras.remove(cam_data)
        d_mesh = dummy.data
        bpy.data.objects.remove(dummy, do_unlink=True)
        bpy.data.meshes.remove(d_mesh)
        bpy.data.materials.remove(dummy_mat)
        for lo, ld in lights:
            bpy.data.objects.remove(lo, do_unlink=True)
            bpy.data.lights.remove(ld)
        for o, hide in saved_hide.items():
            if o.name in bpy.data.objects:
                o.hide_render = hide
        for p in (p_169, p_iso, p_21):
            if os.path.exists(p):
                os.remove(p)
        if os.path.isdir(tmp):
            os.rmdir(tmp)
