# Casual-game logo: bouncy tilted letters, 3D extruded body, white rim, gloss, thick dark outline.
# Also exports every letter as two layers (back: shadow/outline/side, front: rim/face/gloss) for the in-game animation.
import json, os
from PIL import Image, ImageDraw, ImageFilter, ImageFont, ImageChops
FONT = '../MonsterTower/Assets/_Game/Fonts/Fredoka-Bold.ttf'
def grad(size, top, bot, y0=0.0, y1=1.0):
    g = Image.new('RGBA', size); d = ImageDraw.Draw(g); h = size[1]
    for y in range(h):
        t = min(1, max(0, (y / h - y0) / (y1 - y0)))
        d.line([(0, y), (size[0], y)], fill=tuple(int(top[i] + (bot[i] - top[i]) * t) for i in range(3)) + (255,))
    return g
def style(m, size, top, bot, side):
    ext = int(size * 0.11)
    body = Image.new('L', m.size)
    for k in range(ext + 1): body = ImageChops.lighter(body, ImageChops.offset(m, 0, k))
    ol = body.filter(ImageFilter.MaxFilter(int(size * 0.13) | 1))
    sh = ImageChops.offset(ol, 0, int(size * 0.06)).filter(ImageFilter.GaussianBlur(size * 0.05))
    back = Image.new('RGBA', m.size)
    back.paste((20, 8, 40, 150), (0, 0), sh); back.paste((43, 26, 64, 255), (0, 0), ol); back.paste(side + (255,), (0, 0), body)
    front = Image.new('RGBA', m.size)
    front.paste((255, 255, 255, 255), (0, 0), m.filter(ImageFilter.MaxFilter(7)))
    front.paste(grad(m.size, top, bot, 0.25, 0.75), (0, 0), m)
    e = m.filter(ImageFilter.MinFilter(int(size * 0.08) | 1))
    gl = ImageChops.multiply(ImageChops.subtract(e, ImageChops.offset(e, 0, int(size * 0.16))).filter(ImageFilter.GaussianBlur(3)), e)
    front.paste((255, 255, 255, 255), (0, 0), gl.point(lambda v: int(v * 0.6)))
    return back, front
def word(text, size, top, bot, side, arc, tilts, track=4):
    f = ImageFont.truetype(FONT, size)
    pad = int(size * 0.6); ws = [ImageDraw.Draw(Image.new('L', (1, 1))).textlength(c, font=f) for c in text]
    W = int(sum(ws) + track * (len(text) - 1) + pad * 2); H = int(size * 1.9) + int(size * 0.11) + 40
    masks = []; x = pad; n = len(text)
    for i, c in enumerate(text):
        g = Image.new('L', (int(ws[i] + size), H)); ImageDraw.Draw(g).text((size / 2, size * 0.35), c, font=f, fill=255)
        g = g.rotate(tilts[i % len(tilts)], resample=Image.BICUBIC, center=(size / 2 + ws[i] / 2, size * 0.9))
        u = (i + 0.5) / n - 0.5; dy = -arc * (1 - (2 * u) ** 2) + (size * 0.04 if i % 2 else -size * 0.02)
        mk = Image.new('L', (W, H)); mk.paste(255, (int(x - size / 2), int(dy) + int(size * 0.15)), g); masks.append(mk)
        x += ws[i] + track
    layers = [style(mk, size, top, bot, side) for mk in masks]
    whole = Image.new('RGBA', (W, H))
    for b, _ in layers: whole.alpha_composite(b)
    for _, fr in layers: whole.alpha_composite(fr)
    bb = whole.getbbox()
    return whole.crop(bb), [(b.crop(bb), fr.crop(bb)) for b, fr in layers]
def logo(title, parts=False):
    a, b = (title.split(' ', 1) + [''])[:2]
    w1, l1 = word(a, 150, (190, 255, 110), (60, 190, 40), (25, 110, 30), 26, [-6, 4, -3, 5, -4, 3, -5])
    w2, l2 = word(b, 196, (255, 236, 110), (255, 130, 20), (190, 70, 10), 34, [5, -7, 4, -5, 7, -4]) if b else (None, [])
    W = max(w1.width, w2.width if w2 else 0); H = w1.height + (w2.height - 40 if w2 else 0)
    img = Image.new('RGBA', (W, H)); p1 = ((W - w1.width) // 2, 0); img.alpha_composite(w1, p1)
    if w2: p2 = ((W - w2.width) // 2, w1.height - 40); img.alpha_composite(w2, p2)
    if not parts: return img
    out = []
    for word_i, (ls, p) in enumerate(((l1, p1), (l2, p2 if w2 else (0, 0)))):
        for bk, fr in ls:
            bb = bk.getbbox(); out.append(dict(word=word_i, back=bk.crop(bb), front=fr.crop(bb), x=p[0] + bb[0], y=p[1] + bb[1]))
    return img, out
if __name__ == '__main__':
    import sys
    title = sys.argv[1] if len(sys.argv) > 1 else 'MONSTER TUMBLE'
    img, parts = logo(title, True); img.save('hud/logo.png')
    d = '../MonsterTower/Assets/_Game/Resources/Art/logo/'; os.makedirs(d, exist_ok=True)
    meta = dict(w=img.width, h=img.height, letters=[])
    for i, p in enumerate(parts):
        p['back'].save(d + f'l{i:02d}_b.png', optimize=True); p['front'].save(d + f'l{i:02d}_f.png', optimize=True)
        meta['letters'].append(dict(word=p['word'], x=p['x'], y=p['y'], w=p['back'].width, h=p['back'].height))
    open(d + 'logo.json', 'w').write(json.dumps(meta))
    print(len(parts), img.size)
