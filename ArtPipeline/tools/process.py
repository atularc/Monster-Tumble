"""Cut out the raw renders and write the exact files the game draws (monster-tower-prototype/assets)."""
import os, sys, json, numpy as np
from PIL import Image
from scipy import ndimage
from rembg import remove, new_session
HERE = os.path.dirname(os.path.abspath(__file__))
RAW = os.path.join(HERE, "..", "raw")
OUT = os.path.join(HERE, "..", "..", "monster-tower-prototype", "assets")
os.makedirs(OUT, exist_ok=True)
sess = None
def cut(name):
    global sess
    sess = sess or new_session("isnet-general-use")
    im = Image.open(os.path.join(RAW, name + ".png")).convert("RGB")
    rgba = remove(im, session=sess, post_process_mask=True)
    a = np.array(rgba)
    a[..., 3] = np.where(a[..., 3] < 12, 0, a[..., 3])
    rgba = Image.fromarray(a)
    return rgba.crop(rgba.getbbox())
def save(im, name, q=92):
    im.save(os.path.join(OUT, name + ".webp"), "WEBP", quality=q, method=6)
def fit(im, maxw, maxh):
    k = min(maxw / im.width, maxh / im.height, 1.0)
    return im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
def area(im): return float((np.array(im)[..., 3] > 128).sum()) ** 0.5

def cut_hull(name, strong=False):
    """Blocks are convex: keep everything inside the outline of the solid object (white frost included), drop the floor shadow."""
    from scipy.spatial import ConvexHull
    from PIL import ImageDraw, ImageFilter
    rgb = Image.open(os.path.join(RAW, name + ".png")).convert("RGB"); im = np.array(rgb).astype(np.float32)
    border = np.concatenate([im[0], im[-1], im[:, 0], im[:, -1]]); bgc = np.median(border, axis=0)
    d = np.sqrt(((im - bgc) ** 2).sum(-1)); mx, mn = im.max(-1), im.min(-1); sat = (mx - mn) / np.maximum(mx, 1)
    solid = (d > 70) if strong else ((sat > 0.16) | (d > 70))
    solid = ndimage.binary_opening(solid, iterations=2)
    lab, n = ndimage.label(solid); big = np.argmax(np.bincount(lab.ravel())[1:]) + 1; core = lab == big
    ys, xs = np.nonzero(core); pts = np.stack([xs, ys], 1); hull = pts[ConvexHull(pts).vertices]
    W2, H2 = rgb.width * 4, rgb.height * 4      # draw the outline 4x and shrink: smooth edge
    m = Image.new("L", (W2, H2)); ImageDraw.Draw(m).polygon([(x * 4 + 2, y * 4 + 2) for x, y in hull], fill=255)
    m = m.resize(rgb.size, Image.LANCZOS)
    out = rgb.convert("RGBA"); out.putalpha(m)
    return out.crop(m.getbbox())
MON_W, MON_H = 300, 330   # every monster state shares this canvas; feet on the bottom edge, centred
def monster_set(base, states):
    b = cut(base); ref = area(b)
    imgs = {base: b}
    for s in states:
        if os.path.exists(os.path.join(RAW, s + ".png")):
            im = cut(s); k = ref / area(im); imgs[s] = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    big = max(max(i.width for i in imgs.values()) / MON_W, max(i.height for i in imgs.values()) / MON_H)
    for n, im in imgs.items():
        im = im.resize((round(im.width / big), round(im.height / big)), Image.LANCZOS)
        c = Image.new("RGBA", (MON_W, MON_H)); c.paste(im, ((MON_W - im.width) // 2, MON_H - im.height), im); save(c, n)

def have(n): return os.path.exists(os.path.join(RAW, n + ".png"))
done = []
for m in ["orange", "blue", "green", "purple"]:
    if have("mon_" + m): monster_set("mon_" + m, [f"mon_{m}_{s}" for s in ("laugh", "dizzy", "fall")]); done.append(m)
if have("duck"): monster_set("duck", ["duck_fall"]); done.append("duck")
for n in ["wood", "stone", "ice", "tnt", "ice_crack", "stone_crack1", "stone_crack2"]:
    if have(n): save(fit(cut(n), 256, 256), n); done.append(n)
if have("plank"): save(fit(cut("plank"), 1100, 400), "plank"); done.append("plank")
if have("cannon"): save(fit(cut("cannon"), 1000, 800), "cannon"); done.append("cannon")
if have("ball"): save(fit(cut("ball"), 128, 128), "ball"); done.append("ball")
if have("star"): save(fit(cut("star"), 192, 192), "star"); done.append("star")
for th in ["meadow", "candy", "sunset"]:
    if have("island_" + th): save(fit(cut("island_" + th), 1400, 800), "island_" + th); done.append("island_" + th)
    if have("bg_" + th):
        im = Image.open(os.path.join(RAW, "bg_" + th + ".png")).convert("RGB")
        im = im.resize((1080, round(im.height * 1080 / im.width)), Image.LANCZOS)
        im.save(os.path.join(OUT, "bg_" + th + ".jpg"), "JPEG", quality=86, optimize=True); done.append("bg_" + th)
# sizes the game needs to place things exactly
meta = {}
for f in os.listdir(OUT):
    meta[f.rsplit(".", 1)[0]] = Image.open(os.path.join(OUT, f)).size
json.dump(meta, open(os.path.join(OUT, "sizes.json"), "w"), indent=0)
print("done:", " ".join(done))
