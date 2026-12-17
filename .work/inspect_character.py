import urllib.request,json,pathlib
repo=json.load(urllib.request.urlopen('https://api.github.com/repos/makehumancommunity/makehuman/git/trees/master?recursive=1',timeout=20))
paths=[p['path'] for p in repo['tree']]
print('male targets',[p for p in paths if p.endswith('.target') and ('male-young' in p or 'male-old' in p)][:14])
print('expression',[p for p in paths if p.endswith('.target') and any(s in p for s in ['expression','mouth-open','brow','blink'])][:25])
print('skin',[p for p in paths if 'skin' in p and p.endswith(('.png','.jpg','.mhmat'))][:15])
pathlib.Path('.work/CharacterSource/tree.json').write_text(json.dumps(paths))
rig=json.load(open('.work/CharacterSource/default.mhskel'));weights=json.load(open('.work/CharacterSource/default_weights.mhw'))
print('weights keys',weights.keys()); print(str(weights)[:350]);print('joints',str(rig['joints'])[:600]);print('body bones',[(n,v['parent']) for n,v in rig['bones'].items() if any(s in n for s in ['leg','arm','neck','head','spine','pelvis'])])
vs=[list(map(float,l.split()[1:])) for l in pathlib.Path('.work/CharacterSource/base.obj').read_text().splitlines() if l.startswith('v ')];print('bounds',[ (min(p[i] for p in vs),max(p[i] for p in vs)) for i in range(3)])
