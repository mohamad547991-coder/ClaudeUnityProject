import pathlib,sys,json,wave
sys.path.insert(0,str(pathlib.Path('.work/VoiceSetup/python').resolve()))
from piper import PiperVoice
from piper.config import SynthesisConfig
model=pathlib.Path('.work/VoiceSetup/en_US-libritts_r-medium.onnx')
voice=PiperVoice.load(model)
speaker=voice.config.speaker_id_map.get('1089',voice.config.speaker_id_map.get('61',0))
print('speaker index',speaker,flush=True)
lines=json.loads(pathlib.Path('Assets/Resources/Dialogue/lines.json').read_text())['lines']
for line in lines:
 path=pathlib.Path('Assets/Resources/Dialogue')/(line['id']+'.wav')
 with wave.open(str(path),'wb') as wav:
  voice.synthesize_wav(line['text'],wav,SynthesisConfig(speaker_id=speaker,length_scale=1.26 if line['id'].startswith('distress') else 1.12))
 print(path,flush=True)
for i,text in enumerate(['What is your name?','How old are you?','Are you hurt?','What happened?','What is your job?','Calm down.']):
 with wave.open('.work/VoiceSetup/question_'+str(i)+'.wav','wb') as wav: voice.synthesize_wav(text,wav,SynthesisConfig(speaker_id=speaker))

