import urllib.request
u='https://alphacephei.com/vosk/models/vosk-model-ar-mgb2-0.4.zip'
with urllib.request.urlopen(urllib.request.Request(u,method='HEAD'),timeout=40) as r: print(dict(r.headers))
