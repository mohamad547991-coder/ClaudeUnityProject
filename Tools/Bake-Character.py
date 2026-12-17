"""Build the independent fictional avatar from MakeHuman CC0 source assets.

Inputs live in .work/CharacterSource (see ThirdParty/MakeHuman-NOTICE.txt).
No photograph or likeness reference is used. The binary is read by CharacterAvatar.
"""
from pathlib import Path
from collections import defaultdict
import json, struct, re, zipfile, shutil, math

ROOT = Path(__file__).resolve().parents[1]
SRC = ROOT / '.work/CharacterSource'
OUT = ROOT / 'Assets/Resources/Character'
OUT.mkdir(parents=True, exist_ok=True)
with zipfile.ZipFile(SRC/'system_assets.zip') as archive:
    for n in archive.namelist():
        if any(x in n for x in ('eyes/materials/brown_eye.png','eyes/low-poly/','teeth/teeth_base/','hair/short02/','skins/middleage_caucasian_male/','eyebrows/eyebrow001/','eyelashes/eyelashes01/','clothes/male_casualsuit03/','clothes/shoes01/')):
            archive.extract(n,SRC/'system')

def obj(path):
    vertices=[]; uv=[]; faces=[]; group=''
    for line in path.read_text().splitlines():
        s=line.split()
        if not s: continue
        if s[0]=='v': vertices.append(tuple(map(float,s[1:4])))
        elif s[0]=='vt': uv.append(tuple(map(float,s[1:3])))
        elif s[0]=='g': group=s[1]
        elif s[0]=='f': faces.append((group,[(int(t.split('/')[0])-1,int(t.split('/')[1])-1) for t in s[1:]]))
    return vertices,uv,faces

base,baseuv,basefaces=obj(SRC/'base.obj')
def target(name):
    d={}
    for line in (SRC/(name+'.target')).read_text().splitlines():
        if line and not line.startswith('#'):
            s=line.split();d[int(s[0])]=tuple(map(float,s[1:4]))
    return d
for name,weight in [('caucasian-male-young',0.72),('caucasian-male-old',0.28)]:
    for v,d in target(name).items(): base[v]=tuple(base[v][a]+d[a]*weight for a in range(3))
SCALE=.1
rig=json.loads((SRC/'default.mhskel').read_text())
names=[]
def add_bone(n):
    if n in names: return
    p=rig['bones'][n].get('parent')
    if p: add_bone(p)
    names.append(n)
for n in rig['bones']: add_bone(n)
indices={n:i for i,n in enumerate(names)}
weights=defaultdict(dict)
for n,rows in json.loads((SRC/'default_weights.mhw').read_text())['weights'].items():
    for v,w in rows: weights[v][indices[n]]=w
def normalized(d):
    top=sorted(((b,max(0,w)) for b,w in d.items()),key=lambda bw:-bw[1])[:4]
    if not top or sum(w for _,w in top)<1e-8: top=[(indices['root'],1)]
    total=sum(w for _,w in top)
    return [(b,w/total) for b,w in top]+[(0,0)]*(4-len(top))
expressions=['eye-left-closure','eye-right-closure','eyebrows-left-inner-up','eyebrows-right-inner-up','eyebrows-left-down','eyebrows-right-down','mouth-open','mouth-depression','mouth-corner-puller']
targets={name:target(name) for name in expressions}
def proxy(path):
    lines=path.read_text().splitlines(); verts=[]; deleted=set(); mode='';scales=[1,1,1]
    for line in lines:
        s=line.split()
        if not s or s[0].startswith('#'): continue
        if s[0] in ('x_scale','y_scale','z_scale'):
            a='xyz'.index(s[0][0]);scales[a]=abs(base[int(s[1])][a]-base[int(s[2])][a])/float(s[3])
        if s[0]=='verts': mode='verts';continue
        if s[0]=='delete_verts': mode='delete';continue
        if mode=='delete':
            for m in re.finditer(r'(\d+)\s*-\s*(\d+)|(\d+)',line):
                if m[3]: deleted.add(int(m[3]))
                else: deleted.update(range(int(m[1]),int(m[2])+1))
        elif mode=='verts' and s[0].lstrip('-').isdigit():
            if len(s)==1: verts.append(([(int(s[0]),1)],(0,0,0)))
            elif len(s)==9: verts.append((list(zip(map(int,s[:3]),map(float,s[3:6]))),tuple(float(s[a+6])*scales[a] for a in range(3))))
    return verts,deleted

