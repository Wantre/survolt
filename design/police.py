"""Dessine les deux polices de Survolt.

Survolt Bloc  : blocs pleins, fentes horizontales, coins tranches a 45 degres.
Survolt Trait : la meme ossature en fil fin et large.

Chaque lettre est decrite sur une grille de 10 unites de haut. On assemble des formes, on en
retranche d'autres, puis on relit le contour exact.
"""
import sys, os
import numpy as np, cv2
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.feaLib.builder import addOpenTypeFeaturesFromString

OUT = sys.argv[1] if len(sys.argv) > 1 else "."
U, PX, BAS, HAUT = 70, 40, 4, 15          # unites de police par case, pixels par case, marge sous/sur la ligne


class Toile:
    def __init__(s, w): s.w = w; s.m = np.zeros(((HAUT + BAS) * PX, int((w + 6) * PX)), np.uint8)
    def _p(s, pts): return np.array([[round((x + 3) * PX), round((HAUT - y) * PX)] for x, y in pts], np.int32)
    def _peindre(s, pts, v):
        # fillPoly inclut le bord : on peint a double resolution pour garder des aretes justes
        t = np.zeros((s.m.shape[0] * 2, s.m.shape[1] * 2), np.uint8); cv2.fillPoly(t, [s._p(pts) * 2], 255)
        s.m[t[::2, ::2] > 0] = v
    def plus(s, *pts): s._peindre(pts, 255); return s
    def moins(s, *pts): s._peindre(pts, 0); return s
    def r(s, x0, y0, x1, y1): return s.plus((x0, y0), (x1, y0), (x1, y1), (x0, y1))
    def f(s, x0, y0, x1, y1): return s.moins((x0, y0), (x1, y0), (x1, y1), (x0, y1))
    def contours(s):
        cs, h = cv2.findContours(s.m, cv2.RETR_CCOMP, cv2.CHAIN_APPROX_NONE); res = []
        for c, hh in zip(cs, h[0] if h is not None else []):
            a = cv2.approxPolyDP(c, 2.2, True)[:, 0, :]
            if len(a) < 3: continue
            pts = [(round((x / PX - 3) * 10) / 10 * U, round((HAUT - y / PX) * 10) / 10 * U) for x, y in a]
            net = [p for i, p in enumerate(pts) if p != pts[i - 1]]
            # points alignes : inutiles
            net = [p for i, p in enumerate(net) if abs((p[0] - net[i - 1][0]) * (net[(i + 1) % len(net)][1] - p[1]) - (p[1] - net[i - 1][1]) * (net[(i + 1) % len(net)][0] - p[0])) > 1]
            if len(net) < 3: continue
            aire = sum(net[i - 1][0] * net[i][1] - net[i][0] * net[i - 1][1] for i in range(len(net)))
            trou = hh[3] >= 0
            if (aire > 0) != trou: net.reverse()   # plein dans le sens horaire, trou en sens inverse
            res.append([(int(x), int(y)) for x, y in net])
        return res


