import numpy as np
from PIL import Image
L=open('Tools/cart_grid.txt').read().split('\n')[1:]
im=np.zeros((142,158,3),np.uint8)+25
for l in L:
    if not l: continue
    x,z,y,c,zo=map(float,l.split()); i=61-int(z)+1; j=int(x)+97
    col=[(60,110,160),(190,120,40),(170,50,60)][int(zo)]
    k=1.0 if c>=1.2 else .75 if c>=.7 else .45
    im[min(i,141),j]=[int(v*k) for v in col]
for l in open('Tools/cart_counters.txt'):
    if l.strip():
        x,z=map(float,l.split()); im[62-int(round(z)),int(round(x))+97]=(255,255,255)
Image.fromarray(im).resize((158*7,142*7),0).save('Tools/cart_grid.png')
