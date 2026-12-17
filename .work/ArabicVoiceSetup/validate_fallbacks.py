from pathlib import Path
import wave,array,math,json,hashlib
root=Path('.work/ArabicVoiceSetup');results=[]
for line in json.loads(Path('Assets/Resources/Dialogue/lines.json').read_text(encoding='utf-8'))['lines']:
 p=Path('Assets/Resources/Dialogue')/(line['id']+'.wav')
 with wave.open(str(p),'rb') as w:
  pcm=array.array('h',w.readframes(w.getnframes()));rate=w.getframerate()
  result={'id':line['id'],'seconds':round(len(pcm)/rate,3),'sample_rate':rate,'channels':w.getnchannels(),'bits':w.getsampwidth()*8,'peak':round(max(abs(x) for x in pcm)/32768,5),'rms':round(math.sqrt(sum(x*x for x in pcm)/len(pcm))/32768,5),'clipped_samples':sum(abs(x)>=32767 for x in pcm),'sha256':hashlib.sha256(p.read_bytes()).hexdigest()}
  if result['seconds']<.4 or result['rms']<.003:raise RuntimeError('Empty or silent voice:'+p.name)
  results.append(result)
report={'voice':'Microsoft Naayf','locale':'ar-SA','clips':len(results),'total_seconds':round(sum(r['seconds'] for r in results),3),'clipped_samples':sum(r['clipped_samples'] for r in results),'results':results}
(root/'windows_fallback_validation.json').write_text(json.dumps(report,ensure_ascii=False,indent=2),encoding='utf-8')
print(json.dumps({k:v for k,v in report.items() if k!='results'},indent=2))
for r in results:print(r['id'],r['seconds'],r['peak'])
