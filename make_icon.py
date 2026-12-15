#!/usr/bin/env python3
# -*- coding: utf-8 -*-
# Établi — AGPL-3.0
# Générateur d'icône : un « établi » (plan de travail) stylisé teal sur
# fond sombre, dessiné pixel par pixel, écrit en ICO multi-tailles
# (16, 32, 48, 64, 128, 256). Python 3 pur, aucune dépendance.
import struct
import os
import math

SIZES = [16, 32, 48, 64, 128, 256]

# palette
BG = (15, 23, 42, 255)        # fond sombre (slate)
BG2 = (11, 94, 117, 255)       # teal fonce (bord)
TOP = (20, 184, 166, 255)     # teal accent (plan de travail)
TOP2 = (224, 242, 247, 255)   # teal tres clair (reflet)
LEG = (148, 163, 184, 255)    # gris bleu (pieds)
WHITE = (255, 255, 255, 255)
TOOTH = (255, 255, 255, 255)  # dent


def lerp(c1, c2, t):
    return tuple(int(c1[i] + (c2[i] - c1[i]) * t) for i in range(4))


def render(size):
    """Dessine l'établi dans un buffer RGBA top-down."""
    w = h = size
    px = [[None] * w for _ in range(h)]
    cx = (size - 1) / 2.0
    cy = (size - 1) / 2.0
    radius = size * 0.5          # carré arrondi complet (rond de fond)
    for y in range(h):
        for x in range(w):
            # fond : disque doux
            d = math.sqrt((x - cx) ** 2 + (y - cy) ** 2) / (size / 2.0)
            if d > 1.0:
                px[y][x] = (0, 0, 0, 0)
                continue
            if d > 0.88:
                c = lerp(BG2, BG, (d - 0.88) / 0.12)
            else:
                t = min(1.0, d / 0.88)
                c = lerp(BG, BG2, t * 0.35)
            px[y][x] = c

    def put(x, y, c):
        if 0 <= x < w and 0 <= y < h and px[y][x][3] != 0:
            a = c[3] / 255.0
            b = px[y][x]
            px[y][x] = tuple(int(c[i] * a + b[i] * (1 - a)) for i in range(4))

    def rect(x0, y0, x1, y1, c):
        for yy in range(int(y0), int(y1)):
            for xx in range(int(x0), int(x1)):
                put(xx, yy, c)

    # --- plan de travail (barre horizontale epaisse, ~28% de haut) ---
    bar_y0 = h * 0.30
    bar_y1 = h * 0.46
    rect(w * 0.10, bar_y0, w * 0.90, bar_y1, TOP)
    # reflet clair sur le dessus de la barre
    rect(w * 0.10, bar_y0, w * 0.90, bar_y0 + (bar_y1 - bar_y0) * 0.28, TOP2)
    # bord inferieur legerement fonce (epaisseur)
    rect(w * 0.10, bar_y1 - h * 0.02, w * 0.90, bar_y1, BG2)

    # --- pieds ---
    leg_w = max(1.0, w * 0.09)
    leg_top = bar_y1
    leg_bot = h * 0.80
    rect(w * 0.16, leg_top, w * 0.16 + leg_w, leg_bot, LEG)
    rect(w * 0.84 - leg_w, leg_top, w * 0.84, leg_bot, LEG)
    # traverse
    rect(w * 0.16 + leg_w, leg_bot - h * 0.035, w * 0.84 - leg_w, leg_bot - h * 0.035 + h * 0.03, LEG)

    # --- dent stylisee au-dessus de l'etabli ---
    tcx = cx
    tcy = h * 0.16
    tr = size * 0.115           # rayon couronne
    root_y = h * 0.28
    # couronne = deux lobes fusionnes ; racines = deux pointes
    for y in range(h):
        for x in range(w):
            dx = x - tcx
            dy = y - tcy
            # deux cercles fusionnes pour la couronne
            r1 = math.sqrt((dx - tr * 0.75) ** 2 + dy ** 2)
            r2 = math.sqrt((dx + tr * 0.75) ** 2 + dy ** 2)
            inside_crown = r1 < tr or r2 < tr
            if not inside_crown:
                continue
            # coupe en V entre les lobes eteint le bas de la couronne
            if y > tcy + tr * 0.55 and abs(dx) < tr * 0.35 * (y - tcy - tr * 0.55) / (tr * 1.2):
                continue
            put(x, y, TOOTH)
    # racines (deux triangles fins vers le bas)
    for i, sign in ((0, -1), (1, 1)):
        rx = tcx + sign * tr * 0.5
        for t in range(0, int(size * 0.10)):
            yy = int(root_y - size * 0.02) + t
            half = max(0.0, (1.0 - t / (size * 0.10)) * tr * 0.35)
            for xx in range(int(rx - half), int(rx + half) + 1):
                put(xx, yy, TOOTH)
    return px


def bmp_from_rgba(px, size):
    """BMP 32 bits pour ICO : pixels bottom-up BGRA + masque AND 1bpp."""
    rows = []
    for y in range(size - 1, -1, -1):
        row = bytearray()
        for x in range(size):
            r, g, b, a = px[y][x]
            row += bytes((b, g, r, a))
        rows.append(bytes(row))
    # masque AND : 1 = transparent (mais l'alpha 32 bits fait le travail)
    mask_row_bytes = ((size + 31) // 32) * 4
    mask = bytearray()
    for y in range(size - 1, -1, -1):
        bits = bytearray(mask_row_bytes)
        for x in range(size):
            if px[y][x][3] == 0:
                bits[x // 8] |= (0x80 >> (x % 8))
        mask += bits
    header = struct.pack('<IiiHHIIiiII', 40, size, size * 2, 1, 32, 0,
                         0, 0, 0, 0, 0)
    return header + b''.join(rows) + bytes(mask)


def write_ico(path):
    images = []
    for s in SIZES:
        px = render(s)
        data = bmp_from_rgba(px, s)
        images.append((s, data))
    out = bytearray()
    out += struct.pack('<HHH', 0, 1, len(images))
    offset = 6 + 16 * len(images)
    for s, data in images:
        w = 0 if s >= 256 else s
        out += struct.pack('<BBBBHHII', w, w, 0, 0, 1, 32, len(data), offset)
        offset += len(data)
    for s, data in images:
        out += data
    with open(path, 'wb') as f:
        f.write(out)
    print("Etabli.ico genere :", path, len(out), "octets,", len(images), "tailles")


if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    write_ico(os.path.join(here, 'Etabli.ico'))
