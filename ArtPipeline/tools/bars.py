import sys, os, numpy as np
from PIL import Image, ImageFilter
from scipy import ndimage
HERE = os.path.dirname(os.path.abspath(__file__))
DST = os.path.join(HERE, '..', '..', 'MonsterTower', 'Assets', '_Game', 'Resources', 'Art', 'blocks')
for n in sys.argv[1:]:
    a = np.array(Image.open(os.path.join(HERE, '..', 'raw', n + '.png')).convert('RGB')).astype(np.float32)
    border = np.concatenate([a[0], a[-1], a[:, 0], a[:, -1]]); bgc = np.median(border, axis=0)
    dist = np.sqrt(((a - bgc) ** 2).sum(-1))
    m = dist > 22
    m = ndimage.binary_opening(m, iterations=2)
    lab, k = ndimage.label(m); sizes = ndimage.sum(m, lab, range(1, k + 1)); m = lab == (1 + int(np.argmax(sizes)))
    m = ndimage.binary_fill_holes(m)
    alpha = Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.0))
    im = Image.fromarray(a.astype(np.uint8)).convert('RGBA'); im.putalpha(alpha)
    im = im.crop(alpha.point(lambda v: 255 if v > 30 else 0).getbbox())
    k = min(640 / im.width, 180 / im.height); im = im.resize((int(im.width * k) // 4 * 4, int(im.height * k) // 4 * 4), Image.LANCZOS)
    im.save(os.path.join(DST, n + '.png'), optimize=True); print(n, im.size)
