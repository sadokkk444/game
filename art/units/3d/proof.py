"""Build the sprite pair, metadata and map contact sheet after Blender."""
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from pathlib import Path
import json,sys
root=Path(__file__).resolve().parent
tmp=root/'_study'
art=root.parents[1]
concept=Image.open(art/'concept/units.jpg')
terrain=Image.open(art/'map/fantasy/3d/unity-renders/map-light.jpg')
palette=dict(Red='d8232f',Blue='1f6fe5',Gold='f5b81c',Green='12a150',Purple='8f3fd1',Pink='ff5fae')
def fit(a,h):
    return a.resize((round(a.width*h/a.height),h),Image.Resampling.LANCZOS)
def tint(a,m,color):
    im=np.array(a).astype('f')
    t=np.array(m).astype('f')[:,:,None]/255
    dye=np.array(list(bytes.fromhex(color)))/255
    im[:,:,:3]*=1+t*(dye-1)
    return Image.fromarray(np.rint(im).astype('uint8'))
def paste(dst,a,x,y):
    dst.paste(a,(round(x-a.width/2),round(y)),a)
def review():
    sheet=Image.new('RGB',(1430,543),'#eee2d4')
    sheet.paste(concept.crop((209,67,325,241)).resize((348,522)),(0,0))
    for i,f in enumerate(['front','back','north']):
        a=Image.open(tmp/(f+'.png'))
        if i==2:
            m=Image.open(tmp/'mask.png').convert('L')
            a=tint(a,m,palette['Red'])
            a=a.crop(a.getbbox())
            paste(sheet,fit(a,36),1340,490)
        paste(sheet,a,[501,839,1214][i],6)
    sheet.save(tmp/'review.png')
if __name__=='__main__' and 'study' in sys.argv:review()

def sprites():
    raw=Image.open(tmp/'north.png')
    mat=Image.open(tmp/'mask.png').convert('L')
    assert mat.size==raw.size==(1080,1080)
    x0,y0,x1,y1=raw.getbbox()
    assert min(x0,y0,1080-x1,1080-y1)>6
    side=round(1080*400/(y1-y0))
    full=raw.resize((side,side),Image.Resampling.LANCZOS)
    # Retain antialiasing in the mask, independent of base alpha.
    mask=mat.resize(full.size,Image.Resampling.LANCZOS)
    x0,y0,x1,y1=full.getbbox()
    box=(x0-3,y0-3,x1+3,y1+3)
    grey=full.crop(box)
    m=mask.crop(box)
    m.paste(0,mask=grey.getchannel('A').point(lambda a:255 if not a else 0))
    file='sprites/infantry.png'
    dye='sprites/infantry-owner.png'
    (root/'sprites').mkdir(exist_ok=True)
    grey.save(root/file)
    m.save(root/dye)
    ppm=side/2.16
    sx=side/2-box[0]
    sy=side/2+ppm*.926*np.cos(np.deg2rad(51))-box[1]
    path=root/'sprites.json'
    db=json.loads(path.read_text()) if path.exists() else dict(coordinates="Pixels from top left canvas edge, x right, y down. Foot = projected ground origin.",sprites=[])
    db['sprites']=[r for r in db['sprites'] if r['kind']!='infantry']
    db['sprites'].append(dict(kind='infantry',variant=1,file=file,ownerFile=dye,width=grey.width,height=grey.height,pixelsPerMetre=round(ppm,5),footX=round(sx,4),footY=round(sy,4)))
    path.write_text(json.dumps(db,indent=2)+'\n')
    print(db)
    return grey,m,sx,sy
def proof():
    grey,m,sx,sy=sprites()
    paper='#f4ebdc'
    dark='#241f19'
    ink='#452f21'
    gold='#d9b77b'
    col=464
    left=404
    w=left+3*col
    start=95
    row=636
    sheet=Image.new('RGB',(w,start+row*2),paper)
    draw=ImageDraw.Draw(sheet)
    def label(x,y,t,size=19,face='segoeuib',fill=ink,anchor='lm'):
        try: f=ImageFont.truetype(face+'.ttf',size)
        except OSError:f=ImageFont.load_default(size)
        draw.text((x,y),t,fill,font=f,anchor=anchor)
    draw.rectangle((0,0,w,start),dark)
    label(32,46,'Infantry',51,'georgia',paper)
    label(left+20,48,'MAP SPRITES',20,'segoeuib',gold)
    label(left+210,47,'400 px   /   120 px   /   36 px',24,'georgia',paper)
    label(w-35,47,'9,858 triangles    /    1,024 px colour atlas',21,'segoeui',paper,'rm')
    def rule(y):
        draw.line((30,y,left-30,y),'#c7af92',2)
    label(32,133,'CONCEPT',19)
    a=fit(concept.crop((209,67,325,241)),466)
    sheet.paste(a,((left-a.width)//2,165))
    a=fit(concept.crop((326,68,502,241)),285)
    sheet.paste(a,((left-a.width)//2,642))
    rule(953)
    label(32,991,'GAME MESH',19)
    label(32,1023,'Neutral owner material',19,'segoeui')
    for i,name in enumerate(['game-front','game-back']):
        a=Image.open(tmp/(name+'.png'))
        paste(sheet,fit(a.crop(a.getbbox()),261),103+i*196,1062)
    grass=terrain.crop((707,541,839,663)).resize((col,430),Image.Resampling.BICUBIC)
    medium=terrain.crop((703,557,847,655)).resize((232,158),Image.Resampling.BICUBIC)
    small=terrain.crop((658,526,890,684))
    for i,(name,color) in enumerate(palette.items()):
        x=left+i%3*col
        y=start+i//3*row
        draw.rectangle((x,y,x+col,y+48),'#392f26')
        draw.ellipse((x+22,y+15,x+40,y+33),fill='#'+color)
        label(x+56,y+24,name,24,'georgia',paper)
        label(x+col-22,y+24,'#'+color,17,'segoeui',gold,'rm')
        sheet.paste(grass,(x,y+48))
        sheet.paste(medium,(x,y+478))
        sheet.paste(small,(x+232,y+478))
        draw.line((x+232,y+478,x+232,y+row),dark,2)
        a=tint(grey,m,color)
        for px,cx,cy in [(400,x+col//2,y+63),(120,x+116,y+496),(36,x+348,y+544)]:
            # Soft contact only on the comparison sheet. Raw sprites are shadowless.
            size=px/grey.height
            b=fit(a,px)
            sh=Image.new('RGBA',(px,px//2))
            q=ImageDraw.Draw(sh)
            q.ellipse((.215*px,.162*px,.745*px,.343*px),(26,14,8,161))
            sh=sh.filter(ImageFilter.GaussianBlur(.035*px))
            paste(sheet,sh,cx+(sx-grey.width/2)*size,cy+sy*size-px/4)
            paste(sheet,b,cx,cy)
        draw.line((x,y,x,y+row),dark,2)
        draw.line((x,y+478,x+col,y+478),dark,2)
    sheet.save(root/'proof.jpg',quality=88)
    sheet.resize((1197,911),Image.Resampling.LANCZOS).save(tmp/'small.png')
if __name__=='__main__' and 'study' not in sys.argv:proof()
