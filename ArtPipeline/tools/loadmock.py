import os, sys, math, random
from PIL import Image, ImageDraw, ImageFilter, ImageFont
G = '../MonsterTower/Assets/_Game/'
ART = G + 'Resources/Art/'
FONT = G + 'Fonts/Fredoka-Bold.ttf'
INK = (43, 36, 64)
title = sys.argv[1] if len(sys.argv) > 1 else 'MONSTER TUMBLE'
W, H = 1080, 1920
bg = Image.open('raw/bg_cliffs.png').convert('RGB').resize((W, H), Image.LANCZOS).convert('RGBA')
# darken the top for the logo and the bottom for the bar
sh = Image.new('L', (W, H), 0); d = ImageDraw.Draw(sh)
for y in range(H):
    t = max(0, 1 - y / 520) * 0.45 + max(0, (y - 1450) / 470) * 0.6
    d.line([(0, y), (W, y)], fill=int(255 * min(t, 0.7)))
bg.paste(Image.new('RGBA', (W, H), (14, 12, 40, 255)), (0, 0), sh)
# cliff + a tower mid-collapse
isl = Image.open('raw/island_cliffs_cut.png'); k = 1.9
isl = isl.resize((int(isl.width * k), int(isl.height * k)), Image.LANCZOS)
gx, gy = (W - isl.width) // 2, 1080
bg.alpha_composite(isl, (gx, gy))
ground = gy + int(0.075 * isl.height)
def piece(name, w, h, x, y, rot):
    im = Image.open(ART + name).convert('RGBA').resize((int(w), int(h)), Image.LANCZOS).rotate(rot, expand=True, resample=Image.BICUBIC)
    s = Image.new('RGBA', im.size, (20, 10, 40, 0)); s.putalpha(im.split()[3].point(lambda v: int(v * 0.35)))
    bg.alpha_composite(s, (int(x - im.width / 2 + 6), int(y - im.height / 2 + 9))); bg.alpha_composite(im, (int(x - im.width / 2), int(y - im.height / 2)))
c = 120
# still standing on the left
piece('blocks/plank.png', 0.32 * c, 1.3 * c, 300, ground - 0.65 * c, 0) if False else None
up = lambda n, w, h, x, y, r: piece('blocks/' + n, w * c, h * c, x, y, r)
im = Image.open(ART + 'blocks/plank.png')
def post(x, y0, h, rot=0):
    p = Image.open(ART + 'blocks/plank.png').convert('RGBA').resize((int(h * c), int(0.3 * c))).rotate(90 + rot, expand=True, resample=Image.BICUBIC)
    bg.alpha_composite(p, (int(x - p.width / 2), int(y0 - p.height)))
post(330, ground, 1.3); post(520, ground, 1.3)
up('plank.png', 1.9, 0.27, 425, ground - 1.42 * c, 0)
up('tnt.png', 0.6, 0.6, 425, ground - 0.3 * c, 0)
up('wood.png', 0.5, 0.5, 340, ground - 1.82 * c, 0)
# flying debris on the right, blown by the ball
up('plank.png', 1.7, 0.27, 720, ground - 2.3 * c, -32)
up('plank.png', 1.2, 0.27, 820, ground - 3.4 * c, 55)
up('wood.png', 0.5, 0.5, 900, ground - 1.6 * c, 25)
up('ice.png', 0.5, 0.5, 640, ground - 3.1 * c, -18)
up('stone.png', 0.45, 0.45, 960, ground - 2.6 * c, 40)
up('wood.png', 0.4, 0.4, 560, ground - 2.9 * c, 12)
# monsters tumbling
def mon(n, x, y, s, rot):
    m = Image.open(ART + f'monsters/{n}.png').convert('RGBA'); m.thumbnail((int(s), int(s * 1.1)), Image.LANCZOS)
    m = m.rotate(rot, expand=True, resample=Image.BICUBIC); bg.alpha_composite(m, (int(x - m.width / 2), int(y - m.height / 2)))
