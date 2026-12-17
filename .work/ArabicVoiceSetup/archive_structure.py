from pathlib import Path
import zipfile,json
p=Path('.work/ArabicVoiceSetup/vosk-model-ar-mgb2-0.4.zip')
with zipfile.ZipFile(p) as z:
 rows=[{'path':i.filename,'bytes':i.file_size} for i in z.infolist()]
 print('zip_bytes',p.stat().st_size,'uncompressed',sum(x['bytes'] for x in rows))
 print('graph_files',[x for x in rows if '/graph/' in x['path']])
 Path('.work/ArabicVoiceSetup/asr_archive_structure.json').write_text(json.dumps(rows,indent=2),encoding='utf-8')
