import urllib.request,pathlib,concurrent.futures
base='https://raw.githubusercontent.com/makehumancommunity/makehuman/master/makehuman/data/targets/'
files=['macrodetails/caucasian-male-young.target','macrodetails/caucasian-male-old.target']
files+=['expression/units/caucasian/'+s+'.target' for s in ['eye-left-closure','eye-right-closure','eyebrows-left-inner-up','eyebrows-right-inner-up','eyebrows-left-down','eyebrows-right-down','mouth-open','mouth-depression','mouth-corner-puller']]
def fetch(p):
 data=urllib.request.urlopen(base+p,timeout=20).read();(pathlib.Path('.work/CharacterSource')/pathlib.Path(p).name).write_bytes(data);return pathlib.Path(p).name,len(data)
with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
 for r in pool.map(fetch,files): print(r,flush=True)
