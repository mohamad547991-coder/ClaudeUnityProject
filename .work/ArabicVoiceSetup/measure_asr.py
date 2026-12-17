from pathlib import Path
import os,ctypes,json,time,wave,sys,struct
sys.path.insert(0,str(Path('.work/VoiceSetup/python').resolve()))
import numpy as np
root=Path('.work/ArabicVoiceSetup')
plugin=Path('Assets/Plugins/x86_64').resolve();token=os.add_dll_directory(str(plugin))
lib=ctypes.CDLL(str(plugin/'libvosk.dll'))
lib.vosk_set_log_level.argtypes=[ctypes.c_int];lib.vosk_set_log_level(-1)
lib.vosk_model_new.argtypes=[ctypes.c_char_p];lib.vosk_model_new.restype=ctypes.c_void_p
lib.vosk_recognizer_new.argtypes=[ctypes.c_void_p,ctypes.c_float];lib.vosk_recognizer_new.restype=ctypes.c_void_p
lib.vosk_recognizer_accept_waveform.argtypes=[ctypes.c_void_p,ctypes.c_char_p,ctypes.c_int];lib.vosk_recognizer_accept_waveform.restype=ctypes.c_int
lib.vosk_recognizer_final_result.argtypes=[ctypes.c_void_p];lib.vosk_recognizer_final_result.restype=ctypes.c_char_p
lib.vosk_recognizer_free.argtypes=[ctypes.c_void_p];lib.vosk_model_free.argtypes=[ctypes.c_void_p]
class Memory(ctypes.Structure):
 _fields_=[('cb',ctypes.c_ulong),('PageFaultCount',ctypes.c_ulong),('PeakWorkingSetSize',ctypes.c_size_t),('WorkingSetSize',ctypes.c_size_t),('QuotaPeakPagedPoolUsage',ctypes.c_size_t),('QuotaPagedPoolUsage',ctypes.c_size_t),('QuotaPeakNonPagedPoolUsage',ctypes.c_size_t),('QuotaNonPagedPoolUsage',ctypes.c_size_t),('PagefileUsage',ctypes.c_size_t),('PeakPagefileUsage',ctypes.c_size_t)]
def memory():
 m=Memory();m.cb=ctypes.sizeof(m);ctypes.windll.psapi.GetProcessMemoryInfo(ctypes.windll.kernel32.GetCurrentProcess(),ctypes.byref(m),m.cb)
 return {'working_mb':round(m.WorkingSetSize/2**20,1),'peak_mb':round(m.PeakWorkingSetSize/2**20,1),'private_mb':round(m.PagefileUsage/2**20,1)}
print('BASELINE',memory(),flush=True)
started=time.perf_counter();model=lib.vosk_model_new(str((root/'model/vosk-model-ar-mgb2-0.4').resolve()).encode())
if not model:raise RuntimeError('Model did not load')
print('MODEL_LOADED',round(time.perf_counter()-started,2),memory(),flush=True)
results=[]
for f in root.glob('question_*.wav'):
 with wave.open(str(f),'rb') as w:
  rate=w.getframerate();x=np.frombuffer(w.readframes(w.getnframes()),dtype='<i2').astype(np.float32)
 samples=int(len(x)*16000/rate);pcm=np.clip(np.interp(np.arange(samples)*rate/16000,np.arange(len(x)),x),-32768,32767).astype('<i2').tobytes()
 with wave.open(str(root/(f.stem+'_16k.wav')),'wb') as w:w.setnchannels(1);w.setsampwidth(2);w.setframerate(16000);w.writeframes(pcm)
 started=time.perf_counter();rec=lib.vosk_recognizer_new(model,16000)
 for at in range(0,len(pcm),8000):chunk=pcm[at:at+8000];lib.vosk_recognizer_accept_waveform(rec,chunk,len(chunk))
 result=json.loads(lib.vosk_recognizer_final_result(rec).decode('utf-8'))
 result.update(fixture=f.stem,seconds=round(time.perf_counter()-started,2),audio_seconds=len(pcm)/32000)
 lib.vosk_recognizer_free(rec);results.append(result);print(json.dumps(result,ensure_ascii=False),flush=True)
print('FINAL',memory(),flush=True);lib.vosk_model_free(model)
(root/'recognition_results.json').write_text(json.dumps(results,ensure_ascii=False,indent=2),encoding='utf-8')
