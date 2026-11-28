# Paints the tileable textures of the hospital theme (color + normal maps).
# Run by blender_make_hospital.py; needs only the numpy that ships with Blender.
import os

import bpy
import numpy as np


def rng_for(seed):
    return np.random.default_rng(seed)


def noise(w, h, cells, seed):
    """Tileable value noise in 0..1."""
    cx, cy = cells, max(1, round(cells * h / w))
    grid = rng_for(seed).random((cy, cx))
    x = np.arange(w) * cx / w
    y = np.arange(h) * cy / h
    x0, y0 = x.astype(int), y.astype(int)
    fx, fy = x - x0, y - y0
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    x1, y1 = (x0 + 1) % cx, (y0 + 1) % cy
    a = grid[np.ix_(y0, x0)] * (1 - fx) + grid[np.ix_(y0, x1)] * fx
    b = grid[np.ix_(y1, x0)] * (1 - fx) + grid[np.ix_(y1, x1)] * fx
    return a * (1 - fy[:, None]) + b * fy[:, None]


def fbm(w, h, cells, seed, octaves=5):
    total, amp, norm = np.zeros((h, w)), 1.0, 0.0
    for o in range(octaves):
        total += noise(w, h, cells * (2 ** o), seed + o * 17) * amp
        norm += amp
        amp *= 0.55
    return total / norm