mon('mon_red_fall' if os.path.exists(ART + 'monsters/mon_red_fall.png') else 'mon_orange_fall', 800, ground - 1.0 * c, 190, -25)
mon('mon_purple_fall', 930, ground + 0.6 * c, 170, 30)
mon('mon_yellow', 440, ground - 2.25 * c, 175, 0)
mon('mon_green_fall', 640, ground - 4.1 * c, 160, -15)
# the cannonball with a motion streak, coming from the lower left
ball = Image.open(ART + 'fx/ball.png').convert('RGBA').resize((120, 120), Image.LANCZOS)
bx, by = 610, ground - 2.0 * c
streak = Image.new('L', (W, H), 0); sd = ImageDraw.Draw(streak)
for i in range(14):
    t = i / 14; sd.ellipse((bx - 200 * (1 - t) - 50 * t, by + 260 * (1 - t) - 50 * t, bx - 200 * (1 - t) + 50 * t, by + 260 * (1 - t) + 50 * t), fill=int(150 * t))
streak = streak.filter(ImageFilter.GaussianBlur(14))
bg.paste(Image.new('RGBA', (W, H), (255, 240, 200, 255)), (0, 0), streak)
burst = Image.new('L', (W, H), 0); ImageDraw.Draw(burst).ellipse((bx - 120, by - 120, bx + 120, by + 120), fill=170)
bg.paste(Image.new('RGBA', (W, H), (255, 230, 150, 255)), (0, 0), burst.filter(ImageFilter.GaussianBlur(40)))
bg.alpha_composite(ball, (bx - 60, by - 60))
# logo: two lines, chunky, cream-to-gold fill, thick ink outline, deep shadow
words = title.split(' ', 1)
def logo_line(text, size, cy, fill_top, fill_bot):
    f = ImageFont.truetype(FONT, size)
    l = Image.new('L', (W, size * 2)); dl = ImageDraw.Draw(l)
    tw = dl.textlength(text, font=f); x = (W - tw) / 2
    dl.text((x, size * 0.3), text, font=f, fill=255)
    out = l.filter(ImageFilter.MaxFilter(31))
    shadow = out.filter(ImageFilter.GaussianBlur(6))
    y0 = int(cy - size * 0.8)
    bg.paste(Image.new('RGBA', (W, l.height), (10, 6, 30, 255)), (0, y0 + 16), shadow.point(lambda v: int(v * 0.7)))
    bg.paste(Image.new('RGBA', (W, l.height), INK + (255,)), (0, y0), out)
    grad = Image.new('RGBA', (W, l.height)); gd = ImageDraw.Draw(grad)
    for y in range(l.height):
        t = min(1, max(0, (y - size * 0.35) / (size * 0.95)))
        gd.line([(0, y), (W, y)], fill=tuple(int(fill_top[i] + (fill_bot[i] - fill_top[i]) * t) for i in range(3)) + (255,))
    bg.paste(grad, (0, y0), l)
    hi = l.filter(ImageFilter.MinFilter(9)); hl = Image.new('L', l.size); hl.paste(hi.crop((0, 0, W, int(size * 0.75))), (0, 0))
    bg.paste(Image.new('RGBA', (W, l.height), (255, 255, 255, 255)), (0, y0), hl.point(lambda v: int(v * 0.35)))
logo_line(words[0], 150, 250, (255, 246, 210), (255, 190, 60))
if len(words) > 1: logo_line(words[1], 190, 420, (255, 214, 90), (245, 120, 30))
# loading bar (clay style like the HUD)
bw, bh, bx0, by0 = 720, 64, (W - 720) // 2, 1700
d = ImageDraw.Draw(bg)
d.rounded_rectangle((bx0, by0 + 8, bx0 + bw, by0 + bh + 8), 32, fill=(20, 14, 40, 200))
d.rounded_rectangle((bx0, by0, bx0 + bw, by0 + bh), 32, fill=INK)
d.rounded_rectangle((bx0 + 9, by0 + 9, bx0 + bw - 9, by0 + bh - 9), 24, fill=(70, 64, 110))
fw = int((bw - 18) * 0.64)
d.rounded_rectangle((bx0 + 9, by0 + 9, bx0 + 9 + fw, by0 + bh - 9), 24, fill=(255, 150, 40))
d.rounded_rectangle((bx0 + 17, by0 + 14, bx0 + fw, by0 + 30), 10, fill=(255, 205, 120))
f = ImageFont.truetype(FONT, 44)
t = 'Loading... 64%'; d.text(((W - d.textlength(t, font=f)) / 2, by0 + 84), t, font=f, fill=(255, 248, 232))
f2 = ImageFont.truetype(FONT, 34)
t = 'Tip: hit the TNT to blow the whole tower!'; d.text(((W - d.textlength(t, font=f2)) / 2, by0 + 150), t, font=f2, fill=(205, 205, 235))
bg.convert('RGB').save('hud/loading_mock.jpg', quality=90)