# ------------------------------------------------------------------ BLOC
def bloc():
    G = {}
    def g(c, w): t = Toile(w); G[c] = t; return t
    def plein(c, w=11): return g(c, w).r(0, 0, w, 10)
    A = 3.7                                                     # epaisseur d'un fut
    plein("A").moins((0, 10), (0, 6.4), (3.6, 10)).f(A, 5.5, 7.3, 6.6).f(A, 0, 7.3, 2.9)
    plein("B").f(A, 6.3, 7.4, 7.4).f(A, 2.6, 7.4, 3.7).moins((11, 10), (9.2, 10), (11, 8.2)).moins((11, 5.9), (10, 4.9), (11, 3.9)).moins((11, 0), (9.2, 0), (11, 1.8))
    plein("C").f(A, 3.3, 11, 6.7).moins((0, 10), (0, 7.2), (2.8, 10))
    plein("D").f(A, 3.1, 7.3, 6.9).moins((11, 10), (7.8, 10), (11, 6.8)).moins((11, 0), (7.8, 0), (11, 3.2))
    plein("E").f(A, 6.3, 11, 7.4).f(A, 2.6, 11, 3.7).moins((11, 6.3), (8.4, 6.3), (11, 3.7))
    plein("F").f(A, 6.3, 11, 7.4).f(A, 0, 11, 3.7).moins((11, 6.3), (8.4, 6.3), (11, 3.7))
    plein("G").f(A, 3.1, 7.3, 6.9).f(7.2, 5.8, 11, 6.9).moins((0, 10), (0, 7.2), (2.8, 10))
    plein("H").f(A, 6.4, 7.3, 10).f(A, 0, 7.3, 3.8)
    g("I", A).r(0, 0, A, 10)
    plein("J", 10).f(0, 4.4, 6.3, 10).f(A, 3.1, 6.3, 10).moins((0, 0), (2.6, 0), (0, 2.6))
    g("K", 11.4).r(0, 0, A, 10).plus((4.3, 5), (7.0, 10), (11.4, 10), (8.4, 5), (11.4, 0), (7.0, 0))
    plein("L", 10).f(A, 3.1, 10, 10).moins((10, 3.2), (8, 3.2), (10, 1.2))
    plein("M", 14.6).moins((5.0, 10), (9.6, 10), (7.3, 6.4)).moins((A, 0), (A, 5.6), (6.5, 0)).moins((10.9, 0), (10.9, 5.6), (8.1, 0))
    plein("N", 11.6).moins((5.0, 10), (7.9, 10), (7.9, 5.4)).moins((A, 0), (6.6, 0), (A, 4.6))
    plein("O").f(A, 3.1, 7.3, 6.9).moins((0, 10), (0, 7.2), (2.8, 10)).moins((11, 0), (8.2, 0), (11, 2.8))
    plein("P").f(A, 6.1, 7.4, 7.3).f(A, 0, 11, 3.4).moins((11, 10), (8.8, 10), (11, 7.8))
    plein("Q").f(A, 3.1, 7.3, 6.9).moins((0, 10), (0, 7.2), (2.8, 10)).moins((6.9, 4.5), (7.7, 4.5), (11, .8), (11, 0), (10.6, 0))
    plein("R").f(A, 6.1, 7.4, 7.3).f(A, 0, 11, 3.4).moins((11, 10), (8.8, 10), (11, 7.8)).plus((4.3, 2.8), (8.7, 2.8), (11.2, 0), (6.7, 0))
    plein("S").f(A, 6.3, 11, 7.4).f(0, 2.6, 7.3, 3.7).moins((0, 10), (0, 7.4), (2.6, 10)).moins((11, 0), (8.4, 0), (11, 2.6))
    g("T", 11).r(0, 6.9, 11, 10).r(3.65, 0, 7.35, 10).moins((0, 6.9), (0, 8.5), (1.6, 6.9)).moins((11, 6.9), (11, 8.5), (9.4, 6.9))
    plein("U").f(A, 3.1, 7.3, 10).moins((0, 0), (2.8, 0), (0, 2.8))
    g("V", 11.6).plus((0, 10), (4.1, 10), (5.8, 4.2), (7.5, 10), (11.6, 10), (8.1, 0), (3.5, 0))
    g("W", 16.6).plus((0, 10), (3.9, 10), (4.9, 4.4), (6.4, 10), (10.2, 10), (11.7, 4.4), (12.7, 10), (16.6, 10), (14, 0), (9.6, 0), (8.3, 4.6), (7, 0), (2.6, 0))
    g("X", 11.6).plus((0, 10), (4.4, 10), (5.8, 7.2), (7.2, 10), (11.6, 10), (8.3, 5), (11.6, 0), (7.2, 0), (5.8, 2.8), (4.4, 0), (0, 0), (3.3, 5))
    g("Y", 11.6).plus((0, 10), (4.2, 10), (5.8, 7), (7.4, 10), (11.6, 10), (7.65, 3.6), (7.65, 0), (3.95, 0), (3.95, 3.6))
    plein("Z").moins((0, 6.9), (6.2, 6.9), (0, 1.9)).moins((11, 3.1), (4.8, 3.1), (11, 8.1))
    # Chiffres, tous de la meme largeur pour que les nombres ne sautent pas
    D = 10; B = 3.4
    plein("0", D).f(B, 3, 6.6, 7).moins((D, 10), (7.4, 10), (D, 7.4)).moins((0, 0), (2.6, 0), (0, 2.6))
    g("1", D).r(3.6, 0, 7.2, 10).plus((3.6, 10), (1.2, 7.6), (1.2, 6.2), (3.6, 6.2))
    plein("2", D).f(0, 6.3, 6.6, 7.4).f(B, 2.6, D, 3.7).moins((D, 10), (7.6, 10), (D, 7.6))
    plein("3", D).f(0, 6.3, 6.6, 7.4).f(0, 2.6, 6.6, 3.7).moins((0, 6.3), (2.6, 6.3), (0, 3.7)).moins((D, 10), (7.6, 10), (D, 7.6))
    plein("4", D).f(B, 5.8, 6.6, 10).f(0, 0, 6.6, 2.9)
    plein("5", D).f(B, 6.3, D, 7.4).f(0, 2.6, 6.6, 3.7).moins((D, 0), (7.6, 0), (D, 2.4))
    plein("6", D).f(B, 6.3, D, 7.4).f(B, 2.6, 6.6, 3.7).moins((0, 10), (0, 7.6), (2.4, 10))
    g("7", D).plus((0, 10), (D, 10), (D, 7), (6.4, 0), (2.4, 0), (5.9, 7), (0, 7))
    plein("8", D).f(B, 6.3, 6.6, 7.4).f(B, 2.6, 6.6, 3.7).moins((0, 5.7), (.7, 5), (0, 4.3)).moins((D, 5.7), (D - .7, 5), (D, 4.3))
    plein("9", D).f(B, 6.3, 6.6, 7.4).f(0, 2.6, 6.6, 3.7).moins((D, 0), (7.6, 0), (D, 2.4))
    # Signes
    g(".", 3).r(0, 0, 3, 2.7); g(",", 3).plus((0, 2.7), (3, 2.7), (3, .4), (1.2, -1.6), (0, -1.6))
    g(":", 3).r(0, .8, 3, 3.5).r(0, 6, 3, 8.7); g("-", 6).r(0, 3.8, 6, 6); g("+", 9).r(0, 3.9, 9, 6.1).r(3.4, .5, 5.6, 9.5)
    g("×", 8.6).plus((0, 8), (2.9, 8), (4.3, 6.3), (5.7, 8), (8.6, 8), (5.9, 4.8), (8.6, 1.6), (5.7, 1.6), (4.3, 3.3), (2.9, 1.6), (0, 1.6), (2.7, 4.8))
    g("%", 14).r(0, 5.4, 5.4, 10).f(2.1, 7.1, 3.3, 8.3).r(8.6, 0, 14, 4.6).f(10.7, 1.7, 11.9, 2.9).plus((9.2, 10), (11.8, 10), (4.8, 0), (2.2, 0))
    g("/", 7).plus((4.2, 10), (7, 10), (2.8, 0), (0, 0)); g("'", 2.8).plus((0, 10), (2.8, 10), (2.2, 6.4), (.6, 6.4)); g("’", 2.8).plus((0, 10), (2.8, 10), (2.2, 6.4), (.6, 6.4))
    g("!", 3.4).r(0, 3.7, 3.4, 10).r(0, 0, 3.4, 2.6); g("?", 10).r(0, 6.9, 10, 10).r(6.4, 3.7, 10, 10).r(3.2, 3.7, 10, 5.4).r(3.2, 0, 6.8, 2.6)
    g("(", 4.6).plus((4.6, 10), (2.2, 10), (0, 7.8), (0, 2.2), (2.2, 0), (4.6, 0), (4.6, 2.4), (3.4, 3.4), (3.4, 6.6), (4.6, 7.6)); g(")", 4.6).plus((0, 10), (2.4, 10), (4.6, 7.8), (4.6, 2.2), (2.4, 0), (0, 0), (0, 2.4), (1.2, 3.4), (1.2, 6.6), (0, 7.6))
    g("&", 11).r(0, 0, 11, 10).f(3.4, 6.3, 6.4, 7.4).f(3.4, 2.6, 6.4, 3.7).f(8.4, 5.4, 11, 10)
    # Accents : une seule tranche oblique au-dessus de la lettre
    aigu, grave = [(4.2, 11), (7, 11), (9.4, 13.2), (6.6, 13.2)], [(6.8, 11), (4, 11), (1.6, 13.2), (4.4, 13.2)]
    circ, trema = [(1.8, 11), (4.4, 11), (5.5, 12), (6.6, 11), (9.2, 11), (6.8, 13.2), (4.2, 13.2)], None
    for n, base, forme in [("É", "E", aigu), ("È", "E", grave), ("Ê", "E", circ), ("À", "A", grave), ("Â", "A", circ), ("Ô", "O", circ), ("Û", "U", circ), ("Ù", "U", grave)]:
        t = Toile(11); t.m[:] = G[base].m; t.plus(*forme); G[n] = t
    for n, base in [("Ë", "E"), ("Ï", "I"), ("Ü", "U"), ("Ö", "O")]:
        t = Toile(G[base].w); t.m[:] = G[base].m; k = G[base].w / 2; t.r(k - 3.2 if base != "I" else k - 2.4, 11, k - .5, 12.9).r(k + .5, 11, k + 3.2 if base != "I" else k + 2.4, 12.9); G[n] = t
    t = Toile(A); t.m[:] = G["I"].m; t.plus((-.7, 11), (1.1, 11), (1.85, 11.8), (2.6, 11), (4.4, 11), (2.9, 13.2), (.8, 13.2)); G["Î"] = t
    t = Toile(11); t.m[:] = G["C"].m; t.plus((4.4, -.6), (7.2, -.6), (5.6, -2.8), (2.8, -2.8)); G["Ç"] = t
    return G


