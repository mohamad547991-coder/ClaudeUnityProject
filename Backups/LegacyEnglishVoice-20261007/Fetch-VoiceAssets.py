from pathlib import Path
import urllib.request, zipfile, concurrent.futures
root=Path('.work/VoiceSetup'); root.mkdir(parents=True,exist_ok=True)
urls={
'vosk-android.aar':'https://repo.maven.apache.org/maven2/com/alphacephei/vosk-android/0.3.75/vosk-android-0.3.75.aar',
'vosk-model-small-en-us-0.15.zip':'https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip',
'vosk-win64.zip':'https://github.com/alphacep/vosk-api/releases/download/v0.3.45/vosk-win64-0.3.45.zip',
'en_US-libritts_r-medium.onnx':'https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/libritts_r/medium/en_US-libritts_r-medium.onnx',
'en_US-libritts_r-medium.onnx.json':'https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/libritts_r/medium/en_US-libritts_r-medium.onnx.json',
'MODEL_CARD':'https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/libritts_r/medium/MODEL_CARD',
'VOSK_LICENSE':'https://raw.githubusercontent.com/alphacep/vosk-api/master/COPYING'}
def fetch(item):
 n,u=item;p=root/n
 if not p.exists(): urllib.request.urlretrieve(u,p)
 return n,p.stat().st_size
with concurrent.futures.ThreadPoolExecutor(max_workers=4) as pool:
 for result in pool.map(fetch,urls.items()):print(result,flush=True)
for n in ['vosk-android.aar','vosk-win64.zip']:
 with zipfile.ZipFile(root/n) as z:print(n,z.namelist())
