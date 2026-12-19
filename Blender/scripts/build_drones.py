"""Generate 5 distinct companion drone FBX assets for Tank Survivors 2 (Stage 5)."""

import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

import ts2_utils as u  # noqa: E402

REPO_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", ".."))
EXPORT_DIR = os.path.join(REPO_ROOT, "Tank Survivors 2", "Assets", "Models", "Drones")
PREVIEW_PATH = os.path.join(REPO_ROOT, "Blender", "Previews", "drones_preview.png")
COLLECTION_NAME = "TS2_Drones"


class DroneMeshBuilder:
    """Compact procedural low-poly builder writing flat-shaded palette UVs into one BMesh."""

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

    def _xform_verts(self, verts, loc=(0, 0, 0), rot_deg=(0, 0, 0), scale=(1, 1, 1)) -> None:
        mat = (
            Matrix.Translation(Vector(loc))
            @ Matrix.Rotation(math.radians(rot_deg[2]), 4, "Z")
            @ Matrix.Rotation(math.radians(rot_deg[1]), 4, "Y")
            @ Matrix.Rotation(math.radians(rot_deg[0]), 4, "X")
            @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
        )
        bmesh.ops.transform(self.bm, matrix=mat, verts=verts)

    def add_box(
        self,
        size=(1, 1, 1),
        loc=(0, 0, 0),
        rot_deg=(0, 0, 0),
        uv_key="player_steel_base",
        bevel: float = 0.018,
        taper_y: float = 1.0,
    ) -> None:
        prev_faces = set(self.bm.faces)
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        verts = res["verts"]
        for v in verts:
            v.co.x *= size[0]
            v.co.y *= size[1]
            v.co.z *= size[2]
            if taper_y != 1.0 and v.co.y < 0.0:
                v.co.x *= taper_y
                v.co.z *= taper_y

        new_faces = [f for f in self.bm.faces if f not in prev_faces]
        if bevel > 0.0:
            edges = list({e for f in new_faces for e in f.edges})
            bmesh.ops.bevel(
                self.bm,
                geom=edges,
                offset=bevel,
                segments=1,
                affect="EDGES",
                clamp_overlap=True,
            )
            new_faces = [f for f in self.bm.faces if f not in prev_faces]
            verts = list({v for f in new_faces for v in f.verts})

        self._xform_verts(verts, loc=loc, rot_deg=rot_deg)
        self._paint(new_faces, uv_key)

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
        prev_faces = set(self.bm.faces)
        res = bmesh.ops.create_cone(
            self.bm,
            cap_ends=True,
            cap_tris=False,
            segments=segments,
            radius1=r1,
            radius2=r2,
            depth=depth,
        )
        verts = res["verts"]
        self._xform_verts(verts, loc=loc, rot_deg=rot_deg)
        new_faces = [f for f in self.bm.faces if f not in prev_faces]
        self._paint(new_faces, uv_key)

    def build_object(self, collection):
        u.clear_objects(self.name)
        mesh = bpy.data.meshes.new(self.name)
        mat = bpy.data.materials.get("Mat_MasterPalette")
        if mat is None:
            raise RuntimeError("Mat_MasterPalette not found in TS2_Assets.blend")
        mesh.materials.append(mat)

        self.bm.to_mesh(mesh)
        self.bm.free()

        obj = bpy.data.objects.new(self.name, mesh)
        collection.objects.link(obj)
        u.finalize_mesh(obj, pivot_mode="center")
        return obj


