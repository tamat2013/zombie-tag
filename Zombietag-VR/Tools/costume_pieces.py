# What the skins and outfits look like on the 3D characters (VR only: the regular game draws them flat). Used by
# blender_make_hospital.py, which writes them to costumes.blend on the same skeleton as the character, so Unity can put
# any piece on a character by its bones. Which skin wears what, and in which colors, is src/data/vrCostumes.ts.
#
# Colors are not decided here. SuitA and SuitB are cloth, SuitMetal is metal and SuitGlow glows: Unity tints them.
# `h` is blender_make_hospital (its shapes and materials), `ex` is character_extras.
import math

import bmesh
import bpy
from mathutils import Matrix, Vector

A, B, M, G = "SuitA", "SuitB", "SuitMetal", "SuitGlow"
DARK, IVORY = "Frame", "Tooth"

HEAD = ["Head"]
NECK = ["Chest", "Neck"]
CHEST = ["Chest"]
TORSO = ["Hips", "Spine", "Chest"]
HIPS = ["Hips"]

h = ex = None


def on(bones, *objects):
    return [(o, bones) for o in objects]


def tube(points, radius, mat, sides=6, spacing=0.03, caps=(0.6, 0.6)):
    """A round rod through the points; `radius` is one number or one per point."""
    radii = radius if isinstance(radius, (list, tuple)) else [radius] * len(points)
    return h.loft([(*p, r, r) for p, r in zip(points, radii)], mat, sides=sides, spacing=spacing, caps=caps)


def rings(rows, mat, sides=16, spacing=0.03, caps=(None, None), power=2.0):
    """Stacked ellipses: rows of (z, half width, half depth, y)."""
    return h.loft(h.vertical(rows), mat, sides=sides, spacing=spacing, power=power, caps=caps)


def hoop(center, rx, ry, thick, mat, plane="XY", sides=18, around=4):
    """A closed ring lying in a plane."""
    c = Vector(center)
    axes = {"XY": ((1, 0, 0), (0, 1, 0)), "XZ": ((1, 0, 0), (0, 0, 1)), "YZ": ((0, 1, 0), (0, 0, 1))}[plane]
    u, v = Vector(axes[0]), Vector(axes[1])
    out = u.cross(v)
    bm = bmesh.new()
    loops = []
    for i in range(sides):
        a = math.tau * i / sides
        spine = c + u * (math.cos(a) * rx) + v * (math.sin(a) * ry)
        radial = (u * math.cos(a) / max(rx, 1e-4) + v * math.sin(a) / max(ry, 1e-4)).normalized()
        loops.append([bm.verts.new(spine + radial * (math.cos(t) * thick) + out * (math.sin(t) * thick))
                      for t in (math.tau * k / around for k in range(around))])
    for i in range(sides):
        for k in range(around):
            bm.faces.new((loops[i][k], loops[(i + 1) % sides][k], loops[(i + 1) % sides][(k + 1) % around],
                          loops[i][(k + 1) % around]))
    return ex.from_bmesh(h, "hoop", bm, mat)


