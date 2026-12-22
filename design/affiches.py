"""Peint les affiches des huit jeux fictifs qu'on voit sur les captures du site. Tout est calcule, aucune image externe.

python affiches.py dossier
"""
import sys, os, numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
from scipy.ndimage import gaussian_filter, zoom

OUT = sys.argv[1] if len(sys.argv) > 1 else "."; os.makedirs(OUT, exist_ok=True)
C = lambda h: np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], np.float32) / 255


class Peinture:
    def __init__(s, w, h, graine):
        s.w, s.h, s.r = w, h, np.random.default_rng(graine); s.y, s.x = np.mgrid[0:h, 0:w].astype(np.float32); s.u = (s.x - w / 2) / h; s.v = s.y / h; s.im = np.zeros((h, w, 3), np.float32)
    def ciel(s, *pal):
        p = np.linspace(0, 1, len(pal)); c = np.stack([C(x) for x in pal]); s.im[:] = np.stack([np.interp(s.v, p, c[:, k]) for k in range(3)], -1); return s
    def bruit(s, ex, ey, oct=5):
        t = np.zeros((s.h, s.w), np.float32); a = 1; tot = 0
        for o in range(oct):
            nx, ny = max(3, int(ex * 2 ** o)), max(3, int(ey * 2 ** o)); g = s.r.random((ny, nx)).astype(np.float32); t += a * zoom(g, (s.h / ny, s.w / nx), order=3)[:s.h, :s.w]; tot += a; a *= .5
        return t / tot
    def mele(s, m, c, k=1): m = np.clip(m, 0, 1)[..., None] * k; s.im = s.im * (1 - m) + (C(c) if isinstance(c, str) else c) * m; return s
    def lueur(s, x, y, r, c, k=1): d = np.hypot(s.u - x, s.v - y) / r; s.im += (C(c) * k) * np.exp(-d * d * 2.2)[..., None]; return s
    def disque(s, x, y, r, c, k=1): return s.mele((r - np.hypot(s.u - x, s.v - y)) * s.h + .5, c, k)
    def ligne(s, base, amp, f, oct=5, rude=.5):
        l = np.zeros(s.w, np.float32); a = 1; xs = np.arange(s.w) / s.h
        for o in range(oct): p = s.r.random(400); k = xs * f * 2 ** o + s.r.random() * 90; i = np.floor(k).astype(int); t = k - i; t = t * t * (3 - 2 * t); l += a * (p[i % 400] * (1 - t) + p[(i + 1) % 400] * t - .5); a *= rude
        return base - amp * l
    def relief(s, l, haut, bas=None, prof=.4): m = (s.v - l[None]) * s.h + .5; g = np.clip((s.v - l[None]) / prof, 0, 1)[..., None]; return s.mele(m, C(haut) * (1 - g) + C(bas or haut) * g)
    def etoiles(s, n, k=1, bas=.7):
        m = np.zeros((s.h, s.w), np.float32); m[(s.r.random(n) * s.h * bas).astype(int), (s.r.random(n) * s.w).astype(int)] = s.r.random(n) ** 4; s.im += (m + gaussian_filter(m, 1.1) * 3)[..., None] * k; return s
    def dessin(s, f, c, flou=0):
        q = Image.new("L", (s.w * 2, s.h * 2)); f(ImageDraw.Draw(q), lambda u, v: ((u * s.h + s.w / 2) * 2, v * s.h * 2)); q = q.resize((s.w, s.h), Image.LANCZOS); m = np.asarray(q, np.float32) / 255; return s.mele(gaussian_filter(m, flou) if flou else m, c)
    def fini(s, vig=.55):
        d = np.hypot(s.u / (s.w / s.h), s.v - .5) * 1.25; s.im *= (1 - vig * np.clip(d, 0, 1) ** 2.4)[..., None]; s.im += (s.r.random((s.h, s.w, 1)) - .5) * .035; return Image.fromarray((np.clip(s.im, 0, 1) * 255).astype(np.uint8))


