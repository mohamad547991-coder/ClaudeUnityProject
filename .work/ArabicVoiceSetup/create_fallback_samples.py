import json,pathlib
p=pathlib.Path('.work/ArabicVoiceSetup');s=json.loads((p/'samples.json').read_text(encoding='utf-8'))
(p/'fallback-sample-lines.json').write_text(json.dumps({'lines':[{'id':k,'text':v} for k,v in s.items() if k.startswith('sample_')]},ensure_ascii=False,indent=2),encoding='utf-8')
