# Faceted game stars (full gold + empty slot), drawn crisp at 4x and scaled down.
import math, os
from PIL import Image, ImageDraw, ImageFilter
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'MonsterTower', 'Assets', '_Game', 'Resources', 'Art', 'ui')
N = 256; S = 4; R = N * S
def pts(cx, cy, ro, ri, rot=-90):
    p = []
    for i in range(10):
        a = math.radians(rot + i * 36); r = ro if i % 2 == 0 else ri
        p.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return p
def rounded(poly, d, r):
    # round the tips: draw the polygon then blur+threshold the mask
    m = Image.new('L', (R, R), 0); ImageDraw.Draw(m).polygon(poly, fill=255)
    return m.filter(ImageFilter.GaussianBlur(r)).point(lambda v: 255 if v > 128 else 0)
def star(name, rim, light, dark, gloss, inner):
    cx, cy = R / 2, R / 2 + R * 0.03
    ro, ri = R * 0.47, R * 0.47 * 0.5
    outer = rounded(pts(cx, cy, ro, ri), None, R * 0.025)
    body_p = pts(cx, cy, ro * 0.83, ri * 0.83)
    body = rounded(body_p, None, R * 0.018)
    im = Image.new('RGBA', (R, R), (0, 0, 0, 0))
    im.paste(Image.new('RGBA', (R, R), rim), (0, 0), outer)
    # facets: each arm split along its ridge; light comes from the upper left
    fac = Image.new('RGBA', (R, R), (0, 0, 0, 0)); d = ImageDraw.Draw(fac)
    for i in range(10):
        a, b = body_p[i], body_p[(i + 1) % 10]
        mx, my = (a[0] + b[0]) / 2 - cx, (a[1] + b[1]) / 2 - cy
        lit = (-mx * 0.6 - my * 0.8) / math.hypot(mx, my)
        t = (lit + 1) / 2
        col = tuple(int(dark[k] + (light[k] - dark[k]) * t) for k in range(3)) + (255,)
        d.polygon([(cx, cy), a, b], fill=col)
    im.paste(fac, (0, 0), body)
    # a soft centre glow and a gloss streak on the upper-left arms
    g = Image.new('L', (R, R), 0); ImageDraw.Draw(g).ellipse((cx - ri * 0.9, cy - ri * 0.9, cx + ri * 0.9, cy + ri * 0.9), fill=90)
    g = Image.composite(g.filter(ImageFilter.GaussianBlur(R * 0.05)), Image.new('L', (R, R), 0), body)
    im.paste(Image.new('RGBA', (R, R), inner), (0, 0), g)
    gl = Image.new('L', (R, R), 0); ImageDraw.Draw(gl).ellipse((cx - ro * 0.62, cy - ro * 0.78, cx - ro * 0.18, cy - ro * 0.52), fill=gloss)
    gl = gl.rotate(-28, center=(cx - ro * 0.4, cy - ro * 0.65)).filter(ImageFilter.GaussianBlur(R * 0.012))
    gl = Image.composite(gl, Image.new('L', (R, R), 0), body)
    im.paste(Image.new('RGBA', (R, R), (255, 255, 255, 255)), (0, 0), gl)
    im = im.resize((N, N), Image.LANCZOS)
    im.save(os.path.join(OUT, name + '.png'), optimize=True); return im
a = star('star_full', (120, 52, 10, 255), (255, 236, 90), (240, 128, 20), 200, (255, 250, 200, 255))
b = star('star_empty', (52, 48, 82, 255), (126, 128, 168), (72, 72, 108), 60, (150, 150, 190, 255))
prev = Image.new('RGBA', (820, 300), (40, 50, 90, 255)); prev2 = Image.new('RGBA', (820, 300), (255, 255, 255, 255))
for p in (prev, prev2):
    p.alpha_composite(a.resize((200, 200)), (60, 80)); p.alpha_composite(a.resize((250, 250)), (285, 20)); p.alpha_composite(b.resize((200, 200)), (560, 80))
c = Image.new('RGBA', (820, 600)); c.paste(prev, (0, 0)); c.paste(prev2, (0, 300)); c.save('hud/stars_prev.png')
