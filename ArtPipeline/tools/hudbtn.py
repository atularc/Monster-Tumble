# Round game buttons the way Royal Match / Angry Birds 2 draw them: a solid coloured disc with a
# thick dark outline, a lighter top, a darker bottom lip, a gloss highlight, and a bold white symbol
# with its own dark outline. Drawn at 4x and scaled down so the edges are clean.
import math, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops
S = 4; N = 128 * S

def hexc(h): h = h.lstrip('#'); return tuple(int(h[i:i+2], 16) for i in (0, 2, 4))

def arc_arrow(d, cx, cy, r, w, a0, a1, head, fill, ccw=False):
    # thick arc from a0 to a1 (degrees, screen coords: 0 = right, 90 = down) with an arrowhead at a1
    pts_o, pts_i = [], []
    steps = 60
    for i in range(steps + 1):
        a = math.radians(a0 + (a1 - a0) * i / steps)
        pts_o.append((cx + (r + w/2) * math.cos(a), cy + (r + w/2) * math.sin(a)))
        pts_i.append((cx + (r - w/2) * math.cos(a), cy + (r - w/2) * math.sin(a)))
    d.polygon(pts_o + pts_i[::-1], fill=fill)
    # round cap at the tail
    a = math.radians(a0); tx, ty = cx + r*math.cos(a), cy + r*math.sin(a)
    d.ellipse((tx - w/2, ty - w/2, tx + w/2, ty + w/2), fill=fill)
    # arrowhead: a fat triangle pointing along the direction of travel
    a = math.radians(a1); hx, hy = cx + r*math.cos(a), cy + r*math.sin(a)
    sgn = 1 if a1 > a0 else -1
    tang = (-math.sin(a)*sgn, math.cos(a)*sgn)          # direction of travel
    nrm = (math.cos(a), math.sin(a))
    L = head
    p1 = (hx + nrm[0]*L*0.95, hy + nrm[1]*L*0.95)
    p2 = (hx - nrm[0]*L*0.95, hy - nrm[1]*L*0.95)
    p3 = (hx + tang[0]*L*1.05, hy + tang[1]*L*1.05)
    d.polygon([p1, p3, p2], fill=fill)

def glyph(kind, size):
    g = Image.new('L', (size, size), 0); d = ImageDraw.Draw(g); c = size/2
    if kind == 'restart':
        arc_arrow(d, c, c + size*0.02, size*0.26, size*0.13, 130, 400, size*0.17, 255)
    elif kind == 'undo':
        # a U-turn: arrow starts bottom right, goes up and curls back to point left
        w = size*0.13
        r = size*0.2
        cx, cy = c + size*0.05, c - size*0.02
        # straight tail down to the bottom right
        arc_arrow(d, cx, cy, r, w, 90, -90, 0, 255)
        d.rectangle((cx - size*0.22, cy + r - w/2, cx, cy + r + w/2), fill=255)
        d.ellipse((cx - size*0.22 - w/2, cy + r - w/2, cx - size*0.22 + w/2, cy + r + w/2), fill=255)
        # arrowhead at the top end pointing left
        hx, hy = cx, cy - r; L = size*0.17
        d.polygon([(hx + 2, hy - L*0.95), (hx + 2, hy + L*0.95), (hx - L*1.1, hy)], fill=255)
        d.rectangle((hx - 2, hy - w/2, hx + 4, hy + w/2), fill=255)
    elif kind == 'pause':
        w = size*0.13; h = size*0.42
        for x in (c - size*0.12, c + size*0.12):
            d.rounded_rectangle((x - w/2, c - h/2, x + w/2, c + h/2), radius=w*0.35, fill=255)
    return g

def button(kind, base, out_path, ring=None, outline='#3a2340'):
    base = hexc(base); ol = hexc(outline)
    im = Image.new('RGBA', (N, N), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
    pad = N*0.04; R = N/2 - pad
    cx = cy = N/2
    # outline disc (also forms the bottom lip: shifted down)
    d.ellipse((cx-R, cy-R+N*0.02, cx+R, cy+R+N*0.02), fill=ol + (255,))
    d.ellipse((cx-R, cy-R, cx+R, cy+R-N*0.01), fill=ol + (255,))
    t = N*0.045                                    # outline thickness
    inner = R - t
    if ring:
        rc = hexc(ring)
        d.ellipse((cx-inner, cy-inner, cx+inner, cy+inner), fill=rc + (255,))
        inner -= N*0.05
        d.ellipse((cx-inner-N*0.012, cy-inner-N*0.012, cx+inner+N*0.012, cy+inner+N*0.012), fill=ol + (255,))
    # body: darker bottom lip, then the lighter face on top of it
    dark = tuple(int(v*0.72) for v in base)
    d.ellipse((cx-inner, cy-inner, cx+inner, cy+inner), fill=dark + (255,))
    face = Image.new('RGBA', (N, N), (0, 0, 0, 0)); fd = ImageDraw.Draw(face)
    fi = inner*0.96
    fd.ellipse((cx-fi, cy-inner, cx+fi, cy-inner+2*fi*0.94), fill=base + (255,))
    # vertical gradient on the face: lighter at the top
    grad = Image.linear_gradient('L').resize((N, N))
    light = Image.new('RGBA', (N, N), tuple(min(255, int(v + (255-v)*0.35)) for v in base) + (255,))
    fmask = face.split()[3]
    lit = Image.composite(light, face, ImageChops.multiply(ImageChops.invert(grad), fmask).point(lambda v: int(v*0.85)))
    lit.putalpha(fmask)
    im.alpha_composite(lit)
    # gloss: a soft white band across the top
    gl = Image.new('L', (N, N), 0); gd = ImageDraw.Draw(gl)
    gd.ellipse((cx-inner*0.72, cy-inner*0.9, cx+inner*0.72, cy-inner*0.18), fill=120)
    gl = gl.filter(ImageFilter.GaussianBlur(N*0.02))
    im.alpha_composite(Image.merge('RGBA', (Image.new('L', (N, N), 255),)*3 + (ImageChops.multiply(gl, fmask),)))
    # symbol: white with a dark outline and a little drop under it
    g = glyph(kind, N)
    sh = g.filter(ImageFilter.MaxFilter(int(N*0.05) | 1))
    drop = Image.new('L', (N, N), 0); drop.paste(sh, (0, int(N*0.025)))
    im.alpha_composite(Image.merge('RGBA', (Image.new('L', (N, N), ol[0]), Image.new('L', (N, N), ol[1]), Image.new('L', (N, N), ol[2]), drop)))
    im.alpha_composite(Image.merge('RGBA', (Image.new('L', (N, N), ol[0]), Image.new('L', (N, N), ol[1]), Image.new('L', (N, N), ol[2]), sh)))
    im.alpha_composite(Image.merge('RGBA', (Image.new('L', (N, N), 255),)*3 + (g,)))
    im.resize((128, 128), Image.LANCZOS).save(out_path)

if __name__ == '__main__':
    o = 'hud/'
    # A: Royal Match style - coloured disc inside a gold ring
    button('restart', '#3aa7f0', o + 'A_restart.png', ring='#ffc83a')
    button('undo',    '#ff9a2e', o + 'A_undo.png',    ring='#ffc83a')
    # B: Angry Birds 2 style - plain bright disc, thick dark outline
    button('restart', '#ffcf3a', o + 'B_restart.png')
    button('undo',    '#ffcf3a', o + 'B_undo.png')
    # C: game's own colours - teal / coral, thick dark outline
    button('restart', '#38c9b4', o + 'C_restart.png')
    button('undo',    '#38c9b4', o + 'C_undo.png')
    print('ok')