specs=[
 ('Clothing','clothes/male_casualsuit03/male_casualsuit03','male_casualsuit03_diffuse.png',False),
 ('Shoes','clothes/shoes01/shoes01','shoes01_diffuse.png',False),
 ('Hair','hair/short02/short02','short02_diffuse.png',True),
 ('Eyes','eyes/low-poly/low-poly','../../eyes/materials/brown_eye.png',False),
 ('Teeth','teeth/teeth_base/teeth_base','teeth.png',False),
 ('Brows','eyebrows/eyebrow001/eyebrow001','eyebrow001.png',True),
 ('Lashes','eyelashes/eyelashes01/eyelashes01','eyelashes01.png',True),
]
meshes=[];hidden=set()
for name,relative,tex,alpha in specs:
    stem=SRC/'system'/relative
    refs,deleted=proxy(stem.with_suffix('.mhclo'))
    if name in ('Clothing','Shoes'): hidden|=deleted
    vs,uv,faces=obj(stem.with_suffix('.obj'));assert len(refs)==len(vs),(name,len(refs),len(vs))
    fitted=[];ws=[];morphs={n:[] for n in expressions}
    for references,offset in refs:
        fitted.append(tuple(sum(base[v][a]*w for v,w in references)+offset[a] for a in range(3)))
        dw=defaultdict(float)
        for v,w in references:
            for b,bw in weights[v].items(): dw[b]+=w*bw
        ws.append(normalized(dw))
        for n,t in targets.items(): morphs[n].append(tuple(sum(t.get(v,(0,0,0))[a]*w for v,w in references) for a in range(3)))
    if name=='Eyes': texture=SRC/'system/eyes/materials/brown_eye.png'
    else: texture=stem.parent/tex
    shutil.copyfile(texture,OUT/(name+'.png'))
    meshes.append((name,alpha,fitted,uv,faces,ws,morphs))
skin=SRC/'system/skins/middleage_caucasian_male/middleage_lightskinned_male_diffuse.png'
shutil.copyfile(skin,OUT/'Skin.png')
# Hidden clothed surfaces are removed, including all genital/helper geometry.
bodyfaces=[(g,f) for g,f in basefaces if g=='body' and not any(v in hidden for v,u in f)]
meshes.insert(0,('Skin',False,base,baseuv,bodyfaces,[normalized(weights[i]) for i in range(len(base))],{n:[t.get(i,(0,0,0)) for i in range(len(base))] for n,t in targets.items()}))

with (OUT/'FictionalAdult.bytes').open('wb') as out:
    def integer(x): out.write(struct.pack('<i',x))
    def floats(*x): out.write(struct.pack('<'+'f'*len(x),*x))
    def string(x): b=x.encode();integer(len(b));out.write(b)
    def joint(n):
        ids=rig['joints'][n];return [sum(base[v][a] for v in ids)/len(ids)*SCALE for a in range(3)]
    integer(3);integer(len(names))
    for n in names:
        b=rig['bones'][n];string(n);integer(indices[b['parent']] if b.get('parent') else -1)
        floats(*joint(b['head']));floats(*joint(b['tail']))
    integer(len(meshes))
    for name,alpha,vs,uv,faces,ws,morphs in meshes:
        mapping={}; order=[];triangles=[]
        for g,face in faces:
            ids=[]
            for pair in face:
                if pair not in mapping: mapping[pair]=len(order);order.append(pair)
                ids.append(mapping[pair])
            for i in range(1,len(ids)-1): triangles.extend((ids[0],ids[i],ids[i+1]))
        string(name);integer(int(alpha));integer(len(order))
        for v,u in order:
            floats(*(p*SCALE for p in vs[v]));floats(*uv[u])
            for b,w in ws[v]: integer(b);floats(w)
        integer(len(triangles))
        for i in triangles: integer(i)
        active=[n for n,ds in morphs.items() if any(any(abs(c)>1e-7 for c in ds[v]) for v,u in order)]
        integer(len(active))
        for n in active:
            string(n)
            for v,u in order: floats(*(x*SCALE for x in morphs[n][v]))
        print(name,'vertices',len(order),'triangles',len(triangles)//3,'expressions',len(active))
print('bones',len(names),'output bytes',(OUT/'FictionalAdult.bytes').stat().st_size)