def smooth(lo, hi, v):
    t = np.clip((v - lo) / (hi - lo), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = t[..., None]
    return a * (1 - t) + np.asarray(b, dtype=float) * t


def flat(w, h, rgb):
    return np.ones((h, w, 3)) * np.asarray(rgb, dtype=float)


def normal_from_height(height, strength):
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * strength
    n = np.dstack([-dx, -dy, np.ones_like(height)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return n * 0.5 + 0.5


def save(folder, name, rgb, alpha=None):
    """rgb rows run bottom-up (row 0 is the bottom of the image, as in Blender)."""
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(name, w, h, alpha=True)
    rgba = np.ones((h, w, 4), dtype=np.float32)
    rgba[..., :3] = np.clip(rgb, 0, 1)
    if alpha is not None:
        rgba[..., 3] = np.clip(alpha, 0, 1)
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = os.path.join(folder, name + ".png")
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def grout_lines(w, h, cols, rows, width_px):
    x = np.arange(w) % (w / cols)
    y = np.arange(h) % (h / rows)
    gx = np.minimum(x, w / cols - x)
    gy = np.minimum(y, h / rows - y)
    return np.minimum(gx[None, :], gy[:, None]) < width_px


def wall(folder):
    """1.5 m wide, 3 m tall: tiled lower half, painted plaster above, grime, drips and cracks."""
    w, h = 512, 1024
    n1, n2, n3 = fbm(w, h, 4, 1), fbm(w, h, 12, 2), fbm(w, h, 48, 3)
    v = np.arange(h)[:, None] / h * np.ones((1, w))  # 0 floor, 1 ceiling
    tiled = v < 0.48
    plaster = mix(flat(w, h, (0.60, 0.63, 0.55)), (0.46, 0.47, 0.37), smooth(0.45, 0.75, n1))
    plaster = mix(plaster, (0.34, 0.31, 0.22), smooth(0.58, 0.8, n2) * 0.7)
    grout = grout_lines(w, h, 6, 24, 2.2)
    per_tile = rng_for(5).random((25, 6))
    ids = per_tile[(np.arange(h) * 24 // h)[:, None], (np.arange(w) * 6 // w)[None, :]]
    tiles = flat(w, h, (0.52, 0.66, 0.62)) * (0.86 + 0.22 * ids)[..., None]
    tiles = mix(tiles, (0.20, 0.20, 0.17), grout.astype(float))
    tiles = mix(tiles, (0.30, 0.26, 0.18), smooth(0.5, 0.8, n2) * 0.55)
    rgb = np.where(tiled[..., None], tiles, plaster)
    trim = (v >= 0.48) & (v < 0.50)
    rgb = np.where(trim[..., None], flat(w, h, (0.16, 0.30, 0.30)), rgb)
    skirting = v < 0.035
    rgb = np.where(skirting[..., None], flat(w, h, (0.10, 0.11, 0.10)), rgb)
    # Water drips from the ceiling and dirt rising from the floor.
    streak = noise(w, 8, 40, 9)[0:1, :] * noise(w, h, 10, 11)
    rgb = mix(rgb, (0.22, 0.18, 0.11), smooth(0.28, 0.62, streak) * smooth(0.45, 1.0, v) * 0.8)
    rgb = mix(rgb, (0.12, 0.10, 0.07), smooth(0.28, 0.0, v) * smooth(0.3, 0.7, n2) * 0.85)
    cracks = (np.abs(fbm(w, h, 5, 21) - 0.5) < 0.006) & (fbm(w, h, 3, 22) > 0.55)
    rgb = mix(rgb, (0.08, 0.07, 0.05), cracks.astype(float) * 0.85)
    rgb *= (0.88 + 0.24 * n3)[..., None]
    height = np.where(tiled, np.where(grout, 0.0, 0.6) + n3 * 0.08, 0.35 + n3 * 0.25 + n2 * 0.2)
    height = np.where(cracks, height - 0.5, height)
    save(folder, "wall_color", rgb)
    save(folder, "wall_normal", normal_from_height(height, 2.5))


def floor(folder):
    """1.5 m square: four vinyl tiles, worn, with scuffs and old stains."""
    s = 1024
    n1, n2, n3 = fbm(s, s, 5, 31), fbm(s, s, 16, 32), fbm(s, s, 96, 33)
    grout = grout_lines(s, s, 3, 3, 3)
    check = ((np.arange(s) * 3 // s)[:, None] + (np.arange(s) * 3 // s)[None, :]) % 2
    rgb = np.where(check[..., None] == 0, flat(s, s, (0.40, 0.42, 0.38)), flat(s, s, (0.30, 0.34, 0.31)))
    rgb = rgb * (0.8 + 0.4 * n2)[..., None]
    rgb = mix(rgb, (0.17, 0.13, 0.08), smooth(0.52, 0.76, n1) * 0.8)
    scuffs = np.abs(fbm(s, s, 7, 35) - 0.5) < 0.004
    rgb = mix(rgb, (0.09, 0.09, 0.08), scuffs.astype(float) * 0.6)
    rgb = mix(rgb, (0.07, 0.07, 0.06), grout.astype(float))
    rgb *= (0.88 + 0.24 * n3)[..., None]
    height = np.where(grout, 0.0, 0.5) + n3 * 0.1 + n2 * 0.05
    save(folder, "floor_color", rgb)
    save(folder, "floor_normal", normal_from_height(height, 2.0))


def ceiling(folder):
    s = 512
    n1, n3 = fbm(s, s, 4, 41), fbm(s, s, 128, 43, 3)
    grid = grout_lines(s, s, 2, 2, 4)
    rgb = flat(s, s, (0.50, 0.50, 0.46)) * (0.75 + 0.5 * n3)[..., None]
    ring = smooth(0.6, 0.66, n1) - smooth(0.66, 0.75, n1) * 0.5
    rgb = mix(rgb, (0.28, 0.20, 0.09), ring)
    rgb = mix(rgb, (0.14, 0.14, 0.13), grid.astype(float))
    save(folder, "ceiling_color", rgb)
    save(folder, "ceiling_normal", normal_from_height(np.where(grid, 0.9, 0.3) + n3 * 0.25, 2.0))


def metal(folder):
    s = 512
    n1, n2, n3 = fbm(s, s, 5, 51), fbm(s, s, 20, 52), fbm(s, s, 128, 53, 3)
    rust = smooth(0.5, 0.72, n1 * 0.7 + n2 * 0.3)
    rgb = flat(s, s, (0.55, 0.57, 0.58)) * (0.85 + 0.3 * n3)[..., None]
    rgb = mix(rgb, (0.30, 0.14, 0.06), rust)
    save(folder, "metal_color", rgb)
    save(folder, "metal_normal", normal_from_height(rust * 0.4 + n3 * 0.12, 1.5))


def wood(folder):
    s = 512
    n2, n3 = fbm(s, s, 8, 62), fbm(s, s, 64, 63)
    x = np.arange(s) / s
    y = np.arange(s) / s
    rings = np.sin((y[:, None] * 40 + n2 * 9) * np.pi) * 0.5 + 0.5
    plank = (np.arange(s) * 4 // s)[:, None] * np.ones((1, s), dtype=int)
    tone = rng_for(64).random(4)[plank]
    rgb = mix(flat(s, s, (0.42, 0.27, 0.13)), (0.24, 0.14, 0.07), rings * 0.7)
    rgb *= ((0.75 + 0.45 * tone) * (0.85 + 0.3 * n3))[..., None]
    gaps = grout_lines(s, s, 1, 4, 3)
    nails = (np.minimum(np.abs(x - 0.06), np.abs(x - 0.94))[None, :] < 0.012) & (np.abs((y * 4) % 1 - 0.5)[:, None] < 0.05)
    rgb = mix(rgb, (0.07, 0.05, 0.03), gaps.astype(float))
    rgb = mix(rgb, (0.18, 0.17, 0.16), nails.astype(float))
    save(folder, "wood_color", rgb)
    save(folder, "wood_normal", normal_from_height(np.where(gaps, 0.0, 0.6) + rings * 0.12 + n3 * 0.1, 2.0))


def fabric(folder):
    """Light cloth with weave and stains; tinted per material in Unity."""
    s = 512
    n1, n2 = fbm(s, s, 4, 71), fbm(s, s, 24, 72)
    weave = (np.sin(np.arange(s) * np.pi / 2)[None, :] * np.sin(np.arange(s) * np.pi / 2)[:, None]) * 0.5 + 0.5
    rgb = flat(s, s, (0.86, 0.85, 0.80)) * (0.86 + 0.14 * weave)[..., None]
    rgb = mix(rgb, (0.55, 0.45, 0.30), smooth(0.55, 0.75, n1) * 0.7)
    rgb *= (0.85 + 0.3 * n2)[..., None]
    save(folder, "fabric_color", rgb)
    save(folder, "fabric_normal", normal_from_height(weave * 0.15 + n2 * 0.6, 2.0))


def skin(folder):
    """Pale mottled skin with pores and a few veins; tinted per material in Unity (pink alive, green infected)."""
    s = 512
    blotch, fine, veins = fbm(s, s, 6, 75), fbm(s, s, 48, 76), fbm(s, s, 9, 77)
    rgb = flat(s, s, (0.96, 0.93, 0.90)) * (0.90 + 0.16 * fine)[..., None]
    rgb = mix(rgb, (0.80, 0.55, 0.50), smooth(0.52, 0.78, blotch) * 0.55)
    rgb = mix(rgb, (0.52, 0.55, 0.66), smooth(0.035, 0.0, np.abs(veins - 0.5)) * 0.35)
    grime, smears, specks = fbm(s, s, 5, 78), fbm(s, s, 13, 79), fbm(s, s, 40, 80)
    # Dirt is patchy and see-through enough that the face still reads in a dark hall.
    rgb = mix(rgb, (0.58, 0.46, 0.34), smooth(0.53, 0.72, grime) * 0.6)
    rgb = mix(rgb, (0.38, 0.30, 0.23), smooth(0.60, 0.73, smears) * 0.55)
    rgb = mix(rgb, (0.22, 0.17, 0.13), smooth(0.70, 0.78, specks) * 0.6)
    save(folder, "skin_color", rgb)
    save(folder, "skin_normal", normal_from_height(fine * 0.5 + blotch * 0.5, 1.2))


def grime(folder):
    """Worn, filthy clothing: weave, mud, soot, old dried stains and splashes. Tinted per material in Unity."""
    s = 512
    wave = np.sin(np.arange(s) * np.pi / 2)
    weave = (wave[None, :] * wave[:, None]) * 0.5 + 0.5
    mud, soot, wear = fbm(s, s, 4, 83), fbm(s, s, 9, 84), fbm(s, s, 26, 85)
    drops, old = fbm(s, s, 34, 86), fbm(s, s, 6, 87)
    rgb = flat(s, s, (0.92, 0.90, 0.86)) * (0.86 + 0.14 * weave)[..., None]
    rgb *= (0.82 + 0.34 * wear)[..., None]
    rgb = mix(rgb, (0.46, 0.34, 0.20), smooth(0.44, 0.66, mud) * 0.85)
    rgb = mix(rgb, (0.16, 0.14, 0.12), smooth(0.54, 0.70, soot) * 0.8)
    rgb = mix(rgb, (0.34, 0.10, 0.07), smooth(0.64, 0.74, old) * 0.6)
    rgb = mix(rgb, (0.22, 0.15, 0.08), smooth(0.68, 0.75, drops) * 0.9)
    save(folder, "grime_color", rgb)
    save(folder, "grime_normal", normal_from_height(weave * 0.15 + wear * 0.6 + mud * 0.4, 2.2))


def blood(folder):
    for i in range(3):
        s = 512
        yy, xx = np.mgrid[0:s, 0:s] / s - 0.5
        r = np.sqrt(xx * xx + yy * yy)
        wobble = fbm(s, s, 7, 81 + i * 3)
        shape = smooth(0.02, -0.02, r - 0.10 - wobble * 0.34 + 0.12)
        drops = smooth(0.70, 0.74, fbm(s, s, 22, 90 + i)) * smooth(0.48, 0.2, r)
        alpha = np.clip(shape + drops, 0, 1) * (0.75 + 0.25 * fbm(s, s, 30, 95 + i))
        rgb = mix(flat(s, s, (0.23, 0.008, 0.008)), (0.09, 0.004, 0.004), fbm(s, s, 9, 99 + i))
        save(folder, "blood%d" % i, rgb, alpha)


def screen(folder):
    """The monitor of a task console: green readout lines on dark glass."""
    w, h = 256, 160
    rgb = flat(w, h, (0.01, 0.07, 0.04))
    r = rng_for(7)
    for row in range(14, h - 12, 11):
        x = 12
        while x < w - 30:
            length = int(r.integers(8, 40))
            rgb[row:row + 4, x:min(x + length, w - 12)] = (0.25, 1.0, 0.45)
            x += length + int(r.integers(5, 14))
            if r.random() < 0.18:
                break
    rgb *= (0.8 + 0.2 * (np.arange(h) % 3 == 0))[:, None, None]
    save(folder, "screen_color", rgb)


def make_all(folder):
    os.makedirs(folder, exist_ok=True)
    for paint in (wall, floor, ceiling, metal, wood, fabric, skin, grime, blood, screen):
        paint(folder)
