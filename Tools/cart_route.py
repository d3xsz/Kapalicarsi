"""Para arabası rotası: dış bölgenin yürünebilir ızgarasında (cart_grid.txt) ara noktalardan geçen kapalı halka.
Çıktı: Assets/_Project/Data/CartRoute.json (1 m aralıklı dünya noktaları) ve Tools/cart_route.png"""
import heapq, json, math
import numpy as np
from PIL import Image, ImageDraw
G={}
for l in open('Tools/cart_grid.txt').read().split('\n')[1:]:
    if l:
        x,z,y,c,zo=map(float,l.split())
        if zo==2 and c>=0.3: G[(int(x),int(z))]=(y,c)
px=[(255,185),(490,130),(708,82),(745,155),(905,128),(950,330),(990,470),(985,528),(860,558),(880,665),(903,775),(670,822),(452,878),(395,680),(275,702),(228,506),(178,322),(268,298)]
W=[(round(a/7-97),round(62-b/7)) for a,b in px]
def near(p): return min(G,key=lambda q:(q[0]-p[0])**2+(q[1]-p[1])**2-2*min(G[q][1],2))
W=[near(p) for p in W]
def astar(a,b):
    D={a:0};P={};H=[(0,a)]
    while H:
        d,u=heapq.heappop(H)
        if u==b: break
        if d>D[u]: continue
        for dx in(-1,0,1):
            for dz in(-1,0,1):
                v=(u[0]+dx,u[1]+dz)
                if v==u or v not in G: continue
                c=G[v][1]; nd=d+math.hypot(dx,dz)*(1+3*max(0,1.6-c)**2)
                if nd<D.get(v,1e9): D[v]=nd;P[v]=u;heapq.heappush(H,(nd+math.hypot(v[0]-b[0],v[1]-b[1])*0,v))
    r=[b]
    while r[-1]!=a: r.append(P[r[-1]])
    return r[::-1]
path=[]
for i in range(len(W)): path+=astar(W[i],W[(i+1)%len(W)])[:-1]
P=np.array([(x,G[(x,z)][0],z) for x,z in path],float)
def resample(P,step=1.0):
    Q=np.vstack([P,P[:1]]); s=np.r_[0,np.cumsum(np.hypot(*(np.diff(Q[:,[0,2]],axis=0)).T))]
    n=round(s[-1]/step); t=np.linspace(0,s[-1],n,endpoint=False)
    return np.c_[[np.interp(t,s,Q[:,k]) for k in range(3)]].T, s[-1]/n
C=np.zeros((170,170))
for (x,z),(y,c) in G.items(): C[x+100,z+85]=min(c,1.3)
def clr(x,z):
    i,j=int(math.floor(x)),int(math.floor(z)); u,v=x-i,z-j; i+=100;j+=85
    return C[i,j]*(1-u)*(1-v)+C[i+1,j]*u*(1-v)+C[i,j+1]*(1-u)*v+C[i+1,j+1]*u*v
P,step=resample(P)
for it in range(60):
    P=(np.roll(P,1,0)+2*P+np.roll(P,-1,0))/4
    for k in range(len(P)):
        x,_,z=P[k]
        if clr(x,z)<1.1:
            g=np.array([clr(x+.6,z)-clr(x-.6,z),clr(x,z+.6)-clr(x,z-.6)]); P[k,[0,2]]+=0.35*g
    P,step=resample(P)
cl=[min(((x-q[0])**2+(z-q[1])**2,G[q][1]) for q in G)[1] for x,_,z in P]
print(len(P),'nokta, adım',round(step,3),'en dar',min(cl),'<0.7:',sum(c<.7 for c in cl),'<1:',sum(c<1 for c in cl))
json.dump({'spacing':step,'points':[c for p in P for c in map(lambda v:round(float(v),3),p)]},open('Assets/_Project/Data/CartRoute.json','w'))
im=Image.open('Tools/cart_grid.png'); d=ImageDraw.Draw(im)
d.line([((x+97.5)*7,(62.5-z)*7) for x,_,z in list(P)+[P[0]]],fill=(255,230,80),width=3); im.save('Tools/cart_route.png')