def build_drone_mira_healer(col):
    """Healer drone: sleek hexagonal white/steel med-pod with lime beam emitter."""
    b = DroneMeshBuilder("Drone_Mira_Healer")
    # Main hex chassis
    b.add_cyl(0.32, 0.28, 0.24, segments=6, loc=(0, 0, 0.02), uv_key="player_steel_light")
    b.add_cyl(0.26, 0.20, 0.08, segments=6, loc=(0, 0, -0.14), uv_key="dark_steel")
    # Hover repulsor ring
    b.add_cyl(0.18, 0.14, 0.04, segments=10, loc=(0, 0, -0.19), uv_key="glow_lime")
    # Medical cross badge on top
    b.add_box((0.20, 0.06, 0.04), loc=(0, 0.02, 0.16), uv_key="glow_lime", bevel=0.005)
    b.add_box((0.06, 0.20, 0.04), loc=(0, 0.02, 0.16), uv_key="glow_lime", bevel=0.005)
    # Forward beam lens (-Y)
    b.add_cyl(0.11, 0.14, 0.16, segments=8, loc=(0, -0.30, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel")
    b.add_cyl(0.08, 0.09, 0.05, segments=8, loc=(0, -0.37, 0.0), rot_deg=(90, 0, 0), uv_key="glow_lime")
    # Twin curved stabilizer pods
    for s in (-1, 1):
        b.add_box((0.12, 0.34, 0.10), loc=(s * 0.34, 0.04, 0.02), rot_deg=(0, s * 12, s * -10), uv_key="player_steel_base")
        b.add_box((0.04, 0.22, 0.04), loc=(s * 0.40, 0.02, 0.02), rot_deg=(0, s * 12, s * -10), uv_key="glow_lime", bevel=0.004)
    # Rear vent
    b.add_box((0.18, 0.10, 0.10), loc=(0, 0.29, 0.0), uv_key="dark_steel_deep")
    return b.build_object(col)


def build_drone_kira_flamer(col):
    """Flamer drone: aggressive dark-steel wedge with side fuel tanks and twin nozzle."""
    b = DroneMeshBuilder("Drone_Kira_Flamer")
    # Armored wedge hull
    b.add_box((0.46, 0.62, 0.22), loc=(0, 0, 0.02), uv_key="dark_steel", taper_y=0.65)
    b.add_box((0.32, 0.40, 0.10), loc=(0, 0.06, 0.15), uv_key="player_steel_shadow", taper_y=0.75)
    # Side fuel canisters
    for s in (-1, 1):
        b.add_cyl(0.09, 0.09, 0.42, segments=8, loc=(s * 0.30, 0.05, 0.0), rot_deg=(90, 0, 0), uv_key="accent_orange_gold")
        b.add_cyl(0.095, 0.095, 0.06, segments=8, loc=(s * 0.30, -0.10, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
        b.add_cyl(0.095, 0.095, 0.06, segments=8, loc=(s * 0.30, 0.18, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
    # Twin flamethrower snout (-Y)
    for s in (-1, 1):
        b.add_cyl(0.065, 0.085, 0.26, segments=8, loc=(s * 0.09, -0.38, -0.02), rot_deg=(90, 0, 0), uv_key="dark_steel_deep")
        b.add_cyl(0.045, 0.055, 0.05, segments=8, loc=(s * 0.09, -0.50, -0.02), rot_deg=(90, 0, 0), uv_key="glow_orange")
    # Igniter core & rear thrusters
    b.add_box((0.14, 0.16, 0.05), loc=(0, -0.04, 0.21), uv_key="glow_orange", bevel=0.005)
    b.add_cyl(0.12, 0.09, 0.06, segments=8, loc=(0, 0.33, 0.0), rot_deg=(90, 0, 0), uv_key="glow_orange")
    b.add_cyl(0.15, 0.12, 0.05, segments=10, loc=(0, 0.02, -0.12), uv_key="glow_orange")
    return b.build_object(col)


def build_drone_iris_cryo(col):
    """Cryo drone: sharp crystalline interceptor with swept cooling fins and cryo lance."""
    b = DroneMeshBuilder("Drone_Iris_Cryo")
    # Diamond core body
    b.add_cyl(0.30, 0.22, 0.22, segments=8, loc=(0, 0.02, 0.0), uv_key="player_steel_light")
    b.add_box((0.26, 0.56, 0.16), loc=(0, -0.06, 0.02), uv_key="player_steel_base", taper_y=0.45)
    # Forward cryo lance (-Y)
    b.add_cyl(0.06, 0.03, 0.42, segments=6, loc=(0, -0.44, 0.0), rot_deg=(90, 0, 0), uv_key="glow_ice_white")
    b.add_cyl(0.09, 0.08, 0.12, segments=6, loc=(0, -0.30, 0.0), rot_deg=(90, 0, 0), uv_key="dark_steel")
    # Swept cryo wings + dorsal fin
    for s in (-1, 1):
        b.add_box((0.32, 0.20, 0.05), loc=(s * 0.32, 0.08, 0.02), rot_deg=(0, s * -15, s * 28), uv_key="player_steel_shadow", bevel=0.01)
        b.add_box((0.22, 0.05, 0.04), loc=(s * 0.32, 0.06, 0.05), rot_deg=(0, s * -15, s * 28), uv_key="glow_cyan", bevel=0.004)
    b.add_box((0.05, 0.32, 0.18), loc=(0, 0.14, 0.18), rot_deg=(18, 0, 0), uv_key="player_steel_light", bevel=0.008)
    b.add_box((0.03, 0.20, 0.05), loc=(0, 0.12, 0.22), rot_deg=(18, 0, 0), uv_key="glow_ice_white", bevel=0.003)
    # Bottom cryo hover core
    b.add_cyl(0.16, 0.12, 0.05, segments=8, loc=(0, 0.02, -0.14), uv_key="glow_cyan")
    return b.build_object(col)


def build_drone_nova_shield(col):
    """Shield drone: heavy armored ward-core surrounded by 3 shield projector plates."""
    b = DroneMeshBuilder("Drone_Nova_Shield")
    # Central projector core
    b.add_cyl(0.24, 0.24, 0.28, segments=8, loc=(0, 0, 0.0), uv_key="dark_steel")
    b.add_cyl(0.15, 0.15, 0.32, segments=8, loc=(0, 0, 0.0), uv_key="glow_blue")
    # Upper & lower armored caps
    b.add_cyl(0.22, 0.14, 0.08, segments=8, loc=(0, 0, 0.19), uv_key="player_steel_base")
    b.add_cyl(0.14, 0.22, 0.08, segments=8, loc=(0, 0, -0.19), uv_key="player_steel_shadow")
    # 3 heavy outer shield pylons (front + rear-left + rear-right)
    angles = (-90, 30, 150)  # -90 deg puts first pylon directly forward (-Y)
    radius = 0.36
    for ang in angles:
        rad = math.radians(ang)
        px = math.cos(rad) * radius
        py = math.sin(rad) * radius
        rot_z = ang + 90
        b.add_box((0.28, 0.09, 0.30), loc=(px, py, 0.0), rot_deg=(0, 0, rot_z), uv_key="player_steel_light", bevel=0.015)
        b.add_box((0.18, 0.04, 0.18), loc=(px * 1.12, py * 1.12, 0.0), rot_deg=(0, 0, rot_z), uv_key="glow_blue", bevel=0.004)
        # Strut connecting pylon to core
        b.add_box((0.08, 0.16, 0.10), loc=(px * 0.65, py * 0.65, 0.0), rot_deg=(0, 0, rot_z), uv_key="dark_steel_deep", bevel=0.006)
    return b.build_object(col)


def build_drone_volta_storm(col):
    """Storm drone (Day 7 unique): low-profile delta arc-interceptor with twin armored prongs."""
    b = DroneMeshBuilder("Drone_Volta_Storm")
    # Low-profile aggressive central hull
    b.add_box((0.40, 0.56, 0.18), loc=(0, 0.08, 0.0), uv_key="enemy_frame", taper_y=0.72)
    b.add_box((0.26, 0.38, 0.09), loc=(0, 0.12, 0.11), uv_key="dark_steel", taper_y=0.68)
    # Recessed central purple arc-core between front prongs
    b.add_cyl(0.11, 0.09, 0.14, segments=6, loc=(0, -0.22, 0.0), rot_deg=(90, 0, 0), uv_key="glow_purple")
    # Twin heavy forward arc-mandibles (-Y), integrated into hull silhouette
    for s in (-1, 1):
        b.add_box((0.12, 0.42, 0.15), loc=(s * 0.21, -0.18, 0.0), rot_deg=(0, 0, s * -10), uv_key="dark_steel", bevel=0.015, taper_y=0.55)
        # Inner glowing discharge rails facing the center
        b.add_box((0.035, 0.28, 0.06), loc=(s * 0.14, -0.24, 0.0), rot_deg=(0, 0, s * -10), uv_key="glow_magenta", bevel=0.004)
        # Swept delta wings (wide, low, aggressive)
        b.add_box((0.36, 0.28, 0.07), loc=(s * 0.36, 0.10, -0.01), rot_deg=(0, s * 10, s * -26), uv_key="enemy_frame", bevel=0.012, taper_y=0.65)
        b.add_box((0.26, 0.05, 0.04), loc=(s * 0.38, 0.06, 0.03), rot_deg=(0, s * 10, s * -26), uv_key="glow_purple", bevel=0.003)
        # Low-profile sloped dorsal capacitor spines (parallel to hull, no tall spire)
        b.add_box((0.06, 0.30, 0.08), loc=(s * 0.12, 0.14, 0.15), rot_deg=(12, s * -18, 0), uv_key="dark_steel_deep", bevel=0.006)
        b.add_box((0.03, 0.20, 0.04), loc=(s * 0.12, 0.12, 0.18), rot_deg=(12, s * -18, 0), uv_key="glow_purple", bevel=0.003)
        # Rear twin vents
        b.add_box((0.10, 0.08, 0.08), loc=(s * 0.12, 0.37, 0.0), uv_key="glow_magenta", bevel=0.004)
    # Bottom hover repulsor
    b.add_cyl(0.16, 0.12, 0.05, segments=10, loc=(0, 0.06, -0.11), uv_key="glow_purple")
    return b.build_object(col)


def main():
    col = u.get_or_create_collection(COLLECTION_NAME)
    drones = [
        build_drone_mira_healer(col),
        build_drone_kira_flamer(col),
        build_drone_iris_cryo(col),
        build_drone_nova_shield(col),
        build_drone_volta_storm(col),
    ]

    os.makedirs(EXPORT_DIR, exist_ok=True)
    for obj in drones:
        fbx_path = os.path.join(EXPORT_DIR, f"{obj.name}.fbx")
        u.export_clean_fbx(obj, fbx_path)
        tris = sum(max(len(p.vertices) - 2, 1) for p in obj.data.polygons)
        print(f"[TS2] Exported {obj.name}.fbx ({tris} tris)")

    ref_name = "Enemy_HoverSkiff" if bpy.data.objects.get("Enemy_HoverSkiff") else "Hull_Standard"
    if bpy.data.objects.get(ref_name):
        u.render_comparison_preview(drones, ref_name, PREVIEW_PATH)
        print(f"[TS2] Preview saved: {PREVIEW_PATH}")


if __name__ == "__main__":
    main()