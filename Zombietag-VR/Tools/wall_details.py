# Small damage on the walls as real shapes, so it has depth in a headset (a painted line looks like a sticker).
# Used by blender_make_hospital.py. Every model has its origin on the wall surface and stands out toward -Y;
# LevelBuilder places them. VR only.
import math
import random

import bmesh
from mathutils import Vector


def surface(h, faces, mat):
    """Faces given as lists of (x, height, how far out of the wall), turned so they face the room."""
    bm = bmesh.new()
    for corners in faces:
        bm.faces.new([bm.verts.new((x, -out, z)) for x, z, out in corners])
    bm.normal_update()
    for face in bm.faces:
        if face.normal.y > 0:
            face.normal_flip()
    return h.mesh_object("detail", bm, mat)


def walk(r, start, angle, steps, length, wander):
    points = [Vector(start)]
    for _ in range(steps):
        angle += r.uniform(-wander, wander)
        points.append(points[-1] + Vector((math.sin(angle), math.cos(angle))) * length * r.uniform(0.7, 1.3))
    return points


def split(r, points, width):
    """A dark split with broken plaster standing up along both of its edges."""
    dark, lips = [], []
    rows = []
    for i, p in enumerate(points):
        along = points[min(i + 1, len(points) - 1)] - points[max(i - 1, 0)]
        side = Vector((-along.y, along.x)).normalized()
        taper = math.sin(math.pi * (i + 0.4) / (len(points) - 0.2))
        half = max(0.0006, width * taper * r.uniform(0.7, 1.2))
        row = []
        for s in (-1, 1):
            edge = p + side * s * half
            outer = p + side * s * (half + 0.006 + width * 1.6 * taper * r.uniform(0.4, 1.5))
            row.append(((edge.x, edge.y, 0.0015), (edge.x + side.x * s * 0.003, edge.y + side.y * s * 0.003,
                                                    0.003 + 0.011 * taper * r.uniform(0.4, 1.0)),
                        (outer.x, outer.y, 0.0005)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        dark.append((a[0][0], a[1][0], b[1][0], b[0][0]))
        for s in (0, 1):
            lips.append((a[s][0], a[s][1], b[s][1], b[s][0]))
            lips.append((a[s][1], a[s][2], b[s][2], b[s][1]))
    return dark, lips


def chip(r, x, z, size):
    """A loose piece of plaster, lifted on one side."""
    corners = []
    lift = r.uniform(0.006, 0.016)
    for k in range(5):
        a = 2 * math.pi * k / 5 + r.uniform(-0.3, 0.3)
        d = size * r.uniform(0.6, 1.2)
        corners.append((x + math.cos(a) * d, z + math.sin(a) * d, 0.002 + lift * max(0, math.cos(a))))
    return corners


def crack(h, name, seed):
    r = random.Random(seed)
    main = walk(r, (r.uniform(-0.15, 0.15), 0.42), math.pi + r.uniform(-0.4, 0.4), 11, 0.08, 0.7)
    dark, lips = split(r, main, 0.007)
    for _ in range(2):
        i = r.randrange(2, len(main) - 3)
        branch = walk(r, main[i], math.pi + r.choice((-1, 1)) * r.uniform(0.8, 1.4), 4, 0.06, 0.6)
        more_dark, more_lips = split(r, branch, 0.004)
        dark += more_dark
        lips += more_lips
    chips = [chip(r, p.x + r.uniform(-0.05, 0.05), p.y, r.uniform(0.012, 0.028)) for p in r.sample(main[1:-1], 4)]
    h.prop(name, [surface(h, dark, "CrackDark"), surface(h, lips + chips, "Plaster")])


def hole(h):
    """Plaster fallen off: bricks and mortar underneath, a thick broken edge around them."""
    r = random.Random(7)
    spokes = 18
    radius = [r.uniform(0.75, 1.15) for _ in range(spokes)]

    def ring(scale, out):
        return [(math.cos(a) * 0.23 * radius[k] * scale, math.sin(a) * 0.17 * radius[k] * scale, out)
                for k, a in enumerate(2 * math.pi * k / spokes for k in range(spokes))]

    foot, crest, outer = ring(0.93, 0.002), ring(1.02, 0.024), ring(1.3, 0.0005)
    mortar = [((0, 0, 0.002), foot[k], foot[(k + 1) % spokes]) for k in range(spokes)]
    rim = []
    for k in range(spokes):
        j = (k + 1) % spokes
        rim.append((foot[k], crest[k], crest[j], foot[j]))
        rim.append((crest[k], outer[k], outer[j], crest[j]))
    parts = [surface(h, mortar, "CrackDark"), surface(h, rim, "Plaster")]
    for row in range(-2, 3):
        for column in range(-2, 3):
            x, z = column * 0.105 + (0.052 if row % 2 else 0), row * 0.05
            if (x / 0.17) ** 2 + (z / 0.125) ** 2 > 1:
                continue
            out = r.uniform(0.006, 0.015)
            parts.append(h.box((0.095, out, 0.041), (x, -out / 2, z), "Brick", 0,
                               (0, r.uniform(-0.04, 0.04), 0)))
    h.prop("wall_hole", parts)


def flakes(h):
    """Paint curling off the wall."""
    r = random.Random(11)
    faces = []
    for _ in range(9):
        x, z = r.uniform(-0.22, 0.22), r.uniform(-0.22, 0.22)
        w, drop = r.uniform(0.025, 0.065), r.uniform(0.035, 0.085)
        lean = r.uniform(-0.02, 0.02)
        steps = [(0, 0.001), (0.45, 0.008), (0.8, 0.022), (1.0, 0.036)]
        for (t0, o0), (t1, o1) in zip(steps, steps[1:]):
            half0, half1 = w / 2 * (1 - 0.5 * t0), w / 2 * (1 - 0.5 * t1)
            faces.append(((x - half0 + lean * t0, z - drop * t0, o0), (x + half0 + lean * t0, z - drop * t0, o0),
                          (x + half1 + lean * t1, z - drop * t1 * 0.92, o1),
                          (x - half1 + lean * t1, z - drop * t1 * 0.92, o1)))
    h.prop("paint_flakes", [surface(h, faces, "Plaster")])


def broken_tile(h):
    """One wall tile (25 x 12.5 cm) smashed: its mortar bed and the pieces still hanging on."""
    w, t = 0.122, 0.059
    bed = [((-w, -t, 0.0015), (w, -t, 0.0015), (w, t, 0.0015), (-w, t, 0.0015))]
    shards = [
        ((-w, t, 0.009), (-0.02, t, 0.009), (-0.055, 0.012, 0.012), (-w, -0.01, 0.009)),
        ((w, -t, 0.009), (w, 0.016, 0.009), (0.06, -0.005, 0.017), (0.02, -t, 0.009)),
        ((-w, -t, 0.009), (-0.07, -t, 0.009), (-w, -0.032, 0.016)),
        ((0.03, t, 0.006), (w, t, 0.006), (0.085, 0.032, 0.02)),
        ((-0.02, 0.0, 0.004), (0.022, 0.018, 0.019), (0.012, -0.022, 0.008)),
    ]
    edges = []
    for shard in shards:  # their broken thickness, sloping down to the mortar
        cx = sum(c[0] for c in shard) / len(shard)
        cz = sum(c[1] for c in shard) / len(shard)
        low = [(x + (x - cx) * 0.08, z + (z - cz) * 0.08, 0.0015) for x, z, _ in shard]
        for k in range(len(shard)):
            j = (k + 1) % len(shard)
            edges.append((shard[k], low[k], low[j], shard[j]))
    h.prop("tile_broken", [surface(h, bed, "CrackDark"), surface(h, shards, "TileShard"), surface(h, edges, "Plaster")])


def make(h):
    for name, seed in (("crack_a", 3), ("crack_b", 8), ("crack_c", 21)):
        crack(h, name, seed)
    hole(h)
    flakes(h)
    broken_tile(h)
