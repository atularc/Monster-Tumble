"""Landscape 1920x1080 CrazyGames cover: wide background + cut-out game pieces + logo."""
import os, sys, math
from PIL import Image, ImageFilter, ImageEnhance, ImageDraw
HERE = os.path.dirname(os.path.abspath(__file__)); ROOT = os.path.join(HERE, "..")
src = open(os.path.join(HERE, "process.py"), encoding="utf-8").read().split("MON_W, MON_H")[0]
g = {"__file__": os.path.join(HERE, "process.py")}; exec(src, g); cut, cut_hull = g["cut"], g["cut_hull"]
W, H = 1920, 1080
bg = Image.open(os.path.join(ROOT, "raw", "cover_wide.png")).convert("RGB").resize((W, H), Image.LANCZOS)
bg = bg.filter(ImageFilter.UnsharpMask(radius=2, percent=50, threshold=2)).convert("RGBA")
cache = {}
def piece(name, h=None, w=None, hull=False):
    k = (name, hull)
    if k not in cache: cache[k] = (cut_hull(name) if hull else cut(name))
    im = cache[k]
    if h: im = im.resize((max(1, round(im.width * h / im.height)), h), Image.LANCZOS)
    elif w: im = im.resize((w, max(1, round(im.height * w / im.width))), Image.LANCZOS)
    return im
def shadow_of(im, blur=8, alpha=110, off=(0, 8)):
    s = Image.new("RGBA", (im.width + blur * 6, im.height + blur * 6), (0, 0, 0, 0))
    sh = Image.new("RGBA", im.size, (15, 10, 40, 0)); sh.putalpha(im.split()[3].point(lambda a: a * alpha // 255))
    s.alpha_composite(sh, (blur * 3 + off[0], blur * 3 + off[1])); return s.filter(ImageFilter.GaussianBlur(blur)), blur * 3
def place(im, cx, cy, rot=0, shadow=True, anchor="c"):
    if rot: im = im.rotate(rot, resample=Image.BICUBIC, expand=True)
    x, y = round(cx - im.width / 2), round(cy - (im.height if anchor == "b" else im.height / 2))
    if shadow:
        s, p = shadow_of(im); bg.alpha_composite(s, (x - p, y - p))
    bg.alpha_composite(im, (x, y))
def ground_shadow(cx, cy, w, h, a=120):
    m = Image.new("L", (w * 2, h * 2)); ImageDraw.Draw(m).ellipse((w // 2, h // 2, w * 3 // 2, h * 3 // 2), fill=a)
    m = m.filter(ImageFilter.GaussianBlur(h // 3 + 2)); s = Image.new("RGBA", m.size, (10, 20, 10, 255)); s.putalpha(m)
    bg.alpha_composite(s, (cx - w, cy - h))
def glow(cx, cy, r, col=(255, 220, 120), a=170):
    m = Image.new("L", (r * 4, r * 4)); ImageDraw.Draw(m).ellipse((r, r, r * 3, r * 3), fill=a)
    m = m.filter(ImageFilter.GaussianBlur(r // 2)); s = Image.new("RGBA", m.size, col + (255,)); s.putalpha(m)
    bg.alpha_composite(s, (cx - r * 2, cy - r * 2))

GROUND = 655          # where things stand on the grass
TX = 1170             # tower centre
PH, PT = 235, 58      # post height and thickness
post = piece("plank", hull=True)
def bar(length, thick):
    return post.resize((length, thick), Image.LANCZOS)
ground_shadow(TX, GROUND + 4, 230, 24)
for px in (TX - 130, TX + 130):
    place(bar(PH, PT).rotate(90, expand=True), px, GROUND, anchor="b")
place(bar(360, PT), TX, GROUND - PH - PT / 2 + 4)
place(piece("tnt", h=100, hull=True), TX, GROUND, anchor="b")
place(piece("mon_yellow", h=205), TX - 40, GROUND - PH - PT + 10, anchor="b")
# the hit: the ball strikes the right side of the tower, blocks and monsters fly off to the right
glow(1355, 430, 120)
place(piece("ball", h=104), 1355, 430)
place(piece("mon_green_fall", h=185), 1470, 230, rot=-14)
place(bar(190, 50), 1640, 140, rot=-35)
place(piece("ice", h=70, hull=True), 1340, 250, rot=16)
place(piece("stone", h=62, hull=True), 1760, 300, rot=-22)
place(piece("wood", h=66, hull=True), 1600, 380, rot=28)
place(bar(150, 46), 1500, 520, rot=55)
place(piece("mon_orange_fall", h=200), 1720, 560, rot=14)
place(piece("mon_purple_fall", h=185), 1530, 840, rot=-16)
# --- logo on the left, clear of the label corner ---
logo = Image.open(os.path.join(ROOT, "hud", "logo.png")).convert("RGBA")
lw = 800; lg = logo.resize((lw, round(logo.height * lw / logo.width)), Image.LANCZOS)
s, p = shadow_of(lg, blur=12, alpha=170, off=(0, 10)); lx, ly = 470 - lw // 2, 330
bg.alpha_composite(s, (lx - p, ly - p)); bg.alpha_composite(lg, (lx, ly))
out = bg.convert("RGB"); out = ImageEnhance.Color(out).enhance(1.08)
os.makedirs(os.path.join(ROOT, "covers"), exist_ok=True)
out.save(os.path.join(ROOT, "covers", "cover_landscape_1920x1080.png")); print("ok", out.size)