def orbite(p):
    p.ciel("08040a", "2a0a12", "8c2a1e", "e88a4a").etoiles(1400, 1.2, .55); x, y, r = .22, .36, .27
    p.lueur(x, y, r * 1.7, "ff5a30", .35); d = np.hypot(p.u - x, p.v - y) / r; z = np.sqrt(np.clip(1 - d * d, 0, 1)); l = np.clip((-(p.u - x) * .75 - (p.v - y) * .5) / r + z * .45, 0, 1); b = p.bruit(5, 26, 5)
    p.mele((1 - d) * r * p.h + .5, (C("2a0508") + (C("ffb070") - C("2a0508")) * (l * (.55 + .75 * b))[..., None]))
    q = np.hypot((p.u - x) * .97 + (p.v - y) * .24, ((p.v - y) * .97 - (p.u - x) * .24) * 4.6) / r; an = np.clip(1 - np.abs(q - 1.62) / .3, 0, 1) * (.4 + .6 * np.sin(q * 70) ** 2); dev = ((p.v - y) * .97 - (p.u - x) * .24 > 0) | (d > 1); p.mele(an * dev * .8, "ffc79a")
    for b0, a, f, c, e in ((.74, .16, 2.2, "7a2018", "a83a22"), (.82, .13, 3.2, "46100f", "6a1b14"), (.93, .12, 4.5, "14060a", "050204")): p.relief(p.ligne(b0, a, f), c, e)
    def homme(d, P): x0, y0 = -.12, .855; d.ellipse([*P(x0 - .012, y0 - .072), *P(x0 + .012, y0 - .046)], fill=255); d.rounded_rectangle([*P(x0 - .015, y0 - .048), *P(x0 + .015, y0 - .012)], 12, fill=255); d.rectangle([*P(x0 - .012, y0 - .015), *P(x0 - .002, y0 + .03)], fill=255); d.rectangle([*P(x0 + .002, y0 - .015), *P(x0 + .012, y0 + .03)], fill=255)
    p.dessin(homme, "0a0306")
def phare(p):
    p.ciel("050b16", "0f2438", "2f5266", "6f8d8f"); n = p.bruit(4, 5, 6); p.mele((n - .45) * 2.6, "0a141f", .9); x, y = -.10, .40
    for s0, k in ((1, .62), (-1, .4)): a = np.arctan2(p.v - y, (p.u - x) * s0); p.im += (C("ffe7a8") * k) * (np.exp(-((a + .1) / .085) ** 2) * np.exp(-np.hypot(p.u - x, p.v - y) * 1.1) * (.7 + .5 * n))[..., None]
    p.relief(p.ligne(.79, .05, 5), "1b3444", "050d15", .22); r = p.ligne(.86, .07, 6, 6, .6)
    p.relief(p.ligne(.80, .16, 1.6, 5, .55) + np.clip(np.abs(np.arange(p.w) / p.h - p.w / 2 / p.h - x) - .1, 0, 1) * 1.1, "0b1119", "03060a")
    def tour(d, P): d.polygon([P(x - .042, .82), P(x - .026, .45), P(x + .026, .45), P(x + .042, .82)], fill=255); d.rectangle([*P(x - .036, .437), *P(x + .036, .452)], fill=255); d.polygon([P(x - .028, .378), P(x, .345), P(x + .028, .378)], fill=255); d.rectangle([*P(x - .02, .378), *P(x - .015, .44)], fill=255); d.rectangle([*P(x + .015, .378), *P(x + .02, .44)], fill=255)
    p.dessin(tour, "0a0f16"); p.lueur(x, .408, .035, "fff1c0", 1.6).lueur(x, .408, .16, "ffd98a", .4); p.relief(r + .06, "0e2230", "02060b", .12)
def vallee(p):
    p.ciel("9fc0d6", "cfdfe6", "eef0ea"); p.lueur(.2, .3, .3, "ffffff", .5)
    for i, (b, a, f) in enumerate(((.40, .34, 1.5), (.52, .28, 2), (.64, .22, 2.8), (.77, .17, 3.6))): t = i / 3; h = C("8fb0c6") * (1 - t) + C("17344a") * t; b0 = C("c9dbe3") * (1 - t) + C("2c5068") * t; hx = lambda c: "".join(f"{int(v * 255):02x}" for v in c); p.relief(p.ligne(b, a, f, 7, .52), hx(h), hx(b0), .22)
    def pins(d, P):
        for _ in range(170):
            x = p.r.uniform(-1, 1); y = 1.02 - p.r.random() * .06; h = p.r.uniform(.07, .24) * (.55 + abs(x))
            for k in range(6): q = k / 6; d.polygon([P(x, y - h * (1 - q * .82)), P(x - h * .05 * (1 + q * 3.2), y - h * (.72 - q * .74)), P(x + h * .05 * (1 + q * 3.2), y - h * (.72 - q * .74))], fill=255)
    p.dessin(pins, "071520")
