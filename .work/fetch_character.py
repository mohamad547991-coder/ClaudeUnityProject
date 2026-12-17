import urllib.request,json,pathlib
base='https://raw.githubusercontent.com/makehumancommunity/makehuman/master/'
paths=['makehuman/data/3dobjs/base.obj','makehuman/data/rigs/default.mhskel','makehuman/data/rigs/default_weights.mhw','LICENSE.md']
for path in paths:
 try:
  data=urllib.request.urlopen(base+path,timeout=25).read();p=pathlib.Path('.work/CharacterSource')/pathlib.Path(path).name;p.write_bytes(data);print(p,len(data),flush=True)
 except Exception as e:print(path,e,flush=True)
obj=pathlib.Path('.work/CharacterSource/base.obj').read_text();print('groups:',[l for l in obj.splitlines() if l.startswith('g ')][:35])
rig=json.loads(pathlib.Path('.work/CharacterSource/default.mhskel').read_text());print('rig',list(rig)); print(str(rig)[:1800])
