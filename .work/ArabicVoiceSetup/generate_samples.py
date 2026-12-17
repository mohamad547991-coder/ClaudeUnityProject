from pathlib import Path
import sys,wave,json
sys.path.insert(0,str(Path('.work/VoiceSetup/python').resolve()))
from piper import PiperVoice
from piper.config import SynthesisConfig
voice=PiperVoice.load('.work/ArabicVoiceSetup/ar_JO-kareem-medium.onnx')
texts={
'sample_greeting':'مرحباً. اسمي إلياس كورفين. أنا مستعد للإجابة عن أسئلتك. تكلم بوضوح، وسأحاول أن أوضح ما حدث.',
'sample_age':'عمري اثنان وأربعون عاماً. كنت أعمل محاسباً في معرض الفنون.',
'sample_calm':'حسناً. سأحاول أن أهدأ. من فضلك تكلم بهدوء، وأعطني لحظة لأتذكر.',
'question_name':'ما اسمك؟',
'question_age':'كم عمرك؟',
'question_welfare':'هل أنت بخير؟',
'question_account':'ماذا حدث؟',
'question_occupation':'ما هي وظيفتك؟',
'question_calm':'اهدأ من فضلك.'}
for n,t in texts.items():
 with wave.open(str(Path('.work/ArabicVoiceSetup')/(n+'.wav')),'wb') as wav:
  voice.synthesize_wav(t,wav,SynthesisConfig(length_scale=1.1,noise_scale=.6,noise_w_scale=.7))
 print(n,flush=True)
Path('.work/ArabicVoiceSetup/samples.json').write_text(json.dumps(texts,ensure_ascii=False,indent=2),encoding='utf-8')