def neon(p):
    p.ciel("0a0420", "3b0d5e", "c22a8a", "ff9a6a"); p.lueur(0, .52, .4, "ff5fb0", .5); m = np.sin(np.clip(p.v - .3, 0, 1) * 190) > (p.v - .56) * 7; p.mele(((.2 - np.hypot(p.u, p.v - .44)) * p.h + .5) * np.where(p.v > .42, m, 1), "ffd27a")
    for c, n, hm, lum in (("5a1a80", 60, .26, .25), ("230a44", 46, .36, .6), ("0b0420", 26, .30, 1)):
        for _ in range(n):
            x = p.r.uniform(-1, 1); w0 = p.r.uniform(.03, .085); h = p.r.uniform(.07, hm) * (.4 + min(1, abs(x) * 1.7)); X0, X1 = [int(np.clip((q) * p.h + p.w / 2, 0, p.w)) for q in (x - w0 / 2, x + w0 / 2)]; Y = int((.66 - h) * p.h); Yb = int(.66 * p.h)
            if X1 - X0 < 6: continue
            p.im[Y:Yb, X0:X1] = C(c); s0 = max(5, p.h // 130)
            for yy in range(Y + s0, Yb - s0, s0 * 2):
                for xx in range(X0 + s0, X1 - s0, s0 * 2):
                    if p.r.random() < .33: p.im[yy:yy + s0 // 2 + 1, xx:xx + s0 // 2 + 1] = C(["ffd27a", "7af0ff", "ff7ad0"][p.r.integers(3)]) * lum
    sol = p.v > .66; z = 1 / np.clip(p.v - .655, .002, 1); g = np.maximum(np.exp(-(((p.u * z * .9) % 1 - .5) / .035) ** 2), np.exp(-(((z * .55) % 1 - .5) / .06) ** 2)); p.im = np.where(sol[..., None], C("0c0322") + C("ff3fae") * (g * np.clip((p.v - .66) * 5, 0, 1) * .9)[..., None] + C("ff6fb0") * (np.exp(-(p.v - .66) * 16) * .6)[..., None], p.im)
def sable(p):
    p.ciel("f2b56a", "f7cf8f", "fbe6bd"); p.disque(.16, .27, .10, "fffbe8").lueur(.16, .27, .34, "fff2c4", .35)
    for b, a, f, h, o in ((.52, .10, 1.1, "e2a566", "c98246"), (.63, .16, .9, "cf8a4a", "9c5429"), (.78, .2, .8, "a85a2b", "5a2614")):
        l = p.ligne(b, a, f, 2, .3); p.relief(l, h, o, .3); q = p.v - l[None]; e = np.clip(gaussian_filter(np.gradient(l) * p.h, p.h * .02) * 3, 0, 1); p.mele(np.where(q > 0, np.clip(1 - q * 5, 0, 1), 0) * e[None] * .6, "5a2a18"); p.mele(np.where(q > 0, (np.sin((q * 1.6 + p.bruit(3, 3, 3) * .25) * 420) * .5 + .5) * .1, 0), "ffe0ac")
    def car(d, P):
        for i in range(7): x = -.30 + i * .052; y = .655 + i * .006; d.ellipse([*P(x - .010, y - .021), *P(x + .012, y)], fill=255); d.rectangle([*P(x - .008, y - .008), *P(x - .004, y + .014)], fill=255); d.rectangle([*P(x + .006, y - .008), *P(x + .010, y + .014)], fill=255); d.ellipse([*P(x + .010, y - .036), *P(x + .021, y - .026)], fill=255); d.line([P(x + .009, y - .012), P(x + .015, y - .03)], fill=255, width=6)
    p.dessin(car, "2c120a")
def mer(p):
    p.ciel("5fd0d0", "1c7f99", "0b3f5e", "041524"); a = np.arctan2(p.u - .1, p.v + .25); n = np.interp(a, np.linspace(-1.6, 1.6, 90), p.r.random(90)); p.im += C("bff6ee") * (np.clip(n - .5, 0, 1) * np.exp(-p.v * 2.3) * .9)[..., None]; p.lueur(.1, -.05, .3, "e8fff6", .7)
    def baleine(d, P): d.ellipse([*P(-.30, .33), *P(.12, .47)], fill=255); d.polygon([P(.02, .36), P(.30, .40), P(.02, .455)], fill=255); d.polygon([P(.27, .40), P(.40, .325), P(.36, .40), P(.41, .455)], fill=255); d.polygon([P(-.13, .45), P(-.05, .56), P(-.02, .45)], fill=255)
    p.dessin(baleine, "083247", 1.2)
    def plongeur(d, P): x, y = -.02, .70; d.ellipse([*P(x - .013, y - .013), *P(x + .005, y + .005)], fill=255); d.line([P(x, y), P(x + .05, y + .02)], fill=255, width=26); d.line([P(x + .05, y + .02), P(x + .09, y + .015)], fill=255, width=12); d.line([P(x + .05, y + .022), P(x + .088, y + .04)], fill=255, width=12)
    p.dessin(plongeur, "02101b"); b = np.zeros((p.h, p.w), np.float32); q = p.r.random((90, 3))
    for u, v, r in q: b = np.maximum(b, np.exp(-(np.hypot(p.u - (u * 1.8 - .9), p.v - v) / (.002 + r * .003)) ** 2) * .5)
    p.im += b[..., None] * C("c8fff4"); p.relief(p.ligne(.95, .16, 3, 6, .6), "03131f", "010810")
def canopee(p):
    p.ciel("f1f6b8", "a9cf7a", "3f7d4a", "0f3322"); p.lueur(.05, .22, .4, "ffffd8", .6)
    for t in range(4):
        k = t / 3; c = C("7fb56a") * (1 - k) + C("061a12") * k
        def bois(d, P):
            for _ in range(9 - t): x = p.r.uniform(-1, 1); w = .008 + .016 * t; x += np.sign(x) * .06 * t; d.polygon([P(x - w * .7, -.02), P(x + w * .7, -.02), P(x + w, .9), P(x + w * 2.4, 1.05), P(x - w * 2.4, 1.05), P(x - w, .9)], fill=255)
            for _ in range(80 + 30 * t): x = p.r.uniform(-1.1, 1.1); y = (p.r.random() ** 2) * (.24 - .02 * t); r = p.r.uniform(.03, .1); d.ellipse([*P(x - r * 1.5, y - r * .6), *P(x + r * 1.5, y + r * .5)], fill=255)
        p.dessin(bois, c, 3 - t if t < 3 else 0); p.relief(p.ligne(.80 + .06 * t, .1, 4, 6, .6), "".join(f"{int(v * 255):02x}" for v in c))
        if t < 3: a = np.arctan2(p.u + .3, p.v + .5); n = np.interp(a, np.linspace(-1.6, 1.6, 120), p.r.random(120)); p.im += C("fdffc4") * (np.clip(n - .62, 0, 1) * .55 * np.exp(-p.v * 1.2))[..., None]
def monolithe(p):
    p.ciel("03040c", "101a3a", "35406e", "c08a8a"); p.etoiles(2600, 1.4, .75); v = p.bruit(3, 3, 6); b = np.exp(-(((p.v - .3) + p.u * .5) / .17) ** 2); p.im += (C("8a7ad0") * .55) * (b * np.clip(v - .35, 0, 1) * 2)[..., None]
    p.lueur(0, .78, .34, "ffc49a", .4); p.dessin(lambda d, P: d.rectangle([*P(-.085, .24), *P(.085, .84)], fill=255), "020308"); p.mele((np.abs(p.u - .083) < .002) & (p.v > .24) & (p.v < .84), "ffd9b8", .8)
    p.relief(p.ligne(.82, .03, 3), "15131f", "030308", .15)
    def gens(d, P):
        for x in (-.21, -.185, -.15, .14, .17): d.ellipse([*P(x - .005, .800), *P(x + .005, .811)], fill=255); d.rounded_rectangle([*P(x - .006, .811), *P(x + .006, .848)], 6, fill=255)
    p.dessin(gens, "020206")


F = r"C:\Windows\Fonts"; L = [("ORBITE ROUGE", orbite, "bahnschrift.ttf", "ffe6d0"), ("Dernier Phare", phare, "georgiab.ttf", "fff0c8"), ("VALLÉE FROIDE", vallee, "ariblk.ttf", "0f2c40"), ("NÉON 88", neon, "impact.ttf", "ffffff"), ("SABLE", sable, "georgia.ttf", "5a2414"), ("HAUTE MER", mer, "bahnschrift.ttf", "eafffb"), ("Canopée", canopee, "georgiab.ttf", "fbffe0"), ("MONOLITHE", monolithe, "ariblk.ttf", "f4e4e0")]
for i, (nom, f, police, c) in enumerate(L, 1):
    p = Peinture(1920, 1080, i * 7); f(p); p.fini().save(f"{OUT}/fond{i}.jpg", quality=90)
    p = Peinture(600, 900, i * 7); f(p); im = p.fini(.4); d = ImageDraw.Draw(im); mots = nom.split(); t = 200
    while True:
        ft = ImageFont.truetype(os.path.join(F, police), t); 
        if max(d.textlength(m, font=ft) for m in mots) < 500: break
        t -= 4
    y = 60
    for m in mots: d.text((300 - d.textlength(m, font=ft) / 2, y), m, font=ft, fill="#" + c); y += int(t * 1.02)
    im.save(f"{OUT}/affiche{i}.jpg", quality=92)
