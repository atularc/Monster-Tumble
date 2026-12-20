# Draws a level's tower from its real codes with the game's own block and monster art (for scene mockups).
import json, sys
from PIL import Image
ART = '../MonsterTower/Assets/_Game/Resources/Art/'
MON = ['red', 'yellow', 'pink', 'green', 'purple', 'blue', 'orange', 'teal', 'mint']
def sprite(t, w, h):
    long = max(w, h) > min(w, h) * 1.5
    n = {'W': 'plank' if long else 'wood', 'S': 'stone_bar' if long else 'stone', 'I': 'ice_bar' if long else 'ice',
         'X': 'steel', 'T': 'tnt', 'J': 'jelly', 'B': 'barrel'}[t]
    im = Image.open(ART + 'blocks/' + n + '.png').convert('RGBA')
    return im, long and h > w
def draw(level, scene, cell, x0, ground):
    L = json.load(open('../MonsterTower/Assets/_Game/Resources/levels.json'))['levels'][level]
    im = scene.convert('RGBA'); k = 0
    for tok in L['codes'].split():
        t = tok[0]; x, y, w, h = map(float, tok[2:].split(','))
        if t == 'M':
            m = Image.open(ART + f'monsters/mon_{MON[k % len(MON)]}.png').convert('RGBA'); k += 1
            m.thumbnail((int(1.05 * cell), int(1.15 * cell)), Image.LANCZOS)
            im.alpha_composite(m, (int(x0 + (x + 0.48) * cell - m.width / 2), int(ground - y * cell - m.height))); continue
        sp, up = sprite(t, w, h)
        if up: sp = sp.rotate(90, expand=True)
        dw, dh = w * cell * 1.04, h * cell * (1.1 if not up else 1.03)
        sp = sp.resize((max(1, int(dw)), max(1, int(dh))), Image.LANCZOS)
        sh = Image.new('RGBA', sp.size, (40, 20, 50, 0)); sh.putalpha(sp.split()[3].point(lambda v: int(v * 0.3)))
        px, py = int(x0 + x * cell - (dw - w * cell) / 2), int(ground - (y + h) * cell - (dh - h * cell))
        im.alpha_composite(sh, (px + 3, py + 5)); im.alpha_composite(sp, (px, py))
    return im