def slab(outline, thick, mat, at=(0, 0, 0), plane="XZ"):
    """A flat shape cut from a sheet: the outline is (across, up) points, seen from the front."""
    def point(u, v, d):
        if plane == "XZ":
            return Vector((u, d, v))
        if plane == "YZ":
            return Vector((d, u, v))
        return Vector((u, v, d))

    bm = bmesh.new()
    front = [bm.verts.new(point(u, v, -thick / 2) + Vector(at)) for u, v in outline]
    behind = [bm.verts.new(point(u, v, thick / 2) + Vector(at)) for u, v in outline]
    bm.faces.new(front)
    bm.faces.new(behind[::-1])
    n = len(outline)
    for i in range(n):
        bm.faces.new((front[i], behind[i], behind[(i + 1) % n], front[(i + 1) % n]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new("slab")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(h.material(mat))
    return h.link(bpy.data.objects.new("slab", me))


def disc(radius, thick, mat, at, sides=14, sy=1.0, plane="XZ"):
    return slab([(math.cos(a) * radius, math.sin(a) * radius * sy) for a in (math.tau * i / sides for i in range(sides))],
                thick, mat, at, plane)


def star(points, outer, inner, turn=math.pi / 2):
    return [(math.cos(turn + math.pi * i / points) * (inner if i % 2 else outer),
             math.sin(turn + math.pi * i / points) * (inner if i % 2 else outer)) for i in range(points * 2)]


def cone(base, tip, radius, mat, sides=6):
    base, tip = Vector(base), Vector(tip)
    bm = bmesh.new()
    axis = (tip - base).normalized()
    side = axis.orthogonal().normalized()
    other = axis.cross(side)
    ring = [bm.verts.new(base + (side * math.cos(a) + other * math.sin(a)) * radius)
            for a in (math.tau * k / sides for k in range(sides))]
    point = bm.verts.new(tip)
    for k in range(sides):
        bm.faces.new((ring[k], ring[(k + 1) % sides], point))
    bm.faces.new(ring[::-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return ex.from_bmesh(h, "cone", bm, mat)


def sheet(surface, nu, nv, outer, inner, thick=0.004):
    """Cloth with two sides: surface(u, v) -> (point, outward direction), u and v from 0 to 1."""
    out = []
    grid = [[surface(i / nu, j / nv) for i in range(nu + 1)] for j in range(nv + 1)]
    for mat, lift, flip in ((outer, thick / 2, False), (inner, -thick / 2, True)):
        bm = bmesh.new()
        verts = [[bm.verts.new(p + n * lift) for p, n in row] for row in grid]
        for j in range(nv):
            for i in range(nu):
                quad = (verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i])
                face = bm.faces.new(quad)
                face.normal_update()
                facing = face.normal.dot(grid[j][i][1])
                if (facing < 0) != flip:
                    face.normal_flip()
        for face in bm.faces:
            face.smooth = True
        me = bpy.data.meshes.new("sheet")
        bm.to_mesh(me)
        bm.free()
        me.materials.append(h.material(mat))
        out.append(h.link(bpy.data.objects.new("sheet", me)))
    return out


def place(objects, at, turn=(0, 0, 0), size=1.0):
    """Turns (degrees) and moves something that was built around the origin."""
    bpy.context.view_layer.update()
    m = (Matrix.Translation(Vector(at)) @ Matrix.Rotation(math.radians(turn[2]), 4, "Z")
         @ Matrix.Rotation(math.radians(turn[1]), 4, "Y") @ Matrix.Rotation(math.radians(turn[0]), 4, "X")
         @ Matrix.Scale(size, 4))
    for o in objects:
        o.data.transform(m @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
    return objects


# ---- where the body's surface is ---------------------------------------------------------------------

TORSO_ROWS = [(0.95, 0.152, 0.106, 0.002), (1.045, 0.147, 0.103, 0), (1.12, 0.134, 0.094, 0),
              (1.215, 0.150, 0.104, -0.002), (1.29, 0.166, 0.114, -0.006), (1.325, 0.173, 0.118, -0.007),
              (1.385, 0.192, 0.108, -0.002), (1.43, 0.190, 0.092, 0.003), (1.462, 0.150, 0.078, 0.004),
              (1.496, 0.082, 0.072, 0.002), (1.56, 0.060, 0.060, -0.003)]


def torso_at(z):
    rows = TORSO_ROWS
    z = max(rows[0][0], min(rows[-1][0], z))
    for p, q in zip(rows, rows[1:]):
        if p[0] <= z <= q[0]:
            t = (z - p[0]) / (q[0] - p[0])
            return [p[i] + (q[i] - p[i]) * t for i in (1, 2, 3)]
    return list(rows[-1][1:])


def surface(x, z, front=True, lift=0.012):
    """A point just off the torso; the usual lift clears a coat or a vest."""
    a, b, cy = torso_at(z)
    out = max(0.0, 1 - min(1.0, abs(x) / (a + lift)) ** 2.4) ** (1 / 2.4)
    return Vector((x, cy + (-1 if front else 1) * (b + lift) * out, z))


def on_chest(x, z, objects, lift=0.014):
    """Something built flat around the origin (facing -Y), laid on the chest."""
    return place(objects, surface(x, z, True, lift))


def around(z, lift, angle, tilt=0.0, phase=0.0):
    """A point on the ring around the torso at a height; angle 0 is the front."""
    z = z + tilt * math.sin(angle + phase)
    a, b, cy = torso_at(z)
    x, y = math.sin(angle), -math.cos(angle)
    k = (abs(x) ** 2.4 + abs(y) ** 2.4) ** (-1 / 2.4)
    return Vector((x * k * (a + lift), cy + y * k * (b + lift), z))


def skull_ring(z, grow=1.0, extra=0.006):
    """(half width, half depth, y) of the head at a height."""
    rows = h.HEAD_ROWS
    z = max(rows[0][0], min(rows[-1][0], z))
    for p, q in zip(rows, rows[1:]):
        if p[0] <= z <= q[0]:
            t = (z - p[0]) / (q[0] - p[0])
            a, b, y = [p[i] + (q[i] - p[i]) * t for i in (1, 2, 3)]
            return a * grow + extra, b * grow + extra, y


def face_y(tree, x, z, lift=0.003):
    hit = tree.ray_cast(Vector((x, -0.3, z)), Vector((0, 1, 0)), 0.4)[0]
    return (hit.y if hit is not None else -0.095) - lift


# ---- hats --------------------------------------------------------------------------------------------

def top_hat():
    brim = rings([(1.738, 0.122, 0.138, -0.004), (1.748, 0.126, 0.142, -0.004), (1.756, 0.095, 0.112, -0.004)], A, 18,
                 caps=(0.02, None))
    crown = rings([(1.750, 0.088, 0.104, -0.002), (1.830, 0.084, 0.100, 0.002), (1.905, 0.090, 0.108, 0.004)], A, 18,
                  0.05, (None, 0.06), 2.3)
    band = rings([(1.760, 0.092, 0.108, -0.002), (1.790, 0.090, 0.106, -0.001)], B, 18)
    return on(HEAD, brim, crown, band)


def crown_shape(z, rx, ry, y, mat, rows):
    return rings([(z + dz, rx * g, ry * g, y) for dz, g in rows], mat, 16, 0.025)


def cap():
    crown = h.loft(ex.skull(h, 1.12, 1.70) + [(0, 0.003, 1.802, 0.032, 0.038)], A, sides=16, spacing=0.025,
                   caps=(None, 0.3))
    brim = h.loft([(0, -0.096, 1.724, 0.068, 0.006), (0, -0.142, 1.716, 0.060, 0.005), (0, -0.176, 1.704, 0.032, 0.003)],
                  B, sides=12, spacing=0.02, power=2.6)
    button = h.ball(0.010, (0, 0.003, 1.810), B, (1, 1, 0.6), sides=8)
    badge = disc(0.018, 0.006, B, (0, -0.108, 1.752), 10)
    return on(HEAD, crown, brim, button, badge)


def crown():
    parts = [rings([(1.742, 0.087, 0.104, -0.003), (1.775, 0.089, 0.106, -0.003)], M, 20)]
    parts.append(hoop((0, -0.003, 1.744), 0.089, 0.106, 0.005, M, sides=20))
    for i in range(8):
        a = math.tau * i / 8
        x, y = math.sin(a), -math.cos(a)
        base = (x * 0.087, -0.003 + y * 0.104, 1.772)
        tip = (x * 0.100, -0.003 + y * 0.118, 1.822 if i % 2 == 0 else 1.808)
        parts.append(cone(base, tip, 0.020, M, 4))
        parts.append(h.ball(0.0065, tip, G, sides=8))
        if i % 2 == 0:
            parts.append(h.ball(0.009, (x * 0.092, -0.003 + y * 0.109, 1.759), G, (1, 1, 1.2), sides=8))
    return on(HEAD, *parts)


def helmet():
    dome = rings([(1.700, 0.112, 0.132, 0.002), (1.735, 0.111, 0.130, 0.002), (1.775, 0.098, 0.114, 0.002),
                  (1.808, 0.066, 0.078, 0.002), (1.822, 0.022, 0.026, 0.002)], A, 18, 0.025, (None, 0.4))
    lip = hoop((0, 0.002, 1.700), 0.114, 0.134, 0.006, B, sides=20)
    band = hoop((0, 0.002, 1.742), 0.110, 0.129, 0.004, B, sides=20)
    straps = [tube([(s * 0.100, -0.010, 1.700), (s * 0.082, -0.030, 1.630), (s * 0.040, -0.068, 1.590),
                    (0, -0.086, 1.580)], 0.0045, B, 4) for s in (1, -1)]
    return on(HEAD, dome, lip, band, *straps)


def fire_helmet():
    dome = rings([(1.712, 0.110, 0.130, 0.002), (1.750, 0.108, 0.126, 0.002), (1.795, 0.084, 0.098, 0.002),
                  (1.824, 0.040, 0.048, 0.002), (1.832, 0.010, 0.012, 0.002)], A, 18, 0.025, (None, 0.3))
    brim = rings([(1.700, 0.132, 0.160, 0.022), (1.714, 0.110, 0.130, 0.004)], A, 20, caps=(0.02, None))
    comb = tube([(0, -0.118, 1.745), (0, -0.075, 1.815), (0, 0.0, 1.846), (0, 0.080, 1.815), (0, 0.140, 1.720)],
                0.011, B, 6)
    shield = slab([(-0.028, -0.030), (0.028, -0.030), (0.032, 0.016), (0, 0.040), (-0.032, 0.016)], 0.008, M,
                  (0, -0.134, 1.760))
    return on(HEAD, dome, brim, comb, shield)


def grad_cap():
    skullcap = rings([(1.728, 0.090, 0.108, -0.002), (1.785, 0.082, 0.098, -0.002), (1.802, 0.050, 0.060, -0.002)], A,
                     16, caps=(None, 0.2))
    board = place([slab([(-0.125, -0.125), (0.125, -0.125), (0.125, 0.125), (-0.125, 0.125)], 0.012, A, plane="XY")],
                  (0, -0.002, 1.808), (0, 0, 45))[0]
    button = h.ball(0.012, (0, -0.002, 1.816), B, (1, 1, 0.5), sides=8)
    cord = tube([(0, -0.002, 1.818), (0.095, -0.040, 1.818), (0.145, -0.052, 1.800), (0.148, -0.054, 1.730)], 0.004, B, 5)
    tassel = cone((0.148, -0.054, 1.735), (0.150, -0.056, 1.685), 0.016, B, 8)
    return on(HEAD, skullcap, board, button, cord, tassel)


def wide_hat(rows, brim_rows, curl=0.0, band=True):
    brim = rings(brim_rows, A, 24, 0.03, (0.02, None))
    if curl:  # a cowboy's brim turns up at the sides
        for v in brim.data.vertices:
            v.co.z += curl * (abs(v.co.x) / 0.2) ** 3
    crown = rings(rows, A, 18, 0.025, (None, 0.15))
    parts = [brim, crown]
    if band:
        z, a, b, y = rows[0]
        parts.append(rings([(z + 0.010, a + 0.004, b + 0.004, y), (z + 0.036, a + 0.001, b + 0.001, y)], B, 18))
    return parts


def sun_hat():
    return on(HEAD, *wide_hat(
        [(1.742, 0.092, 0.108, -0.002), (1.790, 0.084, 0.098, -0.002), (1.815, 0.056, 0.066, -0.002)],
        [(1.724, 0.178, 0.192, -0.004), (1.736, 0.172, 0.186, -0.004), (1.750, 0.094, 0.110, -0.003)]))


def cowboy():
    parts = wide_hat(
        [(1.742, 0.092, 0.110, 0), (1.800, 0.082, 0.100, 0), (1.850, 0.070, 0.088, 0)],
        [(1.730, 0.190, 0.178, 0), (1.740, 0.186, 0.174, 0), (1.752, 0.096, 0.112, 0)], 0.045)
    parts.append(tube([(0, -0.062, 1.862), (0, 0, 1.850), (0, 0.062, 1.862)], 0.010, A, 6))
    return on(HEAD, *parts)


def chef_hat():
    band = rings([(1.736, 0.090, 0.108, -0.002), (1.800, 0.090, 0.106, -0.002)], A, 18)
    stripe = hoop((0, -0.002, 1.744), 0.092, 0.110, 0.0055, B, sides=20)
    puffs = [h.ball(0.062, (x, y, 1.845), A, (1, 1, 0.9), sides=12)
             for x, y in ((0, -0.052), (0.056, -0.006), (-0.056, -0.006), (0.028, 0.046), (-0.028, 0.046))]
    top = h.ball(0.072, (0, -0.002, 1.866), A, (1.05, 1.1, 0.85), sides=14)
    return on(HEAD, band, stripe, top, *puffs)


def wizard_hat():
    brim = rings([(1.728, 0.165, 0.178, -0.004), (1.740, 0.160, 0.172, -0.004), (1.752, 0.092, 0.110, -0.003)], A, 22,
                 caps=(0.02, None))
    point = h.loft([(0, -0.002, 1.745, 0.094, 0.112), (0, 0.004, 1.840, 0.062, 0.072), (0, 0.022, 1.920, 0.034, 0.038),
                    (0, 0.058, 1.972, 0.016, 0.018), (0, 0.104, 1.978, 0.003, 0.003)], A, sides=16, spacing=0.03,
                   caps=(None, 0.5))
    band = rings([(1.756, 0.095, 0.113, -0.002), (1.790, 0.083, 0.099, 0)], B, 18)
    stars = [slab(star(5, r, r * 0.45), 0.005, M, (x, y, z))
             for x, y, z, r in ((0, -0.112, 1.772, 0.022), (0.042, -0.064, 1.848, 0.014), (-0.024, -0.036, 1.908, 0.011))]
    return on(HEAD, brim, point, band, *stars)


def tricorn():
    crown_ = rings([(1.735, 0.092, 0.108, -0.002), (1.790, 0.084, 0.098, -0.002), (1.820, 0.052, 0.062, -0.002)], A, 18,
                   caps=(None, 0.3))

    # Three sides of the brim turned up, with a corner in front.
    def brim(u, v):
        a = math.tau * u
        corner = 0.5 + 0.5 * math.cos(3 * a)
        reach = 0.100 + v * (0.040 + 0.062 * corner)
        p = Vector((math.sin(a) * reach, -math.cos(a) * reach * 1.05, 1.742 + v * (0.075 * (1 - corner) + 0.006)))
        return p, Vector((0, 0, 1))

    flaps = sheet(brim, 30, 2, A, A, 0.007)
    edge = [brim(i / 30, 1.0)[0] for i in range(31)]
    trim = tube(edge, 0.0045, M, 4, caps=(None, None))
    skull_ = h.ball(0.018, (0, -0.118, 1.786), B, (1, 0.6, 1), sides=10)
    eyes = [h.ball(0.0045, (s * 0.007, -0.130, 1.789), DARK, sides=8) for s in (1, -1)]
    bones = [tube([(-0.030, -0.116, z0), (0.030, -0.116, z1)], 0.0042, B, 5) for z0, z1 in
             ((1.752, 1.776), (1.776, 1.752))]
    return on(HEAD, crown_, trim, skull_, *flaps, *eyes, *bones)


def nurse_cap():
    band = rings([(1.752, 0.084, 0.100, -0.002), (1.800, 0.092, 0.092, -0.010)], A, 18, caps=(None, 0.12), power=3.0)
    cross = [box_at((0.040, 0.008, 0.012), (0, -0.106, 1.778), B), box_at((0.012, 0.008, 0.040), (0, -0.106, 1.778), B)]
    return on(HEAD, band, *cross)


def box_at(size, at, mat, rot=(0, 0, 0), bevel=0.003):
    return h.box(size, at, mat, bevel, tuple(math.radians(r) for r in rot))


def mushroom():
    cap_ = rings([(1.752, 0.165, 0.168, 0), (1.775, 0.162, 0.165, 0), (1.830, 0.126, 0.130, 0),
                  (1.870, 0.070, 0.072, 0), (1.884, 0.020, 0.021, 0)], A, 22, 0.025, (0.1, 0.35))
    under = rings([(1.722, 0.090, 0.108, -0.002), (1.754, 0.100, 0.115, -0.002)], B, 18)
    spots = []
    for a, z, r, size in ((0.0, 1.835, 0.118, 0.028), (1.3, 1.800, 0.148, 0.024), (2.6, 1.845, 0.108, 0.020),
                          (3.8, 1.795, 0.150, 0.030), (5.0, 1.830, 0.123, 0.022), (0.7, 1.874, 0.058, 0.019)):
        spots.append(h.ball(size, (math.sin(a) * r, -math.cos(a) * r, z), B, (1, 1, 0.45), sides=10))
    return on(HEAD, cap_, under, *spots)


def frog():
    seat = (0, -0.004, 1.800)
    body_ = h.ball(0.066, seat, A, (1.15, 1.2, 0.72), sides=14)
    belly = h.ball(0.050, (0, -0.040, 1.790), B, (1.1, 0.8, 0.6), sides=12)
    parts = [body_, belly]
    for s in (1, -1):
        parts.append(h.ball(0.028, (s * 0.038, -0.050, 1.848), A, sides=10))
        parts.append(h.ball(0.018, (s * 0.040, -0.068, 1.852), B, sides=10))
        parts.append(h.ball(0.009, (s * 0.040, -0.084, 1.853), DARK, sides=8))
        parts.append(tube([(s * 0.052, 0.020, 1.790), (s * 0.115, -0.010, 1.768), (s * 0.095, -0.070, 1.756)],
                          [0.024, 0.017, 0.012], A, 8))
        for k in (-1, 0, 1):
            parts.append(h.ball(0.009, (s * (0.095 + k * 0.016), -0.082, 1.752), A, (1, 1.4, 0.6), sides=8))
    mouth = tube([(-0.040, -0.078, 1.800), (0, -0.085, 1.790), (0.040, -0.078, 1.800)], 0.0035, DARK, 4)
    return on(HEAD, mouth, *parts)


def octopus():
    dome = h.ball(0.105, (0, 0.006, 1.800), A, (1.1, 1.15, 0.92), sides=16)
    parts = [dome]
    for i in range(8):
        a = math.radians(48 + i * (264 / 7))
        x, y = math.sin(a), -math.cos(a)
        curl = 0.022 if i % 2 else -0.012
        points = [(x * 0.086, y * 0.092, 1.765), (x * 0.128, y * 0.140, 1.700), (x * 0.122, y * 0.136, 1.612),
                  (x * (0.140 + curl), y * (0.150 + curl), 1.540), (x * (0.165 + curl), y * (0.170 + curl), 1.560)]
        parts.append(tube(points, [0.030, 0.022, 0.017, 0.012, 0.005], A, 6, 0.04))
        parts.append(h.ball(0.010, (x * 0.140, y * 0.152, 1.660), B, (1, 1, 1.3), sides=6))
    for s in (1, -1):
        parts.append(h.ball(0.026, (s * 0.044, -0.104, 1.808), G, (1, 0.6, 1), sides=10))
        parts.append(h.ball(0.010, (s * 0.044, -0.121, 1.808), DARK, (0.6, 0.5, 1.3), sides=8))
    return on(HEAD, *parts)


def ghost_body(at, size, mat, eye):
    x, y, z = at
    keys = [(z, 0.062), (z + 0.035, 0.056), (z + 0.075, 0.052), (z + 0.110, 0.040), (z + 0.132, 0.014)]
    body_ = h.loft([(x, y, k, r * size, r * size) for k, r in keys], mat, sides=18, spacing=0.02, caps=(None, 0.5))
    for v in body_.data.vertices:  # a ragged hem
        if v.co.z < z + 0.008:
            a = math.atan2(v.co.x - x, v.co.y - y)
            v.co.z += 0.020 * math.sin(a * 6)
    parts = [body_]
    for s in (1, -1):
        parts.append(h.ball(0.010 * size, (x + s * 0.019 * size, y - 0.050 * size, z + 0.082), eye, (1, 0.5, 1.5), sides=8))
        parts.append(tube([(x + s * 0.048 * size, y, z + 0.060), (x + s * 0.092 * size, y - 0.015, z + 0.046)],
                          [0.016, 0.006], mat, 6))
    parts.append(h.ball(0.009 * size, (x, y - 0.054 * size, z + 0.048), eye, (1, 0.5, 1.4), sides=8))
    return parts


def ghost_hat():
    return on(HEAD, *ghost_body((0, 0, 1.775), 1.1, A, B))


def hood():
    def shape(u, v):
        # v: 0 at the shoulders, 1 over the top. The front stays open below the brow.
        z = 1.470 + v * 0.340
        open_ = 1.05 * (1 - h.step(0.70, 0.98, v))
        a = open_ + u * (math.tau - 2 * open_)
        grow = 1 - h.step(0.72, 1.0, v) * 0.88
        wide = 0.108 + (1 - h.step(0.0, 0.36, v)) * 0.092
        deep = 0.132 + (1 - h.step(0.0, 0.36, v)) * 0.020
        p = Vector((math.sin(a) * wide * grow, 0.008 - math.cos(a) * deep * grow, z + 0.016 * h.step(0.85, 1.0, v)))
        return p, Vector((math.sin(a), -math.cos(a), 0.8 * h.step(0.7, 1.0, v))).normalized()

    cloth = sheet(shape, 18, 12, A, B, 0.006)
    open_edge = [tube([shape(u, j / 12)[0] for j in range(13)], 0.0065, B, 5) for u in (0.0, 1.0)]
    return [(o, ["Head", "Neck", "Chest"]) for o in cloth + open_edge]


def banana_hat():
    # The head comes out of a peeled banana: a rounded top and three strips of peel hanging back and aside.
    top = h.loft([(0, 0.000, 1.718, 0.100, 0.118), (0, 0.004, 1.790, 0.086, 0.100), (0, 0.010, 1.860, 0.058, 0.064),
                  (0, 0.026, 1.915, 0.026, 0.028), (0, 0.044, 1.940, 0.012, 0.012)], A, sides=10, spacing=0.025,
                 caps=(None, 0.3), power=2.6)
    stem = tube([(0, 0.040, 1.930), (0, 0.062, 1.972)], 0.012, B, 6)
    parts = [top, stem]
    for a in (math.radians(95), math.radians(180), math.radians(265)):
        x, y = math.sin(a), -math.cos(a)
        strip = h.loft([(x * 0.092, y * 0.108, 1.760, 0.050, 0.010), (x * 0.150, y * 0.165, 1.720, 0.042, 0.008),
                        (x * 0.172, y * 0.190, 1.630, 0.028, 0.007), (x * 0.190, y * 0.205, 1.568, 0.006, 0.005)], A,
                       sides=8, spacing=0.03)
        parts.append(strip)
        parts.append(h.ball(0.008, (x * 0.190, y * 0.206, 1.565), B, sides=6))
    return on(HEAD, *parts)


def brain():
    parts = []
    for s in (1, -1):
        lobe = h.ball(0.074, (s * 0.043, 0.002, 1.760), A, (0.86, 1.32, 0.86), sides=14)
        parts.append(lobe)
        for k in range(5):  # folds
            y = -0.072 + k * 0.036
            lift = 0.060 * math.sqrt(max(0.05, 1 - (y / 0.098) ** 2))
            points = [(s * (0.012 + i * 0.017), y + 0.012 * math.sin(i * 2.4 + k), 1.760 + lift * math.cos(i * 0.36) + 0.004)
                      for i in range(5)]
            parts.append(tube(points, 0.0075, B, 5, 0.02))
    return on(HEAD, *parts)


def ninja_hood():
    head = h.head_mesh()

    def keep(c):
        return not (c.y < -0.04 and 1.648 < c.z < 1.690)

    wrap = ex.shell(h, head, keep, 0.0075, A)
    bpy.data.objects.remove(head)
    neck = rings([(1.500, 0.082, 0.074, 0.002), (1.560, 0.062, 0.060, -0.004), (1.600, 0.064, 0.074, -0.012)], A, 16)
    band = rings([(1.700, 0.092, 0.111, -0.004), (1.722, 0.090, 0.109, -0.003)], B, 18)
    knot = h.ball(0.020, (0, 0.108, 1.712), B, (1.2, 0.8, 0.9), sides=10)
    tails = [h.loft([(s * 0.008, 0.112, 1.708, 0.014, 0.004), (s * 0.045, 0.165, 1.668, 0.018, 0.004),
                     (s * 0.060, 0.200, 1.585, 0.012, 0.003)], B, sides=6, spacing=0.03) for s in (1, -1)]
    return on(HEAD, wrap, band, knot, *tails) + on(["Neck", "Head"], neck)


def robot_head():
    shell_ = box_at((0.196, 0.228, 0.236), (0, -0.004, 1.680), A, bevel=0.034)
    plate = box_at((0.162, 0.012, 0.122), (0, -0.120, 1.664), B, bevel=0.010)
    visor = box_at((0.132, 0.012, 0.030), (0, -0.126, 1.690), G, bevel=0.008)
    grill = [box_at((0.080, 0.008, 0.007), (0, -0.128, 1.628 + k * 0.014), M) for k in range(3)]
    ears = [h.cyl(0.034, 0.022, (s * 0.108, 0, 1.680), M, "X", 14) for s in (1, -1)]
    lights = [h.cyl(0.012, 0.008, (s * 0.122, 0, 1.680), G, "X", 10) for s in (1, -1)]
    mast = h.cyl(0.006, 0.062, (0.050, 0.030, 1.826), M, "Z", 8)
    tip = h.ball(0.014, (0.050, 0.030, 1.862), G, sides=10)
    seam = box_at((0.200, 0.232, 0.010), (0, -0.004, 1.752), B)
    neck = h.cyl(0.058, 0.070, (0, 0, 1.540), M, "Z", 14)
    return on(HEAD, shell_, plate, visor, mast, tip, seam, *grill, *ears, *lights) + on(["Neck"], neck)


def pumpkin_head():
    center = Vector((0, -0.004, 1.678))
    shell_ = h.ball(1.0, center, A, (1, 1, 1), sides=30)
    for v in shell_.data.vertices:
        a = math.atan2(v.co.x, v.co.y)
        rib = 1 - 0.075 * abs(math.sin(a * 6)) ** 0.6
        v.co = (v.co.x * 0.142 * rib, v.co.y * 0.150 * rib, v.co.z * 0.132 * (1 - 0.1 * (v.co.x ** 2 + v.co.y ** 2) * 0))
    parts = [shell_]
    front = -0.1495
    for s in (1, -1):
        parts.append(slab([(-0.028, -0.012), (0.028, -0.012), (0, 0.030)], 0.012, G, (s * 0.045, front, 1.700)))
    parts.append(slab([(-0.014, -0.008), (0.014, -0.008), (0, 0.014)], 0.012, G, (0, front - 0.002, 1.668)))
    parts.append(slab([(-0.072, 0.010), (-0.040, -0.002), (-0.022, 0.012), (0, -0.004), (0.022, 0.012), (0.040, -0.002),
                       (0.072, 0.010), (0.044, -0.034), (0.016, -0.018), (-0.008, -0.040), (-0.036, -0.020),
                       (-0.050, -0.030)], 0.014, G, (0, front + 0.006, 1.636)))
    parts.append(tube([(0, 0, 1.800), (0.004, 0.004, 1.840), (0.032, 0.010, 1.868)], [0.024, 0.016, 0.011], B, 8))
    parts.append(slab([(0, 0), (0.040, 0.014), (0.072, -0.004), (0.036, -0.020)], 0.005, B, (0.008, -0.010, 1.822)))
    return on(HEAD, *parts)


def space_helmet():
    def shape(u, v):
        # A rigid bubble open at the face.
        z = 1.540 + v * 0.292
        k = max(0.0, 1 - ((z - 1.682) / 0.152) ** 2) ** 0.5
        open_ = 1.12 * (1 - h.step(0.66, 0.84, v)) * h.step(0.06, 0.2, v)
        a = open_ + u * (math.tau - 2 * open_)
        r = max(0.020, 0.150 * k)
        p = Vector((math.sin(a) * r, -math.cos(a) * r * 1.05, z))
        return p, Vector((p.x, p.y, (z - 1.682))).normalized()

    shell_ = sheet(shape, 22, 12, A, B, 0.008)
    rim = [tube([shape(u, j / 24)[0] for j in range(3, 19)], 0.009, M, 6) for u in (0.0, 1.0)]
    collar = hoop((0, 0, 1.532), 0.096, 0.100, 0.020, M, sides=20, around=6)
    lamps = [box_at((0.024, 0.050, 0.040), (s * 0.150, -0.010, 1.700), B, bevel=0.008) for s in (1, -1)]
    antenna = tube([(0.140, 0.020, 1.730), (0.165, 0.030, 1.870)], 0.004, M, 5)
    return on(HEAD, antenna, *shell_, *rim, *lamps) + on(NECK, collar)


# ---- things on the head ------------------------------------------------------------------------------

def headphones():
    band = tube([(-0.098, 0.000, 1.680), (-0.090, 0.000, 1.766), (-0.052, 0.000, 1.806), (0, 0.000, 1.818),
                 (0.052, 0.000, 1.806), (0.090, 0.000, 1.766), (0.098, 0.000, 1.680)], 0.009, A, 8)
    cups = [h.cyl(0.036, 0.030, (s * 0.103, 0, 1.662), A, "X", 16) for s in (1, -1)]
    pads = [hoop((s * 0.088, 0, 1.662), 0.028, 0.028, 0.008, DARK, "YZ", 14, 6) for s in (1, -1)]
    caps_ = [h.cyl(0.022, 0.010, (s * 0.122, 0, 1.662), B, "X", 14) for s in (1, -1)]
    return on(HEAD, band, *cups, *pads, *caps_)


def horns():
    parts = []
    for s in (1, -1):
        points = [(s * 0.058, -0.030, 1.748), (s * 0.108, -0.032, 1.800), (s * 0.128, -0.016, 1.862),
                  (s * 0.108, 0.010, 1.912), (s * 0.078, 0.022, 1.936)]
        parts.append(tube(points, [0.028, 0.023, 0.017, 0.010, 0.002], A, 8, 0.022))
        for k in (1, 2):
            parts.append(hoop(points[k], 0.020 - k * 0.004, 0.020 - k * 0.004, 0.003, A, "XY", 10))
    return on(HEAD, *parts)


def wolf_ears():
    parts = []
    for s in (1, -1):
        outer = [(-0.036, 0), (0.036, 0), (0.030, 0.050), (0.004, 0.098), (-0.026, 0.046)]
        ear = slab([(u * s, v) for u, v in outer], 0.016, A)
        inner = slab([(u * s * 0.55, v * 0.62) for u, v in outer], 0.006, B, (0, -0.010, 0.010))
        parts += place([ear, inner], (s * 0.062, -0.006, 1.752), (0, s * 24, s * 12))
    tuft = [cone((s * 0.078, -0.030, 1.660), (s * 0.135, -0.040, 1.612), 0.022, A, 5) for s in (1, -1)]
    return on(HEAD, *parts, *tuft)


def grapes():
    parts = []
    spots = [(0, -0.020, 1.816), (0.046, -0.008, 1.806), (-0.046, -0.008, 1.806), (0.022, 0.034, 1.808),
             (-0.022, 0.034, 1.808), (0.020, -0.050, 1.798), (-0.024, -0.048, 1.798), (0, 0.006, 1.848),
             (0.034, 0.010, 1.838), (-0.032, 0.008, 1.840), (0.072, 0.018, 1.778), (-0.072, 0.018, 1.778)]
    for p in spots:
        parts.append(h.ball(0.027, p, A, sides=10))
    leaf = slab(star(5, 0.048, 0.026), 0.005, B, plane="XY")
    place([leaf], (0.040, 0.020, 1.868), (14, -18, 0))
    stem = tube([(0, 0.010, 1.862), (-0.012, 0.020, 1.902), (-0.034, 0.026, 1.916)], 0.006, B, 6)
    return on(HEAD, leaf, stem, *parts)


def flames():
    parts = []
    for i, (x, y, height, lean) in enumerate((
            (0, -0.026, 0.150, 0.010), (0.044, -0.006, 0.108, 0.030), (-0.046, 0.000, 0.116, -0.032),
            (0.022, 0.040, 0.118, 0.014), (-0.022, 0.044, 0.096, -0.016), (0.030, -0.052, 0.080, 0.024),
            (-0.034, -0.048, 0.072, -0.022))):
        points = [(x, y, 1.762), (x + lean * 0.2, y + 0.006, 1.762 + height * 0.35),
                  (x + lean * 1.2, y + 0.014, 1.762 + height * 0.68), (x + lean * 0.5, y + 0.024, 1.762 + height)]
        parts.append(tube(points, [0.020, 0.028 if i == 0 else 0.022, 0.012, 0.001], G, 6, 0.022))
    return on(HEAD, *parts)


def feather():
    shaft = [(0.092, -0.010, 1.710), (0.118, 0.012, 1.790), (0.140, 0.048, 1.862), (0.150, 0.092, 1.912)]
    vane = h.loft([(*shaft[0], 0.005, 0.002), (*shaft[1], 0.030, 0.003), (*shaft[2], 0.026, 0.003),
                   (*shaft[3], 0.004, 0.002)], A, sides=8, spacing=0.02)
    quill = tube([(p[0] + 0.004, p[1], p[2]) for p in shaft], 0.003, B, 4)
    clasp = h.ball(0.014, shaft[0], B, sides=8)
    return on(HEAD, vane, quill, clasp)


def flower_at(center, size):
    x, y, z = center
    petals = [h.ball(0.018 * size, (x + math.cos(a) * 0.022 * size, y, z + math.sin(a) * 0.022 * size), A,
                     (1, 0.42, 1), sides=10) for a in (math.tau * i / 6 + 0.3 for i in range(6))]
    return petals + [h.ball(0.013 * size, (x, y - 0.008 * size, z), B, sides=10)]


def flower():
    parts = place(flower_at((0, 0, 0), 1.2), (0.090, -0.050, 1.728), (0, 0, 52))
    leaf = slab([(0, 0), (0.024, 0.014), (0.054, 0), (0.024, -0.012)], 0.004, B)
    place([leaf], (0.086, -0.036, 1.704), (0, 28, 62))
    return on(HEAD, leaf, *parts)


def star_clip():
    outer = slab(star(5, 0.040, 0.017), 0.012, M)
    inner = slab(star(5, 0.020, 0.009), 0.006, G, (0, -0.008, 0))
    place([outer, inner], (0.085, -0.062, 1.745), (-10, 12, 48))
    return on(HEAD, outer, inner)


def bow_at(at, size, turn=(0, 0, 0)):
    parts = [slab([(0, 0), (s * 0.062, 0.034), (s * 0.052, 0), (s * 0.062, -0.034)], 0.016, A) for s in (1, -1)]
    parts += [slab([(0, 0), (s * 0.026, -0.058), (s * 0.044, -0.046)], 0.008, B) for s in (1, -1)]
    parts.append(h.ball(0.016, (0, -0.004, 0), B, (1, 0.8, 1), sides=10))
    return place(parts, at, turn, size)


def head_bow():
    return on(HEAD, *bow_at((0.052, -0.026, 1.800), 1.1, (-8, 24, 14)))


def bone_shape(a, b, radius, mat):
    a, b = Vector(a), Vector(b)
    axis = (b - a).normalized()
    side = axis.orthogonal().normalized()
    parts = [tube([a, b], radius, mat, 8)]
    for end in (a, b):
        for s in (1, -1):
            parts.append(h.ball(radius * 1.55, end + side * (s * radius * 1.2), mat, sides=8))
    return parts


def bone():
    return on(HEAD, *bone_shape((-0.090, -0.012, 1.808), (0.090, -0.012, 1.808), 0.013, A))


def skull_shape(at, size, mat):
    x, y, z = at
    parts = [h.ball(0.052 * size, (x, y, z), mat, (1, 1.05, 0.95), sides=14),
             box_at((0.050 * size, 0.040 * size, 0.030 * size), (x, y - 0.020 * size, z - 0.046 * size), mat,
                    bevel=0.008)]
    for s in (1, -1):
        parts.append(h.ball(0.015 * size, (x + s * 0.020 * size, y - 0.047 * size, z - 0.004 * size), DARK,
                            (1, 0.6, 1), sides=10))
    parts.append(cone((x, y - 0.052 * size, z - 0.030 * size), (x, y - 0.052 * size, z - 0.014 * size), 0.007 * size, DARK, 4))
    for k in (-1, 0, 1):
        parts.append(box_at((0.003 * size, 0.006 * size, 0.022 * size), (x + k * 0.012 * size, y - 0.040 * size,
                            z - 0.050 * size), DARK, bevel=0.0005))
    return parts


def skull():
    return on(HEAD, *skull_shape((0, -0.020, 1.828), 1.1, A))


def unicorn():
    base, tip = Vector((0, -0.072, 1.758)), Vector((0, -0.142, 1.928))
    parts = [cone(base, tip, 0.024, A, 10)]
    for k in range(5):
        t = 0.1 + k * 0.17
        p = base.lerp(tip, t)
        parts.append(hoop(p, 0.024 * (1 - t) + 0.001, 0.024 * (1 - t) + 0.001, 0.0035, B, "XY", 12))
    return on(HEAD, *parts)


def clover():
    parts = []
    for a in (45, 135, 225, 315):
        heart = [(0, 0), (0.022, 0.010), (0.028, 0.028), (0.016, 0.040), (0, 0.032), (-0.016, 0.040), (-0.028, 0.028),
                 (-0.022, 0.010)]
        leaf = slab(heart, 0.007, A)
        parts += place([leaf], (0, 0, 0), (0, a, 0))
    parts.append(tube([(0, 0, 0), (0.008, 0, -0.050)], 0.004, B, 5))
    parts.append(h.ball(0.008, (0, -0.005, 0), B, sides=8))
    return on(HEAD, *place(parts, (0.060, -0.060, 1.808), (-12, 14, 28)))


def antennae():
    parts = [rings([(1.752, 0.082, 0.098, -0.001), (1.772, 0.066, 0.080, 0)], A, 18)]
    for s in (1, -1):
        parts.append(tube([(s * 0.040, -0.010, 1.765), (s * 0.066, -0.016, 1.842), (s * 0.104, -0.030, 1.892)], 0.006,
                          A, 6))
        parts.append(h.ball(0.028, (s * 0.108, -0.032, 1.898), G, sides=12))
        parts.append(h.ball(0.010, (s * 0.108, -0.056, 1.898), DARK, (1, 0.6, 1.3), sides=8))
    return on(HEAD, *parts)


def rainbow():
    parts = []
    for i, mat in enumerate(("Red", "Hazard", A, B, G)):
        r = 0.150 - i * 0.012
        points = [(math.cos(a) * r, 0.014, 1.742 + math.sin(a) * r) for a in (math.pi * k / 12 for k in range(13))]
        parts.append(tube(points, 0.0065, mat, 5))
    clouds = [h.ball(0.030, (s * x, 0.014, z), IVORY, (1, 0.8, 0.85), sides=10)
              for s in (1, -1) for x, z in ((0.128, 1.742), (0.152, 1.736), (0.106, 1.734))]
    return on(HEAD, *parts, *clouds)


def cloud():
    return on(HEAD, *[h.ball(r, (x, y, z), A if z > 1.86 else B, (1, 0.95, 0.8), sides=12) for x, y, z, r in (
        (0, 0, 1.876, 0.062), (0.064, 0.006, 1.860, 0.046), (-0.064, 0.006, 1.862, 0.048), (0.106, 0.004, 1.848, 0.028),
        (-0.108, 0.004, 1.848, 0.030), (0.030, -0.030, 1.856, 0.040), (-0.030, 0.030, 1.858, 0.042))])


def leaf():
    stem = tube([(0, 0.004, 1.774), (0.002, 0.006, 1.812), (0.018, 0.010, 1.838)], [0.010, 0.007, 0.005], B, 6)
    shape = [(0, 0), (0.030, 0.026), (0.070, 0.024), (0.104, 0), (0.070, -0.022), (0.030, -0.024)]
    leaf_ = slab(shape, 0.005, A, plane="XY")
    place([leaf_], (0.008, 0.006, 1.806), (0, -22, 14))
    vein = tube([(0.012, 0.007, 1.813), (0.096, 0.028, 1.843)], 0.0022, B, 4)
    return on(HEAD, stem, leaf_, vein)


def icicles():
    parts = [rings([(1.746, 0.084, 0.100, -0.002), (1.770, 0.074, 0.088, -0.001)], A, 16)]
    for i in range(10):
        a = math.tau * i / 10
        x, y = math.sin(a), -math.cos(a)
        base = (x * 0.076, y * 0.092, 1.762)
        tall = 0.100 if i % 2 == 0 else 0.062
        parts.append(cone(base, (x * 0.100, y * 0.118, 1.762 + tall), 0.017, G if i % 3 == 0 else A, 5))
    parts += [cone((s * 0.080, -0.040, 1.740), (s * 0.084, -0.046, 1.682), 0.010, A, 5) for s in (1, -1)]
    return on(HEAD, *parts)


def headband():
    band = rings([(1.712, 0.093, 0.112, -0.005), (1.742, 0.088, 0.107, -0.003)], A, 20)
    line = rings([(1.723, 0.0945, 0.1135, -0.005), (1.731, 0.0935, 0.1125, -0.004)], B, 20)
    knot = h.ball(0.015, (0.030, 0.106, 1.724), A, sides=8)
    tails = [h.loft([(0.030, 0.108, 1.722, 0.010, 0.003), (0.030 + k, 0.140, 1.680, 0.014, 0.003),
                     (0.030 + k * 1.6, 0.146, 1.618, 0.010, 0.003)], B, sides=6, spacing=0.03) for k in (0.016, -0.022)]
    return on(HEAD, band, line, knot, *tails)


def cactus_plant(base, size, mat, bloom):
    x, y, z = base
    s = size
    parts = [tube([(x, y, z), (x, y, z + 0.105 * s)], 0.028 * s, mat, 8, caps=(0.2, 1.0))]
    for side, low in ((1, 0.036), (-1, 0.056)):
        parts.append(tube([(x, y, z + low * s), (x + side * 0.050 * s, y, z + (low + 0.004) * s),
                           (x + side * 0.056 * s, y, z + (low + 0.050) * s)], 0.015 * s, mat, 8, 0.02))
    parts += [h.ball(0.012 * s, (x + math.cos(a) * 0.011 * s, y + math.sin(a) * 0.011 * s, z + 0.136 * s), bloom,
                     (1, 1, 0.6), sides=8) for a in (math.tau * i / 5 for i in range(5))]
    for i in range(14):
        a = i * 2.4
        zz = z + (0.015 + (i % 7) * 0.013) * s
        p = Vector((x + math.sin(a) * 0.027 * s, y - math.cos(a) * 0.027 * s, zz))
        parts.append(cone(p, p + Vector((math.sin(a) * 0.016 * s, -math.cos(a) * 0.016 * s, 0.004)), 0.0028 * s, IVORY, 3))
    return parts


def cactus():
    return on(HEAD, *cactus_plant((0, 0, 1.768), 1.15, A, B))


# ---- face --------------------------------------------------------------------------------------------

def shades():
    parts = []
    for s in (1, -1):
        lens = [(-0.026, 0.012), (0.026, 0.012), (0.024, -0.008), (0.010, -0.018), (-0.012, -0.018), (-0.024, -0.008)]
        parts.append(slab(lens, 0.006, DARK, (s * 0.033, -0.108, 1.668)))
        parts.append(tube([(s * 0.056, -0.107, 1.678), (s * 0.082, -0.070, 1.678), (s * 0.090, 0.010, 1.676),
                           (s * 0.086, 0.030, 1.656)], 0.0028, DARK, 4))
    parts.append(tube([(-0.010, -0.112, 1.678), (0, -0.115, 1.681), (0.010, -0.112, 1.678)], 0.003, DARK, 4))
    return on(HEAD, *parts)


def strap(z, mat, thick=0.0075):
    a, b, y = skull_ring(z, 1.02, 0.008)
    return hoop((0, y, z), a, b, thick, mat, "XY", 20)


def goggles():
    parts = [strap(1.676, A)]
    for s in (1, -1):
        parts.append(hoop((s * 0.034, -0.112, 1.670), 0.027, 0.023, 0.0065, M, "XZ", 14, 6))
        parts.append(disc(0.025, 0.006, G, (s * 0.034, -0.112, 1.670), 14, 0.85))
    parts.append(tube([(-0.010, -0.114, 1.672), (0.010, -0.114, 1.672)], 0.006, A, 6))
    return on(HEAD, *parts)


def snorkel():
    mask = slab([(-0.066, 0.028), (0.066, 0.028), (0.068, -0.006), (0.040, -0.030), (0.012, -0.020), (0, -0.006),
                 (-0.012, -0.020), (-0.040, -0.030), (-0.068, -0.006)], 0.010, G, (0, -0.118, 1.668))
    outline = [(-0.070, 0.032), (0.070, 0.032), (0.072, -0.008), (0.042, -0.036), (0.012, -0.026), (0, -0.012),
               (-0.012, -0.026), (-0.042, -0.036), (-0.072, -0.008)]
    frame = tube([(u, -0.114, 1.668 + v) for u, v in outline + outline[:1]], 0.007, A, 6)
    pipe = tube([(-0.006, -0.108, 1.606), (-0.062, -0.100, 1.610), (-0.100, -0.040, 1.660), (-0.108, 0.000, 1.760),
                 (-0.108, 0.006, 1.880)], 0.012, A, 8)
    top = tube([(-0.108, 0.006, 1.866), (-0.108, 0.006, 1.904)], 0.015, B, 8, caps=(0.2, 0.2))
    mouth = box_at((0.032, 0.020, 0.018), (0, -0.106, 1.606), B, bevel=0.006)
    return on(HEAD, mask, frame, pipe, top, mouth, strap(1.676, B))


def eye_patch():
    patch = disc(0.024, 0.008, DARK, (0.033, -0.108, 1.668), 12, 0.9)
    a, b, y = skull_ring(1.69, 1.02, 0.007)
    band = [tube([(0.052, -0.103, 1.680), (a * 0.98, -0.040, 1.700), (a, 0.030, 1.712), (0.040, y + b, 1.718),
                  (-0.040, y + b, 1.716), (-a, 0.020, 1.710), (-0.070, -0.076, 1.704), (0.012, -0.108, 1.682)],
                 0.0035, DARK, 4)]
    return on(HEAD, patch, *band)


def half_mask():
    tree = ex.tree_of(h_head())

    def point(x, z):
        return Vector((x, face_y(tree, x, z, 0.006), z))

    def shape(u, v):
        x = -0.004 + u * 0.080
        z = 1.622 + v * (0.098 - 0.040 * u * u) + 0.016 * u
        return point(x, z), Vector((x * 4, -1, 0)).normalized()

    cloth = sheet(shape, 12, 10, A, A, 0.003)
    eye = hoop(point(0.031, 1.668) + Vector((0, -0.004, 0)), 0.015, 0.008, 0.0026, DARK, "XZ", 14)
    hole = disc(0.0135, 0.002, DARK, point(0.031, 1.668) + Vector((0, -0.0028, 0)), 14, 0.55)
    glint = h.ball(0.0032, point(0.031, 1.668) + Vector((0, -0.005, 0)), IVORY, sides=6)
    return on(HEAD, eye, hole, glint, *cloth)


_head = []


def h_head():
    """A head to lay things on; made once and removed at the end."""
    if not _head:
        _head.append(h.head_mesh())
        bpy.context.view_layer.update()
    return _head[0]


def visor():
    band = tube([(-0.092, -0.010, 1.674), (-0.078, -0.082, 1.672), (-0.040, -0.112, 1.670), (0, -0.118, 1.670),
                 (0.040, -0.112, 1.670), (0.078, -0.082, 1.672), (0.092, -0.010, 1.674)], 0.016, M, 8, 0.02)
    glow = tube([(-0.070, -0.100, 1.670), (-0.036, -0.128, 1.669), (0, -0.134, 1.669), (0.036, -0.128, 1.669),
                 (0.070, -0.100, 1.670)], 0.0068, G, 6, 0.016)
    pods = [h.cyl(0.022, 0.020, (s * 0.096, -0.004, 1.674), M, "X", 12) for s in (1, -1)]
    return on(HEAD, band, glow, *pods, strap(1.676, M, 0.005))


def monocle():
    parts = [hoop((-0.033, -0.108, 1.668), 0.022, 0.022, 0.005, M, "XZ", 16, 6),
             disc(0.020, 0.004, G, (-0.033, -0.107, 1.668), 16),
             disc(0.008, 0.003, DARK, (-0.033, -0.1105, 1.668), 10),
             tube([(-0.052, -0.104, 1.680), (-0.082, -0.060, 1.692), (-0.092, 0.000, 1.700)], 0.003, M, 4)]
    return on(HEAD, *parts)


def brows_angry():
    tree = ex.tree_of(h_head())
    parts = []
    for s in (1, -1):
        points = [(s * x, face_y(tree, x, z, 0.003), z) for x, z in ((0.010, 1.6765), (0.030, 1.6855), (0.052, 1.6900))]
        parts.append(tube(points, [0.0036, 0.0052, 0.0022], DARK, 6, 0.01))
    return on(HEAD, *parts)


def lids():
    """Heavy upper lids for a sleepy look; they take the skin's color."""
    parts = []
    for s in (1, -1):
        center = Vector((s * h.EYE_X, h.EYE_Y, h.EYE_Z))

        def shape(u, v):
            across = -1.15 + u * 2.3
            up = 0.02 + v * 0.75
            r = h.EYE_R + 0.0016
            n = Vector((math.sin(across) * math.cos(up), -math.cos(across) * math.cos(up), math.sin(up)))
            return center + n * r, n

        parts += sheet(shape, 8, 3, "Skin", "Skin", 0.0012)
        parts.append(tube([shape(i / 8, 0)[0] for i in range(9)], 0.0011, DARK, 4, 0.006))
    return on(HEAD, *parts)


def surgical_mask():
    tree = ex.tree_of(h_head())

    def shape(u, v):
        x = -0.064 + u * 0.128
        z = 1.578 + v * 0.066
        pleat = 0.004 * math.sin(v * math.pi * 5) ** 2
        bulge = 0.012 * max(0.0, 1 - (x / 0.064) ** 2)
        y = min(face_y(tree, x, z, 0.004), -0.098 - bulge) if abs(x) < 0.040 else face_y(tree, x, z, 0.008)
        return Vector((x, y - pleat, z)), Vector((x * 4, -1, 0)).normalized()

    cloth = sheet(shape, 10, 10, A, A, 0.003)
    loops = [tube([(s * 0.062, shape(0 if s < 0 else 1, v)[0].y, 1.578 + v * 0.066), (s * 0.090, -0.020, z),
                   (s * 0.086, 0.012, z2)], 0.0022, IVORY, 4)
             for s in (1, -1) for v, z, z2 in ((1.0, 1.668, 1.676), (0.0, 1.618, 1.648))]
    return on(HEAD, *cloth, *loops)


def fangs():
    tree = ex.tree_of(h_head())
    parts = []
    for s in (1, -1):
        y = face_y(tree, 0.011, 1.611, 0.003)
        parts.append(cone((s * 0.011, y, 1.6125), (s * 0.012, y - 0.002, 1.590), 0.0042, IVORY, 6))
    return on(HEAD, *parts)


def snout():
    muzzle = h.loft([(0, -0.072, 1.628, 0.050, 0.044), (0, -0.112, 1.626, 0.038, 0.030), (0, -0.146, 1.628, 0.026, 0.021),
                     (0, -0.164, 1.630, 0.012, 0.012)], A, sides=14, spacing=0.016, caps=(None, 0.4))
    nose = h.ball(0.017, (0, -0.166, 1.642), B, (1.2, 0.9, 0.9), sides=12)
    jaw = h.loft([(0, -0.070, 1.590, 0.036, 0.014), (0, -0.112, 1.586, 0.028, 0.010), (0, -0.140, 1.590, 0.014, 0.007)],
                 B, sides=10, spacing=0.018)
    teeth = [cone((s * x, y, 1.610), (s * x, y - 0.002, 1.590 if long else 1.598), 0.0045, IVORY, 5)
             for s in (1, -1) for x, y, long in ((0.017, -0.136, True), (0.006, -0.150, False))]
    return on(HEAD, muzzle, nose, jaw, *teeth)


def plague_beak():
    beak = h.loft([(0, -0.070, 1.648, 0.056, 0.050), (0, -0.130, 1.636, 0.036, 0.036), (0, -0.190, 1.606, 0.022, 0.022),
                   (0, -0.236, 1.562, 0.008, 0.008), (0, -0.250, 1.536, 0.002, 0.002)], A, sides=12, spacing=0.022)
    hood_ = ex.shell(h, h_head(), lambda c: c.z > 1.592 or c.y < -0.03, 0.006, B)
    parts = [beak, hood_]
    for s in (1, -1):
        parts.append(hoop((s * 0.036, -0.112, 1.676), 0.022, 0.022, 0.0065, M, "XZ", 14, 6))
        parts.append(disc(0.020, 0.006, G, (s * 0.036, -0.110, 1.676), 14))
    for k in range(4):
        parts.append(h.ball(0.004, (0, -0.108 - k * 0.026, 1.682 - 0.004 - k * 0.016 - 0.004 * k), M, sides=6))
    parts.append(strap(1.660, M, 0.004))
    return on(HEAD, *parts)


# ---- neck and chest ----------------------------------------------------------------------------------

def scarf():
    wraps = [hoop((0, -0.003, z), r, r * 0.98, 0.021, mat, "XY", 18, 6)
             for z, r, mat in ((1.506, 0.084, A), (1.538, 0.072, B))]
    tail = h.loft([(0.040, -0.098, 1.505, 0.034, 0.012), (0.052, -0.136, 1.420, 0.036, 0.009),
                   (0.058, -0.138, 1.320, 0.038, 0.008), (0.062, -0.130, 1.235, 0.040, 0.007)], A, sides=10, spacing=0.03,
                  power=3.0)
    stripes = [box_at((0.078, 0.021, 0.013), (0.061, -0.131, z), B) for z in (1.268, 1.248)]
    fringe = [tube([(0.062 + k * 0.016, -0.130, 1.234), (0.062 + k * 0.017, -0.130, 1.204)], 0.0035, B, 4)
              for k in (-2, -1, 0, 1, 2)]
    return on(NECK, *wraps) + on(CHEST, tail, *stripes, *fringe)


def bow_tie():
    parts = bow_at((0, -0.100, 1.492), 0.78)
    collar = hoop((0, -0.003, 1.514), 0.078, 0.076, 0.007, B, "XY", 18)
    return on(CHEST, *parts) + on(NECK, collar)


def stethoscope():
    left = tube([(0.052, -0.040, 1.532), (0.074, -0.104, 1.470), (0.062, -0.136, 1.380), (0.034, -0.140, 1.310),
                 (0, -0.140, 1.290)], 0.0062, A, 6)
    right = tube([(-0.052, -0.040, 1.532), (-0.074, -0.104, 1.470), (-0.062, -0.136, 1.380), (-0.034, -0.140, 1.310),
                  (0, -0.140, 1.290)], 0.0062, A, 6)
    stem = tube([(0, -0.140, 1.290), (0.016, -0.136, 1.230), (0.044, -0.132, 1.190)], 0.0062, A, 6)
    bell = h.cyl(0.026, 0.014, (0.050, -0.136, 1.172), M, "Y", 16)
    face = h.cyl(0.018, 0.006, (0.050, -0.145, 1.172), A, "Y", 14)
    behind = tube([(0.052, -0.040, 1.532), (0.048, 0.045, 1.530), (0, 0.068, 1.526), (-0.048, 0.045, 1.530),
                   (-0.052, -0.040, 1.532)], 0.0062, M, 6)
    return on(TORSO, left, right, stem, bell, face) + on(NECK, behind)


def necklace():
    cord_points = [(math.sin(a) * (0.082 + 0.036 * max(0, math.cos(a))), -math.cos(a) * (0.074 + 0.048 * max(0, math.cos(a))),
                    1.512 - 0.106 * max(0.0, math.cos(a)) ** 3) for a in (math.tau * i / 24 for i in range(25))]
    parts = [tube(cord_points, 0.0045, DARK, 4, 0.04)]
    for i in (-5, -3, -1, 1, 3, 5):
        a = math.tau * i / 40
        p = Vector((math.sin(a) * 0.110, -math.cos(a) * 0.122 - 0.006, 1.512 - 0.106 * math.cos(a) ** 3 - 0.004))
        parts.append(cone(p, p + Vector((0, -0.006, -0.046 if abs(i) < 3 else -0.034)), 0.0095, A, 6))
    return on(TORSO, *parts)


def high_collar():
    def shape(u, v):
        a = 0.85 + u * (math.tau - 1.7)
        flare = 0.092 + v * 0.060
        tall = 0.050 + 0.105 * (0.5 - 0.5 * math.cos(a)) ** 0.7
        p = Vector((math.sin(a) * flare, 0.004 - math.cos(a) * flare * 0.92, 1.468 + v * tall))
        return p, Vector((math.sin(a), -math.cos(a), -0.3)).normalized()

    return on(["Chest"], *sheet(shape, 20, 4, A, B, 0.007))


def medal():
    parts = [slab([(-0.022, 0.050), (-0.004, 0.050), (0.012, 0), (-0.008, 0)], 0.005, A),
             slab([(0.004, 0.050), (0.022, 0.050), (0.008, 0), (-0.012, 0)], 0.005, A, (0, -0.002, 0)),
             disc(0.028, 0.009, M, (0, -0.002, -0.022), 18),
             slab(star(5, 0.017, 0.0075), 0.005, M, (0, -0.010, -0.022)),
             box_at((0.052, 0.008, 0.008), (0, 0, 0.052), M)]
    return on(TORSO, *on_chest(0.074, 1.354, parts))


def badge():
    shield = [(-0.030, 0.030), (0, 0.038), (0.030, 0.030), (0.026, -0.008), (0, -0.036), (-0.026, -0.008)]
    parts = [slab(shield, 0.010, M), slab([(u * 0.74, v * 0.74) for u, v in shield], 0.006, A, (0, -0.007, 0)),
             slab(star(5, 0.012, 0.0055), 0.004, M, (0, -0.011, 0))]
    return on(TORSO, *on_chest(0.074, 1.352, parts))


def chest_symbol(parts, z=1.338):
    return on(TORSO, *on_chest(0, z, parts, 0.017))


def fan(r_in, r_out, mid, spread, steps=5):
    inner = [mid - spread + 2 * spread * i / steps for i in range(steps + 1)]
    return ([(math.cos(a) * r_out, math.sin(a) * r_out) for a in inner]
            + [(math.cos(a) * r_in, math.sin(a) * r_in) for a in reversed(inner)])


def radiation():
    parts = [disc(0.078, 0.008, A, (0, 0, 0), 24), hoop((0, -0.004, 0), 0.078, 0.078, 0.004, B, "XZ", 24)]
    parts += [slab(fan(0.021, 0.063, math.radians(a), math.radians(30)), 0.006, B, (0, -0.006, 0)) for a in (90, 210, 330)]
    parts.append(disc(0.012, 0.007, B, (0, -0.006, 0), 12))
    return chest_symbol(parts)


def biohazard():
    parts = [disc(0.080, 0.008, A, (0, 0, 0), 24)]
    for a in (90, 210, 330):
        cx, cz = math.cos(math.radians(a)) * 0.031, math.sin(math.radians(a)) * 0.031
        ring = [(cx + math.cos(t) * 0.030, -0.007, cz + math.sin(t) * 0.030)
                for t in (math.radians(a + 38 + i * 284 / 14) for i in range(15))]
        parts.append(tube(ring, [0.003] + [0.0068] * 13 + [0.003], B, 5, 0.012))
    parts.append(disc(0.010, 0.008, B, (0, -0.008, 0), 12))
    parts.append(hoop((0, -0.008, 0), 0.024, 0.024, 0.0045, B, "XZ", 18))
    return chest_symbol(parts)


def target():
    parts = [disc(r, 0.006, mat, (0, -k * 0.0035, 0), 24)
             for k, (r, mat) in enumerate(((0.078, A), (0.060, B), (0.042, A), (0.024, B), (0.009, A)))]
    return chest_symbol(parts)


def bolt():
    shape = [(0.014, 0.086), (-0.044, -0.006), (-0.008, -0.004), (-0.026, -0.086), (0.046, 0.018), (0.008, 0.016),
             (0.036, 0.086)]
    return chest_symbol([slab(shape, 0.014, G)])


def diamond():
    top = [(-0.026, 0.024), (0.026, 0.024), (0.044, 0.004), (0, -0.046), (-0.044, 0.004)]
    parts = [slab([(u * 1.18, v * 1.18) for u, v in top], 0.006, M), slab(top, 0.018, G, (0, -0.006, 0))]
    parts += [tube([(u, -0.016, v), (0, -0.016, -0.046)], 0.0018, M, 4) for u, v in ((-0.044, 0.004), (0.044, 0.004),
                                                                                     (-0.014, 0.004), (0.014, 0.004))]
    parts.append(tube([(-0.044, -0.016, 0.004), (0.044, -0.016, 0.004)], 0.0018, M, 4))
    return chest_symbol(parts, 1.352)


def cross():
    parts = [box_at((0.092, 0.008, 0.030), (0, 0, 0), B), box_at((0.030, 0.008, 0.092), (0, 0, 0), B)]
    return chest_symbol(parts)


def apron():
    def shape(u, v):
        z = 0.70 + v * 0.66
        half = 0.150 if z < 1.12 else max(0.072, 0.150 - (z - 1.12) * 0.62)
        x = (u * 2 - 1) * half
        if z < 0.97:  # below the belt it hangs free
            a, b, cy = torso_at(0.97)
            y = cy - (b + 0.020 + (0.97 - z) * 0.08) * (1 - 0.3 * (x / half) ** 2)
        else:
            y = surface(x, z, True, 0.016).y
        return Vector((x, y, z)), Vector((x * 2, -1, 0)).normalized()

    cloth = sheet(shape, 10, 16, A, A, 0.004)
    belt = [tube([around(1.075, 0.018, math.tau * i / 24) for i in range(25)], 0.0085, B, 5, 0.05)]
    straps = [tube([(s * 0.066, -0.126, 1.352), (s * 0.072, -0.096, 1.470), (s * 0.052, -0.020, 1.528),
                    (0, 0.060, 1.524)], 0.007, B, 5) for s in (1, -1)]
    pocket = box_at((0.120, 0.012, 0.075), (0, surface(0, 0.99, True, 0.022).y, 0.985), B, bevel=0.005)
    lower = [(o, ["Hips", "UpperLeg.L", "UpperLeg.R", "Spine", "Chest"]) for o in cloth]
    return lower + on(TORSO, pocket, *belt) + on(["Chest", "Neck"], *straps)


def chest_plate():
    def shape(u, v):
        z = 1.205 + v * 0.240
        a, b, cy = torso_at(z)
        half = (a + 0.014) * (0.62 + 0.30 * h.step(0.0, 0.6, v) - 0.22 * h.step(0.75, 1.0, v))
        x = (u * 2 - 1) * half
        p = surface(x, z, True, 0.022 + 0.010 * max(0.0, 1 - (x / half) ** 2))
        return p, Vector((x * 3, -1, 0)).normalized()

    plate = sheet(shape, 12, 10, A, A, 0.010)
    rim = [tube([shape(u, j / 10)[0] for j in range(11)], 0.0075, M, 5) for u in (0.0, 1.0)]
    rim += [tube([shape(i / 12, v)[0] for i in range(13)], 0.0075, M, 5) for v in (0.0, 1.0)]
    ridge = tube([shape(0.5, j / 10)[0] + Vector((0, -0.006, 0)) for j in range(11)], 0.006, M, 5)
    rivets = [h.ball(0.0085, shape(u, v)[0] + Vector((0, -0.006, 0)), M, sides=8)
              for u in (0.12, 0.88) for v in (0.12, 0.84)]
    return on(TORSO, ridge, *plate, *rim, *rivets)


def reflective():
    parts = []
    for z in (1.075, 1.185):
        parts.append(tube([around(z, 0.014, math.tau * i / 24) for i in range(25)], 0.011, A, 5, 0.05))
        parts.append(tube([around(z, 0.022, math.tau * i / 24) for i in range(25)], 0.0045, M, 4, 0.05))
    straps = [tube([surface(s * 0.080, z, True, 0.016) for z in (1.19, 1.28, 1.36, 1.44)], 0.010, A, 5) for s in (1, -1)]
    return on(TORSO, *parts, *straps)


def core():
    parts = [disc(0.038, 0.020, M, (0, 0, 0), 20), disc(0.026, 0.010, G, (0, -0.014, 0), 18),
             hoop((0, -0.012, 0), 0.032, 0.032, 0.0055, M, "XZ", 20, 6)]
    parts += [box_at((0.008, 0.010, 0.016), (math.cos(a) * 0.044, 0, math.sin(a) * 0.044), M,
                     (0, 90 - math.degrees(a), 0)) for a in (math.tau * i / 6 for i in range(6))]
    return on(TORSO, *on_chest(0, 1.345, parts, 0.030))


def cracks():
    """Glowing splits running through the shirt, front and back."""
    paths = [
        (True, [(0.010, 1.440), (-0.014, 1.390), (0.012, 1.340), (-0.008, 1.280), (0.016, 1.215), (0.002, 1.140),
                (0.024, 1.065)]),
        (True, [(-0.014, 1.390), (-0.052, 1.372), (-0.074, 1.322), (-0.112, 1.306)]),
        (True, [(0.012, 1.340), (0.052, 1.318), (0.070, 1.260), (0.106, 1.236)]),
        (True, [(-0.008, 1.280), (-0.050, 1.226), (-0.044, 1.164), (-0.082, 1.112)]),
        (False, [(0.000, 1.450), (0.030, 1.382), (0.000, 1.310), (0.026, 1.230), (-0.006, 1.140)]),
        (False, [(0.030, 1.382), (0.092, 1.350), (0.112, 1.285)]),
        (False, [(0.000, 1.310), (-0.060, 1.285), (-0.088, 1.205)]),
    ]
    parts = []
    for front, path in paths:
        points = [surface(x, z, front, 0.003) for x, z in path]
        radii = [0.0065 - 0.0045 * i / (len(points) - 1) for i in range(len(points))]
        parts.append(tube(points, radii, G, 4, 0.03, (0.2, 1.0)))
    return on(TORSO, *parts)


def band_ring(points, width, mat, bones):
    """A strip of cloth through a closed loop of points."""
    return [(h.loft([(*p, width, 0.0035) for p in points], mat, sides=4, spacing=0.05, power=4.0,
                    caps=(None, None)), bones)]


def bandages():
    out = []
    for i, (z, tilt) in enumerate(((1.085, 0.030), (1.175, -0.036), (1.262, 0.028), (1.420, -0.022))):
        points = [around(z, 0.013, math.tau * k / 14, tilt, i * 1.7) for k in range(15)]
        out.append((tube(points, 0.0115, A, 4, 0.06, (None, None)), TORSO))
    for i, (z, tilt) in enumerate(((1.742, 0.012), (1.600, -0.018))):
        a, b, y = skull_ring(max(z, 1.60), 1.0, 0.009)
        points = [(math.sin(t) * a, y - math.cos(t) * b, z + tilt * math.sin(t + i)) for t in
                  (math.tau * k / 14 for k in range(15))]
        out.append((tube(points, 0.0095, A, 4, 0.05, (None, None)), HEAD))
    for side, s in (("L", 1), ("R", -1)):
        for (x, z, r), bones in (((0.300, 1.145, 0.044), ["UpperArm." + side, "LowerArm." + side]),
                                 ((0.352, 1.005, 0.043), ["LowerArm." + side]),
                                 ((0.380, 0.930, 0.032), ["LowerArm." + side]),
                                 ((0.103, 0.750, 0.078), ["UpperLeg." + side]),
                                 ((0.113, 0.300, 0.062), ["LowerLeg." + side])):
            points = [(s * x + math.sin(t) * r, math.cos(t) * r * 1.05 - 0.004, z + 0.016 * math.sin(t * s + x * 20))
                      for t in (math.tau * k / 12 for k in range(13))]
            out.append((tube(points, 0.009, A, 4, 0.05, (None, None)), bones))
    loose = h.loft([(0.130, -0.090, 1.180, 0.012, 0.003), (0.150, -0.130, 1.080, 0.013, 0.003),
                    (0.146, -0.124, 0.980, 0.010, 0.003)], A, sides=6, spacing=0.04)
    out.append((loose, TORSO))
    return out


def shoulder_pads():
    out = []
    for side, s in (("L", 1), ("R", -1)):
        bones = ["UpperArm." + side, "Chest"]
        dome = h.ball(0.076, (0, 0, 0), A, (1.05, 1.15, 0.70), sides=16)
        ridge = hoop((0, 0, -0.014), 0.080, 0.088, 0.008, M, "XY", 18)
        lame = h.ball(0.064, (0.030, 0, -0.040), A, (0.95, 1.18, 0.55), sides=14)
        stud = cone((0, 0, 0.048), (0.022, 0, 0.098), 0.016, M, 8)
        parts = [dome, ridge, lame, stud]
        for o in place(parts, (0, 0, 0)):
            if s < 0:
                o.data.transform(Matrix.Scale(-1, 4, (1, 0, 0)))
                o.data.flip_normals()
        out += on(bones, *place(parts, (s * 0.232, 0, 1.418), (0, s * 30, 0)))
    return out


# ---- on the back -------------------------------------------------------------------------------------

def cape():
    def shape(u, v):
        # v: 0 at the shoulders, 1 at the hem.
        z = 1.470 - v * 1.030
        half = 0.165 + 0.135 * v ** 0.8
        x = (u * 2 - 1) * half
        fold = 0.022 * math.sin(u * math.pi * 7) * v
        wrap_ = 0.050 * (u * 2 - 1) ** 2 * (1 - h.step(0.0, 0.25, v))
        y = 0.130 + 0.150 * v ** 1.3 + fold - wrap_
        if v < 0.06:
            y -= 0.030 * (1 - v / 0.06)
        return Vector((x, y, z)), Vector((0, 1, 0))

    cloth = sheet(shape, 22, 18, A, B, 0.007)
    clasps = [h.ball(0.017, (s * 0.122, -0.084, 1.462), M, sides=10) for s in (1, -1)]
    chain = tube([(-0.122, -0.092, 1.458), (0, -0.136, 1.424), (0.122, -0.092, 1.458)], 0.0045, M, 5)
    shoulders = [tube([(s * 0.122, -0.084, 1.464), (s * 0.158, -0.020, 1.486), (s * 0.150, 0.095, 1.470)], 0.012, A, 6)
                 for s in (1, -1)]
    return on(["Chest", "Spine", "Hips"], *cloth) + on(CHEST, chain, *clasps, *shoulders)


def wings():
    parts = []
    for s in (1, -1):
        arm = [(s * 0.055, 0.135, 1.360), (s * 0.170, 0.190, 1.505), (s * 0.330, 0.215, 1.620), (s * 0.470, 0.215, 1.590)]
        parts.append(tube(arm, [0.030, 0.026, 0.017, 0.006], A, 8))
        for i in range(9):
            t = i / 8
            k = min(2, int(t * 3))
            p = Vector(arm[k]).lerp(Vector(arm[k + 1]), t * 3 - k)
            length = 0.20 + 0.28 * math.sin(math.pi * (0.18 + 0.7 * t))
            angle = math.radians(-6 - 46 * t)
            outline = [(0, 0.012), (0.036, -0.030), (0.040, -length * 0.72), (0.010, -length), (-0.022, -length * 0.76),
                       (-0.028, -0.032)]
            f = slab(outline, 0.007, B if i % 2 else A)
            parts += place([f], (p.x, p.y + 0.004 * (i % 2) + 0.006, p.z), (0, s * math.degrees(angle), 0))
        for i in range(6):  # a row of short feathers over their roots
            t = (i + 0.4) / 6
            k = min(2, int(t * 3))
            p = Vector(arm[k]).lerp(Vector(arm[k + 1]), t * 3 - k)
            f = slab([(0, 0.016), (0.034, -0.020), (0.012, -0.135), (-0.026, -0.030)], 0.008, A)
            parts += place([f], (p.x, p.y - 0.008, p.z), (0, s * (-8 - 34 * t), 0))
    return on(CHEST, *parts)


def backpack():
    sack = box_at((0.250, 0.120, 0.300), (0, 0.190, 1.250), A, bevel=0.040)
    flap = box_at((0.262, 0.134, 0.090), (0, 0.192, 1.375), B, bevel=0.030)
    pocket = box_at((0.170, 0.040, 0.110), (0, 0.262, 1.180), B, bevel=0.016)
    roll = h.cyl(0.048, 0.290, (0, 0.188, 1.462), B, "X", 14)
    sides = [box_at((0.050, 0.090, 0.130), (s * 0.145, 0.186, 1.180), A, bevel=0.016) for s in (1, -1)]
    straps = [tube([(s * 0.100, 0.130, 1.400), (s * 0.108, 0.040, 1.502), (s * 0.116, -0.074, 1.470),
                    (s * 0.124, -0.124, 1.370), (s * 0.130, -0.120, 1.240), (s * 0.140, 0.040, 1.140),
                    (s * 0.115, 0.130, 1.130)], 0.011, B, 5) for s in (1, -1)]
    buckles = [box_at((0.024, 0.012, 0.026), (s * 0.060, 0.262, 1.352), M) for s in (1, -1)]
    return on(TORSO, sack, flap, pocket, roll, *sides, *straps, *buckles)


def harness():
    return [tube([(s * 0.092, 0.128, 1.420), (s * 0.104, 0.030, 1.504), (s * 0.108, -0.082, 1.462),
                  (s * 0.062, -0.128, 1.330), (s * 0.020, -0.128, 1.260)], 0.010, B, 5) for s in (1, -1)]


def air_tank():
    tanks = []
    for s in (1, -1):
        tanks.append(tube([(s * 0.070, 0.180, 1.110), (s * 0.070, 0.180, 1.420)], 0.060, A, 14, 0.2, (0.7, 0.9)))
        tanks.append(h.cyl(0.022, 0.044, (s * 0.070, 0.180, 1.490), M, "Z", 10))
        tanks.append(hoop((s * 0.070, 0.180, 1.150), 0.063, 0.063, 0.006, B, "XY", 16))
        tanks.append(hoop((s * 0.070, 0.180, 1.380), 0.063, 0.063, 0.006, B, "XY", 16))
    plate = box_at((0.150, 0.030, 0.220), (0, 0.140, 1.270), M, bevel=0.010)
    hose = tube([(0.070, 0.180, 1.505), (0.100, 0.130, 1.560), (0.110, 0.020, 1.545), (0.080, -0.100, 1.480),
                 (0.050, -0.130, 1.380)], 0.011, DARK, 6)
    return on(TORSO, plate, hose, *tanks, *harness())


def guitar():
    body_ = [(math.sin(a) * (0.118 if math.cos(a) < 0 else 0.092) * (1 - 0.24 * math.exp(-(math.cos(a) - 0.12) ** 2 / 0.05)),
              math.cos(a) * 0.150) for a in (math.tau * i / 30 for i in range(30))]
    parts = [slab(body_, 0.055, A), slab([(u * 0.52, v * 0.42 - 0.042) for u, v in body_], 0.006, B, (0, 0.029, 0)),
             disc(0.032, 0.006, DARK, (0, 0.030, 0.030), 16),
             hoop((0, 0.030, 0.030), 0.037, 0.037, 0.004, M, "XZ", 18),
             box_at((0.040, 0.030, 0.300), (0, 0.004, 0.285), B, bevel=0.006),
             box_at((0.062, 0.028, 0.080), (0, 0.004, 0.468), A, bevel=0.012),
             box_at((0.072, 0.014, 0.014), (0, 0.032, -0.080), M)]
    parts += [box_at((0.038, 0.006, 0.003), (0, 0.021, 0.160 + k * 0.040), M) for k in range(7)]
    parts += [tube([(x, 0.038, -0.078), (x * 0.7, 0.032, 0.440)], 0.0011, M, 3, 0.3) for x in
              (-0.014, -0.0047, 0.0047, 0.014)]
    parts += [h.ball(0.009, (s * 0.040, 0.004, z), M, sides=8) for s in (1, -1) for z in (0.450, 0.486)]
    # Worn across the back, neck up over the left shoulder; the strings face away.
    return on(CHEST, *place(parts, (-0.030, 0.185, 1.170), (0, 34, 0))) + on(
        TORSO, tube([(0.120, -0.070, 1.480), (0.040, -0.135, 1.320), (-0.100, -0.122, 1.160), (-0.150, 0.020, 1.100),
                     (-0.090, 0.150, 1.120)], 0.011, DARK, 5))


def axe_shape():
    parts = [tube([(0, 0, -0.300), (0, 0, 0.250), (0.004, 0, 0.330)], 0.018, B, 8),
             slab([(0.012, 0.030), (0.070, 0.046), (0.128, 0.088), (0.150, 0.010), (0.130, -0.072), (0.066, -0.036),
                   (0.012, -0.030)], 0.022, A, (0, 0, 0.270)),
             slab([(0.128, 0.088), (0.150, 0.010), (0.130, -0.072), (0.172, 0.006)], 0.007, M, (0, 0, 0.270)),
             cone((-0.014, 0, 0.270), (-0.105, 0, 0.262), 0.024, A, 4),
             h.cyl(0.022, 0.070, (0, 0, 0.270), M, "Z", 10)]
    parts += [hoop((0, 0, z), 0.019, 0.019, 0.004, DARK, "XY", 10) for z in (-0.270, -0.245, -0.220)]
    return parts


def axe():
    return on(CHEST, *place(axe_shape(), (-0.020, 0.170, 1.230), (0, 40, 0))) + on(TORSO, *harness())


def sword_shape():
    return [slab([(-0.017, 0), (0.017, 0), (0.014, 0.490), (0, 0.560), (-0.014, 0.490)], 0.008, M),
            slab([(-0.004, 0.020), (0.004, 0.020), (0.003, 0.440), (-0.003, 0.440)], 0.011, A),
            box_at((0.092, 0.024, 0.018), (0, 0, -0.008), B, bevel=0.006),
            tube([(0, 0, -0.016), (0, 0, -0.130)], 0.013, A, 8),
            *[hoop((0, 0, -0.036 - k * 0.026), 0.014, 0.014, 0.003, B, "XY", 10) for k in range(4)],
            h.ball(0.019, (0, 0, -0.142), B, sides=10)]


def swords():
    parts = []
    for s in (1, -1):
        # Handles above the shoulders, blades down and across.
        parts += place(sword_shape(), (s * 0.165, 0.150 + (0.012 if s > 0 else 0), 1.545), (0, 180 + s * 34, 0))
    return on(CHEST, *parts) + on(TORSO, *harness())


def trident():
    parts = [tube([(0, 0, -0.620), (0, 0, 0.360)], 0.017, A, 8),
             tube([(-0.090, 0, 0.500), (-0.082, 0, 0.420), (0, 0, 0.380), (0.082, 0, 0.420), (0.090, 0, 0.500)], 0.015, M, 8),
             tube([(0, 0, 0.360), (0, 0, 0.540)], 0.015, M, 8)]
    for x, top in ((-0.090, 0.570), (0, 0.620), (0.090, 0.570)):
        parts.append(cone((x, 0, top - 0.085), (x, 0, top), 0.028, M, 4))
    parts += [hoop((0, 0, z), 0.020, 0.020, 0.006, M, "XY", 12) for z in (0.340, 0.100, -0.600)]
    return on(CHEST, *place(parts, (-0.040, 0.230, 1.260), (0, 24, 0))) + on(TORSO, *harness())


def scythe():
    parts = [tube([(0, 0, -0.600), (0.016, 0, -0.100), (-0.006, 0, 0.300), (0, 0, 0.540)], 0.018, A, 8),
             slab([(0.010, 0.010), (-0.130, 0.040), (-0.290, -0.004), (-0.420, -0.140), (-0.280, -0.062),
                   (-0.150, -0.040), (0.010, -0.044)], 0.010, M, (0, 0, 0.550)),
             h.cyl(0.026, 0.080, (0, 0, 0.528), M, "Z", 10),
             tube([(0.004, 0, 0.040), (0.070, 0, 0.070)], 0.012, A, 6)]
    return on(CHEST, *place(parts, (0.020, 0.200, 1.240), (0, 22, 0))) + on(TORSO, *harness())


def jetpack():
    parts = [box_at((0.150, 0.070, 0.230), (0, 0.160, 1.270), B, bevel=0.022)]
    for s in (1, -1):
        parts.append(tube([(s * 0.115, 0.185, 1.140), (s * 0.115, 0.185, 1.400)], 0.052, A, 14, 0.2, (0.05, 0.05)))
        parts.append(cone((s * 0.115, 0.185, 1.400), (s * 0.115, 0.185, 1.510), 0.053, B, 14))
        parts.append(rings_at(s * 0.115, 0.185, ((1.085, 0.058), (1.140, 0.036)), M))
        parts.append(cone((s * 0.115, 0.185, 1.088), (s * 0.115, 0.185, 0.960), 0.040, G, 10))
        parts.append(slab([(0, 0.070), (s * 0.090, -0.060), (s * 0.090, -0.100), (0, -0.060)], 0.010, B,
                          (s * 0.162, 0.188, 1.180)))
        parts.append(disc(0.016, 0.008, G, (s * 0.115, 0.238, 1.330), 12))
    return on(TORSO, *parts, *harness())


def rings_at(x, y, rows, mat):
    return h.loft([(x, y, z, r, r) for z, r in rows], mat, sides=12, spacing=0.05, caps=(None, None))


def tail():
    spine = [(0, 0.100, 0.960), (0, 0.210, 0.820), (0, 0.320, 0.620), (0, 0.420, 0.470), (0, 0.520, 0.430),
             (0, 0.590, 0.490)]
    radii = [0.060, 0.052, 0.040, 0.028, 0.016, 0.005]
    parts = [tube(spine, radii, A, 10, 0.045)]
    for i in range(1, 5):
        p = Vector(spine[i])
        parts.append(cone(p + Vector((0, 0, radii[i] * 0.7)), p + Vector((0, 0.030, radii[i] + 0.050)), radii[i] * 0.5, B, 5))
    parts.append(slab([(0.580, 0.500), (0.640, 0.505), (0.660, 0.575), (0.598, 0.540)], 0.012, B, plane="YZ"))
    return on(HIPS, *parts)


def spikes():
    parts = []
    for z, size, bones in ((1.445, 0.075, CHEST), (1.360, 0.100, CHEST), (1.265, 0.085, TORSO), (1.165, 0.066, TORSO),
                           (1.070, 0.050, TORSO)):
        p = surface(0, z, False, 0.006)
        parts.append((cone(p - Vector((0, 0.010, 0)), p + Vector((0, size, size * 0.45)), size * 0.30, A, 6), bones))
    for side, s in (("L", 1), ("R", -1)):
        base = Vector((s * 0.205, 0.020, 1.455))
        parts.append((cone(base, base + Vector((s * 0.050, 0.022, 0.062)), 0.020, A, 6), ["UpperArm." + side, "Chest"]))
        arm = Vector((s * 0.355, 0.016, 1.030))
        parts.append((cone(arm, arm + Vector((s * 0.048, 0.040, 0.014)), 0.014, A, 5), ["LowerArm." + side]))
    return parts


def tentacles():
    parts = []
    for s in (1, -1):
        for i, (reach, high) in enumerate(((0.34, 1.62), (0.42, 1.28), (0.30, 0.92))):
            start = (s * 0.050, 0.130, 1.360 - i * 0.090)
            points = [start, (s * reach * 0.45, 0.240, start[2] + (high - start[2]) * 0.3),
                      (s * reach * 0.85, 0.250, high), (s * reach, 0.170, high + 0.070),
                      (s * (reach - 0.060), 0.130, high + 0.095)]
            parts.append(tube(points, [0.036, 0.028, 0.019, 0.012, 0.004], A, 8, 0.045))
            for k in range(1, 4):
                p = Vector(points[k])
                parts.append(h.ball(0.016 - k * 0.003, p + Vector((0, -0.028 + k * 0.007, 0)), B, (1, 0.6, 1), sides=8))
    return on(["Chest", "Spine"], *parts)


def extinguisher():
    parts = [tube([(0, 0.185, 1.090), (0, 0.185, 1.400)], 0.074, A, 16, 0.2, (0.2, 0.8)),
             h.cyl(0.024, 0.050, (0, 0.185, 1.478), M, "Z", 10),
             box_at((0.100, 0.020, 0.018), (0.024, 0.185, 1.512), B),
             tube([(0, 0.185, 1.500), (-0.090, 0.190, 1.490), (-0.125, 0.200, 1.340), (-0.100, 0.205, 1.170)], 0.012, B, 6),
             cone((-0.100, 0.205, 1.185), (-0.094, 0.206, 1.090), 0.026, B, 10),
             box_at((0.080, 0.012, 0.090), (0, 0.262, 1.250), B, bevel=0.006)]
    parts += [hoop((0, 0.185, z), 0.078, 0.078, 0.008, M, "XY", 18) for z in (1.140, 1.360)]
    return on(TORSO, *parts, *harness())


def shield():
    outline = [(-0.150, 0.180), (0, 0.205), (0.150, 0.180), (0.135, -0.040), (0.080, -0.140), (0, -0.200),
               (-0.080, -0.140), (-0.135, -0.040)]
    parts = [slab(outline, 0.022, A, (0, 0.180, 1.230))]
    edge = [(u, 0.188, 1.230 + v) for u, v in outline + outline[:1]]
    parts.append(tube(edge, 0.012, M, 6, 0.05))
    parts.append(slab([(u * 0.52, v * 0.52) for u, v in outline], 0.008, B, (0, 0.196, 1.235)))
    parts.append(slab(star(5, 0.050, 0.022), 0.010, M, (0, 0.204, 1.240)))
    return on(CHEST, *parts) + on(TORSO, *harness())


# ---- companions --------------------------------------------------------------------------------------
# Small things that keep the player company: on the left shoulder, or floating over the right one.

SEAT = (0.215, -0.004, 1.478)  # on top of the left shoulder
SHOULDER = ["Chest"]


def bat():
    x, y, z = 0.235, -0.010, 1.520
    parts = [h.ball(0.034, (x, y, z), A, (1, 0.9, 1.2), sides=12), h.ball(0.030, (x, y - 0.008, z + 0.052), A, sides=12)]
    for s in (1, -1):
        parts.append(cone((x + s * 0.016, y - 0.006, z + 0.072), (x + s * 0.032, y - 0.006, z + 0.118), 0.012, A, 5))
        parts.append(h.ball(0.0065, (x + s * 0.011, y - 0.036, z + 0.058), G, sides=8))
        wing = [(0, 0.020), (s * 0.052, 0.062), (s * 0.118, 0.056), (s * 0.106, 0.022), (s * 0.082, 0.026),
                (s * 0.070, -0.004), (s * 0.044, 0.006), (s * 0.026, -0.022), (0, -0.016)]
        parts.append(slab(wing, 0.004, B, (x + s * 0.024, y + 0.012, z + 0.008)))
        parts.append(tube([(x + s * 0.024, y + 0.010, z + 0.028), (x + s * 0.076, y + 0.010, z + 0.070),
                           (x + s * 0.142, y + 0.010, z + 0.064)], 0.004, A, 5))
        parts.append(cone((x + s * 0.007, y - 0.034, z + 0.038), (x + s * 0.007, y - 0.036, z + 0.024), 0.0034, IVORY, 4))
    return on(SHOULDER, *parts)


def spider():
    x, y, z = 0.222, -0.012, 1.512
    parts = [h.ball(0.040, (x, y + 0.026, z + 0.008), A, (1, 1.15, 0.9), sides=14),
             h.ball(0.025, (x, y - 0.028, z), A, sides=12),
             slab([(-0.008, 0.020), (0.008, 0.020), (0, 0), (0.008, -0.020), (-0.008, -0.020), (0, 0)], 0.004, B,
                  (x, y + 0.026, z + 0.045), plane="XY")]
    for s in (1, -1):
        for k in range(4):
            spread = -0.052 + k * 0.034
            parts.append(tube([(x + s * 0.018, y - 0.014 + k * 0.007, z), (x + s * 0.064, y + spread * 0.8, z + 0.040),
                               (x + s * 0.090, y + spread * 1.25, z - 0.032)], [0.0065, 0.005, 0.0025], A, 5, 0.025))
        parts.append(h.ball(0.0065, (x + s * 0.010, y - 0.051, z + 0.008), G, sides=8))
        parts.append(h.ball(0.004, (x + s * 0.019, y - 0.046, z + 0.015), G, sides=6))
    return on(SHOULDER, *parts)


def trex():
    x, y, z = SEAT
    parts = [h.ball(0.034, (x, y, z + 0.052), A, (0.9, 1.15, 1), sides=12),
             h.ball(0.024, (x, y - 0.018, z + 0.040), B, (0.8, 0.8, 1.1), sides=10),
             tube([(x, y - 0.018, z + 0.066), (x, y - 0.034, z + 0.106)], 0.017, A, 8),
             box_at((0.046, 0.070, 0.036), (x, y - 0.052, z + 0.118), A, bevel=0.012),
             box_at((0.038, 0.050, 0.012), (x, y - 0.058, z + 0.092), A, bevel=0.004),
             tube([(x, y + 0.030, z + 0.046), (x, y + 0.072, z + 0.032), (x, y + 0.108, z + 0.044)], [0.022, 0.013, 0.003], A, 8)]
    for s in (1, -1):
        parts.append(tube([(x + s * 0.018, y + 0.006, z + 0.042), (x + s * 0.022, y - 0.004, z + 0.004)], 0.012, A, 6))
        parts.append(box_at((0.020, 0.034, 0.010), (x + s * 0.022, y - 0.014, z + 0.002), A))
        parts.append(tube([(x + s * 0.022, y - 0.028, z + 0.060), (x + s * 0.028, y - 0.052, z + 0.050)], 0.0055, A, 5))
        parts.append(h.ball(0.0055, (x + s * 0.022, y - 0.070, z + 0.130), DARK, sides=6))
        for k in range(3):
            parts.append(cone((x + s * 0.016, y - 0.084 + k * 0.014, z + 0.100), (x + s * 0.016, y - 0.084 + k * 0.014,
                              z + 0.089), 0.0035, IVORY, 4))
    parts += [cone((x, y + k * 0.022, z + 0.082 - k * 0.008), (x, y + 0.010 + k * 0.022, z + 0.104 - k * 0.012),
                   0.007, B, 4) for k in range(3)]
    return on(SHOULDER, *parts)


def moai():
    x, y, z = SEAT
    head_ = box_at((0.070, 0.062, 0.140), (x, y, z + 0.078), A, bevel=0.016)
    parts = [head_,
             box_at((0.078, 0.014, 0.020), (x, y - 0.034, z + 0.116), A, bevel=0.005),
             box_at((0.018, 0.022, 0.058), (x, y - 0.038, z + 0.078), A, bevel=0.006),
             box_at((0.038, 0.012, 0.009), (x, y - 0.034, z + 0.036), B),
             box_at((0.086, 0.070, 0.016), (x, y, z + 0.008), B, bevel=0.004)]
    parts += [box_at((0.018, 0.006, 0.010), (x + s * 0.020, y - 0.032, z + 0.101), B) for s in (1, -1)]
    parts += [box_at((0.012, 0.020, 0.050), (x + s * 0.040, y + 0.004, z + 0.080), A, bevel=0.004) for s in (1, -1)]
    return on(SHOULDER, *parts)


def cactus_pot():
    x, y, z = SEAT
    pot = rings_at(x, y, ((z - 0.002, 0.028), (z + 0.048, 0.040)), B)
    lip = hoop((x, y, z + 0.048), 0.042, 0.042, 0.007, B, "XY", 16)
    soil = disc(0.037, 0.006, DARK, (x, y, z + 0.046), 14, plane="XY")
    return on(SHOULDER, pot, lip, soil, *cactus_plant((x, y, z + 0.044), 0.85, A, IVORY))


def pizza():
    x, y, z = 0.230, -0.030, 1.545
    parts = [slab([(-0.068, 0.052), (0.068, 0.052), (0, -0.082)], 0.018, A),
             tube([(-0.072, 0, 0.056), (0, -0.002, 0.070), (0.072, 0, 0.056)], 0.017, B, 8)]
    parts[1].data.materials[0] = h.material("Cardboard")
    parts += [disc(r, 0.008, B, (px, -0.012, pz), 12) for px, pz, r in
              ((-0.024, 0.022, 0.018), (0.028, 0.014, 0.016), (0.000, -0.026, 0.014))]
    parts.append(h.ball(0.007, (0.030, -0.006, -0.018), A, (1, 1, 2.4), sides=8))
    return on(SHOULDER, *place(parts, (x, y, z), (0, 14, -12)))


def donut():
    x, y, z = 0.232, -0.020, 1.552
    dough = hoop((0, 0, 0), 0.048, 0.048, 0.026, B, "XZ", 20, 8)
    icing = hoop((0, -0.010, 0), 0.048, 0.048, 0.0225, A, "XZ", 20, 8)
    parts = [dough, icing]
    for i in range(16):
        a, r = i * 2.4, 0.048 + 0.012 * math.sin(i * 1.7)
        mat = ("Hazard", "LedBlue", "Light")[i % 3]
        parts.append(box_at((0.014, 0.005, 0.0045), (math.cos(a) * r, -0.033, math.sin(a) * r), mat, (0, i * 53, 0),
                            0.0015))
    return on(SHOULDER, *place(parts, (x, y, z), (0, 0, -20)))


def trophy():
    x, y, z = SEAT
    base = box_at((0.070, 0.070, 0.030), (x, y, z + 0.014), A, bevel=0.006)
    stem = rings_at(x, y, ((z + 0.028, 0.024), (z + 0.042, 0.009), (z + 0.064, 0.012)), M)
    cup = rings_at(x, y, ((z + 0.062, 0.016), (z + 0.082, 0.036), (z + 0.128, 0.044)), M)
    inside = disc(0.039, 0.003, DARK, (x, y, z + 0.1265), 16, plane="XY")
    lip = hoop((x, y, z + 0.128), 0.044, 0.044, 0.005, M, "XY", 18)
    handles = [tube([(x + s * 0.040, y, z + 0.118), (x + s * 0.070, y, z + 0.108), (x + s * 0.064, y, z + 0.080),
                     (x + s * 0.032, y, z + 0.078)], 0.0055, M, 5, 0.02) for s in (1, -1)]
    plate = slab(star(5, 0.017, 0.0075), 0.005, B, (x, y - 0.043, z + 0.104))
    return on(SHOULDER, base, stem, cup, inside, lip, plate, *handles)


FLOAT = Vector((-0.235, 0.000, 1.855))  # beside the head, on the right
ABOVE = ["Chest"]


def planet():
    ball_ = h.ball(0.066, FLOAT, A, sides=18)
    bands = [hoop(FLOAT + Vector((0, 0, dz)), r, r, 0.006, B, "XY", 22) for dz, r in ((0.030, 0.0585), (-0.022, 0.0620))]
    ring = [hoop((0, 0, 0), r, r, t, B, "XY", 30) for r, t in ((0.098, 0.0075), (0.114, 0.0045))]
    place(ring, FLOAT, (16, -22, 0))
    return on(ABOVE, ball_, *bands, *ring)


def moon():
    outer = [(math.cos(a) * 0.090, math.sin(a) * 0.090) for a in (math.radians(62 + i * 236 / 16) for i in range(17))]
    inner = [(0.038 + math.cos(a) * 0.070, math.sin(a) * 0.070) for a in
             (math.radians(272 - i * 184 / 12) for i in range(13))]
    shape = outer + inner[1:-1]
    crescent = slab(shape, 0.030, G)
    stars = [slab(star(4, r, r * 0.35), 0.006, G, (x, 0, z)) for x, z, r in ((0.052, 0.066, 0.022), (0.072, -0.030, 0.015))]
    return on(ABOVE, *place([crescent, *stars], FLOAT, (0, -18, 0)))


def ufo():
    saucer = rings([(-0.022, 0.044, 0.044, 0), (-0.006, 0.112, 0.112, 0), (0.008, 0.108, 0.108, 0),
                    (0.028, 0.050, 0.050, 0)], M, 22, caps=(0.2, 0.2))
    dome = h.ball(0.046, (0, 0, 0.026), A, (1, 1, 0.9), sides=14)
    lights = [h.ball(0.0105, (math.cos(a) * 0.100, math.sin(a) * 0.100, -0.006), G, sides=8)
              for a in (math.tau * i / 8 for i in range(8))]
    beam = rings([(-0.100, 0.050, 0.050, 0), (-0.024, 0.016, 0.016, 0)], G, 10)
    for v in beam.data.vertices:
        if v.co.z < -0.06:
            v.co.x *= 0.7
            v.co.y *= 0.7
    legs = [tube([(math.cos(a) * 0.050, math.sin(a) * 0.050, -0.018), (math.cos(a) * 0.080, math.sin(a) * 0.080, -0.052)],
                 0.0045, M, 5) for a in (math.tau * i / 3 + 0.4 for i in range(3))]
    core_ = h.ball(0.022, (0, 0, -0.026), G, (1, 1, 0.5), sides=10)
    return on(ABOVE, *place([saucer, dome, core_, *lights, *legs], FLOAT, (-8, -12, 0)))


def comet():
    head_ = h.ball(0.044, (0, 0, 0), A, sides=14)
    glow = [h.ball(0.022, (-0.016 + dx, -0.030, dz), G, sides=8) for dx, dz in ((0, 0.006), (0.020, -0.014))]
    trails = [tube([(0.010, dy, dz), (0.090, dy * 1.6, dz * 1.7 + 0.016), (0.200 - abs(dz), dy * 2, dz * 2.2 + 0.046)],
                   [0.028 - abs(dz) * 0.2, 0.016, 0.001], G, 8) for dy, dz in ((0, 0), (0.016, 0.030), (-0.014, -0.028))]
    return on(ABOVE, *place([head_, *glow, *trails], FLOAT, (0, -14, 180 + 180)))


# ---- hanging from the belt ---------------------------------------------------------------------------

HIP = (-0.178, -0.016, 0.985)  # on the belt, right side


def hang(parts, turn=(0, 0, 0), at=HIP):
    """Things built hanging below the origin, clipped to the belt."""
    loop = hoop((at[0] + 0.006, at[1], at[2]), 0.018, 0.026, 0.005, DARK, "YZ", 12)
    return on(HIPS, loop, *place(parts, at, turn))


def wrench():
    parts = [box_at((0.014, 0.032, 0.190), (0, 0, -0.100), M, bevel=0.005),
             slab([(-0.034, 0.004), (-0.040, -0.034), (-0.022, -0.058), (-0.008, -0.036), (0.008, -0.036),
                   (0.022, -0.058), (0.040, -0.034), (0.034, 0.004), (0, 0.018)], 0.016, M, (0, 0, -0.200), plane="YZ"),
             hoop((0, 0, -0.004), 0.024, 0.024, 0.009, M, "YZ", 14, 6)]
    return hang(parts, (0, -6, 0))


def torch():
    parts = [tube([(0, 0, -0.030), (0, 0, -0.170)], 0.022, A, 12, 0.2, (0.1, 0.1)),
             rings_at(0, 0, ((-0.215, 0.036), (-0.170, 0.024)), M),
             disc(0.032, 0.005, G, (0, 0, -0.216), 14, plane="XY"),
             box_at((0.010, 0.018, 0.026), (-0.024, 0, -0.080), M)]
    parts += [hoop((0, 0, z), 0.023, 0.023, 0.003, M, "XY", 12) for z in (-0.036, -0.120, -0.140)]
    return hang(parts, (0, -8, 0))


def magnet():
    bend = [(0, math.sin(a) * 0.052, -0.070 + math.cos(a) * 0.052) for a in
            (math.radians(-90 + i * 18) for i in range(11))]
    arms = [(0, -0.052, -0.150)] + bend + [(0, 0.052, -0.150)]
    parts = [tube(arms, 0.019, A, 8, 0.02, (0.1, 0.1))]
    parts += [tube([(0, s * 0.052, -0.148), (0, s * 0.052, -0.190)], 0.0205, M, 8, 0.2, (0.1, 0.1)) for s in (1, -1)]
    return hang(parts, (0, -8, 0))


def wand():
    parts = [tube([(0, 0, 0.050), (0, 0, -0.200)], [0.010, 0.007], A, 8),
             hoop((0, 0, 0.032), 0.012, 0.012, 0.004, M, "XY", 10),
             slab(star(5, 0.040, 0.017, -math.pi / 2), 0.014, G, (0, 0, -0.232), plane="YZ")]
    parts += [slab(star(4, 0.014, 0.004), 0.005, G, (0, y, z), plane="YZ") for y, z in
              ((-0.052, -0.180), (0.046, -0.262), (0.056, -0.150))]
    return hang(parts, (0, -10, 0))


def magnifier():
    parts = [tube([(0, 0, -0.010), (0, 0, -0.090)], 0.012, A, 8),
             h.cyl(0.015, 0.016, (0, 0, -0.098), M, "Z", 10),
             hoop((0, 0, -0.150), 0.048, 0.048, 0.007, M, "YZ", 22, 6),
             disc(0.043, 0.004, "Glass", (0, 0, -0.150), 20, plane="YZ")]
    return hang(parts, (0, -8, 0))


def syringe():
    parts = [tube([(0, 0, -0.050), (0, 0, -0.170)], 0.021, "Glass", 12, 0.2, (0.05, 0.05)),
             tube([(0, 0, -0.092), (0, 0, -0.172)], 0.0222, A, 12, 0.2, (0.05, 0.05)),
             h.cyl(0.0055, 0.062, (0, 0, -0.022), M, "Z", 8),
             box_at((0.012, 0.048, 0.010), (0, 0, 0.012), B), box_at((0.014, 0.060, 0.009), (0, 0, -0.050), B),
             h.cyl(0.010, 0.022, (0, 0, -0.184), M, "Z", 8),
             cone((0, 0, -0.194), (0, 0, -0.268), 0.0042, M, 5)]
    parts += [hoop((0, 0, z), 0.0228, 0.0228, 0.0018, DARK, "XY", 14) for z in (-0.072, -0.100, -0.128, -0.156)]
    return hang(parts, (0, -8, 0))


def potion():
    flask = h.ball(0.044, (0, 0, -0.128), "Glass", sides=16)
    liquid = h.ball(0.0452, (0, 0, -0.134), G, (1, 1, 0.74), sides=16)
    parts = [flask, liquid, h.cyl(0.016, 0.052, (0, 0, -0.068), "Glass", "Z", 12),
             h.cyl(0.019, 0.022, (0, 0, -0.034), "Wood", "Z", 10),
             hoop((0, 0, -0.048), 0.018, 0.018, 0.004, A, "XY", 12)]
    parts += [h.ball(r, (-0.046, y, z), G, sides=6) for y, z, r in ((0.022, -0.116, 0.007), (-0.016, -0.100, 0.005))]
    return hang(parts, (0, -12, 0))


def spyglass():
    parts = [tube([(0, 0, -0.040), (0, 0, -0.110)], 0.018, A, 12, 0.2, (0.05, 0.05)),
             tube([(0, 0, -0.110), (0, 0, -0.180)], 0.024, M, 12, 0.2, (0.05, 0.05)),
             tube([(0, 0, -0.180), (0, 0, -0.232)], 0.030, A, 12, 0.2, (0.05, 0.05)),
             disc(0.024, 0.004, "Glass", (0, 0, -0.237), 14, plane="XY")]
    parts += [hoop((0, 0, z), r, r, 0.004, M, "XY", 14) for z, r in ((-0.040, 0.019), (-0.232, 0.031), (-0.184, 0.031))]
    return hang(parts, (0, -10, 0))


def belt():
    parts = [tube([around(1.000, 0.016, math.tau * i / 24) for i in range(25)], 0.016, A, 6, 0.05),
             box_at((0.062, 0.016, 0.046), (0, surface(0, 1.0, True, 0.030).y, 1.000), M, bevel=0.007)]
    for angle in (-1.15, -0.62, 0.62, 1.15, 2.6, -2.6):
        p = around(0.975, 0.036, angle)
        turn = math.degrees(math.atan2(p.x, -p.y))
        pouch = box_at((0.056, 0.032, 0.070), (0, 0, 0), B, bevel=0.012)
        flap = box_at((0.060, 0.036, 0.022), (0, 0, 0.028), A, bevel=0.008)
        parts += place([pouch, flap], p, (0, 0, turn))
    return on(HIPS, *parts)


# ---- patterns on the shirt ---------------------------------------------------------------------------

def stripes():
    parts = []
    for z in (1.095, 1.185, 1.375):
        def shape(u, v, z=z):
            a = math.tau * u
            p = around(z + v * 0.032, 0.0042, a)
            return p, Vector((p.x, p.y, 0)).normalized()

        parts += sheet(shape, 24, 1, B, B, 0.0016)
    return on(TORSO, *parts)


def patch(angle, z, radius, mat, lift=0.0044, sides=12):
    """A round mark lying on the shirt."""
    bm = bmesh.new()
    a, _, _ = torso_at(z)
    middle = bm.verts.new(around(z, lift, angle))
    loops = []
    for ring in (0.5, 1.0):
        loops.append([bm.verts.new(around(z + math.sin(t) * radius * ring, lift,
                                          angle + math.cos(t) * radius * ring / (a + 0.02)))
                      for t in (math.tau * k / sides for k in range(sides))])
    for k in range(sides):
        j = (k + 1) % sides
        bm.faces.new((middle, loops[0][k], loops[0][j]))
        bm.faces.new((loops[0][k], loops[1][k], loops[1][j], loops[0][j]))
    bm.normal_update()
    out = middle.co - Vector((0, 0, middle.co.z))
    if sum((f.normal for f in bm.faces), Vector()).dot(out) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    for face in bm.faces:
        face.smooth = True
    me = bpy.data.meshes.new("patch")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(h.material(mat))
    return h.link(bpy.data.objects.new("patch", me))


def spots():
    marks = [(0.35, 1.385, 0.026), (-0.52, 1.305, 0.034), (0.60, 1.200, 0.023), (-0.18, 1.115, 0.028),
             (0.95, 1.320, 0.022), (-1.15, 1.170, 0.026), (1.45, 1.120, 0.030), (2.35, 1.360, 0.030),
             (-2.50, 1.250, 0.026), (3.00, 1.140, 0.032), (-1.75, 1.380, 0.020)]
    return on(TORSO, *[patch(a, z, r, B) for a, z, r in marks])


def ring_pattern():
    # One broad ring on the chest and back, like a target without the middle.
    parts = []
    for turn in (0.0, math.pi):
        def shape(u, v, turn=turn):
            t = math.tau * u
            r = 0.052 + v * 0.022
            z = 1.320 + math.sin(t) * r
            a, _, _ = torso_at(z)
            p = around(z, 0.0042, turn + math.cos(t) * r / (a + 0.012))
            return p, Vector((p.x, p.y, 0)).normalized()

        parts += sheet(shape, 28, 1, B, B, 0.0016)
    return on(TORSO, *parts)


def split():
    """Half of the shirt in the other color."""
    def shape(u, v):
        a = u * math.pi
        z = 1.030 + v * 0.410
        p = around(z, 0.0038, a)
        return p, Vector((p.x, p.y, 0)).normalized()

    return on(TORSO, *sheet(shape, 10, 12, B, B, 0.0014))


# Mesh name (as in src/data/vrCostumes.ts) -> how it is made.
MAKERS = {
    "TopHat": top_hat, "Cap": cap, "Crown": crown, "Helmet": helmet, "FireHelmet": fire_helmet, "GradCap": grad_cap,
    "SunHat": sun_hat, "Cowboy": cowboy, "ChefHat": chef_hat, "WizardHat": wizard_hat, "Tricorn": tricorn,
    "NurseCap": nurse_cap, "Mushroom": mushroom, "Frog": frog, "Octopus": octopus, "GhostHat": ghost_hat, "Hood": hood,
    "BananaHat": banana_hat, "Brain": brain, "NinjaHood": ninja_hood, "RobotHead": robot_head,
    "PumpkinHead": pumpkin_head, "SpaceHelmet": space_helmet, "Headphones": headphones, "Horns": horns,
    "WolfEars": wolf_ears, "Grapes": grapes, "Flames": flames, "Feather": feather, "Flower": flower,
    "StarClip": star_clip, "HeadBow": head_bow, "Bone": bone, "Skull": skull, "Unicorn": unicorn, "Clover": clover,
    "Antennae": antennae, "Rainbow": rainbow, "Cloud": cloud, "Leaf": leaf, "Icicles": icicles, "Headband": headband,
    "Cactus": cactus,
    "Shades": shades, "Goggles": goggles, "Snorkel": snorkel, "EyePatch": eye_patch, "HalfMask": half_mask,
    "Visor": visor, "Monocle": monocle, "BrowsAngry": brows_angry, "Lids": lids, "SurgicalMask": surgical_mask,
    "Fangs": fangs, "Snout": snout, "PlagueBeak": plague_beak,
    "Scarf": scarf, "BowTie": bow_tie, "Stethoscope": stethoscope, "Necklace": necklace, "HighCollar": high_collar,
    "Medal": medal, "Badge": badge, "Radiation": radiation, "Biohazard": biohazard, "Target": target, "Bolt": bolt,
    "Diamond": diamond, "Cross": cross, "Apron": apron, "ChestPlate": chest_plate, "Reflective": reflective,
    "Core": core, "Cracks": cracks, "Bandages": bandages, "ShoulderPads": shoulder_pads,
    "Cape": cape, "Wings": wings, "Backpack": backpack, "AirTank": air_tank, "Guitar": guitar, "Axe": axe,
    "Swords": swords, "Jetpack": jetpack, "Trident": trident, "Scythe": scythe, "Tail": tail, "Spikes": spikes,
    "Tentacles": tentacles, "Extinguisher": extinguisher, "Shield": shield,
    "Bat": bat, "Spider": spider, "Trex": trex, "Moai": moai, "CactusPot": cactus_pot, "Pizza": pizza, "Donut": donut,
    "Trophy": trophy, "Planet": planet, "Moon": moon, "Ufo": ufo, "Comet": comet,
    "Wrench": wrench, "Torch": torch, "Magnet": magnet, "Wand": wand, "Magnifier": magnifier, "Syringe": syringe,
    "Potion": potion, "Spyglass": spyglass, "Belt": belt,
    "Stripes": stripes, "Spots": spots, "Ring": ring_pattern, "Split": split,
}


def pieces(hospital, extras):
    """name -> [(object, bones)]."""
    global h, ex
    h, ex = hospital, extras
    _head.clear()
    out = {name: make() for name, make in MAKERS.items()}
    if _head:
        bpy.data.objects.remove(_head.pop())
    return out
