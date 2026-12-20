# Puts level 5 (real tower art + the HUD and cannon from the in-game shot) onto a background: compose5.py name ground cx cell
import sys, numpy as np
sys.path.insert(0,'tools')
from PIL import Image, ImageFilter
from scipy import ndimage
import towerdraw as td
name, ground, cx, cell = sys.argv[1], float(sys.argv[2]), float(sys.argv[3]), float(sys.argv[4])
td.MON=['red','yellow']
shot=Image.open('../MonsterTower/Logs/shots/L05.png').convert('RGB'); a=np.array(shot).astype(int)
R,G,B=a[...,0],a[...,1],a[...,2]
H,W=R.shape; yy,xx=np.mgrid[0:H,0:W]
bg_top=(B>R-8)&(R>170)&(G>160); bg_bot=(R>195)&(B>165)&(R-G>15)
top=(yy<235)&~bg_top&~(((xx>780)|(xx<300))&(yy>206))&~((xx>700)&(xx<822))
top=ndimage.binary_fill_holes(ndimage.binary_closing(top,iterations=4))
lab,n=ndimage.label(top); sz=ndimage.sum(top,lab,range(1,n+1)); top=np.isin(lab,[i+1 for i in sorted(range(n),key=lambda i:-sz[i])[:3]])
bot=(yy>1430)&(((xx>230)&(xx<850))|(yy>1700)&((xx<200)|(xx>880)))&~bg_bot
bot=ndimage.binary_fill_holes(ndimage.binary_opening(bot,iterations=1))
lab,n=ndimage.label(bot); sz=ndimage.sum(bot,lab,range(1,n+1)); bot=np.isin(lab,[i+1 for i,s in enumerate(sz) if s>1500])
scene=Image.open(f'raw/{name}.png').convert('RGB').resize((1080,1920),Image.LANCZOS)
im=td.draw(4,scene,cell=cell,x0=cx-3.5*cell/2,ground=ground)
al=Image.fromarray(((top|bot)*255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1))
lay=shot.convert('RGBA'); lay.putalpha(al); im.alpha_composite(lay)
im.convert('RGB').save(f'hud/{name}_L5.jpg',quality=90)
