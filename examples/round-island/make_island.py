"""Makes the ground of the Round Island in Assets/models/round_island/: its mesh (and collision), the two pictures that paint it, and its map (G).

  pip install numpy pillow
  python make_island.py

Change the numbers below, run it again, and the s&box editor compiles the model. A ground made in Blender works the same way: export it over
island.obj, with the material names of MATERIALS, and keep island.vmdl, whose collision is the same file.

The ground looks like the game's because it is drawn by the game's own shader, shaders/legacy_ground.shader: it mixes the four textures of the real island
(you ship none) as ground_splat.png says, in the colors of ground_color.png. Both are seen from above and laid flat on the mesh, so its texture
coordinates go from 0 to 1 over the whole model.
Meters, x forward, y left, z up. The sea is at z = 0: RoundIsland.server.csx raises the sea of its room to that height.
"""
import math
import os

import numpy as np
from PIL import Image

SHORE = 150.0        # radius where the beach meets the sea
FOOT = 200.0         # radius of the model: under the sea, out of sight
PLATEAU = (27.0, 9.0)          # the monument: radius, height
ROAD = (85.0, 5.0, 4.5)        # the round road: radius of its middle, half its width, height. 10 m wide as the game's, whose material it wears
BEACH = 20.0                   # meters of sand before the sea
HILLS = 1.9                    # height of the hills on both sides of the road. Bears stop at slopes over 12 degrees, the other animals over 15
PATHS = (0, 90, 180, 270)      # degrees: the dirt paths from the road up to the monument
AROUND = 180                   # slices of the circle

SIZE = 1024                    # pixels of a side of the pictures

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Assets", "models", "round_island")
HERE = "models/round_island"
MATERIALS = {"ground": HERE + "/ground.vmat", "road": "models/legacy/road/road.vmat"}     # name in island.obj -> material; the road's is the game's


# ---------------------------------------------------------------- the shape

