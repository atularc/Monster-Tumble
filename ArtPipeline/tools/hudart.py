# Exports the HUD widgets (no text: labels and numbers are TextMesh Pro in the scene).
import sys; sys.path.insert(0, 'tools'); import hudmock as h
from PIL import Image
OUT = '../MonsterTower/Assets/_Game/Resources/Art/ui/'
FR = h.hexc('#5b6cf2'); TAB = h.hexc('#ff8a3d'); M = 16
def panel(name, w, hh, tabw, ins):
    im = Image.new('RGBA', (w + 2*M, 24 + M + hh + 8 + 30), (0, 0, 0, 0))
    bx, by = M, 24 + M
    h.clay_box(im, (bx, by, bx + w, by + hh), 30, FR)
    if tabw: h.clay_box(im, (bx + w//2 - tabw//2, by - 24, bx + w//2 + tabw//2, by + 20), 22, TAB, ow=5, lip=5)
    x0, y0, x1, y1 = ins; h.inset(im, (bx + x0, by + y0, bx + x1, by + y1), 20)
    im.save(OUT + name + '.png'); print(name, im.size)
panel('hud_panel', 220, 140, 150, (24, 34, 196, 116))
panel('hud_goal', 300, 170, 170, (26, 36, 274, 144))
panel('hud_btn', 148, 136, 0, (20, 22, 128, 116))
import shutil
for k in ('restart', 'undo'): shutil.copy(f'hud/glyph_{k}.png', OUT + f'hud_{k}.png')