# ------------------------------------------------------------------ TRAIT
E = 1.24
def segment(t, a, b, debut, fin):
    (x0, y0), (x1, y1) = a, b; L = np.hypot(x1 - x0, y1 - y0); ux, uy = (x1 - x0) / L, (y1 - y0) / L; nx, ny = -uy * E / 2, ux * E / 2
    t.plus((x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny))
def noeud(t, p, a, b):
    droit = lambda q: abs(q[0] - p[0]) < .01 or abs(q[1] - p[1]) < .01; h = E / 2; x, y = p
    if droit(a) and droit(b): t.r(x - h, y - h, x + h, y + h)
    else: k = h * .4142; t.plus((x - h, y - k), (x - k, y - h), (x + k, y - h), (x + h, y - k), (x + h, y + k), (x + k, y + h), (x - k, y + h), (x - h, y + k))

def trait():
    e = E / 2; L, B, T = e, e, 10 - e; G = {}
    def g(c, w, *lignes):
        t = Toile(w); G[c] = t
        for l in lignes:
            ferme = l[0] == l[-1] and len(l) > 2
            for i in range(len(l) - 1): segment(t, l[i], l[i + 1], i == 0, i == len(l) - 2)
            for i in range(1, len(l) - 1): noeud(t, l[i], l[i - 1], l[i + 1])
            if ferme: noeud(t, l[0], l[-2], l[1])
        return t
    W = 10.6; R = W - e; c = 2
    g("A", W, [(L, 0), (L, T - c), (L + c, T), (R, T), (R, 0)], [(L, 3.7), (R, 3.7)])
    g("B", W, [(L, B), (L, T), (R - 1.6, T), (R - .4, T - 1.2), (R - .4, 6.3), (R - 1.6, 5.1), (R, 3.6), (R, B + 1.2), (R - 1.2, B), (L, B)], [(L, 5.1), (R - 1.6, 5.1)])
    g("C", W, [(W, T), (L + c, T), (L, T - c), (L, B), (W, B)])
    g("D", W, [(L, B), (L, T), (R - c, T), (R, T - c), (R, B + c), (R - c, B), (L, B)])
    g("E", W - .6, [(W - .6, T), (L, T), (L, B), (W - .6, B)], [(L, 5), (W - 2.4, 5)])
    g("F", W - .6, [(W - .6, T), (L, T), (L, 0)], [(L, 5), (W - 2.4, 5)])
    g("G", W, [(W, T), (L + c, T), (L, T - c), (L, B), (R, B), (R, 5), (5.6, 5)])
    g("H", W, [(L, 0), (L, 10)], [(R, 0), (R, 10)], [(L, 5), (R, 5)])
    g("I", E, [(L, 0), (L, 10)])
    g("J", W - 1, [(R - 1, 10), (R - 1, B + c), (R - 1 - c, B), (L, B), (L, 3.2)])
    g("K", W, [(L, 0), (L, 10)], [(L, 5), (4.6, 5), (9.6, 10)], [(4.6, 5), (9.6, 0)])
    g("L", W - 1, [(L, 10), (L, B), (W - 1, B)])
    g("M", 13, [(L, 0), (L, T), (13 - e - c, T), (13 - e, T - c), (13 - e, 0)], [(6.5, T), (6.5, 3.4)])
    g("N", W + .6, [(L, 0), (L, T), (L + 1.6, T), (R - 1, B), (R + .6, B), (R + .6, 10)])
    O = [(L, B), (L, T - c), (L + c, T), (R, T), (R, B + c), (R - c, B), (L, B)]
    g("O", W, O); g("Q", W, O, [(6.2, 4.2), (W + .6, -.2)])
    P = [(L, 0), (L, T), (R - c, T), (R, T - c), (R, 4.2), (L, 4.2)]
    g("P", W, P); g("R", W, P, [(5.8, 4.2), (9.8, 0)])
    g("S", W, [(W, T), (L + c, T), (L, T - c), (L, 5), (R, 5), (R, B + c), (R - c, B), (0, B)])
    g("T", W, [(0, T), (W, T)], [(W / 2, T), (W / 2, 0)])
    g("U", W, [(L, 10), (L, B + c), (L + c, B), (R, B), (R, 10)])
    g("V", W, [(.5, 10), (W / 2 - .7, B), (W / 2 + .7, B), (W - .5, 10)])
    g("W", 14, [(L, 10), (L, B), (14 - e - c, B), (14 - e, B + c), (14 - e, 10)], [(7, B), (7, 6.6)])
    g("X", W, [(.7, 10), (W - .7, 0)], [(W - .7, 10), (.7, 0)])
    g("Y", W, [(L, 10), (L, 6.6), (L + 1.8, 4.8), (R - 1.8, 4.8), (R, 6.6), (R, 10)], [(W / 2, 4.8), (W / 2, 0)])
    g("Z", W, [(0, T), (R - .3, T), (L + .3, B), (W, B)])
    D = 9.6; R = D - e
    g("0", D, [(L, B + c), (L, T), (R - c, T), (R, T - c), (R, B), (L + c, B), (L, B + c)])
    g("1", D, [(1.8, 7), (4.6, T), (5.4, T), (5.4, 0)]); g("2", D, [(0, T), (R - c, T), (R, T - c), (R, 5), (L, 5), (L, B), (D, B)])
    g("3", D, [(0, T), (R - c, T), (R, T - c), (R, B), (0, B)], [(2.6, 5), (R, 5)]); g("4", D, [(L, 10), (L, 3.8), (D, 3.8)], [(R - 1.4, 10), (R - 1.4, 0)])
    g("5", D, [(D, T), (L, T), (L, 5), (R, 5), (R, B + c), (R - c, B), (0, B)]); g("6", D, [(D, T), (L + c, T), (L, T - c), (L, B), (R, B), (R, 5), (L, 5)])
    g("7", D, [(0, T), (R, T), (R, 7), (4.4, 0)]); g("8", D, [(L, B), (L, T), (R, T), (R, B), (L, B)], [(L, 5), (R, 5)]); g("9", D, [(R, 5), (L, 5), (L, T), (R, T), (R, B + c), (R - c, B), (0, B)])
    g(".", 1.5).r(0, 0, 1.5, 1.5); g(",", 1.5).plus((0, 1.5), (1.5, 1.5), (1.5, .2), (.4, -1.4), (0, -1.4)); g(":", 1.5).r(0, 1.4, 1.5, 2.9).r(0, 6.6, 1.5, 8.1)
    g("-", 6, [(0, 5), (6, 5)]); g("+", 8, [(0, 5), (8, 5)], [(4, 1), (4, 9)]); g("×", 7.6, [(.4, 8.2), (7.2, 1.4)], [(7.2, 8.2), (.4, 1.4)]); g("/", 6.6, [(6, 10), (.6, 0)])
    g("%", 13, [(L, 6.4), (L, T), (4, T), (4, 6.4), (L, 6.4)], [(13 - 4, B), (13 - 4, 3.6), (13 - e, 3.6), (13 - e, B), (13 - 4, B)], [(10.2, 10), (2.8, 0)])
    g("'", E, [(L, 10), (L, 7)]); g("’", E, [(L, 10), (L, 7)]); g("!", 1.5).r(.2, 3, 1.3, 10).r(0, 0, 1.5, 1.5); g("?", D, [(0, T), (R - c, T), (R, T - c), (R, 5), (4.6, 5), (4.6, 3)]).r(3.9, 0, 5.4, 1.5)
    g("(", 3.4, [(3.2, 10), (L, 7.4), (L, 2.6), (3.2, 0)]); g(")", 3.4, [(.2, 10), (3.4 - e, 7.4), (3.4 - e, 2.6), (.2, 0)]); g("°", 4.4, [(L, 6.6), (L, T), (4.4 - e, T), (4.4 - e, 6.6), (L, 6.6)])
    def sur(n, base, *lignes):
        t = g(n, G[base].w, *lignes); t.m |= G[base].m
    for n, b in (("É", "E"),): sur(n, b, [(4, 11.4), (7, 13)])
    for n, b in (("È", "E"), ("À", "A"), ("Ù", "U")): sur(n, b, [(3.4, 13), (6.4, 11.4)])
    for n, b in (("Ê", "E"), ("Â", "A"), ("Ô", "O"), ("Û", "U")): sur(n, b, [(2.6, 11.3), (5.2, 13), (7.8, 11.3)])
    sur("Î", "I", [(-1.6, 11.3), (E / 2, 13), (E + 1.6, 11.3)])
    for n, b in (("Ë", "E"), ("Ï", "I"), ("Ü", "U"), ("Ö", "O")): k = G[b].w / 2; d = 1.5 if b == "I" else 2; sur(n, b, [(k - d - .6, 12), (k - d + .6, 12)], [(k + d - .6, 12), (k + d + .6, 12)])
    sur("Ç", "C", [(6, 0), (4.4, -2.4)])
    return G