def ease(a, b, r):
    t = np.clip((r - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def height(x, y):
    """The ground, in meters over the sea. Flat under the monument and the road: buildings and cars like it."""
    r, a = np.hypot(x, y), np.arctan2(y, x)
    road, half, level = ROAD
    inner, outer = road - half, road + half
    z = PLATEAU[1] + (level - PLATEAU[1]) * ease(PLATEAU[0], inner - 12, r)
    z = z + (1.2 - level) * ease(outer + 6, SHORE - BEACH + 8, r) - 1.2 * ease(SHORE - BEACH + 8, SHORE, r)
    z = z - 3.0 * ease(SHORE - 4, SHORE + 14, r) - 16.0 * ease(SHORE + 8, FOOT, r)
    bumps = 0.5 + 0.28 * np.sin(x / 11 + 1.3) * np.cos(y / 13) + 0.22 * np.sin((x + y) / 17 + 0.6) + 0.2 * np.sin(5 * a + 1)
    inside = ease(PLATEAU[0] + 2, PLATEAU[0] + 14, r) * (1 - ease(inner - 14, inner - 2, r))
    outside = ease(outer + 1, outer + 18, r) * (1 - ease(SHORE - BEACH - 22, SHORE - BEACH, r))
    for path in PATHS:      # no hill on a path
        along = np.cos(a - math.radians(path)) * r
        aside = np.abs(np.sin(a - math.radians(path)) * r)
        inside = inside * np.where(along > 0, ease(3, 10, aside), 1)
    return z + HILLS * bumps * (inside * 0.5 + outside)


def normal(x, y, e=0.25):
    n = np.array([height(x - e, y) - height(x + e, y), height(x, y - e) - height(x, y + e), 2 * e])
    return n / np.linalg.norm(n)


class Mesh:
    def __init__(self):
        self.v, self.uv, self.n, self.faces = [], [], [], {m: [] for m in MATERIALS}

    def point(self, x, y, uv, lift=0.0):
        self.v.append((x, y, float(height(x, y)) + lift))
        self.uv.append(uv)
        self.n.append(normal(x, y))
        return len(self.v) - 1

    def ring(self, r0, r1, material, uv, lift=0.0):
        """The ground between two circles. uv( x, y, slice, outside ): where its picture is read."""
        def edge(r, outside):
            angles = [2 * math.pi * k / AROUND for k in range(AROUND + 1)]
            return [self.point(r * math.cos(a), r * math.sin(a), uv(r * math.cos(a), r * math.sin(a), k, outside), lift) for k, a in enumerate(angles)]
        a, b = edge(r0, 0), edge(r1, 1)
        for k in range(AROUND):
            if r0 > 0:
                self.faces[material] += [(a[k], b[k], b[k + 1]), (a[k], b[k + 1], a[k + 1])]
            else:
                self.faces[material].append((a[k], b[k], b[k + 1]))

    def write(self, path):
        with open(path, "w", newline="\n") as f:
            f.write("# Round Island, made by make_island.py\n")
            # s&box reads an OBJ as Y up and turns (a, b, c) into (c, a, b): written as (y, z, x), the axes come back as they are here
            f.writelines(f"v {y:.3f} {z:.3f} {x:.3f}\n" for x, y, z in self.v)
            f.writelines(f"vt {u:.4f} {v:.4f}\n" for u, v in self.uv)
            f.writelines(f"vn {y:.3f} {z:.3f} {x:.3f}\n" for x, y, z in self.n)
            for material, faces in self.faces.items():
                f.write(f"usemtl {material}\n")
                f.writelines("f " + " ".join(f"{i + 1}/{i + 1}/{i + 1}" for i in t) + "\n" for t in faces)


def island():
    m = Mesh()
    road, half, _ = ROAD
    tiles = round(2 * math.pi * road / 14)      # the picture of the game's road is 14 m long
    edges = [0.0]
    while edges[-1] < FOOT:
        edges.append(min(FOOT, edges[-1] + (3.0 if edges[-1] < SHORE + 15 else 8.0)))
    for a, b in zip(edges, edges[1:]):
        m.ring(a, b, "ground", lambda x, y, k, outside: ((x + FOOT) / (2 * FOOT), (y + FOOT) / (2 * FOOT)))
    m.ring(road - half, road + half, "road", lambda x, y, k, outside: (outside, k / AROUND * tiles), 0.04)     # 4 cm over the ground
    m.write(os.path.join(OUT, "island.obj"))
    x, y = np.meshgrid(np.arange(-SHORE, SHORE), np.arange(-SHORE, SHORE))
    slope = np.degrees(np.arctan(np.hypot(*np.gradient(height(x, y)))))[np.hypot(x, y) < SHORE]
    print(f"island.obj: {sum(len(f) for f in m.faces.values())} triangles, {(slope > 12).mean() * 100:.1f} % of the land over 12 degrees, {slope.max():.0f} at most")


# ---------------------------------------------------------------- the paint: where each ground is, then its pictures

rng = np.random.default_rng(7)


def noise(power):
    """0 to 1, a value per pixel. power: 0 is sand, 2 is clouds."""
    f = np.maximum(np.hypot(*np.meshgrid(np.fft.fftfreq(SIZE) * SIZE, np.fft.fftfreq(SIZE) * SIZE)), 1)
    n = np.fft.ifft2(np.fft.fft2(rng.standard_normal((SIZE, SIZE))) / f ** power).real
    lo, hi = np.percentile(n, (1, 99))
    return np.clip((n - lo) / (hi - lo), 0, 1)


def grounds(x, y, clouds, spots):
    """How much of each ground there is at every point, 1 in all. Change this to paint your own map."""
    r, a = np.hypot(x, y), np.arctan2(y, x)
    ragged = (spots - 0.5) * 4        # meters: no edge is a clean line
    sand = ease(-3, 3, r - (SHORE - BEACH) + ragged * 1.5)
    dirt = 1 - ease(ROAD[1] - 0.5, ROAD[1] + 2, np.abs(r - ROAD[0]) + ragged)          # under the road and along it
    for path in PATHS:
        along, aside = np.cos(a - math.radians(path)) * r, np.abs(np.sin(a - math.radians(path)) * r)
        dirt = np.maximum(dirt, (1 - ease(1.2, 3, aside + ragged * 0.7)) * (along > 0) * (r < ROAD[0]))
    worn = (1 - ease(PLATEAU[0] - 9, PLATEAU[0] - 2, r + ragged * 2)) * ease(0.25, 0.6, clouds)      # the ground of the monument
    dirt = np.maximum(dirt, worn) * (1 - sand)
    grass, pale = 1 - sand - dirt, 0.15 + 0.7 * ease(0.45, 0.8, clouds)
    return {"rock": 0 * r, "grass": grass * (1 - pale), "pale grass": grass * pale, "dirt": dirt, "sand": sand}


def mix(parts, colors):
    return sum(parts[k][..., None] * np.array(c, float) for k, c in colors.items())


def save(picture, name):
    Image.fromarray(np.clip(picture + 0.5, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name), optimize=True)


def paint(clouds, spots):
    at = (np.arange(SIZE) + 0.5) / SIZE * 2 * FOOT - FOOT
    x, y = np.meshgrid(at, -at)       # the top row of a picture is the end of the mesh where y is the highest
    part = grounds(x, y, clouds, spots)
    # red: rock, green: grass, blue: pale grass, alpha: dirt. There is no sand among the four: it is dirt, made pale by the colors
    save(np.stack([part["rock"], part["grass"], part["pale grass"], part["dirt"] + part["sand"]], -1) * 255, "ground_splat.png")
    # the colors the game's own islands have: dark, because the light of the game is strong
    color = mix(part, {"rock": (62, 64, 61), "grass": (49, 46, 40), "pale grass": (49, 46, 40), "dirt": (50, 47, 41), "sand": (80, 82, 76)})
    save(color * (0.92 + 0.16 * spots[..., None]), "ground_color.png")
    with open(os.path.join(OUT, "ground.vmat"), "w", newline="\n") as f:
        f.write('"Layer0"\n{\n\t"shader"\t\t"shaders/legacy_ground.shader"\n'
                f'\t"LegacySplat"\t\t"{HERE}/ground_splat.png"\n'
                f'\t"LegacyWorldColor"\t\t"{HERE}/ground_color.png"\n'
                '\t"g_flLegacyNoContactShadows"\t\t"1"\n}\n')


def draw_map(clouds, spots):
    """What the players see with G: the island from above, lit from the top left. Its top is the world's -x, its right +y, as the game's maps."""
    at = (np.arange(SIZE) + 0.5) / SIZE * 2 * FOOT - FOOT
    y, x = np.meshgrid(at, at)
    clouds, spots = clouds[::-1].T, spots[::-1].T       # the noise of the ground, turned as this picture is
    r, part = np.hypot(x, y), grounds(x, y, clouds, spots)
    land = mix(part, {"rock": (156, 151, 141), "grass": (86, 112, 52), "pale grass": (124, 122, 72), "dirt": (122, 92, 64), "sand": (206, 188, 146)})
    bare = (ease(0.62, 0.72, spots) * (part["grass"] + part["pale grass"]) * 0.55)[..., None]                # earth that shows through the grass
    land = land * (1 - bare) + np.array((126, 96, 66)) * bare
    road = (1 - ease(2.6, 3.4, np.abs(r - ROAD[0])))[..., None]
    land = land * (1 - road) + np.array((88, 68, 50)) * road
    flat = np.clip(road[..., 0] + part["sand"] * 0.8, 0, 1)
    meters = 2 * FOOT / SIZE
    rough = [g * (1 - 0.85 * flat) for g in np.gradient(clouds * 7 + spots * 0.9, meters)]
    dx, dy = [g * 5 + n for g, n in zip(np.gradient(height(x, y), meters), rough)]       # relief made stronger and rougher, to be read from this far
    light = (0.5 * dx + 0.5 * dy + 0.7071) / np.sqrt(dx ** 2 + dy ** 2 + 1) / 0.7071
    land = land * np.clip(0.25 + 0.75 * light, 0.15, 1.15)[..., None]
    out = r - SHORE                   # meters from the beach
    sea = np.array((20, 32, 42)) + np.array((34, 60, 72)) * np.exp(-np.maximum(out, 0) / 5)[..., None]
    for k, line in enumerate((8, 17, 27, 38)):
        sea = sea + np.array((110, 140, 145)) * ((0.42 - 0.09 * k) * np.clip(1.2 - np.abs(out - line) / 0.4, 0, 1))[..., None]
    shore = ease(-0.4, 0.4, out)[..., None]
    save(land * (1 - shore) + sea * shore, "map.png")


# ---------------------------------------------------------------- the model: the mesh in inches, solid as it is drawn

VMDL = """<!-- kv3 encoding:text:version{e21c7f3c-8a33-41c5-9977-a76d3a32aa0d} format:modeldoc29:version{3cec427c-1b0e-4d48-a90a-0436f33a6041} -->
{
	rootNode = 
	{
		_class = "RootNode"
		children = 
		[
			{
				_class = "MaterialGroupList"
				children = 
				[
					{
						_class = "DefaultMaterialGroup"
						remaps = 
						[
%s
						]
						use_global_default = false
						global_default_material = "materials/default.vmat"
					},
				]
			},
			{
				_class = "RenderMeshList"
				children = 
				[
					{
						_class = "RenderMeshFile"
						name = "island"
						filename = "HERE/island.obj"
						import_scale = 39.37
					},
				]
			},
			{
				_class = "PhysicsShapeList"
				children = 
				[
					{
						_class = "PhysicsMeshFile"
						name = "collision"
						parent_bone = ""
						surface_prop = "dirt"
						collision_tags = "solid"
						filename = "HERE/island.obj"
						import_scale = 39.37
						maxMeshVertices = 0
						qemError = 0.0
					},
				]
			},
		]
		model_archetype = ""
		primary_associated_entity = ""
		anim_graph_name = ""
		base_model_name = ""
	}
}
"""


def model():
    remaps = "\n".join('\t\t\t\t\t\t\t{\n\t\t\t\t\t\t\t\tfrom = "%s.vmat"\n\t\t\t\t\t\t\t\tto = "%s"\n\t\t\t\t\t\t\t},' % m for m in MATERIALS.items())
    with open(os.path.join(OUT, "island.vmdl"), "w", newline="\n") as f:
        f.write((VMDL % remaps).replace("HERE", HERE))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    seen = noise(1.5), noise(1.1)
    island()
    paint(*seen)
    draw_map(*seen)
    model()
