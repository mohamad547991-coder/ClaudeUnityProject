import pathlib,urllib.request
p=pathlib.Path('.work/VoiceSetup/en_US-libritts_r-medium.onnx')
if not p.exists():urllib.request.urlretrieve('https://huggingface.co/rhasspy/piper-voices/resolve/main/en/en_US/libritts_r/medium/en_US-libritts_r-medium.onnx',p)
print(p.stat().st_size)
