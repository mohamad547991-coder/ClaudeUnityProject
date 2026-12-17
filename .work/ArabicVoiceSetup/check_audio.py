from pathlib import Path
import wave,array,math
for p in Path('.work/ArabicVoiceSetup/WindowsSamples').glob('*.wav'):
 with wave.open(str(p),'rb') as w:
  pcm=array.array('h',w.readframes(w.getnframes()))
  print(p.name,'seconds',round(len(pcm)/w.getframerate(),2),'rate',w.getframerate(),'channels',w.getnchannels(),'peak',round(max(abs(x) for x in pcm)/32768,3),'rms',round(math.sqrt(sum(x*x for x in pcm)/len(pcm))/32768,3))
