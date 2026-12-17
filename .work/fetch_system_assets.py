from pathlib import Path
import urllib.request,zipfile,time
p=Path('.work/CharacterSource/system_assets.zip')
if not p.exists():
 request=urllib.request.urlopen('https://files2.makehumancommunity.org/asset_packs/makehuman_system_assets/makehuman_system_assets_cc0.zip',timeout=30)
 total=int(request.headers.get('Content-Length',0));last=time.monotonic();n=0
 with p.with_suffix('.partial').open('wb') as f:
  while True:
   block=request.read(1024*1024)
   if not block:break
   f.write(block);n+=len(block)
   if time.monotonic()-last>8: print(n,total,flush=True);last=time.monotonic()
 p.with_suffix('.partial').rename(p)
with zipfile.ZipFile(p) as z:
 names=z.namelist();Path('.work/CharacterSource/asset_names.txt').write_text('\n'.join(names))
 selected=[n for n in names if any(x in n for x in ['middleage_caucasian_male','male_casualsuit04','short02','low-poly','brown.png','teeth_base'])]
 for n in selected:z.extract(n,'.work/CharacterSource/system')
 print('\n'.join(selected),flush=True)
