"""CrazyGames cover images from the game's own key art + logo. Output: covers/cover_*.png"""
import os, sys
from PIL import Image, ImageEnhance, ImageFilter, ImageDraw
ROOT = os.path.join(os.path.dirname(__file__), "..")
GAME = os.path.join(ROOT, "..", "MonsterTower", "Assets", "_Game", "Resources", "Art")
OUT = os.path.join(ROOT, "covers")
key = Image.open(os.path.join(GAME, "ui", "loading_bg.jpg")).convert("RGB")
logo = Image.open(os.path.join(ROOT, "hud", "logo.png")).convert("RGBA")

def pop(im):  # a touch richer, like store art
    im = ImageEnhance.Color(im).enhance(1.12); im = ImageEnhance.Contrast(im).enhance(1.05)
    return im.filter(ImageFilter.UnsharpMask(radius=1.6, percent=60, threshold=2))

def shadowed(lg, blur=10, off=6, alpha=150):
    pad = blur * 3; w, h = lg.size
    base = Image.new("RGBA", (w + pad * 2, h + pad * 2), (0, 0, 0, 0))
    sh = Image.new("RGBA", lg.size, (20, 12, 50, 0)); sh.putalpha(lg.split()[3].point(lambda a: a * alpha // 255))
    base.alpha_composite(sh, (pad, pad + off)); base = base.filter(ImageFilter.GaussianBlur(blur))
    base.alpha_composite(lg, (pad, pad)); return base, pad

def put_logo(canvas, width, cx, top):
    lg = logo.resize((width, round(logo.height * width / logo.width)), Image.LANCZOS)
    s, pad = shadowed(lg, blur=max(6, width // 60), off=max(4, width // 90))
    canvas.alpha_composite(s, (round(cx - s.width / 2), round(top - pad)))

def scene_crop(w, h, focus_y):
    # scale the key art to cover w x h, centred on focus_y (0..1 of the art's height)
    k = max(w / key.width, h / key.height)
    im = key.resize((round(key.width * k), round(key.height * k)), Image.LANCZOS)
    y = min(max(0, round(focus_y * im.height - h / 2)), im.height - h); x = (im.width - w) // 2
    return im.crop((x, y, x + w, y + h)).convert("RGBA")

def bottom_glow(c, strength=150, frac=0.42):
    # darken the rock a little behind the logo so it reads on any thumbnail
    g = Image.new("L", (1, c.height)); g.putdata([round(strength * max(0, 1 - (c.height - y) / (c.height * frac))) for y in range(c.height)])
    dark = Image.new("RGBA", c.size, (18, 14, 46, 255)); dark.putalpha(g.resize(c.size)); c.alpha_composite(dark)

os.makedirs(OUT, exist_ok=True)
which = set(sys.argv[1:]) or {"portrait", "square"}
if "portrait" in which:
    c = scene_crop(800, 1200, 1.0); bottom_glow(c)
    put_logo(c, 720, 400, 1200 - 30 - round(logo.height * 720 / logo.width))
    pop(c.convert("RGB")).save(os.path.join(OUT, "cover_portrait_800x1200.png"))
if "square" in which:
    c = scene_crop(800, 800, 0.577); bottom_glow(c, 160, 0.34)
    put_logo(c, 450, 400, 800 - 16 - round(logo.height * 450 / logo.width))
    pop(c.convert("RGB")).save(os.path.join(OUT, "cover_square_800x800.png"))
print("ok", sorted(which))
