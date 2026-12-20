# Full HUD mockup in the Royal Match / claymorphism pattern, drawn on a clean game screenshot.
# Top = information (labelled panels: level, goal, balls). Bottom = actions (round buttons in the thumb zone).
import sys
from PIL import Image, ImageDraw, ImageFont, ImageFilter
FONT = 'C:/Users/zod/Downloads/new-game/MonsterTower/Assets/_Game/Fonts/Fredoka-Bold.ttf'
INK = (43, 36, 64); CREAM = (255, 248, 232)
def F(s): return ImageFont.truetype(FONT, s)
def hexc(h): h = h.lstrip('#'); return tuple(int(h[i:i+2], 16) for i in (0, 2, 4))
def lighter(c, k): return tuple(int(v + (255 - v) * k) for v in c)
def darker(c, k): return tuple(int(v * (1 - k)) for v in c)

def clay_box(im, box, r, fill, outline=INK, ow=6, lip=8):
    """Chunky clay panel: dark outline, darker bottom lip, lighter top half, soft drop shadow."""
    x0, y0, x1, y1 = box
    sh = Image.new('RGBA', im.size, (0, 0, 0, 0)); ImageDraw.Draw(sh).rounded_rectangle((x0, y0 + 10, x1, y1 + 14), r, fill=(30, 20, 50, 90))
    im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(8)))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle((x0, y0, x1, y1 + lip), r, fill=outline)
    d.rounded_rectangle((x0 + ow, y0 + ow, x1 - ow, y1 + lip - ow), r - ow, fill=darker(fill, 0.25))
    d.rounded_rectangle((x0 + ow, y0 + ow, x1 - ow, y1 - ow), r - ow, fill=fill)
    d.rounded_rectangle((x0 + ow + 6, y0 + ow + 4, x1 - ow - 6, (y0 + y1) // 2), max(4, r - ow - 6), fill=lighter(fill, 0.18))

def inset(im, box, r):
    """Cream number window sunk into the panel."""
    d = ImageDraw.Draw(im); x0, y0, x1, y1 = box
    d.rounded_rectangle(box, r, fill=darker(CREAM, 0.22))
    d.rounded_rectangle((x0, y0 + 5, x1, y1), r, fill=CREAM)

def center_text(d, cx, cy, s, size, col):
    f = F(size); b = d.textbbox((0, 0), s, font=f, anchor='mm')
    d.text((cx, cy), s, font=f, fill=col, anchor='mm')

def tab(im, cx, y, w, text, col):
    clay_box(im, (cx - w // 2, y, cx + w // 2, y + 44), 22, col, ow=5, lip=5)
    center_text(ImageDraw.Draw(im), cx, y + 22, text, 28, (255, 255, 255))

def paste_fit(im, path, cx, cy, size):
    t = Image.open(path).convert('RGBA'); t.thumbnail((size, size), Image.LANCZOS)
    im.alpha_composite(t, (int(cx - t.width / 2), int(cy - t.height / 2)))

def mock(bg, out, frame, tabc, btn_base, icons):
    im = Image.open(bg).convert('RGBA'); d = ImageDraw.Draw(im)
    W = im.width
    # ---- top: three labelled panels ----
    y = 58
    # level
    clay_box(im, (28, y, 248, y + 140), 30, frame); tab(im, 138, y - 24, 150, 'LEVEL', tabc)
    inset(im, (52, y + 34, 224, y + 116), 20); center_text(ImageDraw.Draw(im), 138, y + 78, '5', 62, INK)
    # goal: the monsters to topple, the centre of attention
    clay_box(im, (W // 2 - 150, y - 10, W // 2 + 150, y + 160), 34, frame); tab(im, W // 2, y - 34, 170, 'TOPPLE', tabc)
    inset(im, (W // 2 - 124, y + 26, W // 2 + 124, y + 134), 24)
    paste_fit(im, icons['mon'], W // 2 - 44, y + 80, 96)
    center_text(ImageDraw.Draw(im), W // 2 + 58, y + 82, '×3', 60, INK)
    # balls
    clay_box(im, (W - 248, y, W - 28, y + 140), 30, frame); tab(im, W - 138, y - 24, 150, 'BALLS', tabc)
    inset(im, (W - 224, y + 34, W - 52, y + 116), 20)
    paste_fit(im, icons['ball'], W - 176, y + 76, 58)
    center_text(ImageDraw.Draw(im), W - 108, y + 78, '3', 62, INK)
    # ---- bottom: actions in the thumb zone ----
    by = im.height - 120
    for cx, ic in ((112, icons['restart']), (W - 112, icons['undo'])):
        sh = Image.new('RGBA', im.size, (0, 0, 0, 0)); ImageDraw.Draw(sh).ellipse((cx - 78, by - 64, cx + 78, by + 92), fill=(30, 20, 50, 90))
        im.alpha_composite(sh.filter(ImageFilter.GaussianBlur(8)))
        paste_fit(im, btn_base, cx, by, 168)
        paste_fit(im, ic, cx, by - 4, 92)
    im.convert('RGB').save(out, quality=92)

if __name__ == '__main__':
    pass
