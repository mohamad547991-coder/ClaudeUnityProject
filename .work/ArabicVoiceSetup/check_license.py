import urllib.request,json
u='https://api.github.com/repos/AliMokhammad/arabicttstrain/git/trees/master?recursive=1'
r=json.load(urllib.request.urlopen(u))
for x in r['tree']:
 p=x['path']
 if any(t in p.lower() for t in ['license','copying','readme','dataset','kareem']): print(p,x.get('size'))