def fabriquer(nom, formes, approche, graisse, crenage):
    noms, larg, gl, cmap = [".notdef", "space"], {".notdef": (600, 0), "space": (int(U * (4.4 if nom.endswith("Bloc") else 6.4)), 0)}, {}, {32: "space", 160: "space", 0x202F: "space"}
    vide = TTGlyphPen(None).glyph(); gl[".notdef"] = vide; gl["space"] = vide
    for c, t in formes.items():
        n = "u%04X" % ord(c); pen = TTGlyphPen(None); dx = int(approche * U)
        for k in t.contours():
            pen.moveTo((k[0][0] + dx, k[0][1]))
            for p in k[1:]: pen.lineTo((p[0] + dx, p[1]))
            pen.closePath()
        noms.append(n); gl[n] = pen.glyph(); larg[n] = (int(round((t.w + 2 * approche) * U)), 0); cmap[ord(c)] = n
        if c.isalpha(): cmap[ord(c.lower())] = n
    cmap[ord("œ")] = cmap[ord("o")]; cmap[0x2013] = cmap[0x2212] = cmap[ord("-")]
    fb = FontBuilder(1000, isTTF=True); fb.setupGlyphOrder(noms); fb.setupCharacterMap(cmap); fb.setupGlyf(gl)
    fb.setupHorizontalMetrics({n: (larg[n][0], gl[n].xMin if hasattr(gl[n], "xMin") and gl[n].numberOfContours else 0) for n in noms})
    fb.setupHorizontalHeader(ascent=930, descent=-200); fb.setupNameTable({"familyName": nom, "styleName": "Regular", "uniqueFontIdentifier": nom + " 1.0", "fullName": nom, "psName": nom.replace(" ", ""), "version": "Version 1.0"})
    fb.setupOS2(sTypoAscender=930, sTypoDescender=-200, sTypoLineGap=0, usWinAscent=930, usWinDescent=200, sCapHeight=700, sxHeight=700, usWeightClass=graisse); fb.setupPost()
    fea = "feature kern {\n" + "".join("  pos u%04X u%04X %d;\n" % (ord(a), ord(b), v) for a, b, v in crenage) + "} kern;\n"
    addOpenTypeFeaturesFromString(fb.font, fea); p = os.path.join(OUT, nom.replace(" ", "") + ".ttf"); fb.save(p); print(p, len(noms), "lettres,", os.path.getsize(p), "octets")


KB = [("L", "T", -190), ("L", "V", -170), ("L", "Y", -170), ("T", "A", -90), ("V", "A", -110), ("A", "V", -40), ("F", "A", -120), ("P", "A", -110), ("R", "V", -30), ("O", "V", -20), ("V", "O", -20), ("K", "O", -30), ("T", "J", -120)]
fabriquer("Survolt Bloc", bloc(), .5, 900, KB)
fabriquer("Survolt Trait", trait(), 1.05, 400, [("L", "T", -120), ("L", "V", -120), ("L", "Y", -120), ("T", "A", -60)])
