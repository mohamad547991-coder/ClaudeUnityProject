"""Optional: fetch hash-verified MakeHuman CC0 assets for Bake-Character.py."""
from pathlib import Path
import hashlib, json, urllib.request
root=Path(__file__).resolve().parents[1]
destination=root/'.work/CharacterSource'
destination.mkdir(parents=True,exist_ok=True)
def digest(path):
    with path.open('rb') as source: return hashlib.file_digest(source,'sha256').hexdigest()
for item in json.loads((root/'Tools/CharacterSources.json').read_text()):
    path=destination/item['file']
    if path.exists() and digest(path)==item['sha256']:
        print('Present:',path.name);continue
    temporary=path.with_suffix(path.suffix+'.download')
    print('Downloading:',path.name,flush=True)
    with urllib.request.urlopen(item['url'],timeout=120) as source, temporary.open('wb') as output:
        while chunk:=source.read(1024*1024): output.write(chunk)
    if digest(temporary)!=item['sha256']:
        raise RuntimeError('Upstream asset changed: '+path.name+'. Inspect its source before updating the manifest.')
    temporary.replace(path)
print('Ready. Run python Tools/Bake-Character.py from the project root.')
