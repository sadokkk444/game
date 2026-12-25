"""Author the surface tiles at 4x resolution. Run with Python, Pillow and numpy."""
from PIL import Image, ImageDraw, ImageFilter
from pathlib import Path
import numpy as np
import random
N=1024
rng=np.random.default_rng(262)
random.seed(1661)
out=Path(__file__).resolve().parent/'_study'
out.mkdir(exist_ok=True)
tiles=Image.new('RGB',(4*N,4*N))
v,u=np.mgrid[0:N,0:N]/N
def noise(n,m=None):
    return np.array(Image.fromarray(rng.standard_normal((m or n,n)).astype('f')).resize((N,N),Image.Resampling.BICUBIC))
def peak(d,w):
    return np.exp(-(d/w)**2)
def tile(idx,hexcode,f,strokes=None):
    rgb=np.array(list(bytes.fromhex(hexcode)))
    a=Image.fromarray(np.clip(rgb*f[:,:,None],0,255).astype('uint8'))
    if strokes: strokes(ImageDraw.Draw(a))
    tiles.paste(a,((idx%4)*N,idx//4*N))
fine=noise(N)
weather=noise(14)*.046+noise(47)*.038+noise(120)*.04+fine*.055
wool=1+weather+.04*np.sin(920*u)*np.cos(1030*v)
# Ash, russet leather, boot hide, ring mail
tile(0,'895436',1+noise(40,3)*.145+noise(110,8)*.11+weather+np.sin(372*u+noise(12,3)*3)*.053)
grain=1+weather+noise(8)*.08+noise(83)*.05+np.abs(noise(145))*.05
edge=np.minimum(v,1-v)
def seam(d):
    return .29*peak(d-.028,.014)-.36*peak(d-.052,.011)+.22*peak(d-.065,.008)+.65*peak(d-.108,.009)*(np.sin(245*u)>.0)
tile(1,'77442a',grain*.91+seam(edge))
tile(2,'513127',grain+noise(40,14)*.072+.14*peak(v-.92,.1))
mail=Image.new('RGB',(N,N),'#24202a')
d=ImageDraw.Draw(mail)
for j in range(-1,18):
    for i in range(-1,47):
        x=int((i+(j%2)*.5)*N/45)
        y=int(j*N/16)
        b=(x-13,y-41,x+13,y+41)
        d.ellipse(b,outline='#120f0f',width=9)
        d.ellipse(b,outline=random.choice(['#747171','#696362','#938674']),width=6)
        d.arc(b,185,322,fill='#dbc9a7',width=3)
        d.arc(b,30,133,fill='#39343a',width=4)
        d.arc(b,210,243,fill='#fff7d7',width=4)
tiles.paste(mail,(3*N,0))
def scratches(draw):
    for i in range(650):
        x,y=random.uniform(0,N),random.uniform(0,N)
        size=random.expovariate(.035)
        a=random.uniform(0,6.28)
        draw.line((x,y,x+np.cos(a)*size,y+np.sin(a)*size),fill=random.choice(['#766557','#ddd4b7','#32251f']),width=random.choice([1,2,3]))
# Cold steel, burnished brass, gambeson, beard
metal=1+weather+noise(5)*.075+noise(12,67)*.039+fine*.032
tile(4,'92929a',metal+.29*peak(edge-.019,.018)-.15*peak(edge-.045,.015),scratches)
tile(5,'cf9e59',metal+.17*peak(edge-.042,.032),scratches)
diags=lambda t: peak((t+.5)%1-.5,.045)
tile(6,'b49b77',wool-.29*(diags(11*u+4*v)+diags(11*u-4*v)))
tile(7,'472a1e',1+weather+noise(103,6)*.24+noise(33,5)*.115)
# Neutral livery. Shade gathered folds and embroider hems.
tile(8,'cccccc',wool*.97)
fold=1+.078*np.sin(43*u+1.5*v)+.044*np.sin(71*u-2*v)
d=1-v
border=.27*peak(d-.028,.008)-.35*peak(d-.045,.009)+.2*peak(d-.06,.006)+.21*peak(d-.079-.013*np.cos(u*202),.005)
tile(9,'cccccc',wool*fold*(.79+.21*np.sin(v*2.7))+border)
r=np.hypot(u-.5,v-.5)*2
tile(10,'cecece',1.04-.21*r**3+weather+noise(70,5)*.039+.26*peak(r-.874,.007)-.23*peak(r-.894,.009))
tile(11,'bb7852',1+weather*.63+noise(6)*.05-.26*peak(v-.1,.14))
# Tarnish, pale gold, padded dark gloves, shaded wool
tile(12,'504945',metal+.31*peak(edge-.042,.03),scratches)
tile(13,'ffdb8f',metal*.98)
tile(14,'39231d',grain)
tile(15,'bababa',wool*(.87+.14*np.sin(v*2.9))+.16*peak(v-.12,.04))
tiles.save(out/'detail.png')
tiles.resize((1024,1024),Image.Resampling.LANCZOS).save(out/'Infantry.png')
