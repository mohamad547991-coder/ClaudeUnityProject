import json, pathlib, zipfile, shutil
root=pathlib.Path('.')
for p in ['Assets/Plugins/Android/arm64-v8a','Assets/Plugins/x86_64','Assets/StreamingAssets','Assets/Resources/Dialogue','ThirdParty']:(root/p).mkdir(parents=True,exist_ok=True)
with zipfile.ZipFile('.work/VoiceSetup/vosk-android.aar') as z:
 (root/'Assets/Plugins/Android/arm64-v8a/libvosk.so').write_bytes(z.read('jni/arm64-v8a/libvosk.so'))
with zipfile.ZipFile('.work/VoiceSetup/vosk-win64.zip') as z:
 for name in z.namelist():
  if name.endswith('.dll'):(root/'Assets/Plugins/x86_64'/pathlib.Path(name).name).write_bytes(z.read(name))
shutil.copyfile('.work/VoiceSetup/vosk-model-small-en-us-0.15.zip','Assets/StreamingAssets/vosk-model-small-en-us-0.15.zip')
shutil.copyfile('.work/VoiceSetup/VOSK_LICENSE','ThirdParty/Vosk-Apache-2.0.txt')
shutil.copyfile('.work/VoiceSetup/MODEL_CARD','ThirdParty/Piper-LibriTTS-R-Model-Card.txt')
lines={
'name':'My name is Elias Corvin.',
'age':'I am forty two years old.',
'occupation':'I keep the accounts for the gallery. Receipts, payments, that sort of thing.',
'welfare':'I am not hurt. I can feel my hands. I understand this interview is being recorded.',
'welfare_hurt':'I am frightened. You hit me. Please give me a moment. My hands still feel all right.',
'account':'At the gallery, before midnight. I never went to the boathouse. I did not copy those signatures.',
'evidence':'I was there. I was afraid to say so. I still deny forging the receipts.',
'calm':'All right. I will try to calm down. Please speak slowly.',
'distress':'Please, stop. I am scared. Just give me a moment.',
'unknown':'I do not understand. Could you ask about my name, my age, my work, or what happened that night?',
}
if not (root/'Assets/Resources/Dialogue/lines.json').exists():
 (root/'Assets/Resources/Dialogue/lines.json').write_text(json.dumps({'lines':[{'id':k,'text':v} for k,v in lines.items()]},indent=2),encoding='utf8')
print((root/'ThirdParty/Piper-LibriTTS-R-Model-Card.txt').read_text())
