"""Calcule la carte de la planete (bruit sur une sphere, donc sans raccord) et le grain de l'image.

Rouge = relief et cotes, vert = nuages, bleu = villes allumees la nuit.
"""
import sys, numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter
from PIL import Image

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
W, H = 3072, 1536
rng = np.random.default_rng(1977)
lon = (np.arange(W) + .5) / W * 2 * np.pi; lat = (.5 - (np.arange(H) + .5) / H) * np.pi
LO, LA = np.meshgrid(lon, lat); P = np.stack([np.cos(LA) * np.cos(LO), np.sin(LA), np.cos(LA) * np.sin(LO)]).astype(np.float32)
N = 64
treillis = [rng.random((N, N, N), dtype=np.float32) * 2 - 1 for _ in range(4)]

def bruit(p, k): return map_coordinates(treillis[k % 4], [(c % N) for c in p], order=1, mode="grid-wrap", prefilter=False)
def lisse(p, k):  # interpolation adoucie : evite les facettes du treillis
    f = np.floor(p); u = p - f; return bruit(f + u * u * u * (u * (u * 6 - 15) + 10), k)
def fbm(p, o, k=0, gain=.5, lac=2.03):
    s, a, t = 0, 1, 0
    for i in range(o): s = s + a * lisse(p + 7.3 * i, k + i); t += a; a *= gain; p = p * lac
    return s / t
def crete(p, o, k=0):
    s, a, t = 0, 1, 0
    for i in range(o): s = s + a * (1 - np.abs(lisse(p + 3.1 * i, k + i))) ** 2; t += a; a *= .5; p = p * 2.07
    return s / t
def seuil(x, a, b): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

print("relief")
q = P * 1.5 + 11; dev = np.stack([fbm(q + d, 4, i) for i, d in enumerate((0, 19, 37))])
h = fbm(P * 1.7 + 20 + dev * 1.1, 9, 1, .54); h = (h - h.mean()) / h.std()
terre = seuil(h, .12, .3); mont = crete(P * 7 + dev * 2 + 5, 7, 2); detail = fbm(P * 26 + 3, 5, 3)
relief = terre * (.34 + .5 * mont ** 1.5 + .12 * detail) + (1 - terre) * (.05 + .05 * seuil(h, -.5, .15) + .015 * detail)
glace = seuil(np.abs(LA) + .06 * detail + .05 * dev[0], 1.26, 1.44); relief = relief * (1 - glace) + glace * (.86 + .1 * detail)

print("nuages")
# Les vents etirent les nuages en longitude et les enroulent
vent = np.stack([fbm(P * 2.2 + 41 + d, 5, i + 1) for i, d in enumerate((0, 13, 29))])
pc = P * np.array([2.6, 5.4, 2.6], np.float32)[:, None, None] + vent * 2.6
c = fbm(pc + 60, 9, 2, .57); c = (c - c.mean()) / c.std(); fin = crete(P * 12 + vent * 5, 6, 1)
nuages = np.clip(seuil(c, .05, 1.7) * (.55 + .6 * fin), 0, 1) ** .9
nuages = np.clip(nuages + .22 * seuil(c, -.5, .8) * seuil(fin, .45, .9), 0, 1)

print("villes")
cote = np.exp(-((h - .34) / .3) ** 2) * terre; amas = seuil(fbm(P * 9 + 80, 5, 0), .0, .5); lat_ok = seuil(1.05 - np.abs(LA), 0, .3)
pts = rng.random((H, W)) ** 34; pts = gaussian_filter(pts, .7, mode="wrap") * 2.6 + gaussian_filter(pts, 2.4, mode="wrap") * 3.2
routes = seuil(crete(P * 30 + 9, 4, 3), .72, .95) * .5
villes = np.clip((pts + routes * amas) * cote * (amas * 1.5 + .05) * lat_ok, 0, 1)

rgb = np.stack([np.clip(relief, 0, 1), nuages, villes], -1); Image.fromarray((rgb * 255 + rng.random(rgb.shape) * .9).astype(np.uint8)).save(OUT + "/planete.jpg", quality=90, subsampling=0)
g = rng.normal(0, 1, (256, 256)); g = g - gaussian_filter(g, 2, mode="wrap"); g = g / np.abs(g).max(); a = np.zeros((256, 256, 4), np.uint8); a[..., :3] = np.where(g > 0, 255, 0)[..., None]; a[..., 3] = np.clip(np.abs(g) * 120, 0, 255); Image.fromarray(a).save(OUT + "/grain.png")
import os; print({f: os.path.getsize(OUT + "/" + f) for f in ("planete.jpg", "grain.png")})
