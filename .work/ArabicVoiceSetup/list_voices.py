import urllib.request,json
r=json.load(urllib.request.urlopen('https://huggingface.co/rhasspy/piper-voices/resolve/main/voices.json'))
for k,v in r.items():
 if k.startswith('ar_'):print(k, v.get('files'))
